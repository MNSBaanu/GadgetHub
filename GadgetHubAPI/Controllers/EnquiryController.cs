using System.ComponentModel.DataAnnotations;
using GadgetHubAPI.Data;
using GadgetHubAPI.Model;
using GadgetHubAPI.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace GadgetHubAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class EnquiryController : ControllerBase
    {
        public static readonly string[] Statuses = { "New", "In Progress", "Resolved", "Closed" };

        private readonly GadgetHubDBContext _context;
        private readonly SessionValidator _sessions;
        private readonly ILogger<EnquiryController> _logger;
        private readonly IMemoryCache _cache;

        public const int MaxPerClientPerHour = 10;

        public EnquiryController(GadgetHubDBContext context, SessionValidator sessions, ILogger<EnquiryController> logger, IMemoryCache cache)
        {
            _context = context;
            _sessions = sessions;
            _logger = logger;
            _cache = cache;
        }

        [HttpPost]
        public async Task<IActionResult> Submit([FromBody] EnquiryCreateDTO dto)
        {
            var email = dto.Email.Trim().ToLowerInvariant();
            var since = DateTime.UtcNow.AddHours(-1);
            if (await _context.Enquiries.CountAsync(e => e.Email == email && e.CreatedAt > since) >= 5)
            {
                return StatusCode(429, new { message = "Too many enquiries. Please try again later." });
            }

            // The per-email limit alone is bypassed by changing the email, so also limit each client.
            var clientKey = "enquiry-client:" + (HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown");
            _cache.TryGetValue(clientKey, out int fromClient);
            if (fromClient >= MaxPerClientPerHour)
            {
                return StatusCode(429, new { message = "Too many enquiries. Please try again later." });
            }
            _cache.Set(clientKey, fromClient + 1, TimeSpan.FromHours(1));

            var enquiry = new Enquiry
            {
                Name = dto.Name.Trim(),
                Email = email,
                Subject = dto.Subject.Trim(),
                Message = dto.Message.Trim(),
                Status = "New",
                CustomerId = await _sessions.GetCustomerIdAsync(Request),
                CreatedAt = DateTime.UtcNow
            };
            _context.Enquiries.Add(enquiry);
            await _context.SaveChangesAsync();
            _logger.LogInformation("Enquiry {Id} received", enquiry.Id);
            return Ok(new { id = enquiry.Id, message = "Thanks! We'll get back to you soon." });
        }

        [HttpGet("mine")]
        [RequireCustomer]
        public async Task<IActionResult> GetMine()
        {
            var customerId = HttpContext.CustomerId();
            if (customerId == null) return Ok(Array.Empty<Enquiry>());
            var items = await _context.Enquiries.AsNoTracking()
                .Where(e => e.CustomerId == customerId)
                .OrderByDescending(e => e.CreatedAt)
                .Take(20)
                .ToListAsync();
            return Ok(items);
        }

        [HttpGet]
        [RequireAdmin]
        public async Task<IActionResult> GetAll([FromQuery] string? status)
        {
            var query = _context.Enquiries.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(status) && status != "all")
            {
                query = query.Where(e => e.Status == status);
            }
            return Ok(await query.OrderByDescending(e => e.CreatedAt).Take(200).ToListAsync());
        }

        [HttpPut("{id:int}")]
        [RequireAdmin]
        public async Task<IActionResult> Update(int id, [FromBody] EnquiryUpdateDTO dto)
        {
            if (!Statuses.Contains(dto.Status))
            {
                return BadRequest(new { message = "Invalid status." });
            }
            var enquiry = await _context.Enquiries.FindAsync(id);
            if (enquiry == null) return NotFound();

            enquiry.Status = dto.Status;
            var reply = dto.AdminReply?.Trim();
            if (!string.IsNullOrEmpty(reply) && reply != enquiry.AdminReply)
            {
                enquiry.AdminReply = reply;
                enquiry.RepliedAt = DateTime.UtcNow;
            }
            await _context.SaveChangesAsync();
            return Ok(enquiry);
        }
    }

    public class EnquiryCreateDTO
    {
        [Required, MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required, EmailAddress, MaxLength(200)]
        public string Email { get; set; } = string.Empty;

        [Required, MaxLength(200)]
        public string Subject { get; set; } = string.Empty;

        [Required, MinLength(10), MaxLength(2000)]
        public string Message { get; set; } = string.Empty;
    }

    public class EnquiryUpdateDTO
    {
        [Required]
        public string Status { get; set; } = "New";

        [MaxLength(2000)]
        public string? AdminReply { get; set; }
    }
}
