using Microsoft.Extensions.Caching.Memory;

namespace GadgetHubAPI.Security
{
    // Limits password guessing: too many failures for one account from one client, or from one client across
    // many accounts, block further attempts for a while.
    public class LoginThrottle
    {
        public const int MaxFailuresPerAccount = 5;
        public const int MaxFailuresPerClient = 20;
        private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

        private readonly IMemoryCache _cache;

        public LoginThrottle(IMemoryCache cache) => _cache = cache;

        public bool IsLockedOut(string account, string client) =>
            Count(AccountKey(account, client)) >= MaxFailuresPerAccount || Count(ClientKey(client)) >= MaxFailuresPerClient;

        public void RecordFailure(string account, string client)
        {
            Increment(AccountKey(account, client));
            Increment(ClientKey(client));
        }

        public void RecordSuccess(string account, string client) => _cache.Remove(AccountKey(account, client));

        private int Count(string key) => _cache.TryGetValue(key, out int failures) ? failures : 0;

        private void Increment(string key) => _cache.Set(key, Count(key) + 1, Window);

        private static string AccountKey(string account, string client) =>
            $"login-fail:{account.Trim().ToLowerInvariant()}:{client}";

        private static string ClientKey(string client) => $"login-fail-client:{client}";
    }
}
