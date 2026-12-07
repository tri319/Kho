using System.Text.Json;
using KhoBackend.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;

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
        private static readonly TimeSpan AuthStateCacheTtl = TimeSpan.FromSeconds(60);

        public static string GetCacheKey(int userId) => $"auth_user_state_{userId}";

        public static async Task<CachedUserAuthState> GetOrCreateUserAuthStateAsync(
            IDistributedCache? distributedCache,
            IMemoryCache? memoryCache,
            AppDbContext db,
            int userId,
            CancellationToken cancellationToken = default)
        {
            var cacheKey = GetCacheKey(userId);

            if (distributedCache != null)
            {
                try
                {
                    var cachedJson = await distributedCache.GetStringAsync(cacheKey, cancellationToken);
                    if (!string.IsNullOrWhiteSpace(cachedJson))
                    {
                        var deserialized = JsonSerializer.Deserialize<CachedUserAuthState>(cachedJson);
                        if (deserialized != null)
                        {
                            return deserialized;
                        }
                    }
                }
                catch
                {
                    // Fallback transparently to DB query if distributed cache transiently fails
                }
            }
            else if (memoryCache != null && memoryCache.TryGetValue(cacheKey, out CachedUserAuthState? memCached) && memCached != null)
            {
                return memCached;
            }

            var row = await db.Users
                .AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.IsActive, u.Role, u.TokenVersion })
                .FirstOrDefaultAsync(cancellationToken);

            var state = row == null
                ? new CachedUserAuthState { Exists = false, IsActive = false }
                : new CachedUserAuthState
                {
                    Exists = true,
                    IsActive = row.IsActive,
                    Role = row.Role,
                    TokenVersion = row.TokenVersion
                };

            if (distributedCache != null)
            {
                try
                {
                    await distributedCache.SetStringAsync(
                        cacheKey,
                        JsonSerializer.Serialize(state),
                        new DistributedCacheEntryOptions
                        {
                            AbsoluteExpirationRelativeToNow = AuthStateCacheTtl
                        },
                        cancellationToken);
                }
                catch
                {
                    // Non-fatal cache write failure
                }
            }
            else
            {
                memoryCache?.Set(cacheKey, state, AuthStateCacheTtl);
            }

            return state;
        }

        public static async Task InvalidateUserAsync(
            IDistributedCache? distributedCache,
            IMemoryCache? memoryCache,
            int userId,
            CancellationToken cancellationToken = default)
        {
            var cacheKey = GetCacheKey(userId);
            memoryCache?.Remove(cacheKey);

            if (distributedCache != null)
            {
                try
                {
                    await distributedCache.RemoveAsync(cacheKey, cancellationToken);
                }
                catch
                {
                    // Non-fatal cache eviction failure
                }
            }
        }
    }
}
