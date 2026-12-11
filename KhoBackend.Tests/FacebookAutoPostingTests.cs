using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Auth;
using KhoBackend.DTOs.Social;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Implementations.Social;
using KhoBackend.Services.Interfaces;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;

namespace KhoBackend.Tests
{
    [Collection("EnvDependentTests")]
    public class FacebookAutoPostingTests
    {
        private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true
        };

        private sealed class FakeFacebookGraphClient : IFacebookGraphClient
        {
            public List<(string Version, string PageId, string Token)> VerifyCalls { get; } = new();
            public List<(string Version, string PageId, string Token, string Caption, byte[] ImageBytes, string FileName, string ContentType)> PhotoCalls { get; } = new();
            public List<(string Version, string PageId, string Token, string Caption)> FeedCalls { get; } = new();

            public string PageNameToReturn { get; set; } = "KhoXR Official Store";
            public string? ExchangedTokenToReturn { get; set; }
            public bool FailNextPublish { get; set; }
            public string? NextPublishError { get; set; }

            public Task<FacebookGraphVerifyResult> VerifyPageTokenAsync(
                string graphApiVersion,
                string pageId,
                string pageAccessToken,
                CancellationToken cancellationToken = default)
            {
                VerifyCalls.Add((graphApiVersion, pageId, pageAccessToken));
                return Task.FromResult(new FacebookGraphVerifyResult
                {
                    Success = true,
                    PageId = pageId,
                    PageName = PageNameToReturn,
                    ExchangedPageAccessToken = ExchangedTokenToReturn
                });
            }

            public async Task<FacebookGraphPublishResult> PublishPhotoPostAsync(
                string graphApiVersion,
                string pageId,
                string pageAccessToken,
                string caption,
                Stream imageStream,
                string fileName,
                string contentType,
                CancellationToken cancellationToken = default)
            {
                using var ms = new MemoryStream();
                await imageStream.CopyToAsync(ms, cancellationToken);
                PhotoCalls.Add((graphApiVersion, pageId, pageAccessToken, caption, ms.ToArray(), fileName, contentType));

                if (FailNextPublish)
                {
                    FailNextPublish = false;
                    var err = NextPublishError ?? "Meta Graph (190): Token hết hạn";
                    NextPublishError = null;
                    return new FacebookGraphPublishResult
                    {
                        Success = false,
                        UsedPhoto = true,
                        ErrorSummary = err
                    };
                }

                return new FacebookGraphPublishResult
                {
                    Success = true,
                    UsedPhoto = true,
                    PostId = $"{pageId}_photo_{PhotoCalls.Count}"
                };
            }

            public Task<FacebookGraphPublishResult> PublishFeedPostAsync(
                string graphApiVersion,
                string pageId,
                string pageAccessToken,
                string caption,
                CancellationToken cancellationToken = default)
            {
                FeedCalls.Add((graphApiVersion, pageId, pageAccessToken, caption));

                if (FailNextPublish)
                {
                    FailNextPublish = false;
                    return Task.FromResult(new FacebookGraphPublishResult
                    {
                        Success = false,
                        UsedPhoto = false,
                        ErrorSummary = "Meta Graph (100): Thiếu quyền pages_manage_posts"
                    });
                }

                return Task.FromResult(new FacebookGraphPublishResult
                {
                    Success = true,
                    UsedPhoto = false,
                    PostId = $"{pageId}_feed_{FeedCalls.Count}"
                });
            }

            public Task<FacebookMessengerSendResult> SendMessengerTextAsync(
                string graphApiVersion,
                string pageId,
                string pageAccessToken,
                string recipientPsid,
                string text,
                CancellationToken cancellationToken = default)
            {
                return Task.FromResult(new FacebookMessengerSendResult
                {
                    Success = true,
                    FirstMessageId = $"m_test_{recipientPsid}",
                    ChunksSent = 1
                });
            }

            public Task<FacebookMessengerProfile?> GetMessengerUserProfileAsync(
                string graphApiVersion,
                string pageAccessToken,
                string psid,
                CancellationToken cancellationToken = default)
            {
                return Task.FromResult<FacebookMessengerProfile?>(new FacebookMessengerProfile
                {
                    FirstName = "Khách",
                    LastName = "Test"
                });
            }
        }

        private sealed class RecordingHttpHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, int, Task<HttpResponseMessage>> _responder;
            private int _calls;

            public List<(string Url, HttpMethod Method, string Body, string? ContentType)> Requests { get; } = new();

            public RecordingHttpHandler(Func<HttpRequestMessage, int, Task<HttpResponseMessage>> responder)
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
                    Requests.Add((
                        request.RequestUri?.ToString() ?? string.Empty,
                        request.Method,
                        body,
                        request.Content?.Headers.ContentType?.ToString()));
                }

                return await _responder(request, attempt);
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
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_USER", "fb-admin@kho.test");
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_PASSWORD", "FbAdmin@2026!");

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

        private static HttpResponseMessage CreateGeminiSuccessResponse(string replyText)
        {
            var payload = JsonSerializer.Serialize(new
            {
                candidates = new[]
                {
                    new
                    {
                        content = new
                        {
                            parts = new[] { new { text = replyText } }
                        }
                    }
                },
                usageMetadata = new
                {
                    promptTokenCount = 120,
                    candidatesTokenCount = 90,
                    totalTokenCount = 210
                }
            });

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
        }

        [Fact]
        public async Task FacebookGraphClient_BuildsCorrectMultipartPhoto_FeedAndVerifyRequests()
        {
            var handler = new RecordingHttpHandler((req, _) =>
            {
                var uri = req.RequestUri!.ToString();
                if (uri.Contains("/photos"))
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("{\"id\":\"111\",\"post_id\":\"999_111\"}", Encoding.UTF8, "application/json")
                    });
                }
                if (uri.Contains("/feed"))
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("{\"id\":\"999_222\"}", Encoding.UTF8, "application/json")
                    });
                }
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"id\":\"999\",\"name\":\"KhoXR Store\"}", Encoding.UTF8, "application/json")
                });
            });

            var client = new FacebookGraphClient(new FakeHttpClientFactory(handler), NullLogger<FacebookGraphClient>.Instance);

            var verify = await client.VerifyPageTokenAsync("v22.0", "999", "EAAG_TEST_TOKEN");
            Assert.True(verify.Success);
            Assert.Equal("KhoXR Store", verify.PageName);

            using var imgStream = new MemoryStream(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 });
            var photo = await client.PublishPhotoPostAsync("v22.0", "999", "EAAG_TEST_TOKEN", "Caption ảnh", imgStream, "item.jpg", "image/jpeg");
            Assert.True(photo.Success);
            Assert.True(photo.UsedPhoto);
            Assert.Equal("999_111", photo.PostId);

            var feed = await client.PublishFeedPostAsync("v22.0", "999", "EAAG_TEST_TOKEN", "Caption chữ");
            Assert.True(feed.Success);
            Assert.False(feed.UsedPhoto);
            Assert.Equal("999_222", feed.PostId);

            Assert.Contains(handler.Requests, r => r.Url.Contains("https://graph.facebook.com/v22.0/999?fields=id,name"));
            Assert.Contains(handler.Requests, r => r.Url.Contains("/999/photos") && (r.ContentType?.Contains("multipart/form-data") ?? false) && r.Body.Contains("name=source", StringComparison.OrdinalIgnoreCase) && r.Body.Contains("filename=item.jpg", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(handler.Requests, r => r.Url.Contains("/999/feed") && r.Body.Contains("message="));
        }

        [Fact]
        public async Task FacebookGraphClient_DetectsUserToken_ExchangesForPageToken_AndTranslatesPublishActionsError()
        {
            var handler = new RecordingHttpHandler((req, _) =>
            {
                var uri = req.RequestUri!.ToString();
                if (uri.Contains("/me?"))
                {
                    // Return personal User ID != Target Page ID to simulate pasting a User Access Token
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("{\"id\":\"user_888111\",\"name\":\"Nguyen Van A\"}", Encoding.UTF8, "application/json")
                    });
                }
                if (uri.Contains("fields=id,name,access_token"))
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("{\"id\":\"1611658945360197\",\"name\":\"Khoxr Store\",\"access_token\":\"EAAG_REAL_PAGE_TOKEN_999\"}", Encoding.UTF8, "application/json")
                    });
                }
                if (uri.Contains("/feed"))
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden)
                    {
                        Content = new StringContent("{\"error\":{\"message\":\"(#200) The permission(s) publish_actions are not available.\",\"code\":200}}", Encoding.UTF8, "application/json")
                    });
                }
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"id\":\"1611658945360197\",\"name\":\"Khoxr Store\"}", Encoding.UTF8, "application/json")
                });
            });

            var client = new FacebookGraphClient(new FakeHttpClientFactory(handler), NullLogger<FacebookGraphClient>.Instance);

            var verify = await client.VerifyPageTokenAsync("v22.0", "1611658945360197", "USER_TOKEN_ABC");
            Assert.True(verify.Success);
            Assert.Equal("Khoxr Store", verify.PageName);
            Assert.Equal("EAAG_REAL_PAGE_TOKEN_999", verify.ExchangedPageAccessToken);

            var failedFeed = await client.PublishFeedPostAsync("v22.0", "1611658945360197", "USER_TOKEN_ABC", "Test");
            Assert.False(failedFeed.Success);
            Assert.Contains("User Access Token", failedFeed.ErrorSummary);
            Assert.Contains("me/accounts", failedFeed.ErrorSummary);
        }

        [Fact]
        public async Task ConfigProtection_AndRbac_EncryptsToken_NeverExposesOnGet_AndBlocksEmployeeAndManagerCredEdits()
        {
            var dbName = $"KhoDb_Test_Fb1_{Guid.NewGuid():N}"[..22];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoFbTest1_{Guid.NewGuid():N}");
            string? connStr = null;
            var fakeGraph = new FakeFacebookGraphClient();

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, fakeGraph, out connStr);
                var adminClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var adminToken = await LoginAsync(adminClient, "fb-admin@kho.test", "FbAdmin@2026!");
                adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

                const string rawPageToken = "EAAG_Super_Secret_Page_Token_2026_XYZ";
                var putResp = await adminClient.PutAsJsonAsync("/api/facebook/config", new UpdateFacebookPageConfigRequestDto
                {
                    IsAutoPostEnabled = true,
                    GraphApiVersion = "v22.0",
                    PageId = "1029384756",
                    PageAccessToken = rawPageToken,
                    AutoPostTriggerType = "NearExpiry",
                    ScheduleHourLocal = 10,
                    ScheduleMinuteLocal = 30
                });
                Assert.Equal(HttpStatusCode.OK, putResp.StatusCode);

                // Verify SQL Server encrypted storage with DP1: prefix
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var dp = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
                    var row = await db.FacebookPageConfigs.AsNoTracking().FirstAsync();
                    Assert.StartsWith(FacebookPageTokenProtector.EncryptedPrefix, row.EncryptedPageAccessToken);
                    Assert.DoesNotContain(rawPageToken, row.EncryptedPageAccessToken);
                    Assert.Equal(rawPageToken, FacebookPageTokenProtector.Unprotect(dp, row.EncryptedPageAccessToken));
                }

                // GET /api/facebook/config must NEVER expose raw token or DP1 ciphertext
                var getResp = await adminClient.GetAsync("/api/facebook/config");
                Assert.Equal(HttpStatusCode.OK, getResp.StatusCode);
                var getJson = await getResp.Content.ReadAsStringAsync();
                Assert.DoesNotContain(rawPageToken, getJson);
                Assert.DoesNotContain("DP1:", getJson);
                var getDto = JsonSerializer.Deserialize<FacebookPageConfigDto>(getJson, JsonOpts)!;
                Assert.True(getDto.HasPageAccessToken);
                Assert.True(getDto.CanEditPageCredentials);

                // Verify connection persists official PageName
                var verifyResp = await adminClient.PostAsJsonAsync("/api/facebook/verify-connection", new VerifyFacebookConnectionRequestDto());
                Assert.Equal(HttpStatusCode.OK, verifyResp.StatusCode);
                var verifyDto = await verifyResp.Content.ReadFromJsonAsync<VerifyFacebookConnectionResponseDto>(JsonOpts)!;
                Assert.True(verifyDto!.Success);
                Assert.Equal("KhoXR Official Store", verifyDto.PageName);
                Assert.Single(fakeGraph.VerifyCalls);
                Assert.Equal(rawPageToken, fakeGraph.VerifyCalls[0].Token);

                // Create Employee and Manager
                await adminClient.PostAsJsonAsync("/api/Users", new
                {
                    name = "Nhan Vien",
                    email = "emp-fb@kho.test",
                    password = "EmpPassword123!",
                    role = "Employee"
                });
                await adminClient.PostAsJsonAsync("/api/Users", new
                {
                    name = "Quan Ly",
                    email = "mgr-fb@kho.test",
                    password = "MgrPassword123!",
                    role = "Manager"
                });

                var empClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                empClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(empClient, "emp-fb@kho.test", "EmpPassword123!"));
                Assert.Equal(HttpStatusCode.Forbidden, (await empClient.GetAsync("/api/facebook/config")).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await empClient.PostAsJsonAsync("/api/facebook/generate-draft", new GenerateFacebookDraftRequestDto { ProductId = 1 })).StatusCode);

                var mgrClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                mgrClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await LoginAsync(mgrClient, "mgr-fb@kho.test", "MgrPassword123!"));

                // Manager blocked 403 when attempting to alter PageId or Token
                var mgrBad = await mgrClient.PutAsJsonAsync("/api/facebook/config", new UpdateFacebookPageConfigRequestDto
                {
                    PageId = "999999999",
                    PageAccessToken = "NEW_TOKEN_BLOCKED"
                });
                Assert.Equal(HttpStatusCode.Forbidden, mgrBad.StatusCode);

                // Manager allowed to change CTA and schedule
                var mgrOk = await mgrClient.PutAsJsonAsync("/api/facebook/config", new UpdateFacebookPageConfigRequestDto
                {
                    IsAutoPostEnabled = true,
                    AutoPostTriggerType = "NearExpiryAndNew",
                    ScheduleHourLocal = 14,
                    ScheduleMinuteLocal = 15,
                    DefaultCallToAction = "Ghé ngay hôm nay!"
                });
                Assert.Equal(HttpStatusCode.OK, mgrOk.StatusCode);
                var mgrDto = await mgrOk.Content.ReadFromJsonAsync<FacebookPageConfigDto>(JsonOpts)!;
                Assert.False(mgrDto!.CanEditPageCredentials);
                Assert.Equal(14, mgrDto.ScheduleHourLocal);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        [Fact]
        public async Task AiDraft_AndManualPublish_WithLocalProductPhoto_RoutesThroughLlmGateway_AndCallsPublishPhotoPostAsync()
        {
            var dbName = $"KhoDb_Test_Fb2_{Guid.NewGuid():N}"[..22];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoFbTest2_{Guid.NewGuid():N}");
            string? connStr = null;
            var fakeGraph = new FakeFacebookGraphClient();
            var fakeLlmHandler = new RecordingHttpHandler((_, _) =>
                Task.FromResult(CreateGeminiSuccessResponse("🔥 XẢ KHO GIÁ SỐC Sữa Tươi Matcha!\n💰 Giá chỉ 150.000đ\n👉 Inbox ngay!\n#KhoXR #DealHot")));

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, fakeGraph, out connStr, fakeLlmHandler);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var token = await LoginAsync(client, "fb-admin@kho.test", "FbAdmin@2026!");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                var uploadsProductsDir = Path.Combine(tempRoot, "wwwroot", "uploads", "products");
                Directory.CreateDirectory(uploadsProductsDir);
                var expectedBytes = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46 };
                await File.WriteAllBytesAsync(Path.Combine(uploadsProductsDir, "matcha.jpg"), expectedBytes);

                int productId;
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var dp = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();

                    var cat = new Category { Name = "Đồ uống", Description = "Nước giải khát" };
                    db.Categories.Add(cat);
                    await db.SaveChangesAsync();

                    var prod = new Product
                    {
                        Sku = "MAT-001",
                        Name = "Sữa Tươi Matcha Uji",
                        CategoryId = cat.Id,
                        Price = 150000m,
                        CostPrice = 100000m,
                        StockQuantity = 30,
                        MinStockLevel = 5,
                        ImageUrl = "/uploads/products/matcha.jpg",
                        ExpiryDate = DateTime.UtcNow.AddDays(5),
                        CreatedAt = DateTime.UtcNow.AddDays(-10)
                    };
                    db.Products.Add(prod);

                    db.AiApiConfigs.Add(new AiApiConfig
                    {
                        ProviderName = "Gemini",
                        ApiKey = AiApiKeyProtector.Protect(dp, "AIzaSyFakeGeminiKeyForSocialTest"),
                        ModelName = "gemini-3.5-flash",
                        IsEnabled = true,
                        UpdatedAt = DateTime.UtcNow,
                        UpdatedBy = "fb-admin@kho.test"
                    });

                    await db.SaveChangesAsync();
                    productId = prod.Id;
                }

                await client.PutAsJsonAsync("/api/facebook/config", new UpdateFacebookPageConfigRequestDto
                {
                    IsAutoPostEnabled = false,
                    PageId = "555666777",
                    PageAccessToken = "EAAG_PHOTO_TEST_TOKEN"
                });

                // 1. AI Draft generation routes via LlmGatewayService with real SQL price & expiry context
                var draftResp = await client.PostAsJsonAsync("/api/facebook/generate-draft", new GenerateFacebookDraftRequestDto
                {
                    ProductId = productId
                });
                Assert.Equal(HttpStatusCode.OK, draftResp.StatusCode);
                var draft = await draftResp.Content.ReadFromJsonAsync<GenerateFacebookDraftResponseDto>(JsonOpts)!;
                Assert.True(draft!.UsedAi);
                Assert.True(draft.HasProductImage);
                Assert.Contains("150.000đ", draft.Caption);

                Assert.Contains(fakeLlmHandler.Requests, r =>
                {
                    var decoded = System.Text.RegularExpressions.Regex.Unescape(r.Body);
                    return decoded.Contains("150.000đ") && decoded.Contains("Sữa Tươi Matcha Uji");
                });

                // 2. Publish with product photo calls PublishPhotoPostAsync cleanly with exact local disk bytes
                var pubResp = await client.PostAsJsonAsync("/api/facebook/publish", new PublishFacebookPostRequestDto
                {
                    ProductId = productId,
                    CustomCaption = draft.Caption,
                    AttachPhoto = true
                });
                Assert.Equal(HttpStatusCode.OK, pubResp.StatusCode);
                var pub = await pubResp.Content.ReadFromJsonAsync<PublishFacebookPostResponseDto>(JsonOpts)!;
                Assert.True(pub!.Success);
                Assert.True(pub.HasPhoto);
                Assert.Equal("555666777_photo_1", pub.FacebookPostId);

                Assert.Single(fakeGraph.PhotoCalls);
                Assert.Empty(fakeGraph.FeedCalls);
                Assert.Equal("matcha.jpg", fakeGraph.PhotoCalls[0].FileName);
                Assert.Equal("image/jpeg", fakeGraph.PhotoCalls[0].ContentType);
                Assert.Equal(expectedBytes, fakeGraph.PhotoCalls[0].ImageBytes);

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    Assert.True(await db.FacebookPostLogs.AsNoTracking().AnyAsync(l => l.ProductId == productId && l.HasPhoto && l.IsSuccess));
                    Assert.True(await db.AuditLogs.AsNoTracking().AnyAsync(a => a.Action == "PUBLISH_FACEBOOK_POST"));
                }

                // 3. Auto-upgrade stored User Token when Graph returns (#200) publish_actions and retry cleanly
                fakeGraph.FailNextPublish = true;
                fakeGraph.NextPublishError = "Meta Graph (200): (#200) publish_actions is deprecated";
                fakeGraph.ExchangedTokenToReturn = "EAAG_UPGRADED_PAGE_TOKEN_777";

                var retryPubResp = await client.PostAsJsonAsync("/api/facebook/publish", new PublishFacebookPostRequestDto
                {
                    ProductId = productId,
                    CustomCaption = "Retry post caption",
                    AttachPhoto = true
                });
                Assert.Equal(HttpStatusCode.OK, retryPubResp.StatusCode);
                Assert.Equal(3, fakeGraph.PhotoCalls.Count);
                Assert.Equal("EAAG_UPGRADED_PAGE_TOKEN_777", fakeGraph.PhotoCalls[2].Token);

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var dp = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
                    var cfgRow = await db.FacebookPageConfigs.AsNoTracking().FirstAsync();
                    Assert.Equal("EAAG_UPGRADED_PAGE_TOKEN_777", FacebookPageTokenProtector.Unprotect(dp, cfgRow.EncryptedPageAccessToken));
                }
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        [Fact]
        public async Task ScheduledAutoPost_PrioritizesNearExpiryOverNewArrival_PostsOncePerDay_AndRespects7DayCooldown()
        {
            var dbName = $"KhoDb_Test_Fb3_{Guid.NewGuid():N}"[..22];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoFbTest3_{Guid.NewGuid():N}");
            string? connStr = null;
            var fakeGraph = new FakeFacebookGraphClient();

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, fakeGraph, out connStr);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var token = await LoginAsync(client, "fb-admin@kho.test", "FbAdmin@2026!");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                var baseUtc = DateTime.UtcNow;
                int nearExpiryId;
                int newArrivalId;

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var cat = new Category { Name = "Thực phẩm" };
                    db.Categories.Add(cat);
                    await db.SaveChangesAsync();

                    var pNear = new Product
                    {
                        Sku = "EXP-01",
                        Name = "Bánh Trung Thu Hạn Ngắn",
                        CategoryId = cat.Id,
                        Price = 120000m,
                        CostPrice = 80000m,
                        StockQuantity = 15,
                        MinStockLevel = 2,
                        ExpiryDate = baseUtc.Date.AddDays(6),
                        CreatedAt = baseUtc.AddDays(-20)
                    };
                    var pNew = new Product
                    {
                        Sku = "NEW-01",
                        Name = "Nước Ép Lựu Mới Nhập",
                        CategoryId = cat.Id,
                        Price = 65000m,
                        CostPrice = 40000m,
                        StockQuantity = 50,
                        MinStockLevel = 5,
                        ExpiryDate = baseUtc.Date.AddDays(180),
                        CreatedAt = baseUtc.AddHours(-12)
                    };

                    db.Products.AddRange(pNear, pNew);
                    await db.SaveChangesAsync();
                    nearExpiryId = pNear.Id;
                    newArrivalId = pNew.Id;
                }

                await client.PutAsJsonAsync("/api/facebook/config", new UpdateFacebookPageConfigRequestDto
                {
                    IsAutoPostEnabled = true,
                    PageId = "777888999",
                    PageAccessToken = "EAAG_SCHED_TOKEN",
                    AutoPostTriggerType = "NearExpiryAndNew",
                    ScheduleHourLocal = 10,
                    ScheduleMinuteLocal = 0,
                    TimeZoneId = "Asia/Ho_Chi_Minh"
                });

                using var workerScope = factory.Services.CreateScope();
                var fbService = workerScope.ServiceProvider.GetRequiredService<IAiFacebookPostService>();
                var appDb = workerScope.ServiceProvider.GetRequiredService<AppDbContext>();

                // Today 09:50 VN = 02:50 UTC -> Not due yet
                var todayDate = baseUtc.Date;
                var beforeDueUtc = new DateTime(todayDate.Year, todayDate.Month, todayDate.Day, 2, 50, 0, DateTimeKind.Utc);
                Assert.False(await fbService.RunScheduledAutoPostAsync(beforeDueUtc));
                Assert.Empty(fakeGraph.FeedCalls);

                // Today 10:05 VN = 03:05 UTC -> Due, must pick nearExpiryId first!
                var dueDay1Utc = new DateTime(todayDate.Year, todayDate.Month, todayDate.Day, 3, 5, 0, DateTimeKind.Utc);
                Assert.True(await fbService.RunScheduledAutoPostAsync(dueDay1Utc));
                Assert.Single(fakeGraph.FeedCalls);
                Assert.Contains("Bánh Trung Thu Hạn Ngắn", fakeGraph.FeedCalls[0].Caption, StringComparison.OrdinalIgnoreCase);

                var log1 = await appDb.FacebookPostLogs.AsNoTracking().OrderByDescending(l => l.Id).FirstAsync();
                Assert.Equal(nearExpiryId, log1.ProductId);
                Assert.Equal("ScheduledAutoPost", log1.TriggerType);

                // Same day 11:00 VN -> must NOT post a second time today
                var laterDay1Utc = new DateTime(todayDate.Year, todayDate.Month, todayDate.Day, 4, 0, 0, DateTimeKind.Utc);
                Assert.False(await fbService.RunScheduledAutoPostAsync(laterDay1Utc));
                Assert.Single(fakeGraph.FeedCalls);

                // Next day 10:05 VN -> nearExpiryId is in 7-day cooldown, so must pick newArrivalId!
                var dueDay2Utc = dueDay1Utc.AddDays(1);
                Assert.True(await fbService.RunScheduledAutoPostAsync(dueDay2Utc));
                Assert.Equal(2, fakeGraph.FeedCalls.Count);
                Assert.Contains("Nước Ép Lựu Mới Nhập", fakeGraph.FeedCalls[1].Caption, StringComparison.OrdinalIgnoreCase);

                var log2 = await appDb.FacebookPostLogs.AsNoTracking().OrderByDescending(l => l.Id).FirstAsync();
                Assert.Equal(newArrivalId, log2.ProductId);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }
    }
}
