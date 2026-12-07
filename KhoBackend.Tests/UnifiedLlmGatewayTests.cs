using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using KhoBackend.Data;
using KhoBackend.DTOs.Auth;
using KhoBackend.DTOs.Chat;
using KhoBackend.Models;
using KhoBackend.Services.Implementations.Copilot;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace KhoBackend.Tests
{
    [Collection("EnvDependentTests")]
    public class UnifiedLlmGatewayTests
    {
        private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true
        };

        private sealed class RecordingHttpHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, int, Task<HttpResponseMessage>> _responder;
            private int _callCount;

            public List<(string Url, string Body)> RecordedRequests { get; } = new();

            public RecordingHttpHandler(Func<HttpRequestMessage, int, Task<HttpResponseMessage>> responder)
            {
                _responder = responder;
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var attempt = Interlocked.Increment(ref _callCount);
                var body = request.Content != null
                    ? await request.Content.ReadAsStringAsync(cancellationToken)
                    : string.Empty;

                lock (RecordedRequests)
                {
                    RecordedRequests.Add((request.RequestUri?.ToString() ?? string.Empty, body));
                }

                return await _responder(request, attempt);
            }
        }

        private sealed class FakeHttpClientFactory : IHttpClientFactory
        {
            private readonly HttpMessageHandler _handler;

            public FakeHttpClientFactory(HttpMessageHandler handler)
            {
                _handler = handler;
            }

            public HttpClient CreateClient(string name) => new(_handler, disposeHandler: false);
        }

        private static WebApplicationFactory<Program> CreateFactory(
            string dbName,
            string tempRoot,
            HttpMessageHandler fakeHandler,
            Dictionary<string, string?>? extraConfig = null)
        {
            if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("JWT_SECRET_KEY")))
            {
                Environment.SetEnvironmentVariable("JWT_SECRET_KEY", "TestSecretKeyForUnitTestingWhichIsAtLeast32CharsLong!");
            }
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_USER", "ai-gw-admin@kho.test");
            Environment.SetEnvironmentVariable("KHO_BOOTSTRAP_ADMIN_PASSWORD", "AiGwAdmin@2026!");

            var connStr = SqlServerTestDb.BuildTestConnectionString(dbName);
            var webRoot = Path.Combine(tempRoot, "wwwroot");
            Directory.CreateDirectory(webRoot);

            return new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
            {
                host.UseEnvironment("Production");
                host.UseWebRoot(webRoot);
                host.ConfigureAppConfiguration((_, config) =>
                {
                    var dict = new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:DefaultConnection"] = connStr,
                        ["SeedDemoData"] = "false",
                        ["Jwt:Issuer"] = "KhoAppBackend",
                        ["Jwt:Audience"] = "KhoAppClients",
                        ["DataProtection:KeysDirectory"] = Path.Combine(tempRoot, "keys"),
                        ["Logging:RollingFile:Directory"] = Path.Combine(tempRoot, "logs"),
                        ["Metrics:ScrapeApiKey"] = "TestScrapeKey-AiGw-2026",
                        ["AiSecurity:AnonymizePiiBeforeExternalCall"] = "true",
                        ["AiSecurity:RetryBaseDelayMs"] = "5"
                    };
                    if (extraConfig != null)
                    {
                        foreach (var kv in extraConfig)
                        {
                            dict[kv.Key] = kv.Value;
                        }
                    }
                    config.AddInMemoryCollection(dict);
                });
                host.ConfigureServices(services =>
                {
                    services.RemoveAll<IHttpClientFactory>();
                    services.AddSingleton<IHttpClientFactory>(new FakeHttpClientFactory(fakeHandler));
                });
            });
        }

        private static async Task<string> LoginAdminAsync(HttpClient client)
        {
            var res = await client.PostAsJsonAsync("/api/Auth/login", new LoginRequestDto
            {
                Email = "ai-gw-admin@kho.test",
                Password = "AiGwAdmin@2026!"
            });
            res.EnsureSuccessStatusCode();
            var dto = await res.Content.ReadFromJsonAsync<LoginResponseDto>(JsonOpts);
            return dto!.Token;
        }

        private static HttpResponseMessage CreateGeminiSuccessResponse(string replyText, int promptTokens, int completionTokens)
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
                    promptTokenCount = promptTokens,
                    candidatesTokenCount = completionTokens,
                    totalTokenCount = promptTokens + completionTokens
                }
            });

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
        }

        private static void CleanupTempRoot(string tempRoot)
        {
            try
            {
                if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
            }
            catch { }
        }

        [Fact]
        public async Task AiChat_And_AiCopilot_BothRouteThrough_LlmGateway_MaskPii_And_TrackMetrics()
        {
            var dbName = $"KhoDb_Test_Gw1_{Guid.NewGuid():N}";
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoGw1_{Guid.NewGuid():N}");
            var handler = new RecordingHttpHandler((_, callIndex) =>
                Task.FromResult(CreateGeminiSuccessResponse($"Phan hoi AI Gateway lan #{callIndex}", 120, 45)));

            try
            {
                using var factory = CreateFactory(dbName, tempRoot, handler);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var token = await LoginAdminAsync(client);
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                // Seed AI Config (encrypted) + customer containing raw PII
                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var gw = scope.ServiceProvider.GetRequiredService<ILlmGatewayService>();
                    db.AiApiConfigs.Add(new AiApiConfig
                    {
                        ProviderName = "Gemini",
                        ApiKey = gw.ProtectApiKey("AIzaSyDummyTestKey1234567890"),
                        ModelName = "gemini-3.5-flash",
                        IsEnabled = true,
                        UpdatedAt = DateTime.UtcNow,
                        UpdatedBy = "test"
                    });
                    db.Customers.Add(new Customer
                    {
                        Name = "Nguyễn Văn VIP",
                        Phone = "0987654321",
                        Email = "khachhangvip@example.com",
                        TotalPurchased = 1500000m
                    });
                    await db.SaveChangesAsync();
                }

                // 1) Multi-turn AI Chat via /api/chat/ask containing raw email + phone in history and message
                var askRes = await client.PostAsJsonAsync("/api/chat/ask", new ChatAskRequestDto
                {
                    Message = "Liên hệ khách qua 0912345678 hoặc khachle@domain.vn giúp tôi",
                    History = new List<ChatHistoryItemDto>
                    {
                        new() { Role = "user", Text = "Email nhân sự là secretstaff@company.org, SĐT 0901222333" },
                        new() { Role = "model", Text = "Đã ghi nhận thông tin." }
                    }
                });
                Assert.Equal(HttpStatusCode.OK, askRes.StatusCode);
                var askDto = await askRes.Content.ReadFromJsonAsync<ChatAskResponseDto>(JsonOpts);
                Assert.NotNull(askDto);
                Assert.Contains("Phan hoi AI Gateway lan #1", askDto!.Reply);

                // 2) Copilot via /api/chat/copilot (customers module)
                var copilotRes = await client.PostAsJsonAsync("/api/chat/copilot", new ModuleCopilotRequestDto
                {
                    Module = "customers",
                    TaskType = "overview",
                    CustomPrompt = "Kiểm tra khách VIP có email backup@testmail.com và sđt 0938111222"
                });
                Assert.Equal(HttpStatusCode.OK, copilotRes.StatusCode);
                var copilotDto = await copilotRes.Content.ReadFromJsonAsync<ModuleCopilotResponseDto>(JsonOpts);
                Assert.NotNull(copilotDto);
                Assert.True(copilotDto!.UsedLiveAi);
                Assert.Contains("Phan hoi AI Gateway lan #2", copilotDto.AnalysisMarkdown);

                // Assert both calls routed through LlmGatewayService and scrubbed all raw PII
                Assert.Equal(2, handler.RecordedRequests.Count);
                foreach (var (_, body) in handler.RecordedRequests)
                {
                    Assert.DoesNotContain("0987654321", body);
                    Assert.DoesNotContain("0912345678", body);
                    Assert.DoesNotContain("0901222333", body);
                    Assert.DoesNotContain("0938111222", body);
                    Assert.DoesNotContain("khachhangvip@example.com", body);
                    Assert.DoesNotContain("khachle@domain.vn", body);
                    Assert.DoesNotContain("secretstaff@company.org", body);
                    Assert.DoesNotContain("backup@testmail.com", body);
                }

                // Assert Prometheus metrics track AI tokens and USD cost
                var metricsRes = await client.GetAsync("/metrics");
                Assert.Equal(HttpStatusCode.OK, metricsRes.StatusCode);
                var metricsText = await metricsRes.Content.ReadAsStringAsync();
                Assert.Contains("khoxr_ai_tokens_total", metricsText);
                Assert.Contains("khoxr_ai_estimated_cost_usd", metricsText);
            }
            finally
            {
                await SqlServerTestDb.DropDatabaseForceAsync(SqlServerTestDb.BuildTestConnectionString(dbName), dbName);
                CleanupTempRoot(tempRoot);
            }
        }

        [Fact]
        public async Task LlmGateway_RetriesTransient503And429_And_DoesNotRetry401()
        {
            var dbName = $"KhoDb_Test_Gw2_{Guid.NewGuid():N}";
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoGw2_{Guid.NewGuid():N}");

            int mode = 0; // 0 = transient 503 -> 429 -> 200; 1 = non-transient 401
            var handler = new RecordingHttpHandler((_, attempt) =>
            {
                if (mode == 0)
                {
                    if (attempt == 1)
                        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
                    if (attempt == 2)
                        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests));

                    var openAiOk = JsonSerializer.Serialize(new
                    {
                        choices = new[]
                        {
                            new { message = new { content = "Recovered after retries!" } }
                        },
                        usage = new { prompt_tokens = 80, completion_tokens = 20 }
                    });
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(openAiOk, Encoding.UTF8, "application/json")
                    });
                }

                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
            });

            try
            {
                using var factory = CreateFactory(dbName, tempRoot, handler);
                using var scope = factory.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var gw = scope.ServiceProvider.GetRequiredService<ILlmGatewayService>();

                db.AiApiConfigs.Add(new AiApiConfig
                {
                    ProviderName = "OpenAI",
                    ApiKey = gw.ProtectApiKey("sk-test-openai-key-1234567890"),
                    ModelName = "gpt-4o-mini",
                    IsEnabled = true,
                    UpdatedAt = DateTime.UtcNow,
                    UpdatedBy = "test"
                });
                await db.SaveChangesAsync();

                // Part A: 503 -> 429 -> 200 succeeds on attempt #3 (2 retries)
                var retryResult = await gw.GenerateAsync("sys", "user prompt", 200);
                Assert.True(retryResult.Success);
                Assert.Equal("Recovered after retries!", retryResult.Content);
                Assert.Equal(80, retryResult.PromptTokens);
                Assert.Equal(20, retryResult.CompletionTokens);
                Assert.True(retryResult.EstimatedCostUsd > 0);
                Assert.Equal(3, handler.RecordedRequests.Count);

                // Part B: 401 stops immediately without retrying
                mode = 1;
                handler.RecordedRequests.Clear();
                var unauthResult = await gw.GenerateAsync("sys", "user prompt", 200);
                Assert.False(unauthResult.Success);
                Assert.Single(handler.RecordedRequests);
            }
            finally
            {
                await SqlServerTestDb.DropDatabaseForceAsync(SqlServerTestDb.BuildTestConnectionString(dbName), dbName);
                CleanupTempRoot(tempRoot);
            }
        }

        [Fact]
        public async Task LlmGateway_WhenDailyTokenBudgetExceeded_AutoFallbacksWithoutExternalHttpCall()
        {
            var dbName = $"KhoDb_Test_Gw3_{Guid.NewGuid():N}";
            var tempRoot = Path.Combine(Path.GetTempPath(), $"KhoGw3_{Guid.NewGuid():N}");
            var handler = new RecordingHttpHandler((_, _) =>
                Task.FromResult(CreateGeminiSuccessResponse("Live AI response", 60, 40)));

            try
            {
                var extraConfig = new Dictionary<string, string?>
                {
                    ["AiSecurity:DailyTokenBudget"] = "50"
                };
                using var factory = CreateFactory(dbName, tempRoot, handler, extraConfig);
                var client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
                var token = await LoginAdminAsync(client);
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

                using (var scope = factory.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var gw = scope.ServiceProvider.GetRequiredService<ILlmGatewayService>();
                    db.AiApiConfigs.Add(new AiApiConfig
                    {
                        ProviderName = "Gemini",
                        ApiKey = gw.ProtectApiKey("AIzaSyDummyBudgetKey12345678"),
                        ModelName = "gemini-3.5-flash",
                        IsEnabled = true,
                        UpdatedAt = DateTime.UtcNow,
                        UpdatedBy = "test"
                    });
                    await db.SaveChangesAsync();
                }

                // Call 1 consumes 100 tokens (> budget 50)
                var firstCopilot = await client.PostAsJsonAsync("/api/chat/copilot", new ModuleCopilotRequestDto
                {
                    Module = "dashboard",
                    TaskType = "overview"
                });
                firstCopilot.EnsureSuccessStatusCode();
                var firstDto = await firstCopilot.Content.ReadFromJsonAsync<ModuleCopilotResponseDto>(JsonOpts);
                Assert.True(firstDto!.UsedLiveAi);
                Assert.Single(handler.RecordedRequests);

                // Call 2 (Copilot) must short-circuit cleanly to internal SQL fallback without external HTTP call
                var secondCopilot = await client.PostAsJsonAsync("/api/chat/copilot", new ModuleCopilotRequestDto
                {
                    Module = "dashboard",
                    TaskType = "overview"
                });
                secondCopilot.EnsureSuccessStatusCode();
                var secondDto = await secondCopilot.Content.ReadFromJsonAsync<ModuleCopilotResponseDto>(JsonOpts);
                Assert.False(secondDto!.UsedLiveAi);
                Assert.Equal("SQL-Copilot-Fallback", secondDto.ModelUsed);

                // Call 3 (Chat Ask) must also gracefully return SQL-Quant-Fallback without external HTTP call
                var chatAsk = await client.PostAsJsonAsync("/api/chat/ask", new ChatAskRequestDto
                {
                    Message = "Tóm tắt tình hình kho"
                });
                Assert.Equal(HttpStatusCode.OK, chatAsk.StatusCode);
                var chatDto = await chatAsk.Content.ReadFromJsonAsync<ChatAskResponseDto>(JsonOpts);
                Assert.Equal("SQL-Quant-Fallback", chatDto!.ModelUsed);

                // Still only 1 external HTTP call made!
                Assert.Single(handler.RecordedRequests);
            }
            finally
            {
                await SqlServerTestDb.DropDatabaseForceAsync(SqlServerTestDb.BuildTestConnectionString(dbName), dbName);
                CleanupTempRoot(tempRoot);
            }
        }
    }
}
