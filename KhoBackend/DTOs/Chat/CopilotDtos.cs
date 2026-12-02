namespace KhoBackend.DTOs.Chat
{
    public class ModuleCopilotRequestDto
    {
        public string Module { get; set; } = "dashboard";
        public string TaskType { get; set; } = "overview";
        public List<int>? EntityIds { get; set; }
        public DateTime? DateFrom { get; set; }
        public DateTime? DateTo { get; set; }
        public string? FilterSummary { get; set; }
        public string? CustomPrompt { get; set; }
    }

    public class CopilotQuickActionDto
    {
        public string ActionType { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public string PayloadJson { get; set; } = "{}";
    }

    public class ModuleCopilotResponseDto
    {
        public string AnalysisMarkdown { get; set; } = string.Empty;
        public string ContextMetricsSummary { get; set; } = string.Empty;
        public bool UsedLiveAi { get; set; }
        public string ModelUsed { get; set; } = string.Empty;
        public string? Notice { get; set; }
        public DateTime Timestamp { get; set; }
        public List<CopilotQuickActionDto> QuickActions { get; set; } = new();
    }

    public class ProductAutoFillRequestDto
    {
        public string ProductName { get; set; } = string.Empty;
        public string? CurrentCategoryName { get; set; }
        public decimal? ImportPrice { get; set; }
    }

    public class ProductAutoFillResponseDto
    {
        public string SuggestedSku { get; set; } = string.Empty;
        public int SuggestedCategoryId { get; set; }
        public string SuggestedCategoryName { get; set; } = string.Empty;
        public string SuggestedUnit { get; set; } = "Cái";
        public decimal SuggestedPrice { get; set; }
        public int? SuggestedShelfLifeDays { get; set; }
        public string SuggestedDescription { get; set; } = string.Empty;
        public bool UsedLiveAi { get; set; }
        public string ModelUsed { get; set; } = string.Empty;
    }

    public class RestockDraftRequestDto
    {
        public int TargetDays { get; set; } = 14;
        public int MaxItems { get; set; } = 10;
    }

    public class RestockDraftItemDto
    {
        public int ProductId { get; set; }
        public string Sku { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public int CurrentStock { get; set; }
        public decimal AvgDailySales { get; set; }
        public int SuggestedQuantity { get; set; }
        public decimal SuggestedUnitPrice { get; set; }
        public int? PreferredSupplierId { get; set; }
        public string Reason { get; set; } = string.Empty;
    }

    public class RestockDraftSuggestionResponseDto
    {
        public string Advice { get; set; } = string.Empty;
        public bool UsedLiveAi { get; set; }
        public string ModelUsed { get; set; } = string.Empty;
        public List<RestockDraftItemDto> Items { get; set; } = new();
    }

    public class OrderUpsellRequestDto
    {
        public int? CustomerId { get; set; }
        public List<int> CartProductIds { get; set; } = new();
    }

    public class OrderUpsellItemDto
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string Sku { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int AvailableStock { get; set; }
        public string ShortPitch { get; set; } = string.Empty;
    }

    public class OrderUpsellResponseDto
    {
        public bool UsedLiveAi { get; set; }
        public string ModelUsed { get; set; } = string.Empty;
        public List<OrderUpsellItemDto> Suggestions { get; set; } = new();
    }
}
