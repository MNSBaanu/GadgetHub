using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Caching.Memory;

namespace GadgetHubAPI.Security
{
    public class DistributorSessionStore
    {
        public const string Header = "X-Distributor-Session";
        private static readonly TimeSpan Lifetime = TimeSpan.FromHours(8);
        private const int MaxFailures = 5;

        private readonly IMemoryCache _cache;
        private readonly IConfiguration _configuration;

        public DistributorSessionStore(IMemoryCache cache, IConfiguration configuration)
        {
            _cache = cache;
            _configuration = configuration;
        }

        public bool IsConfigured(string distributor) =>
            !string.IsNullOrEmpty(_configuration[$"DistributorPortal:Passwords:{distributor}"]);

        public bool IsLockedOut(string distributor, string client) =>
            _cache.TryGetValue(FailureKey(distributor, client), out int failures) && failures >= MaxFailures;

        public string? Login(string distributor, string password, string client)
        {
            var expected = _configuration[$"DistributorPortal:Passwords:{distributor}"];
            if (string.IsNullOrEmpty(expected)) return null;

            var match = CryptographicOperations.FixedTimeEquals(
                SHA256.HashData(Encoding.UTF8.GetBytes(password)),
                SHA256.HashData(Encoding.UTF8.GetBytes(expected)));
            if (!match)
            {
                var key = FailureKey(distributor, client);
                _cache.TryGetValue(key, out int failures);
                _cache.Set(key, failures + 1, TimeSpan.FromMinutes(15));
                return null;
            }

            var sessionId = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            _cache.Set(SessionKey(sessionId), distributor, new MemoryCacheEntryOptions { SlidingExpiration = Lifetime });
            return sessionId;
        }

        public string? GetDistributor(string? sessionId) =>
            !string.IsNullOrEmpty(sessionId) && _cache.TryGetValue(SessionKey(sessionId), out string? name) ? name : null;

        public void Logout(string? sessionId)
        {
            if (!string.IsNullOrEmpty(sessionId)) _cache.Remove(SessionKey(sessionId));
        }

        private static string SessionKey(string sessionId) => "distributor-session:" + sessionId;
        private static string FailureKey(string distributor, string client) => $"distributor-login-fail:{distributor}:{client}";
    }

    public class RequireDistributorAttribute : TypeFilterAttribute
    {
        public RequireDistributorAttribute() : base(typeof(RequireDistributorFilter)) { }
    }

    public class RequireDistributorFilter : IAsyncActionFilter
    {
        private readonly DistributorSessionStore _sessions;

        public RequireDistributorFilter(DistributorSessionStore sessions) => _sessions = sessions;

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var distributor = _sessions.GetDistributor(context.HttpContext.Request.Headers[DistributorSessionStore.Header].ToString());
            if (distributor == null)
            {
                context.Result = new UnauthorizedObjectResult(new { message = "Distributor login required" });
                return;
            }
            context.HttpContext.Items["Distributor"] = distributor;
            await next();
        }
    }

    public static class DistributorContextExtensions
    {
        public static string DistributorName(this HttpContext context) => (string)context.Items["Distributor"]!;
    }
}
