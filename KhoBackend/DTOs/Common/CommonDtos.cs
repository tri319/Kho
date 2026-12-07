namespace KhoBackend.DTOs.Common
{
    public class ApiMessageDto
    {
        public string Message { get; set; } = string.Empty;
    }

    public class UploadResponseDto
    {
        public string Url { get; set; } = string.Empty;
        public string FileName { get; set; } = string.Empty;
        public long Size { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public class AuditLogDto
    {
        public int Id { get; set; }
        public string ActorEmail { get; set; } = string.Empty;
        public string ActorName { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string EntityType { get; set; } = string.Empty;
        public int? EntityId { get; set; }
        public string Details { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class PaginationQueryDto
    {
        private int _page = 1;
        private int _pageSize = 20;

        public int Page
        {
            get => _page;
            set => _page = Math.Max(1, value);
        }

        public int PageSize
        {
            get => _pageSize;
            set => _pageSize = Math.Clamp(value, 1, 100);
        }

        public string? Search { get; set; }
        public string? SortBy { get; set; }
        public int? AfterId { get; set; }
        public DateTime? CursorDate { get; set; }
    }

    public class PagedSummaryDto
    {
        public int? TotalStockUnits { get; set; }
        public decimal? TotalStockValue { get; set; }
        public decimal? TotalStockRetailValue { get; set; }
        public int? LowStockCount { get; set; }
        public int? ExpiringCount { get; set; }
        public decimal? TotalRevenue { get; set; }
        public decimal? TotalPaidAmount { get; set; }
        public decimal? TotalDebtAmount { get; set; }
        public int? PendingCount { get; set; }
        public decimal? TotalAmount { get; set; }
        public int? TotalQuantity { get; set; }
    }

    public class PagedResultDto<T>
    {
        public IReadOnlyList<T> Items { get; set; } = Array.Empty<T>();
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
        public int TotalCount { get; set; }
        public int TotalPages { get; set; }
        public bool HasPreviousPage { get; set; }
        public bool HasNextPage { get; set; }
        public int? NextCursorId { get; set; }
        public DateTime? NextCursorDate { get; set; }
        public PagedSummaryDto? Summary { get; set; }

        public static PagedResultDto<T> Create(
            IReadOnlyList<T> items,
            int page,
            int pageSize,
            int totalCount,
            PagedSummaryDto? summary = null,
            bool? hasNextOverride = null,
            int? nextCursorId = null,
            DateTime? nextCursorDate = null)
        {
            var safePageSize = Math.Clamp(pageSize, 1, 100);
            var safePage = Math.Max(1, page);
            var totalPages = totalCount > 0 ? (int)Math.Ceiling(totalCount / (double)safePageSize) : 0;

            return new PagedResultDto<T>
            {
                Items = items,
                Page = safePage,
                PageSize = safePageSize,
                TotalCount = totalCount,
                TotalPages = totalPages,
                HasPreviousPage = safePage > 1 && totalPages > 0,
                HasNextPage = hasNextOverride ?? (safePage < totalPages),
                NextCursorId = nextCursorId,
                NextCursorDate = nextCursorDate,
                Summary = summary
            };
        }
    }

    public class AuditLogPagedQueryDto : PaginationQueryDto
    {
        public string? Action { get; set; }
        public int? UserId { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
    }

    public class ServiceResult
    {
        public bool Success { get; init; }
        public int StatusCode { get; init; } = 200;
        public string? ErrorMessage { get; init; }

        public static ServiceResult Ok() => new() { Success = true, StatusCode = 200 };
        public static ServiceResult NoContent() => new() { Success = true, StatusCode = 204 };
        public static ServiceResult Fail(int statusCode, string message) => new()
        {
            Success = false,
            StatusCode = statusCode,
            ErrorMessage = message
        };
    }

    public class ServiceResult<T> : ServiceResult
    {
        public T? Data { get; init; }

        public static ServiceResult<T> Ok(T data) => new()
        {
            Success = true,
            StatusCode = 200,
            Data = data
        };

        public static ServiceResult<T> Created(T data) => new()
        {
            Success = true,
            StatusCode = 201,
            Data = data
        };

        public new static ServiceResult<T> Fail(int statusCode, string message) => new()
        {
            Success = false,
            StatusCode = statusCode,
            ErrorMessage = message
        };
    }
}
