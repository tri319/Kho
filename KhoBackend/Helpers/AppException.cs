namespace KhoBackend.Helpers
{
    public class AppException : Exception
    {
        public int StatusCode { get; }
        public string PublicMessage { get; }

        public AppException(int statusCode, string publicMessage, Exception? innerException = null)
            : base(publicMessage, innerException)
        {
            StatusCode = statusCode;
            PublicMessage = publicMessage;
        }
    }
}
