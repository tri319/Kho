using System.Net;
using System.Text;
using KhoBackend.Helpers;
using KhoBackend.Services.Implementations.Storage;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;

namespace KhoBackend.Tests
{
    public class StorageSecurityTests
    {
        private sealed class FakeWebHostEnv : IWebHostEnvironment
        {
            public FakeWebHostEnv(string webRootPath) => WebRootPath = webRootPath;
            public string WebRootPath { get; set; }
            public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
            public string ApplicationName { get; set; } = "KhoBackend.Tests";
            public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
            public string ContentRootPath { get; set; } = Path.GetTempPath();
            public string EnvironmentName { get; set; } = "Production";
        }

        private sealed class StubHttpClientFactory : IHttpClientFactory
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
            public int RequestCount { get; private set; }

            public StubHttpClientFactory(Func<HttpRequestMessage, HttpResponseMessage> responder)
                => _responder = responder;

            public HttpClient CreateClient(string name)
                => new(new DelegateHandler(req =>
                {
                    RequestCount++;
                    return _responder(req);
                }), disposeHandler: true);
        }

        private sealed class DelegateHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _fn;
            public DelegateHandler(Func<HttpRequestMessage, HttpResponseMessage> fn) => _fn = fn;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
                => Task.FromResult(_fn(request));
        }

        private sealed class OversizedNoContentLengthStream : Stream
        {
            private long _remaining = 11L * 1024 * 1024;
            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => throw new NotSupportedException();
            public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
            public override void Flush() { }
            public override int Read(byte[] buffer, int offset, int count)
            {
                if (_remaining <= 0) return 0;
                int take = (int)Math.Min(count, _remaining);
                _remaining -= take;
                return take;
            }
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }

        [Fact]
        public async Task LocalFileStorageProvider_BlocksSiblingPrefixPathTraversal()
        {
            var root = Path.Combine(Path.GetTempPath(), $"KhoStorTest_{Guid.NewGuid():N}");
            var webRoot = Path.Combine(root, "wwwroot");
            var uploads = Path.Combine(webRoot, "uploads");
            var siblingPrivate = Path.Combine(webRoot, "uploads_private");
            Directory.CreateDirectory(uploads);
            Directory.CreateDirectory(siblingPrivate);

            var secretPng = Path.Combine(siblingPrivate, "secret.png");
            await File.WriteAllBytesAsync(secretPng, new byte[] { 0x89, 0x50, 0x4E, 0x47 });

            try
            {
                var provider = new LocalFileStorageProvider(new FakeWebHostEnv(webRoot));

                // Attempt reading sibling prefix directory via ../uploads_private/secret.png
                var result = await provider.OpenReadAsync("/uploads/../uploads_private/secret.png");
                Assert.Null(result);

                // Attempt saving into sibling prefix directory via ../uploads_private/evil.png
                using var ms = new MemoryStream(Encoding.UTF8.GetBytes("test"));
                await Assert.ThrowsAsync<AppException>(() =>
                    provider.SaveAsync(ms, "../uploads_private/evil.png", "image/png"));
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
            }
        }

        [Fact]
        public async Task S3CompatibleStorageProvider_BlocksSsrfHosts_AndEnforcesHardStreamingByteCap()
        {
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Storage:S3:Endpoint"] = "https://s3.example.test",
                    ["Storage:S3:Bucket"] = "khoxr-media",
                    ["Storage:S3:PublicBaseUrl"] = "https://cdn.khoxr.test",
                    ["Storage:S3:AccessKey"] = "key",
                    ["Storage:S3:SecretKey"] = "secret"
                })
                .Build();

            // 1. Disallowed SSRF hosts must never trigger an HTTP request
            var ssrfFactory = new StubHttpClientFactory(_ => new HttpResponseMessage(HttpStatusCode.OK));
            var ssrfProvider = new S3CompatibleStorageProvider(ssrfFactory, config);

            Assert.Null(await ssrfProvider.OpenReadAsync("http://169.254.169.254/latest/meta-data/"));
            Assert.Null(await ssrfProvider.OpenReadAsync("http://127.0.0.1:5187/metrics"));
            Assert.Null(await ssrfProvider.OpenReadAsync("https://s3.example.test/other-bucket/photo.jpg"));
            Assert.Equal(0, ssrfFactory.RequestCount);

            // 2. Oversized chunked response without Content-Length must abort and return null
            var oversizedFactory = new StubHttpClientFactory(_ =>
            {
                var content = new StreamContent(new OversizedNoContentLengthStream());
                content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
            });
            var oversizedProvider = new S3CompatibleStorageProvider(oversizedFactory, config);

            var oversizedResult = await oversizedProvider.OpenReadAsync("https://cdn.khoxr.test/uploads/products/big.jpg");
            Assert.Null(oversizedResult);
            Assert.Equal(1, oversizedFactory.RequestCount);

            // 3. Valid allowed URL under PublicBaseUrl succeeds
            var okFactory = new StubHttpClientFactory(_ =>
            {
                var content = new ByteArrayContent(new byte[] { 1, 2, 3, 4 });
                content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
            });
            var okProvider = new S3CompatibleStorageProvider(okFactory, config);

            var okResult = await okProvider.OpenReadAsync("https://cdn.khoxr.test/uploads/products/ok.png");
            Assert.NotNull(okResult);
            using (okResult!.Stream)
            {
                Assert.Equal(4, okResult.Stream.Length);
                Assert.Equal("ok.png", okResult.FileName);
            }
        }
    }
}
