namespace KhoBackend.Services.Interfaces
{
    public sealed class FileStorageSaveResult
    {
        public string PublicUrl { get; init; } = string.Empty;
        public long SavedBytes { get; init; }
    }

    public interface IFileStorageProvider
    {
        Task<FileStorageSaveResult> SaveAsync(
            Stream content,
            string relativePath,
            string contentType,
            CancellationToken cancellationToken = default);
    }
}
