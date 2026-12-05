using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using GadgetHubAPI.Data;
using GadgetHubAPI.Model;
using GadgetHubAPI.Security;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GadgetHubAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly GadgetHubDBContext _context;
        private readonly ILogger<AuthController> _logger;

        public AuthController(GadgetHubDBContext context, ILogger<AuthController> logger)
        {
            _context = context;
            _logger = logger;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            try
            {
                // Check if user exists
                var customer = await _context.Customers
                    .FirstOrDefaultAsync(c => c.Email == request.Email && c.IsActive);

                if (customer == null)
                {
                    return Unauthorized(new { success = false, message = "Invalid email or password" });
                }

                // Verify password
                if (!VerifyPassword(customer, request.Password))
                {
                    return Unauthorized(new { success = false, message = "Invalid email or password" });
                }

                // Create session
                var sessionId = GenerateSessionId();
                var session = new UserSession
                {
                    SessionId = sessionId,
                    CustomerId = customer.Id,
                    Email = customer.Email,
                    CreatedAt = DateTime.UtcNow,
                    ExpiresAt = DateTime.UtcNow.AddDays(7)
                };

                // Update last login
                customer.LastLogin = DateTime.UtcNow;

                _context.UserSessions.Add(session);
                await _context.SaveChangesAsync();

                // Return success response
                return Ok(new
                {
                    success = true,
                    sessionId = sessionId,
                    user = new
                    {
                        id = customer.Id,
                        firstName = customer.FirstName,
                        lastName = customer.LastName,
                        email = customer.Email,
                        phone = customer.Phone
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during login");
                return StatusCode(500, new { success = false, message = "An error occurred during login" });
            }
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            try
            {
                // Check if email already exists
                var existingCustomer = await _context.Customers
                    .FirstOrDefaultAsync(c => c.Email == request.Email);

                if (existingCustomer != null)
                {
                    return Conflict(new { success = false, message = "Email already registered" });
                }

                // Create new customer
                var customer = new Customer
                {
                    FirstName = request.FirstName,
                    LastName = request.LastName,
                    Email = request.Email,
                    Phone = request.Phone,
                    Address = request.Address,
                    City = request.City,
                    Country = request.Country,
                    Password = HashPassword(request.Password),
                    CreatedDate = DateTime.UtcNow,
                    IsActive = true
                };

                _context.Customers.Add(customer);
                await _context.SaveChangesAsync();

                return Ok(new { success = true, message = "Registration successful" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during registration");
                return StatusCode(500, new { success = false, message = "An error occurred during registration" });
            }
        }

        [HttpPost("logout")]
        public async Task<IActionResult> Logout([FromBody] LogoutRequest request)
        {
            try
            {
                var session = await _context.UserSessions
                    .FirstOrDefaultAsync(s => s.SessionId == request.SessionId);

                if (session != null)
                {
                    _context.UserSessions.Remove(session);
                    await _context.SaveChangesAsync();
                }

                return Ok(new { success = true, message = "Logged out successfully" });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during logout");
                return StatusCode(500, new { success = false, message = "An error occurred during logout" });
            }
        }

        [HttpPost("validate-session")]
        public async Task<IActionResult> ValidateSession([FromBody] ValidateSessionRequest request)
        {
            try
            {
                var session = await _context.UserSessions
                    .Include(s => s.Customer)
                    .FirstOrDefaultAsync(s => s.SessionId == request.SessionId && s.ExpiresAt > DateTime.UtcNow);

                if (session == null)
                {
                    return Unauthorized(new { success = false, message = "Invalid or expired session" });
                }

                if (session.ExpiresAt < DateTime.UtcNow.AddDays(6))
                {
                    session.ExpiresAt = DateTime.UtcNow.AddDays(7);
                    await _context.SaveChangesAsync();
                }

                return Ok(new
                {
                    success = true,
                    user = new
                    {
                        id = session.Customer?.Id ?? 0,
                        firstName = session.Customer?.FirstName ?? string.Empty,
                        lastName = session.Customer?.LastName ?? string.Empty,
                        email = session.Customer?.Email ?? string.Empty,
                        phone = session.Customer?.Phone ?? string.Empty
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during session validation");
                return StatusCode(500, new { success = false, message = "An error occurred during session validation" });
            }
        }

        [HttpGet("profile")]
        [RequireCustomer]
        public async Task<IActionResult> GetProfile()
        {
            var customer = await _context.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == HttpContext.CustomerId());
            if (customer == null)
                return NotFound();

            return Ok(new
            {
                firstName = customer.FirstName,
                lastName = customer.LastName,
                email = customer.Email,
                phone = customer.Phone,
                address = customer.Address,
                city = customer.City,
                country = customer.Country
            });
        }

        [HttpPut("profile")]
        [RequireCustomer]
        public async Task<IActionResult> UpdateAddress([FromBody] UpdateAddressRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Address) || string.IsNullOrWhiteSpace(request.City) || string.IsNullOrWhiteSpace(request.Country))
                return BadRequest(new { success = false, message = "Address, city and country are required" });

            var customer = await _context.Customers.FirstOrDefaultAsync(c => c.Id == HttpContext.CustomerId());
            if (customer == null)
                return NotFound();

            customer.Phone = request.Phone.Trim();
            customer.Address = request.Address.Trim();
            customer.City = request.City.Trim();
            customer.Country = request.Country.Trim();
            await _context.SaveChangesAsync();
            return Ok(new { success = true });
        }

        [HttpPost("change-password")]
        [RequireCustomer]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
        {
            if (string.IsNullOrEmpty(request.NewPassword) || request.NewPassword.Length < 6)
                return BadRequest(new { success = false, message = "New password must be at least 6 characters" });

            var customer = await _context.Customers.FirstOrDefaultAsync(c => c.Id == HttpContext.CustomerId());
            if (customer == null)
                return NotFound();

            if (!VerifyPassword(customer, request.CurrentPassword))
                return BadRequest(new { success = false, message = "Current password is incorrect" });

            customer.Password = HashPassword(request.NewPassword);
            await _context.SaveChangesAsync();
            return Ok(new { success = true });
        }

        [HttpPost("delete-account")]
        [RequireCustomer]
        public async Task<IActionResult> DeleteAccount([FromBody] DeleteAccountRequest request)
        {
            var customer = await _context.Customers.FirstOrDefaultAsync(c => c.Id == HttpContext.CustomerId());
            if (customer == null)
                return NotFound();

            if (!VerifyPassword(customer, request.Password))
                return BadRequest(new { success = false, message = "Password is incorrect" });

            customer.IsActive = false;
            customer.Password = null;
            customer.FirstName = "Deleted";
            customer.LastName = "User";
            customer.Email = $"deleted-{customer.Id}@deleted.gadgethub";
            customer.Phone = string.Empty;
            customer.Address = string.Empty;
            customer.City = string.Empty;
            customer.Country = string.Empty;

            _context.UserSessions.RemoveRange(_context.UserSessions.Where(s => s.CustomerId == customer.Id));
            await _context.SaveChangesAsync();
            return Ok(new { success = true });
        }

        private static readonly PasswordHasher<Customer> PasswordHasher = new();

        private string HashPassword(string password)
        {
            return PasswordHasher.HashPassword(null!, password);
        }

        private static string LegacySha256Hash(string password)
        {
            using var sha256 = SHA256.Create();
            var hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
            return Convert.ToBase64String(hashedBytes);
        }

        private bool VerifyPassword(Customer customer, string password)
        {
            var storedHash = customer.Password;
            if (string.IsNullOrEmpty(storedHash) || string.IsNullOrEmpty(password))
                return false;

            if (storedHash == LegacySha256Hash(password))
            {
                customer.Password = HashPassword(password);
                return true;
            }

            try
            {
                var result = PasswordHasher.VerifyHashedPassword(customer, storedHash, password);
                if (result == PasswordVerificationResult.SuccessRehashNeeded)
                    customer.Password = HashPassword(password);
                return result != PasswordVerificationResult.Failed;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private string GenerateSessionId()
        {
            return Guid.NewGuid().ToString();
        }
    }

    public class LoginRequest
    {
        public string Email { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    public class RegisterRequest
    {
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    public class LogoutRequest
    {
        public string SessionId { get; set; } = string.Empty;
    }

    public class ValidateSessionRequest
    {
        public string SessionId { get; set; } = string.Empty;
    }

    public class UpdateAddressRequest
    {
        public string Phone { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
    }

    public class ChangePasswordRequest
    {
        public string CurrentPassword { get; set; } = string.Empty;
        public string NewPassword { get; set; } = string.Empty;
    }

    public class DeleteAccountRequest
    {
        public string Password { get; set; } = string.Empty;
    }
}
