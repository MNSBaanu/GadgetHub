using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using GadgetHubAPI.Data;
using GadgetHubAPI.Model;
using GadgetHubAPI.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GadgetHubAPI.Controllers
{
    // Extra admin accounts. The main admin (configured in the web app) adds and manages them; each one signs in
    // with their own email and password and gets the same admin access, except managing admin accounts.
    [ApiController]
    [Route("api/[controller]")]
    public class AdminAccountController : ControllerBase
    {
        public const int MinPasswordLength = 8;
        private static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(8);
        private static readonly PasswordHasher<AdminAccount> Hasher = new();

        // Checked when the email is unknown, so a wrong email takes as long as a wrong password.
        private static readonly string DummyHash = Hasher.HashPassword(new AdminAccount(), Guid.NewGuid().ToString());

        private readonly GadgetHubDBContext _context;
        private readonly LoginThrottle _throttle;
        private readonly ILogger<AdminAccountController> _logger;

        public AdminAccountController(GadgetHubDBContext context, LoginThrottle throttle, ILogger<AdminAccountController> logger)
        {
            _context = context;
            _throttle = throttle;
            _logger = logger;
        }

        private string ClientAddress => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] AdminAccountLoginRequest request)
        {
            var email = request.Email?.Trim() ?? string.Empty;
            if (email.Length == 0 || string.IsNullOrEmpty(request.Password))
                return BadRequest(new { success = false, message = "Email and password are required" });

            var throttleKey = "admin:" + email;
            if (_throttle.IsLockedOut(throttleKey, ClientAddress))
                return StatusCode(429, new { success = false, message = "Too many failed attempts. Try again in 15 minutes." });

            var admin = await _context.AdminAccounts.FirstOrDefaultAsync(a => a.Email == email);
            var verified = Hasher.VerifyHashedPassword(admin ?? new AdminAccount(), admin?.PasswordHash ?? DummyHash, request.Password)
                != PasswordVerificationResult.Failed;

            if (admin == null)
            {
                // The login page tries admin sign-in before customer sign-in, so unknown emails are usually
                // customers: don't count them as failures.
                return Unauthorized(new { success = false, message = "Invalid admin credentials" });
            }
            if (!verified || !admin.IsActive)
            {
                _throttle.RecordFailure(throttleKey, ClientAddress);
                _logger.LogWarning("Admin account login failed for account {AdminId}", admin.Id);
                return Unauthorized(new { success = false, message = "Invalid admin credentials" });
            }

            _throttle.RecordSuccess(throttleKey, ClientAddress);
            var now = DateTime.UtcNow;
            _context.AdminSessions.RemoveRange(_context.AdminSessions.Where(s => s.AdminAccountId == admin.Id && s.ExpiresAt <= now));
            var session = new AdminSession
            {
                SessionId = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
                AdminAccountId = admin.Id,
                CreatedAt = now,
                ExpiresAt = now.Add(SessionLifetime)
            };
            _context.AdminSessions.Add(session);
            admin.LastLoginAt = now;
            await _context.SaveChangesAsync();

            return Ok(new
            {
                success = true,
                message = "Admin login successful",
                sessionId = session.SessionId,
                admin = new { id = admin.Id, email = admin.Email, name = admin.Name, role = "admin" }
            });
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout()
        {
            var sessionId = Request.Headers[SessionValidator.AdminHeader].ToString();
            if (!string.IsNullOrEmpty(sessionId))
            {
                _context.AdminSessions.RemoveRange(_context.AdminSessions.Where(s => s.SessionId == sessionId));
                await _context.SaveChangesAsync();
            }
            return Ok(new { success = true });
        }

        [HttpGet("me")]
        [RequireAdmin]
        public IActionResult Me() => Ok(new { isMainAdmin = HttpContext.IsMainAdmin() });

        [HttpGet]
        [RequireAdmin]
        public async Task<IActionResult> List()
        {
            if (!HttpContext.IsMainAdmin()) return MainAdminOnly();
            var admins = await _context.AdminAccounts.AsNoTracking()
                .OrderBy(a => a.Name)
                .Select(a => new { a.Id, a.Email, a.Name, a.IsActive, a.CreatedAt, a.LastLoginAt })
                .ToListAsync();
            return Ok(admins);
        }

        [HttpPost]
        [RequireAdmin]
        public async Task<IActionResult> Create([FromBody] AdminAccountCreateRequest request)
        {
            if (!HttpContext.IsMainAdmin()) return MainAdminOnly();
            var error = Validate(request.Name, request.Email, request.Password, passwordRequired: true);
            if (error != null) return BadRequest(new { message = error });

            var email = request.Email.Trim();
            if (await _context.AdminAccounts.AnyAsync(a => a.Email == email))
                return Conflict(new { message = "An admin with this email already exists" });

            var admin = new AdminAccount
            {
                Email = email,
                Name = request.Name.Trim(),
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            admin.PasswordHash = Hasher.HashPassword(admin, request.Password!);
            _context.AdminAccounts.Add(admin);
            await _context.SaveChangesAsync();
            return Ok(new { admin.Id, admin.Email, admin.Name, admin.IsActive, admin.CreatedAt, admin.LastLoginAt });
        }

        [HttpPut("{id:int}")]
        [RequireAdmin]
        public async Task<IActionResult> Update(int id, [FromBody] AdminAccountUpdateRequest request)
        {
            if (!HttpContext.IsMainAdmin()) return MainAdminOnly();
            var admin = await _context.AdminAccounts.FindAsync(id);
            if (admin == null) return NotFound();

            var newPassword = string.IsNullOrEmpty(request.Password) ? null : request.Password;
            var error = Validate(request.Name, admin.Email, newPassword, passwordRequired: false);
            if (error != null) return BadRequest(new { message = error });

            admin.Name = request.Name.Trim();
            admin.IsActive = request.IsActive;
            if (newPassword != null)
                admin.PasswordHash = Hasher.HashPassword(admin, newPassword);
            // A deactivated account or a reset password signs the admin out everywhere.
            if (!admin.IsActive || newPassword != null)
                _context.AdminSessions.RemoveRange(_context.AdminSessions.Where(s => s.AdminAccountId == admin.Id));
            await _context.SaveChangesAsync();
            return Ok(new { admin.Id, admin.Email, admin.Name, admin.IsActive, admin.CreatedAt, admin.LastLoginAt });
        }

        [HttpDelete("{id:int}")]
        [RequireAdmin]
        public async Task<IActionResult> Delete(int id)
        {
            if (!HttpContext.IsMainAdmin()) return MainAdminOnly();
            var admin = await _context.AdminAccounts.FindAsync(id);
            if (admin == null) return NotFound();
            _context.AdminSessions.RemoveRange(_context.AdminSessions.Where(s => s.AdminAccountId == admin.Id));
            _context.AdminAccounts.Remove(admin);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        public static string? Validate(string? name, string? email, string? password, bool passwordRequired)
        {
            var trimmedName = name?.Trim() ?? string.Empty;
            if (trimmedName.Length == 0 || trimmedName.Length > 100)
                return "Name is required (at most 100 characters)";
            var trimmedEmail = email?.Trim() ?? string.Empty;
            if (trimmedEmail.Length > 200 || !new EmailAddressAttribute().IsValid(trimmedEmail) || !trimmedEmail.Contains('.'))
                return "Enter a valid email address";
            if (password == null)
                return passwordRequired ? $"Password must be at least {MinPasswordLength} characters" : null;
            if (password.Length < MinPasswordLength || password.Length > 128)
                return $"Password must be {MinPasswordLength} to 128 characters";
            return null;
        }

        private ObjectResult MainAdminOnly() =>
            StatusCode(403, new { message = "Only the main admin can manage admin accounts" });
    }

    public class AdminAccountLoginRequest
    {
        public string? Email { get; set; }
        public string? Password { get; set; }
    }

    public class AdminAccountCreateRequest
    {
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Password { get; set; }
    }

    public class AdminAccountUpdateRequest
    {
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public string? Password { get; set; }
    }
}
