using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mail;
using System.Text;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Auth;
using KhoBackend.DTOs.Reports;
using KhoBackend.Helpers;
using KhoBackend.Models;
using KhoBackend.Services.Implementations.Copilot;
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
    public class EmailReportAutomationTests
    {
        private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true
        };

        private sealed class FakeEmailSenderService : IEmailSenderService
        {
            public List<EmailSendMessage> SentMessages { get; } = new();
            public Exception? ExceptionToThrow { get; set; }

            public Task SendHtmlEmailAsync(EmailSendMessage message, CancellationToken cancellationToken = default)
            {
                if (ExceptionToThrow != null)
                {
                    throw ExceptionToThrow;
                }

                lock (SentMessages)
                {
                    SentMessages.Add(message);
                }

                return Task.CompletedTask;
            }
        }

        private sealed class RecordingHttpHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, int, Task<HttpResponseMessage>> _responder;
            private int _calls;

            public List<(string Url, string Body)> Requests { get; } = new();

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
                    Requests.Add((request.RequestUri?.ToString() ?? string.Empty, body));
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
            FakeEmailSenderService fakeEmailSender,
            out string connStr,
            HttpMessageHandler? fakeLlmHandler = null)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JWT_SECRET_KEY")))
            {
                Environment.SetEnvironmentVariable("JWT_SECRET_KEY", "TestSecretKeyForUnitTestingWhichIsAtLeast32CharsLong!");
            }
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_USER", "email-admin@kho.test");
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_PASSWORD", "EmailAdmin@2026!");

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
                    services.RemoveAll<IEmailSenderService>();
                    services.AddSingleton<IEmailSenderService>(fakeEmailSender);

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
                    promptTokenCount = 150,
                    candidatesTokenCount = 80,
                    totalTokenCount = 230
                }
            });

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
        }

        [Fact]
        public async Task Config_EncryptsAppPasswordWithDp1_StripsSpaces_KeepsExistingOnBlank_AndNeverExposesSecret()
        {
            var dbName = $"KhoDb_Test_Em1_{Guid.NewGuid():N}"[..22];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoEmailTest1_{Guid.NewGuid():N}");
            string? connStr = null;
            var fakeSender = new FakeEmailSenderService();

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, fakeSender, out connStr);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var token = await LoginAsync(client, "email-admin@kho.test", "EmailAdmin@2026!");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                // 1. Invalid email must return 400
                var invalidResp = await client.PutAsJsonAsync("/api/email-reports/config", new UpdateEmailReportConfigRequestDto
                {
                    IsEnabled = true,
                    SenderEmail = "not-an-email",
                    AppPassword = "abcd efgh ijkl mnop",
                    RecipientEmails = "boss@kho.test"
                });
                Assert.Equal(HttpStatusCode.BadRequest, invalidResp.StatusCode);

                // 2. Valid update with spaced Gmail App Password
                var putResp = await client.PutAsJsonAsync("/api/email-reports/config", new UpdateEmailReportConfigRequestDto
                {
                    IsEnabled = true,
                    SenderEmail = "mailer.khoxr@gmail.com",
                    SenderName = "KhoXR Report Bot",
                    AppPassword = "  abcd efgh ijkl mnop  ",
                    RecipientEmails = "ceo@kho.test; manager@kho.test",
                    ScheduleFrequency = "Daily",
                    SendHourLocal = 21,
                    SendMinuteLocal = 30,
                    IncludeAiExecutiveSummary = true
                });
                Assert.Equal(HttpStatusCode.OK, putResp.StatusCode);
                var putJsonText = await putResp.Content.ReadAsStringAsync();
                Assert.DoesNotContain("DP1:", putJsonText);
                Assert.DoesNotContain("abcdefghijklmnop", putJsonText);
                Assert.DoesNotContain("abcd efgh", putJsonText);

                var putDto = JsonSerializer.Deserialize<EmailReportConfigDto>(putJsonText, JsonOpts)!;
                Assert.True(putDto.HasAppPassword);
                Assert.True(putDto.CanEditSmtpCredentials);
                Assert.Equal("ceo@kho.test, manager@kho.test", putDto.RecipientEmails);

                // 3. Verify SQL Server column stores DP1:-encrypted value without spaces
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var dp = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
                    var row = await db.EmailReportConfigs.AsNoTracking().FirstAsync();
                    Assert.StartsWith(EmailAppPasswordProtector.EncryptedPrefix, row.EncryptedAppPassword);
                    Assert.DoesNotContain("abcd", row.EncryptedAppPassword);
                    Assert.Equal("abcdefghijklmnop", EmailAppPasswordProtector.Unprotect(dp, row.EncryptedAppPassword));
                }

                // 4. GET /api/email-reports/config never exposes encrypted or raw password
                var getResp = await client.GetAsync("/api/email-reports/config");
                Assert.Equal(HttpStatusCode.OK, getResp.StatusCode);
                var getRaw = await getResp.Content.ReadAsStringAsync();
                Assert.DoesNotContain("DP1:", getRaw);
                Assert.DoesNotContain("EncryptedAppPassword", getRaw, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("abcdefghijklmnop", getRaw);

                // 5. PUT with blank AppPassword preserves existing encrypted password
                var updateNoPass = await client.PutAsJsonAsync("/api/email-reports/config", new UpdateEmailReportConfigRequestDto
                {
                    IsEnabled = true,
                    SenderEmail = "mailer.khoxr@gmail.com",
                    AppPassword = "",
                    RecipientEmails = "ceo@kho.test",
                    SendHourLocal = 22,
                    SendMinuteLocal = 0
                });
                Assert.Equal(HttpStatusCode.OK, updateNoPass.StatusCode);
                var updatedDto = await updateNoPass.Content.ReadFromJsonAsync<EmailReportConfigDto>(JsonOpts)!;
                Assert.True(updatedDto!.HasAppPassword);
                Assert.Equal(22, updatedDto.SendHourLocal);

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var dp = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>();
                    var row = await db.EmailReportConfigs.AsNoTracking().FirstAsync();
                    Assert.Equal("abcdefghijklmnop", EmailAppPasswordProtector.Unprotect(dp, row.EncryptedAppPassword));
                }
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        [Fact]
        public async Task SendNow_AggregatesRealSqlMetrics_RoutesThroughLlmGatewayWithFallback_AndLogsHistory()
        {
            var dbName = $"KhoDb_Test_Em2_{Guid.NewGuid():N}"[..22];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoEmailTest2_{Guid.NewGuid():N}");
            string? connStr = null;
            var fakeSender = new FakeEmailSenderService();
            var llmHandler = new RecordingHttpHandler((_, _) =>
                Task.FromResult(CreateGeminiSuccessResponse("**1. Nhận định điều hành:** Doanh số đạt đỉnh.\n**2. Cảnh báo:** Chú ý mã tồn thấp.\n**3. 3 Hành động:**\n- Nhập hàng ngay.")));

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, fakeSender, out connStr, llmHandler);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var token = await LoginAsync(client, "email-admin@kho.test", "EmailAdmin@2026!");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                // Configure email settings
                var cfgResp = await client.PutAsJsonAsync("/api/email-reports/config", new UpdateEmailReportConfigRequestDto
                {
                    IsEnabled = true,
                    SenderEmail = "report.sender@gmail.com",
                    SenderName = "KhoXR Automated",
                    AppPassword = "pass 1234 5678 wxyz",
                    RecipientEmails = "director@kho.test",
                    ScheduleFrequency = "Daily",
                    IncludeAiExecutiveSummary = true
                });
                Assert.Equal(HttpStatusCode.OK, cfgResp.StatusCode);

                // Seed real SQL business data (including XSS payload in product name + expiring batch)
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var cat = new Category { Name = "Điện tử", Description = "Test" };
                    db.Categories.Add(cat);
                    await db.SaveChangesAsync();

                    var p1 = new Product
                    {
                        Sku = "SKU-HOT-01",
                        Name = "Tai nghe Studio <script>alert('xss')</script>",
                        CategoryId = cat.Id,
                        Price = 1_000_000m,
                        CostPrice = 700_000m,
                        StockQuantity = 3,
                        MinStockLevel = 10,
                        CreatedAt = DateTime.UtcNow.AddDays(-5)
                    };
                    var p2 = new Product
                    {
                        Sku = "SKU-BATCH-02",
                        Name = "Sữa Hạt Hữu Cơ",
                        CategoryId = cat.Id,
                        Price = 200_000m,
                        CostPrice = 120_000m,
                        StockQuantity = 25,
                        MinStockLevel = 5,
                        ExpiryDate = DateTime.UtcNow.Date.AddDays(12),
                        CreatedAt = DateTime.UtcNow.AddDays(-10)
                    };
                    db.Products.AddRange(p1, p2);
                    await db.SaveChangesAsync();

                    db.ProductBatches.Add(new ProductBatch
                    {
                        ProductId = p2.Id,
                        BatchNumber = "LOT-EXP-12D",
                        Quantity = 25,
                        InitialQuantity = 30,
                        UnitCost = 120_000m,
                        ExpiryDate = DateTime.UtcNow.Date.AddDays(12),
                        CreatedAt = DateTime.UtcNow.AddDays(-10)
                    });

                    var cust = new Customer
                    {
                        Name = "Công ty Minh An",
                        Phone = "0901234567",
                        Email = "minhan@example.com"
                    };
                    db.Customers.Add(cust);
                    await db.SaveChangesAsync();

                    var completedOrder = new Order
                    {
                        CustomerId = cust.Id,
                        OrderDate = DateTime.UtcNow,
                        Status = "COMPLETED",
                        TotalAmount = 3_000_000m,
                        PaidAmount = 3_000_000m,
                        OrderItems = new List<OrderItem>
                        {
                            new() { ProductId = p1.Id, Quantity = 3, Price = 1_000_000m, CostPrice = 700_000m }
                        }
                    };
                    var pendingOrder = new Order
                    {
                        CustomerId = cust.Id,
                        OrderDate = DateTime.UtcNow,
                        Status = "PENDING",
                        TotalAmount = 1_000_000m,
                        PaidAmount = 200_000m,
                        OrderItems = new List<OrderItem>
                        {
                            new() { ProductId = p2.Id, Quantity = 5, Price = 200_000m, CostPrice = 120_000m }
                        }
                    };
                    db.Orders.AddRange(completedOrder, pendingOrder);
                    await db.SaveChangesAsync();
                }

                // Part A: No LLM key -> uses SQL-Quantitative-Fallback seamlessly
                var sendFallbackResp = await client.PostAsJsonAsync("/api/email-reports/send-now", new { });
                Assert.Equal(HttpStatusCode.OK, sendFallbackResp.StatusCode);
                var fallbackDto = await sendFallbackResp.Content.ReadFromJsonAsync<SendEmailReportNowResponseDto>(JsonOpts)!;
                Assert.True(fallbackDto!.Success);
                Assert.False(fallbackDto.UsedAiSummary);
                Assert.Equal("SQL-Quantitative-Fallback", fallbackDto.ModelUsed);

                Assert.Single(fakeSender.SentMessages);
                var mail1 = fakeSender.SentMessages[0];
                Assert.Equal("pass12345678wxyz", mail1.AppPassword);
                Assert.Contains("3.200.000", mail1.HtmlBody); // Collected revenue: 3,000,000 + 200,000
                Assert.Contains("4.000.000", mail1.HtmlBody); // Total order revenue
                Assert.Contains("SKU-HOT-01", mail1.HtmlBody);
                Assert.Contains("LOT-EXP-12D", mail1.HtmlBody);
                Assert.DoesNotContain("<script>alert('xss')</script>", mail1.HtmlBody);
                Assert.Contains("&lt;script&gt;alert(&#39;xss&#39;)&lt;/script&gt;", mail1.HtmlBody);

                // Part B: Configure Gemini key -> goes through ILlmGatewayService & fake HTTP handler
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var gw = scope.ServiceProvider.GetRequiredService<ILlmGatewayService>();
                    db.AiApiConfigs.Add(new AiApiConfig
                    {
                        ProviderName = "Gemini",
                        ApiKey = gw.ProtectApiKey("AIzaSyEmailReportTestKey123456"),
                        ModelName = "gemini-3.5-flash",
                        IsEnabled = true,
                        UpdatedAt = DateTime.UtcNow,
                        UpdatedBy = "test"
                    });
                    await db.SaveChangesAsync();
                }

                var sendAiResp = await client.PostAsJsonAsync("/api/email-reports/send-now", new SendEmailReportNowRequestDto
                {
                    OverrideRecipientEmails = "override-ceo@kho.test"
                });
                Assert.Equal(HttpStatusCode.OK, sendAiResp.StatusCode);
                var aiDto = await sendAiResp.Content.ReadFromJsonAsync<SendEmailReportNowResponseDto>(JsonOpts)!;
                Assert.True(aiDto!.Success);
                Assert.True(aiDto.UsedAiSummary);
                Assert.Equal("override-ceo@kho.test", aiDto.Recipients);
                Assert.NotEmpty(llmHandler.Requests);

                Assert.Equal(2, fakeSender.SentMessages.Count);
                var mail2 = fakeSender.SentMessages[1];
                Assert.Contains("Doanh số đạt đỉnh", mail2.HtmlBody);

                // Check logs endpoint returns both records newest-first
                var logs = await client.GetFromJsonAsync<List<EmailReportLogDto>>("/api/email-reports/logs?limit=20", JsonOpts);
                Assert.NotNull(logs);
                Assert.Equal(2, logs!.Count);
                Assert.True(logs[0].UsedAiSummary);
                Assert.False(logs[1].UsedAiSummary);
                Assert.All(logs, l => Assert.True(l.IsSuccess));
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        [Fact]
        public async Task ScheduledWorker_SendsOnlyOncePerLocalDay_AndSupportsWeeklySundaySchedule()
        {
            var dbName = $"KhoDb_Test_Em3_{Guid.NewGuid():N}"[..22];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoEmailTest3_{Guid.NewGuid():N}");
            string? connStr = null;
            var fakeSender = new FakeEmailSenderService();

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, fakeSender, out connStr);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var token = await LoginAsync(client, "email-admin@kho.test", "EmailAdmin@2026!");
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                var cfgResp = await client.PutAsJsonAsync("/api/email-reports/config", new UpdateEmailReportConfigRequestDto
                {
                    IsEnabled = true,
                    SenderEmail = "scheduler@gmail.com",
                    AppPassword = "sched app pass 9988",
                    RecipientEmails = "ops@kho.test",
                    ScheduleFrequency = "Daily",
                    SendHourLocal = 21,
                    SendMinuteLocal = 0,
                    TimeZoneId = "Asia/Ho_Chi_Minh",
                    IncludeAiExecutiveSummary = false
                });
                Assert.Equal(HttpStatusCode.OK, cfgResp.StatusCode);

                using var scope = factory.Services.CreateScope();
                var svc = scope.ServiceProvider.GetRequiredService<IAiEmailReportService>();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                // 1. Before 21:00 VN (20:59 VN = 13:59 UTC on 2026-12-07 Monday) -> must NOT send
                var beforeUtc = new DateTime(2026, 12, 7, 13, 59, 0, DateTimeKind.Utc);
                Assert.False(await svc.ProcessScheduledReportIfDueAsync(beforeUtc));
                Assert.Empty(fakeSender.SentMessages);

                // 2. At 21:05 VN (14:05 UTC on 2026-12-07) -> must send once
                var dueUtc = new DateTime(2026, 12, 7, 14, 5, 0, DateTimeKind.Utc);
                Assert.True(await svc.ProcessScheduledReportIfDueAsync(dueUtc));
                Assert.Single(fakeSender.SentMessages);

                // Verify LastSentDateLocal + EmailReportLog + AuditLog
                var cfgRow = await db.EmailReportConfigs.AsNoTracking().FirstAsync();
                Assert.Equal("2026-12-07", cfgRow.LastSentDateLocal);
                Assert.True(await db.EmailReportLogs.AsNoTracking().AnyAsync(l => l.TriggerType == "Scheduled" && l.IsSuccess));
                Assert.True(await db.AuditLogs.AsNoTracking().AnyAsync(a => a.Action == "SEND_EMAIL_REPORT_SCHEDULED"));

                // 3. Re-running at 21:15 VN same local day -> must NOT duplicate
                var laterSameDayUtc = new DateTime(2026, 12, 7, 14, 15, 0, DateTimeKind.Utc);
                Assert.False(await svc.ProcessScheduledReportIfDueAsync(laterSameDayUtc));
                Assert.Single(fakeSender.SentMessages);

                // 4. Switch to Weekly (Sunday only): Monday must skip, Sunday must send
                var trackedCfg = await db.EmailReportConfigs.FirstAsync();
                trackedCfg.ScheduleFrequency = "Weekly";
                trackedCfg.LastSentDateLocal = null;
                await db.SaveChangesAsync();

                // Monday 2026-12-07 21:05 VN -> skip
                Assert.False(await svc.ProcessScheduledReportIfDueAsync(dueUtc));
                Assert.Single(fakeSender.SentMessages);

                // Sunday 2026-12-13 21:05 VN (14:05 UTC) -> send!
                var sundayUtc = new DateTime(2026, 12, 13, 14, 5, 0, DateTimeKind.Utc);
                Assert.True(await svc.ProcessScheduledReportIfDueAsync(sundayUtc));
                Assert.Equal(2, fakeSender.SentMessages.Count);
                Assert.Contains("Báo cáo Kinh doanh Tuần", fakeSender.SentMessages[1].Subject);
                Assert.Contains("Báo cáo Tuần (7 ngày)", WebUtility.HtmlDecode(fakeSender.SentMessages[1].HtmlBody));
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }

        [Fact]
        public async Task Rbac_EmployeeBlocked403_ManagerCanEditScheduleButNotSmtp_AndSmtpErrorsAreSanitized()
        {
            var dbName = $"KhoDb_Test_Em4_{Guid.NewGuid():N}"[..22];
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoEmailTest4_{Guid.NewGuid():N}");
            string? connStr = null;
            var fakeSender = new FakeEmailSenderService();

            try
            {
                await SqlServerTestDb.EnsureOrphanedTestDatabasesSweptOnceAsync();
                using var factory = CreateFactory(dbName, tempRoot, fakeSender, out connStr);
                var adminClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var adminToken = await LoginAsync(adminClient, "email-admin@kho.test", "EmailAdmin@2026!");
                adminClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);

                // Seed Employee and Manager accounts
                var createEmp = await adminClient.PostAsJsonAsync("/api/Users", new
                {
                    name = "Nhan Vien Thuong",
                    email = "emp-email@kho.test",
                    password = "EmpPassword123!",
                    role = "Employee"
                });
                Assert.Equal(HttpStatusCode.OK, createEmp.StatusCode);

                var createMgr = await adminClient.PostAsJsonAsync("/api/Users", new
                {
                    name = "Quan Ly Kho",
                    email = "mgr-email@kho.test",
                    password = "MgrPassword123!",
                    role = "Manager"
                });
                Assert.Equal(HttpStatusCode.OK, createMgr.StatusCode);

                // Admin sets initial SMTP config
                var initPut = await adminClient.PutAsJsonAsync("/api/email-reports/config", new UpdateEmailReportConfigRequestDto
                {
                    IsEnabled = true,
                    SenderEmail = "admin-mailer@gmail.com",
                    AppPassword = "admin app pass 1234",
                    RecipientEmails = "board@kho.test"
                });
                Assert.Equal(HttpStatusCode.OK, initPut.StatusCode);

                // 1. Employee is strictly forbidden (403) across all email-reports endpoints
                var empClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var empToken = await LoginAsync(empClient, "emp-email@kho.test", "EmpPassword123!");
                empClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", empToken);

                Assert.Equal(HttpStatusCode.Forbidden, (await empClient.GetAsync("/api/email-reports/config")).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await empClient.PutAsJsonAsync("/api/email-reports/config", new UpdateEmailReportConfigRequestDto { IsEnabled = false })).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await empClient.PostAsJsonAsync("/api/email-reports/send-now", new { })).StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, (await empClient.GetAsync("/api/email-reports/logs")).StatusCode);

                // 2. Manager can view config (canEditSmtpCredentials=false), edit schedule/recipients, and send now,
                //    but is blocked 403 if trying to change SMTP host/sender or App Password
                var mgrClient = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var mgrToken = await LoginAsync(mgrClient, "mgr-email@kho.test", "MgrPassword123!");
                mgrClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", mgrToken);

                var mgrGet = await mgrClient.GetFromJsonAsync<EmailReportConfigDto>("/api/email-reports/config", JsonOpts);
                Assert.NotNull(mgrGet);
                Assert.False(mgrGet!.CanEditSmtpCredentials);

                var mgrBlockedPass = await mgrClient.PutAsJsonAsync("/api/email-reports/config", new UpdateEmailReportConfigRequestDto
                {
                    AppPassword = "hacked-password-1234"
                });
                Assert.Equal(HttpStatusCode.Forbidden, mgrBlockedPass.StatusCode);

                var mgrBlockedSender = await mgrClient.PutAsJsonAsync("/api/email-reports/config", new UpdateEmailReportConfigRequestDto
                {
                    SenderEmail = "attacker@gmail.com"
                });
                Assert.Equal(HttpStatusCode.Forbidden, mgrBlockedSender.StatusCode);

                var mgrAllowedSchedule = await mgrClient.PutAsJsonAsync("/api/email-reports/config", new UpdateEmailReportConfigRequestDto
                {
                    RecipientEmails = "board@kho.test, mgr-email@kho.test",
                    SendHourLocal = 20,
                    SendMinuteLocal = 45
                });
                Assert.Equal(HttpStatusCode.OK, mgrAllowedSchedule.StatusCode);

                // 3. Simulated SMTP failure must never leak internal ex.Message
                fakeSender.ExceptionToThrow = new SmtpException(
                    SmtpStatusCode.MustIssueStartTlsFirst,
                    "INTERNAL_SMTP_STACK_SECRET_DO_NOT_LEAK");

                var failResp = await mgrClient.PostAsJsonAsync("/api/email-reports/send-now", new { });
                Assert.Equal(HttpStatusCode.BadGateway, failResp.StatusCode);
                var failBody = await failResp.Content.ReadAsStringAsync();
                Assert.DoesNotContain("INTERNAL_SMTP_STACK_SECRET_DO_NOT_LEAK", failBody);

                var logsAfterFail = await mgrClient.GetFromJsonAsync<List<EmailReportLogDto>>("/api/email-reports/logs?limit=5", JsonOpts);
                Assert.NotNull(logsAfterFail);
                Assert.NotEmpty(logsAfterFail!);
                Assert.False(logsAfterFail[0].IsSuccess);
                Assert.DoesNotContain("INTERNAL_SMTP_STACK_SECRET_DO_NOT_LEAK", logsAfterFail[0].ErrorSummary ?? string.Empty);
            }
            finally
            {
                await CleanupAsync(connStr, tempRoot);
            }
        }
    }
}
