using Microsoft.Extensions.Caching.Memory;
using System.ComponentModel.DataAnnotations;
using System.Net.Http.Json;
using System.Text.Json;
using GadgetHubAPI.Configuration;
using GadgetHubAPI.Data;
using GadgetHubAPI.Security;
using GadgetHubAPI.Services;
using Microsoft.AspNetCore.Mvc;

namespace GadgetHubAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class DistributorPortalController : ControllerBase
    {
        public static readonly string[] OrderStatuses = { "Received", "Processing", "Shipped", "Delivered" };

        private readonly DistributorSessionStore _sessions;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ServiceUrlsOptions _serviceUrls;
        private readonly DistributorOpsService _distributorOps;
        private readonly OrderRepo _orderRepo;
        private readonly QuotationComparisonRepo _quotationComparisonRepo;
        private readonly ILogger<DistributorPortalController> _logger;

        public DistributorPortalController(
            DistributorSessionStore sessions,
            IHttpClientFactory httpClientFactory,
            ServiceUrlsOptions serviceUrls,
            DistributorOpsService distributorOps,
            OrderRepo orderRepo,
            QuotationComparisonRepo quotationComparisonRepo,
            ILogger<DistributorPortalController> logger)
        {
            _sessions = sessions;
            _httpClientFactory = httpClientFactory;
            _serviceUrls = serviceUrls;
            _distributorOps = distributorOps;
            _orderRepo = orderRepo;
            _quotationComparisonRepo = quotationComparisonRepo;
            _logger = logger;
        }

        [HttpPost("login")]
        public IActionResult Login([FromBody] DistributorLoginRequest request)
        {
            var distributor = ProductAdminService.Distributors.FirstOrDefault(d => d.Equals(request.Distributor, StringComparison.OrdinalIgnoreCase));
            if (distributor == null)
            {
                return BadRequest(new { message = "Unknown distributor." });
            }
            if (!_sessions.IsConfigured(distributor))
            {
                return StatusCode(503, new { message = $"Login for {distributor} has not been set up yet." });
            }
            var client = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            if (_sessions.IsLockedOut(distributor, client))
            {
                return StatusCode(429, new { message = "Too many failed attempts. Try again in 15 minutes." });
            }
            var sessionId = _sessions.Login(distributor, request.Password, client);
            if (sessionId == null)
            {
                return Unauthorized(new { message = "Incorrect password." });
            }
            _logger.LogInformation("Distributor portal login for {Distributor}", distributor);
            return Ok(new { sessionId, distributor });
        }

        [HttpPost("logout")]
        public IActionResult Logout()
        {
            _sessions.Logout(Request.Headers[DistributorSessionStore.Header].ToString());
            return NoContent();
        }

        [HttpGet("me")]
        [RequireDistributor]
        public IActionResult Me() => Ok(new { distributor = HttpContext.DistributorName() });

        [HttpGet("orders")]
        [RequireDistributor]
        public Task<IActionResult> GetOrders() => ForwardGetAsync("/api/order");

        [HttpGet("products")]
        [RequireDistributor]
        public Task<IActionResult> GetProducts() => ForwardGetAsync("/api/product");

        [HttpPut("orders/{id:int}/status")]
        [RequireDistributor]
        public async Task<IActionResult> UpdateOrderStatus(int id, [FromBody] DistributorOrderStatusRequest request)
        {
            if (!OrderStatuses.Contains(request.Status))
            {
                return BadRequest(new { message = "Invalid status." });
            }

            var distributor = HttpContext.DistributorName();
            var client = CreateClient();
            var baseUrl = _serviceUrls.GetDistributorUrl(distributor);
            try
            {
                var existing = await client.GetFromJsonAsync<JsonElement>($"{baseUrl}/api/order/{id}");
                if (existing.TryGetProperty("status", out var current) &&
                    string.Equals(current.GetString(), "Cancelled", StringComparison.OrdinalIgnoreCase))
                {
                    return BadRequest(new { message = "This order was cancelled by the customer." });
                }

                var now = DateTime.UtcNow;
                using var response = await client.PutAsJsonAsync($"{baseUrl}/api/order/{id}/status", new
                {
                    request.Status,
                    ShippedDate = request.Status is "Shipped" or "Delivered" ? now : (DateTime?)null,
                    DeliveredDate = request.Status == "Delivered" ? now : (DateTime?)null
                });
                if (!response.IsSuccessStatusCode)
                {
                    return StatusCode(502, new { message = $"{distributor} rejected the update ({(int)response.StatusCode})." });
                }

                if (existing.TryGetProperty("orderNumber", out var number) && number.GetString() is { Length: > 0 } orderNumber)
                {
                    await SyncGadgetHubOrderAsync(orderNumber);
                }
                return Ok(new { status = request.Status });
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "Distributor portal status update failed for {Distributor}", distributor);
                return StatusCode(502, new { message = $"Could not reach {distributor}." });
            }
        }

        [HttpPut("products/{id:int}")]
        [RequireDistributor]
        public async Task<IActionResult> UpdateProduct(int id, [FromBody] DistributorProductUpdateRequest request, [FromServices] IMemoryCache cache)
        {
            var distributor = HttpContext.DistributorName();
            var client = CreateClient();
            var baseUrl = _serviceUrls.GetDistributorUrl(distributor);
            try
            {
                var product = await client.GetFromJsonAsync<JsonElement>($"{baseUrl}/api/product/{id}");
                using var response = await client.PutAsJsonAsync($"{baseUrl}/api/product/{id}", new
                {
                    Name = product.GetProperty("name").GetString(),
                    Description = product.GetProperty("description").GetString(),
                    Category = product.GetProperty("category").GetString(),
                    request.Price,
                    request.Stock
                });
                if (!response.IsSuccessStatusCode)
                {
                    return StatusCode(502, new { message = $"{distributor} rejected the update ({(int)response.StatusCode})." });
                }
                ProductService.InvalidateCatalogue(cache);
                return Ok(new { id, request.Price, request.Stock });
            }
            catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return NotFound(new { message = "Product not found." });
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(ex, "Distributor portal product update failed for {Distributor}", distributor);
                return StatusCode(502, new { message = $"Could not reach {distributor}." });
            }
        }

        private async Task SyncGadgetHubOrderAsync(string orderNumber)
        {
            var order = _orderRepo.GetOrderByOrderNumber(orderNumber);
            if (order == null || order.Status is "Cancelled" or "Delivered") return;

            var distributors = (await _quotationComparisonRepo.GetByOrderId(order.Id))
                .Where(q => q.Status == "Confirmed")
                .Select(q => q.DistributorName)
                .Distinct()
                .ToList();
            if (distributors.Count == 0) return;

            var statuses = await Task.WhenAll(distributors.Select(d => _distributorOps.GetOrderStatusAsync(d, orderNumber)));
            string? next = null;
            if (statuses.All(s => s == "Delivered")) next = "Delivered";
            else if (statuses.All(s => s is "Shipped" or "Delivered")) next = "Shipped";
            if (next == null || next == order.Status) return;

            order.Status = next;
            if (next == "Shipped") order.ShippedDate = DateTime.UtcNow;
            if (next == "Delivered") order.DeliveredDate = DateTime.UtcNow;
            _orderRepo.UpdateOrder(order);
            _logger.LogInformation("Order {OrderNumber} is now {Status} after distributor updates", orderNumber, next);
        }

        private async Task<IActionResult> ForwardGetAsync(string path)
        {
            var distributor = HttpContext.DistributorName();
            try
            {
                var json = await CreateClient().GetStringAsync($"{_serviceUrls.GetDistributorUrl(distributor)}{path}");
                return Content(json, "application/json");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Distributor portal read failed for {Distributor}", distributor);
                return StatusCode(502, new { message = $"Could not reach {distributor}." });
            }
        }

        private HttpClient CreateClient()
        {
            var client = _httpClientFactory.CreateClient("Distributor");
            client.Timeout = TimeSpan.FromSeconds(15);
            return client;
        }
    }

    public class DistributorLoginRequest
    {
        [Required, MaxLength(50)]
        public string Distributor { get; set; } = string.Empty;

        [Required, MaxLength(200)]
        public string Password { get; set; } = string.Empty;
    }

    public class DistributorOrderStatusRequest
    {
        [Required]
        public string Status { get; set; } = string.Empty;
    }

    public class DistributorProductUpdateRequest
    {
        [Range(0.01, 100000000)]
        public decimal Price { get; set; }

        [Range(0, 1000000)]
        public int Stock { get; set; }
    }
}
