namespace KhoBackend.DTOs.Chat
{
    public class ChatHistoryItemDto
    {
        public string Role { get; set; } = "user"; // "user" | "model"
        public string Text { get; set; } = string.Empty;
    }

    public class ChatAskRequestDto
    {
        public string Message { get; set; } = string.Empty;
        public List<ChatHistoryItemDto>? History { get; set; }
    }

    public class ChatStatsDto
    {
        public int TotalProducts { get; set; }
        public int TotalStockQty { get; set; }
        public int LowStockCount { get; set; }
        public int ExpiringCount { get; set; }
        public int PendingOrders { get; set; }
        public decimal TotalDebt { get; set; }
    }

    public class ChatAskResponseDto
    {
        public string Reply { get; set; } = string.Empty;
        public string ModelUsed { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }
        public ChatStatsDto Stats { get; set; } = new();
    }

    public class AiConfigResponseDto
    {
        public string ProviderName { get; set; } = string.Empty;
        public bool HasApiKey { get; set; }
        public string MaskedApiKey { get; set; } = string.Empty;
        public string? ApiKey { get; set; }
        public string ModelName { get; set; } = string.Empty;
        public bool IsEnabled { get; set; }
        public string SystemPrompt { get; set; } = string.Empty;
        public DateTime UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }
        public bool IsAdmin { get; set; }
        public string[] RecommendedModels { get; set; } = Array.Empty<string>();
    }

    public class UpdateAiConfigRequestDto
    {
        public string? ProviderName { get; set; }
        public string? ApiKey { get; set; }
        public string? ModelName { get; set; }
        public bool? IsEnabled { get; set; }
        public string? SystemPrompt { get; set; }
    }

    public class UpdateAiConfigResponseDto
    {
        public string Message { get; set; } = string.Empty;
        public string ProviderName { get; set; } = string.Empty;
        public bool HasApiKey { get; set; }
        public string MaskedApiKey { get; set; } = string.Empty;
        public string ModelName { get; set; } = string.Empty;
        public bool IsEnabled { get; set; }
        public string? SystemPrompt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }
    }

    public class TestAiConnectionRequestDto
    {
        public string? ApiKey { get; set; }
        public string? ModelName { get; set; }
        public bool PingGenerate { get; set; } = false;
    }

    public class TestAiConnectionResponseDto
    {
        public bool Ok { get; set; }
        public string Message { get; set; } = string.Empty;
        public int? ModelsCount { get; set; }
        public string? TestedModel { get; set; }
        public string? PingReply { get; set; }
        public List<string>? AvailableModels { get; set; }
        public long LatencyMs { get; set; }
    }
}
