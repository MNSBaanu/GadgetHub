using Microsoft.AspNetCore.Mvc;
using GadgetHubWeb.Services;
using Microsoft.Extensions.Caching.Memory;
using System.Security.Cryptography;
using System.Text;

namespace GadgetHubWeb.Controllers
{
    [ApiController]
    [Route("api/simple-admin")]
    public class SimpleAdminController : ControllerBase
    {
        private readonly ILogger<SimpleAdminController> _logger;
        private readonly IConfiguration _configuration;
        private readonly AdminSessionStore _sessions;
        private readonly IMemoryCache _cache;

        public SimpleAdminController(ILogger<SimpleAdminController> logger, IConfiguration configuration, AdminSessionStore sessions, IMemoryCache cache)
        {
            _logger = logger;
            _configuration = configuration;
            _sessions = sessions;
            _cache = cache;
        }

        private const int MaxFailures = 5;
        private static readonly TimeSpan LockoutWindow = TimeSpan.FromMinutes(15);

        [HttpPost("login")]
        public IActionResult AdminLogin([FromBody] AdminLoginRequest request)
        {
            try
            {
                // Validate input
                if (string.IsNullOrEmpty(request?.Email) || string.IsNullOrEmpty(request?.Password))
                {
                    return BadRequest(new { success = false, message = "Email and password are required" });
                }

                var adminEmail = _configuration["AdminCredentials:Email"];
                var adminPassword = _configuration["AdminCredentials:Password"];
                if (string.IsNullOrEmpty(adminEmail) || string.IsNullOrEmpty(adminPassword))
                {
                    return Unauthorized(new { success = false, message = "Invalid admin credentials" });
                }

                // The login page tries every sign-in here first, so only attempts at the admin email count
                // towards the lockout; customers signing in never lock the admin out.
                var targetsAdmin = string.Equals(request.Email.Trim(), adminEmail, StringComparison.OrdinalIgnoreCase);
                var failureKey = "admin-login-fail:" + (HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown");
                if (targetsAdmin && _cache.TryGetValue(failureKey, out int failures) && failures >= MaxFailures)
                {
                    _logger.LogWarning("Admin login blocked after repeated failures");
                    return StatusCode(429, new { success = false, message = "Too many failed attempts. Try again in 15 minutes." });
                }

                if (targetsAdmin && FixedTimeEquals(request.Password, adminPassword))
                {
                    _cache.Remove(failureKey);
                    var sessionId = _sessions.Create();
                    _logger.LogInformation("Admin login successful");

                    return Ok(new
                    {
                        success = true,
                        message = "Admin login successful",
                        sessionId = sessionId,
                        admin = new
                        {
                            id = 1,
                            email = "admin@gadgethub.com",
                            name = "Administrator",
                            role = "admin"
                        }
                    });
                }

                if (targetsAdmin)
                {
                    _cache.TryGetValue(failureKey, out int count);
                    _cache.Set(failureKey, count + 1, LockoutWindow);
                    _logger.LogWarning("Admin login failed");
                }
                return Unauthorized(new { success = false, message = "Invalid admin credentials" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Admin login error");
                return StatusCode(500, new { success = false, message = "Internal server error" });
            }
        }

        private static bool FixedTimeEquals(string supplied, string expected) =>
            CryptographicOperations.FixedTimeEquals(
                SHA256.HashData(Encoding.UTF8.GetBytes(supplied)),
                SHA256.HashData(Encoding.UTF8.GetBytes(expected)));
    }
}
