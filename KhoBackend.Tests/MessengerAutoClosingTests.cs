using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Auth;
using KhoBackend.DTOs.Social;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace KhoBackend.Tests
{
    [Collection("EnvDependentTests")]
    public class MessengerAutoClosingTests
    {
        private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true
        };

        private sealed class FakeMessengerGraphClient : IFacebookGraphClient
        {
            public List<(string Version, string PageId, string Token, string Psid, string Text)> MessengerSendCalls { get; } = new();
            public List<(string Version, string Token, string Psid)> ProfileLookups { get; } = new();

            public Task<FacebookGraphVerifyResult> VerifyPageTokenAsync(
                string graphApiVersion,
                string pageId,
                string pageAccessToken,
                CancellationToken cancellationToken = default) =>
                Task.FromResult(new FacebookGraphVerifyResult
                {
                    Success = true,
                    PageId = pageId,
                    PageName = "KhoXR Store"
                });

            public Task<FacebookGraphPublishResult> PublishPhotoPostAsync(
                string graphApiVersion,
                string pageId,
                string pageAccessToken,
                string caption,
                Stream imageStream,
                string fileName,
                string contentType,
                CancellationToken cancellationToken = default) =>
                Task.FromResult(new FacebookGraphPublishResult { Success = true, UsedPhoto = true, PostId = $"{pageId}_p1" });

            public Task<FacebookGraphPublishResult> PublishFeedPostAsync(
                string graphApiVersion,
                string pageId,
                string pageAccessToken,
                string caption,
                CancellationToken cancellationToken = default) =>
                Task.FromResult(new FacebookGraphPublishResult { Success = true, UsedPhoto = false, PostId = $"{pageId}_f1" });

            public Task<FacebookMessengerSendResult> SendMessengerTextAsync(
                string graphApiVersion,
                string pageId,
                string pageAccessToken,
                string recipientPsid,
                string text,
                CancellationToken cancellationToken = default)
            {
                lock (MessengerSendCalls)
                {
                    MessengerSendCalls.Add((graphApiVersion, pageId, pageAccessToken, recipientPsid, text));
                }

                return Task.FromResult(new FacebookMessengerSendResult
                {
                    Success = true,
                    FirstMessageId = $"m_out_{Guid.NewGuid():N}"[..16],
                    ChunksSent = 1
                });
            }

            public Task<FacebookMessengerProfile?> GetMessengerUserProfileAsync(
                string graphApiVersion,
                string pageAccessToken,
                string psid,
                CancellationToken cancellationToken = default)
            {
                lock (ProfileLookups)
                {
                    ProfileLookups.Add((graphApiVersion, pageAccessToken, psid));
                }

                return Task.FromResult<FacebookMessengerProfile?>(new FacebookMessengerProfile
                {
                    FirstName = "Nguyễn",
                    LastName = "An"
                });
            }
        }

        private sealed class RecordingHttpHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, int, string, Task<HttpResponseMessage>> _responder;
            private int _calls;

            public List<(string Url, string Body)> Requests { get; } = new();

            public RecordingHttpHandler(Func<HttpRequestMessage, int, string, Task<HttpResponseMessage>> responder)
            {
                _responder = responder;
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var attempt = Interlocked.Increment(ref _calls);
                var body = request.Content != null
                    ? await request.Content.ReadAsStringAsync(cancellationToken)
                    : string.Empty;

                lock (Requests)
                {
                    Requests.Add((request.RequestUri?.ToString() ?? string.Empty, body));
                }

                return await _responder(request, attempt, body);
            }
        }

        private sealed class FakeHttpClientFactory : IHttpClientFactory
        {
            private readonly HttpMessageHandler _handler;
            public FakeHttpClientFactory(HttpMessageHandler handler) => _handler = handler;
            public HttpClient CreateClient(string name) => new(_handler, disposeHandler: false);
        }

        private static WebApplicationFactory<Program> CreateFactory(
            string dbName,
            string tempRoot,
            IFacebookGraphClient fakeGraphClient,
            out string connStr,
            HttpMessageHandler? fakeLlmHandler = null)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JWT_SECRET_KEY")))
            {
                Environment.SetEnvironmentVariable("JWT_SECRET_KEY", "TestSecretKeyForUnitTestingWhichIsAtLeast32CharsLong!");
            }
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_USER", "msg-admin@kho.test");
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_PASSWORD", "MsgAdmin@2026!");

            connStr = SqlServerTestDb.BuildTestConnectionString(dbName);
            var capturedConnStr = connStr;
            var webRoot = Path.Combine(tempRoot, "wwwroot");
            Directory.CreateDirectory(webRoot);

            return new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
            {
                host.UseEnvironment("Production");
                host.UseWebRoot(webRoot);
                host.ConfigureAppConfiguration((_, config) =>
                {
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:DefaultConnection"] = capturedConnStr,
                        ["SeedDemoData"] = "false",
                        ["Jwt:Issuer"] = "KhoAppBackend",
                        ["Jwt:Audience"] = "KhoAppClients",
                        ["DataProtection:KeysDirectory"] = Path.Combine(tempRoot, "keys"),
                        ["Logging:RollingFile:Directory"] = Path.Combine(tempRoot, "logs"),
                        ["AiSecurity:AnonymizePiiBeforeExternalCall"] = "true",
                        ["AiSecurity:RetryBaseDelayMs"] = "5"
                    });
                });
                host.ConfigureServices(services =>
                {
                    services.RemoveAll<IFacebookGraphClient>();
                    services.AddSingleton(fakeGraphClient);

                    if (fakeLlmHandler != null)
                    {
                        services.RemoveAll<IHttpClientFactory>();
                        services.AddSingleton<IHttpClientFactory>(new FakeHttpClientFactory(fakeLlmHandler));
                    }
                });
            });
        }

        private static async Task<string> LoginAsync(HttpClient client, string email, string password)
        {
            var resp = await client.PostAsJsonAsync("/api/Auth/Login", new LoginRequestDto
            {
                Email = email,
                Password = password
            });
            resp.EnsureSuccessStatusCode();
            var dto = await resp.Content.ReadFromJsonAsync<LoginResponseDto>(JsonOpts);
            return dto!.Token;
        }

        private static async Task CleanupAsync(string? connStr, string tempRoot)
        {
            if (!string.IsNullOrWhiteSpace(connStr))
            {
                await SqlServerTestDb.DropDatabaseForceAsync(connStr);
            }

            try
            {
                if (Directory.Exists(tempRoot))
                {
                    Directory.Delete(tempRoot, recursive: true);
                }
            }
            catch
            {
                // Best-effort cleanup
            }
        }

        private static HttpResponseMessage CreateGeminiJsonResponse(object payloadObj)
        {
            var jsonText = JsonSerializer.Serialize(payloadObj);
            var envelope = JsonSerializer.Serialize(new
            {
                candidates = new[]
                {
                    new
                    {
                        content = new
                        {
                            parts = new[] { new { text = jsonText } }
                        }
                    }
                },
                usageMetadata = new
                {
                    promptTokenCount = 150,
                    candidatesTokenCount = 80,
                    totalTokenCount = 230
                }
            });

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(envelope, Encoding.UTF8, "application/json")
            };
        }

        private static string ComputeHmacSha256Signature(string appSecret, byte[] bodyBytes)
        {
            var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(appSecret), bodyBytes);
            return "sha256=" + Convert.ToHexString(hash).ToLowerInvariant();
        }

        [Fact]
        public async Task WebhookGet_VerifyChallenge_Returns200WithChallenge_And403OnMismatch_WithoutLeakingSecrets()
        {
            var dbName = $"KhoDb_Test_Msg1_{Guid.NewGuid():N}"[..22];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoMsgTest1_{Guid.NewGuid():N}");
            string? connStr = null;
            var fakeGraph = new FakeMessengerGraphClient();

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, fakeGraph, out connStr);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var token = await LoginAsync(client, "msg-admin@kho.test", "MsgAdmin@2026!");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                const string rawVerifyToken = "khoxr_verify_secret_9988";
                const string rawAppSecret = "meta_app_secret_776655";

                var putResp = await client.PutAsJsonAsync("/api/facebook/config", new UpdateFacebookPageConfigRequestDto
                {
                    PageId = "1611658945360197",
                    PageAccessToken = "EAAG_PAGE_SECRET",
                    IsMessengerBotEnabled = true,
                    WebhookVerifyToken = rawVerifyToken,
                    AppSecret = rawAppSecret,
                    MessengerOrderHoldMinutes = 120,
                    AutoCreateOrderOnCheckoutIntent = true
                });
                Assert.Equal(HttpStatusCode.OK, putResp.StatusCode);

                var getRawJson = await client.GetStringAsync("/api/facebook/config");
                Assert.DoesNotContain(rawVerifyToken, getRawJson);
                Assert.DoesNotContain(rawAppSecret, getRawJson);
                Assert.DoesNotContain("EAAG_PAGE_SECRET", getRawJson);

                var cfgDto = JsonSerializer.Deserialize<FacebookPageConfigDto>(getRawJson, JsonOpts)!;
                Assert.True(cfgDto.IsMessengerBotEnabled);
                Assert.True(cfgDto.HasWebhookVerifyToken);
                Assert.True(cfgDto.HasAppSecret);

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var cfgEntity = await db.FacebookPageConfigs.AsNoTracking().FirstAsync();
                    Assert.StartsWith("DP1:", cfgEntity.EncryptedWebhookVerifyToken);
                    Assert.StartsWith("DP1:", cfgEntity.EncryptedAppSecret);
                }

                // Anonymous GET webhook challenge test
                var anonClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

                var badResp = await anonClient.GetAsync("/api/messenger/webhook?hub.mode=subscribe&hub.verify_token=WRONG_TOKEN&hub.challenge=987654");
                Assert.Equal(HttpStatusCode.Forbidden, badResp.StatusCode);

                var okResp = await anonClient.GetAsync($"/api/messenger/webhook?hub.mode=subscribe&hub.verify_token={rawVerifyToken}&hub.challenge=challenge_ok_777");
                Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);
                var challengeText = await okResp.Content.ReadAsStringAsync();
                Assert.Equal("challenge_ok_777", challengeText);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        [Fact]
        public async Task WebhookPost_ValidatesSignature_Rejects401OnTamperedBody_AndProcessesValid200InWorker()
        {
            var dbName = $"KhoDb_Test_Msg2_{Guid.NewGuid():N}"[..22];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoMsgTest2_{Guid.NewGuid():N}");
            string? connStr = null;
            var fakeGraph = new FakeMessengerGraphClient();
            var fakeLlmHandler = new RecordingHttpHandler((_, _, _) =>
                Task.FromResult(CreateGeminiJsonResponse(new
                {
                    replyText = "Dạ chào anh/chị, shop sẵn sàng tư vấn ạ!",
                    intent = "GREETING",
                    customerName = "",
                    customerPhone = "",
                    customerAddress = "",
                    items = Array.Empty<object>(),
                    readyToCreateOrder = false
                })));

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, fakeGraph, out connStr, fakeLlmHandler);
                var adminClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var token = await LoginAsync(adminClient, "msg-admin@kho.test", "MsgAdmin@2026!");
                adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var dp = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
                    db.AiApiConfigs.Add(new AiApiConfig
                    {
                        ProviderName = "Gemini",
                        ApiKey = AiApiKeyProtector.Protect(dp, "AIzaSyMessengerSignatureTestKey"),
                        ModelName = "gemini-3.5-flash",
                        IsEnabled = true
                    });
                    await db.SaveChangesAsync();
                }

                const string appSecret = "secret_for_hmac_sha256_check";
                await adminClient.PutAsJsonAsync("/api/facebook/config", new UpdateFacebookPageConfigRequestDto
                {
                    PageId = "1611658945360197",
                    PageAccessToken = "EAAG_MSG_LIVE_TOKEN",
                    IsMessengerBotEnabled = true,
                    AppSecret = appSecret,
                    WebhookVerifyToken = "vtok_sig",
                    MessengerOrderHoldMinutes = 120,
                    AutoCreateOrderOnCheckoutIntent = true
                });

                var anonClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var webhookJson = JsonSerializer.Serialize(new
                {
                    @object = "page",
                    entry = new[]
                    {
                        new
                        {
                            id = "1611658945360197",
                            messaging = new[]
                            {
                                new
                                {
                                    sender = new { id = "psid_sig_user_1" },
                                    recipient = new { id = "1611658945360197" },
                                    message = new { mid = "mid.sig.0001", text = "Shop ơi còn hàng không ạ?" }
                                }
                            }
                        }
                    }
                });
                var bodyBytes = Encoding.UTF8.GetBytes(webhookJson);

                // Invalid signature -> 401
                using (var badReq = new HttpRequestMessage(HttpMethod.Post, "/api/messenger/webhook"))
                {
                    badReq.Content = new ByteArrayContent(bodyBytes);
                    badReq.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                    badReq.Headers.Add("X-Hub-Signature-256", "sha256=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa");
                    var badResp = await anonClient.SendAsync(badReq);
                    Assert.Equal(HttpStatusCode.Unauthorized, badResp.StatusCode);
                }

                // Valid signature -> 200 and background worker processes it
                using (var okReq = new HttpRequestMessage(HttpMethod.Post, "/api/messenger/webhook"))
                {
                    okReq.Content = new ByteArrayContent(bodyBytes);
                    okReq.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
                    okReq.Headers.Add("X-Hub-Signature-256", ComputeHmacSha256Signature(appSecret, bodyBytes));
                    var okResp = await anonClient.SendAsync(okReq);
                    Assert.Equal(HttpStatusCode.OK, okResp.StatusCode);
                }

                // Wait cleanly for MessengerWebhookWorker to deliver reply
                var deadline = DateTime.UtcNow.AddSeconds(5);
                while (DateTime.UtcNow < deadline)
                {
                    lock (fakeGraph.MessengerSendCalls)
                    {
                        if (fakeGraph.MessengerSendCalls.Count > 0)
                        {
                            break;
                        }
                    }
                    await Task.Delay(50);
                }

                Assert.Single(fakeGraph.MessengerSendCalls);
                Assert.Equal("psid_sig_user_1", fakeGraph.MessengerSendCalls[0].Psid);
                Assert.Contains("sẵn sàng tư vấn", fakeGraph.MessengerSendCalls[0].Text);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        [Fact]
        public async Task DuplicateFacebookMid_IsIdempotent_AndPiiMaskingPreservesCustomerPhoneFromRawSqlLog()
        {
            var dbName = $"KhoDb_Test_Msg3_{Guid.NewGuid():N}"[..22];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoMsgTest3_{Guid.NewGuid():N}");
            string? connStr = null;
            var fakeGraph = new FakeMessengerGraphClient();
            int seededProductId = 0;

            var fakeLlmHandler = new RecordingHttpHandler((_, _, _) =>
                Task.FromResult(CreateGeminiJsonResponse(new
                {
                    replyText = "Dạ em đã tiếp nhận thông tin đặt hàng ạ.",
                    intent = "CHECKOUT",
                    customerName = "Chị Hoa",
                    customerPhone = "[REDACTED_PHONE]",
                    customerAddress = "45 Lê Lợi, Quận 1, TP.HCM",
                    items = new[] { new { productId = seededProductId, quantity = 2 } },
                    readyToCreateOrder = true
                })));

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, fakeGraph, out connStr, fakeLlmHandler);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var token = await LoginAsync(client, "msg-admin@kho.test", "MsgAdmin@2026!");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var dp = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();

                    var cat = new Category { Name = "Cà phê" };
                    db.Categories.Add(cat);
                    await db.SaveChangesAsync();

                    var prod = new Product
                    {
                        Sku = "CF-DUP-01",
                        Name = "Cà phê Arabica Cầu Đất",
                        CategoryId = cat.Id,
                        Price = 150000m,
                        CostPrice = 95000m,
                        StockQuantity = 10,
                        MinStockLevel = 2
                    };
                    db.Products.Add(prod);
                    db.AiApiConfigs.Add(new AiApiConfig
                    {
                        ProviderName = "Gemini",
                        ApiKey = AiApiKeyProtector.Protect(dp, "AIzaSyDupTestKey123"),
                        ModelName = "gemini-3.5-flash",
                        IsEnabled = true
                    });
                    await db.SaveChangesAsync();
                    seededProductId = prod.Id;
                }

                await client.PutAsJsonAsync("/api/facebook/config", new UpdateFacebookPageConfigRequestDto
                {
                    PageId = "1611658945360197",
                    PageAccessToken = "EAAG_DUP_TEST",
                    IsMessengerBotEnabled = true,
                    MessengerOrderHoldMinutes = 120,
                    AutoCreateOrderOnCheckoutIntent = true
                });

                using var msgScope = factory.Services.CreateScope();
                var messengerSvc = msgScope.ServiceProvider.GetRequiredService<IMessengerSalesService>();

                var firstRes = await messengerSvc.HandleIncomingMessageAsync(
                    senderPsid: "psid_dup_01",
                    facebookMid: "mid.duplicate.001",
                    text: "Cho chị 2 gói cà phê Arabica về 45 Lê Lợi, Quận 1, SĐT 0912345678",
                    isEcho: false,
                    echoAppId: null,
                    sendToFacebook: true);

                Assert.True(firstRes.Processed);
                Assert.False(firstRes.DuplicateSkipped);
                Assert.NotNull(firstRes.CreatedOrderId);
                Assert.Equal(300000m, firstRes.OrderTotalAmount);

                // Ensure PiiMasker masked raw phone before calling Gemini API
                Assert.Single(fakeLlmHandler.Requests);
                Assert.DoesNotContain("0912345678", fakeLlmHandler.Requests[0].Body);
                Assert.Contains("[REDACTED_PHONE]", fakeLlmHandler.Requests[0].Body);

                // Replay the exact same FacebookMid -> must skip idempotently without creating second order
                var replayRes = await messengerSvc.HandleIncomingMessageAsync(
                    senderPsid: "psid_dup_01",
                    facebookMid: "mid.duplicate.001",
                    text: "Cho chị 2 gói cà phê Arabica về 45 Lê Lợi, Quận 1, SĐT 0912345678",
                    isEcho: false,
                    echoAppId: null,
                    sendToFacebook: true);

                Assert.False(replayRes.Processed);
                Assert.True(replayRes.DuplicateSkipped);
                Assert.Single(fakeGraph.MessengerSendCalls);

                using (var verifyScope = factory.Services.CreateScope())
                {
                    var db = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
                    Assert.Equal(1, await db.Orders.CountAsync());
                    Assert.Equal(1, await db.Customers.CountAsync());
                    var customer = await db.Customers.FirstAsync();
                    Assert.Equal("0912345678", customer.Phone);

                    var updatedProd = await db.Products.FirstAsync(p => p.Id == seededProductId);
                    Assert.Equal(8, updatedProd.StockQuantity);
                }
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        [Fact]
        public async Task AiSalesClosing_AsksWithoutOrderWhenPhoneMissing_ThenCreatesOrderWithHoldExpiresAtWhenPhoneProvided()
        {
            var dbName = $"KhoDb_Test_Msg4_{Guid.NewGuid():N}"[..22];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoMsgTest4_{Guid.NewGuid():N}");
            string? connStr = null;
            var fakeGraph = new FakeMessengerGraphClient();
            int seededProductId = 0;

            var fakeLlmHandler = new RecordingHttpHandler((_, attempt, _) =>
            {
                if (attempt == 1)
                {
                    return Task.FromResult(CreateGeminiJsonResponse(new
                    {
                        replyText = "Dạ anh/chị vui lòng cho shop xin thêm số điện thoại để giữ đơn giao tới 12 Nguyễn Trãi ạ!",
                        intent = "COLLECT_INFO",
                        customerName = "Khách Mới",
                        customerPhone = "",
                        customerAddress = "12 Nguyễn Trãi, Hà Nội",
                        items = new[] { new { productId = seededProductId, quantity = 3 } },
                        readyToCreateOrder = false
                    }));
                }

                return Task.FromResult(CreateGeminiJsonResponse(new
                {
                    replyText = "Cảm ơn anh/chị, shop đã chốt đơn ngay ạ!",
                    intent = "CHECKOUT",
                    customerName = "Minh Anh",
                    customerPhone = "0909888777",
                    customerAddress = "12 Nguyễn Trãi, Hà Nội",
                    items = new[] { new { productId = seededProductId, quantity = 3 } },
                    readyToCreateOrder = true
                }));
            });

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, fakeGraph, out connStr, fakeLlmHandler);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var token = await LoginAsync(client, "msg-admin@kho.test", "MsgAdmin@2026!");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var dp = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();

                    var cat = new Category { Name = "Thực phẩm" };
                    db.Categories.Add(cat);
                    await db.SaveChangesAsync();

                    var prod = new Product
                    {
                        Sku = "TEA-CLOSE-01",
                        Name = "Trà Ô Long Nhật Bản",
                        CategoryId = cat.Id,
                        Price = 80000m,
                        CostPrice = 50000m,
                        StockQuantity = 15,
                        MinStockLevel = 2
                    };
                    db.Products.Add(prod);
                    db.AiApiConfigs.Add(new AiApiConfig
                    {
                        ProviderName = "Gemini",
                        ApiKey = AiApiKeyProtector.Protect(dp, "AIzaSyCheckoutFlowTestKey"),
                        ModelName = "gemini-3.5-flash",
                        IsEnabled = true
                    });
                    await db.SaveChangesAsync();
                    seededProductId = prod.Id;
                }

                await client.PutAsJsonAsync("/api/facebook/config", new UpdateFacebookPageConfigRequestDto
                {
                    PageId = "1611658945360197",
                    IsMessengerBotEnabled = true,
                    MessengerOrderHoldMinutes = 90,
                    AutoCreateOrderOnCheckoutIntent = true
                });

                // Turn 1: Missing phone -> must ask for info, zero orders
                var sim1Resp = await client.PostAsJsonAsync("/api/messenger/simulate", new SimulateMessengerRequestDto
                {
                    SenderPsid = "psid_flow_1",
                    SenderName = "Minh Anh",
                    MessageText = "Đặt 3 hộp trà ô long giao tới 12 Nguyễn Trãi, Hà Nội"
                });
                Assert.Equal(HttpStatusCode.OK, sim1Resp.StatusCode);
                var sim1 = await sim1Resp.Content.ReadFromJsonAsync<SimulateMessengerResponseDto>(JsonOpts)!;
                Assert.Equal("COLLECT_INFO", sim1!.DetectedIntent);
                Assert.Null(sim1.CreatedOrderId);

                // Turn 2: Provide phone -> creates Customer, PENDING Order with HoldExpiresAt (~90m), deducts stock
                var sim2Resp = await client.PostAsJsonAsync("/api/messenger/simulate", new SimulateMessengerRequestDto
                {
                    SenderPsid = "psid_flow_1",
                    SenderName = "Minh Anh",
                    MessageText = "SĐT của mình là 0909888777"
                });
                Assert.Equal(HttpStatusCode.OK, sim2Resp.StatusCode);
                var sim2 = await sim2Resp.Content.ReadFromJsonAsync<SimulateMessengerResponseDto>(JsonOpts)!;
                Assert.Equal("CHECKOUT", sim2!.DetectedIntent);
                Assert.NotNull(sim2.CreatedOrderId);
                Assert.Equal(240000m, sim2.OrderTotalAmount);
                Assert.Contains("XÁC NHẬN ĐƠN HÀNG", sim2.ReplyText);

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var order = await db.Orders.AsNoTracking().Include(o => o.OrderItems).FirstAsync(o => o.Id == sim2.CreatedOrderId);
                    Assert.Equal("PENDING", order.Status);
                    Assert.Equal("Facebook Messenger AI", order.CreatedByName);
                    Assert.NotNull(order.HoldExpiresAt);
                    var holdDiffMinutes = (order.HoldExpiresAt!.Value - order.OrderDate).TotalMinutes;
                    Assert.InRange(holdDiffMinutes, 88, 92);

                    var prodAfter = await db.Products.AsNoTracking().FirstAsync(p => p.Id == seededProductId);
                    Assert.Equal(12, prodAfter.StockQuantity);

                    var conv = await db.MessengerConversations.AsNoTracking().FirstAsync(c => c.SenderPsid == "psid_flow_1");
                    Assert.Equal(order.Id, conv.LastOrderId);
                    Assert.NotNull(conv.LinkedCustomerId);
                }

                // Conversations list & message history APIs work for Admin
                var convs = await client.GetFromJsonAsync<List<MessengerConversationDto>>("/api/messenger/conversations?limit=10", JsonOpts);
                Assert.NotNull(convs);
                Assert.Single(convs!);
                var history = await client.GetFromJsonAsync<List<MessengerMessageLogDto>>($"/api/messenger/conversations/{convs[0].Id}/messages", JsonOpts);
                Assert.NotNull(history);
                Assert.Equal(4, history!.Count);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        [Fact]
        public async Task HumanEchoEvent_SetsIsBotPausedForHuman_UntilAdminResumes()
        {
            var dbName = $"KhoDb_Test_Msg5_{Guid.NewGuid():N}"[..22];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoMsgTest5_{Guid.NewGuid():N}");
            string? connStr = null;
            var fakeGraph = new FakeMessengerGraphClient();
            var fakeLlmHandler = new RecordingHttpHandler((_, _, _) =>
                Task.FromResult(CreateGeminiJsonResponse(new
                {
                    replyText = "Dạ AI đã hoạt động lại để hỗ trợ bạn ạ!",
                    intent = "GREETING",
                    customerName = "",
                    customerPhone = "",
                    customerAddress = "",
                    items = Array.Empty<object>(),
                    readyToCreateOrder = false
                })));

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, fakeGraph, out connStr, fakeLlmHandler);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var token = await LoginAsync(client, "msg-admin@kho.test", "MsgAdmin@2026!");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var dp = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
                    db.AiApiConfigs.Add(new AiApiConfig
                    {
                        ProviderName = "Gemini",
                        ApiKey = AiApiKeyProtector.Protect(dp, "AIzaSyEchoTestKey123"),
                        ModelName = "gemini-3.5-flash",
                        IsEnabled = true
                    });
                    await db.SaveChangesAsync();
                }

                await client.PutAsJsonAsync("/api/facebook/config", new UpdateFacebookPageConfigRequestDto
                {
                    PageId = "1611658945360197",
                    PageAccessToken = "EAAG_ECHO_TEST",
                    IsMessengerBotEnabled = true
                });

                using var msgScope = factory.Services.CreateScope();
                var messengerSvc = msgScope.ServiceProvider.GetRequiredService<IMessengerSalesService>();

                // Step 1: Human agent replies via Page inbox (isEcho == true)
                var echoRes = await messengerSvc.HandleIncomingMessageAsync(
                    senderPsid: "psid_handoff_01",
                    facebookMid: "mid.human.echo.1",
                    text: "Chào bạn, nhân viên Huy đang hỗ trợ bạn trực tiếp nhé!",
                    isEcho: true,
                    echoAppId: null,
                    sendToFacebook: true);

                Assert.True(echoRes.Processed);
                Assert.True(echoRes.IsBotPausedForHuman);
                Assert.Empty(fakeGraph.MessengerSendCalls);

                // Step 2: Subsequent customer inbound message while paused -> AI stays silent
                var pausedInbound = await messengerSvc.HandleIncomingMessageAsync(
                    senderPsid: "psid_handoff_01",
                    facebookMid: "mid.customer.while.paused",
                    text: "Cảm ơn nhân viên Huy!",
                    isEcho: false,
                    echoAppId: null,
                    sendToFacebook: true);

                Assert.True(pausedInbound.IsBotPausedForHuman);
                Assert.Equal("PAUSED_FOR_HUMAN", pausedInbound.DetectedIntent);
                Assert.Empty(fakeGraph.MessengerSendCalls);

                // Step 3: Admin resumes AI bot via API -> next customer message receives AI reply
                var toggleResp = await client.PostAsJsonAsync(
                    $"/api/messenger/conversations/{echoRes.ConversationId}/toggle-bot",
                    new ToggleMessengerBotRequestDto { IsPaused = false });
                Assert.Equal(HttpStatusCode.OK, toggleResp.StatusCode);
                var toggleDto = await toggleResp.Content.ReadFromJsonAsync<ToggleMessengerBotResponseDto>(JsonOpts)!;
                Assert.False(toggleDto!.IsBotPausedForHuman);

                var resumedInbound = await messengerSvc.HandleIncomingMessageAsync(
                    senderPsid: "psid_handoff_01",
                    facebookMid: "mid.customer.after.resume",
                    text: "Cho mình hỏi thêm nhé",
                    isEcho: false,
                    echoAppId: null,
                    sendToFacebook: true);

                Assert.False(resumedInbound.IsBotPausedForHuman);
                Assert.Single(fakeGraph.MessengerSendCalls);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }
    }
}
