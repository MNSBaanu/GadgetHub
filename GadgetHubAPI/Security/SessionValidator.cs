using GadgetHubAPI.Configuration;
using GadgetHubAPI.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace GadgetHubAPI.Security
{
    public class SessionValidator
    {
        public const string CustomerHeader = "X-Session-Id";
        public const string AdminHeader = "X-Admin-Session";
        public const string AdminAccountIdKey = "AdminAccountId";

        private readonly GadgetHubDBContext _context;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IMemoryCache _cache;
        private readonly ServiceUrlsOptions _urls;
        private readonly ILogger<SessionValidator> _logger;

        public SessionValidator(GadgetHubDBContext context, IHttpClientFactory httpClientFactory, IMemoryCache cache, ServiceUrlsOptions urls, ILogger<SessionValidator> logger)
        {
            _context = context;
            _httpClientFactory = httpClientFactory;
            _cache = cache;
            _urls = urls;
            _logger = logger;
        }

        public async Task<bool> IsAdminAsync(HttpRequest request)
        {
            var sessionId = request.Headers[AdminHeader].ToString();
            if (string.IsNullOrEmpty(sessionId))
                return false;

            // Sessions of the extra admin accounts live in this database; the main admin's live in the web app.
            var adminAccountId = await _context.AdminSessions
                .AsNoTracking()
                .Where(s => s.SessionId == sessionId && s.ExpiresAt > DateTime.UtcNow && s.AdminAccount!.IsActive)
                .Select(s => (int?)s.AdminAccountId)
                .FirstOrDefaultAsync();
            if (adminAccountId != null)
            {
                request.HttpContext.Items[AdminAccountIdKey] = adminAccountId.Value;
                return true;
            }

            var cacheKey = "admin-session:" + sessionId;
            if (_cache.TryGetValue(cacheKey, out bool cached))
                return cached;

            try
            {
                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(10);
                var response = await client.PostAsJsonAsync($"{_urls.GadgetHubWeb}/api/admin/verify", new { sessionId });
                var isValid = response.IsSuccessStatusCode;
                _cache.Set(cacheKey, isValid, TimeSpan.FromMinutes(isValid ? 2 : 1));
                return isValid;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Admin session verification failed");
                return false;
            }
        }

        public async Task<int?> GetCustomerIdAsync(HttpRequest request)
        {
            var sessionId = request.Headers[CustomerHeader].ToString();
            if (string.IsNullOrEmpty(sessionId))
                return null;

            var session = await _context.UserSessions
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.SessionId == sessionId && s.ExpiresAt > DateTime.UtcNow && s.Customer!.IsActive);
            return session?.CustomerId;
        }
    }
}
