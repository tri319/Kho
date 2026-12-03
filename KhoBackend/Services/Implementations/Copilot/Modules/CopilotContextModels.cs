using KhoBackend.DTOs.Chat;

namespace KhoBackend.Services.Implementations.Copilot.Modules
{
    internal sealed record CopilotContextResult(
        string MetricsSummary,
        string ContextData,
        List<string> Bullets,
        List<CopilotQuickActionDto> Actions);
}
