namespace KhoBackend.Helpers
{
    public sealed class CachedUserAuthState
    {
        public bool Exists { get; init; }
        public bool IsActive { get; init; }
        public string Role { get; init; } = string.Empty;
        public int TokenVersion { get; init; } = 1;
    }

    public static class UserAuthCacheHelper
    {
        public static string GetCacheKey(int userId) => $"auth_user_state_{userId}";
    }
}
