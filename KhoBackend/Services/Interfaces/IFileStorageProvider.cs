namespace KhoBackend.Services.Interfaces
{
    public sealed class FileStorageSaveResult
    {
        public string PublicUrl { get; init; } = string.Empty;
        public long SavedBytes { get; init; }
    }

    public sealed class FileStorageOpenResult : IAsyncDisposable, IDisposable
    {
        public Stream Stream { get; init; } = Stream.Null;
        public string FileName { get; init; } = "image.jpg";
        public string ContentType { get; init; } = "image/jpeg";

        public void Dispose() => Stream.Dispose();
        public ValueTask DisposeAsync() => Stream.DisposeAsync();
    }

    public interface IFileStorageProvider
    {
        Task<FileStorageSaveResult> SaveAsync(
            Stream content,
            string relativePath,
            string contentType,
            CancellationToken cancellationToken = default);

        Task<FileStorageOpenResult?> OpenReadAsync(
            string publicUrlOrRelativePath,
            CancellationToken cancellationToken = default);
    }
}
