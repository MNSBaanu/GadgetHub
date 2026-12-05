using System.Text.Json;
using GadgetHubAPI.Data;
using GadgetHubAPI.Model;
using GadgetHubAPI.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GadgetHubAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [RequireCustomer]
    public class CartController : ControllerBase
    {
        private const int MaxItems = 100;
        private const int MaxBytes = 64 * 1024;

        private readonly GadgetHubDBContext _context;

        public CartController(GadgetHubDBContext context) => _context = context;

        [HttpGet]
        public async Task<IActionResult> Get()
        {
            var customerId = HttpContext.CustomerId();
            if (customerId == null) return Ok(Array.Empty<object>());
            var cart = await _context.CustomerCarts.AsNoTracking().FirstOrDefaultAsync(c => c.CustomerId == customerId);
            return Content(cart?.ItemsJson ?? "[]", "application/json");
        }

        [HttpPut]
        public async Task<IActionResult> Save([FromBody] JsonElement items)
        {
            var customerId = HttpContext.CustomerId();
            if (customerId == null) return BadRequest(new { message = "Only customers have a cart." });
            if (items.ValueKind != JsonValueKind.Array || items.GetArrayLength() > MaxItems)
            {
                return BadRequest(new { message = $"The cart must be a list of at most {MaxItems} items." });
            }
            foreach (var item in items.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object ||
                    !item.TryGetProperty("id", out _) ||
                    !item.TryGetProperty("quantity", out var quantity) ||
                    quantity.ValueKind != JsonValueKind.Number ||
                    !quantity.TryGetInt32(out var count) || count < 1 || count > 999)
                {
                    return BadRequest(new { message = "Each cart item needs an id and a quantity between 1 and 999." });
                }
            }

            var json = items.GetRawText();
            if (json.Length > MaxBytes)
            {
                return BadRequest(new { message = "The cart is too large." });
            }

            var cart = await _context.CustomerCarts.FindAsync(customerId.Value);
            if (cart == null)
            {
                _context.CustomerCarts.Add(new CustomerCart { CustomerId = customerId.Value, ItemsJson = json, UpdatedAt = DateTime.UtcNow });
            }
            else
            {
                cart.ItemsJson = json;
                cart.UpdatedAt = DateTime.UtcNow;
            }
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}
