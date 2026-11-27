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
