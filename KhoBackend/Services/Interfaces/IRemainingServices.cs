using KhoBackend.DTOs.Chat;
using KhoBackend.DTOs.Common;
using KhoBackend.DTOs.Dashboard;
using KhoBackend.DTOs.Reports;
using Microsoft.AspNetCore.Http;

namespace KhoBackend.Services.Interfaces
{
    public interface IDashboardService
    {
        Task<DashboardSummaryDto> GetSummaryAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
    }

    public interface IReportService
    {
        Task<OverviewReportDto> GetOverviewReportAsync();
        Task<OverviewReportDto> GetOverviewReportAsync(DateTime? fromDate, DateTime? toDate);
    }

    public interface IAiChatService
    {
        Task<AiConfigResponseDto> GetConfigAsync(bool isAdmin, bool canViewDetails = false);
        Task<UpdateAiConfigResponseDto> UpdateConfigAsync(UpdateAiConfigRequestDto request, string actorEmail, string actorName);
        Task<ServiceResult<TestAiConnectionResponseDto>> TestConnectionAsync(TestAiConnectionRequestDto? request);
        Task<ServiceResult<ChatAskResponseDto>> AskAsync(ChatAskRequestDto request, string actorLabel, bool isAdmin);
        Task<ServiceResult<ProductAiAdvisorResponseDto>> AdviseProductsAsync(ProductAiAdvisorRequestDto request, string actorLabel, bool isAdmin);
    }

    public interface IFileUploadService
    {
        Task<ServiceResult<UploadResponseDto>> UploadImageAsync(IFormFile? file, string? folder);
    }
}
