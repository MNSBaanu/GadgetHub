using Microsoft.AspNetCore.Mvc;
using System.Text.Json;
using GadgetHubAPI.Data;
using GadgetHubAPI.Services;
using GadgetHubAPI.Security;
using Microsoft.EntityFrameworkCore;

namespace GadgetHubAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [RequireAdmin]
    public class AdminController : ControllerBase
    {
        private readonly ILogger<AdminController> _logger;
        private readonly OrderRepo _orderRepo;
        private readonly ProductRepo _productRepo;
        private readonly QuotationComparisonRepo _quotationComparisonRepo;
        private readonly CustomerRepo _customerRepo;
        private readonly GadgetHubDBContext _context;
        private readonly DistributorOpsService _distributorOps;
        private readonly AppSettingsService _settings;

        public AdminController(
            ILogger<AdminController> logger,
            OrderRepo orderRepo,
            ProductRepo productRepo,
            QuotationComparisonRepo quotationComparisonRepo,
            CustomerRepo customerRepo,
            GadgetHubDBContext context,
            DistributorOpsService distributorOps,
            AppSettingsService settings)
        {
            _logger = logger;
            _orderRepo = orderRepo;
            _productRepo = productRepo;
            _quotationComparisonRepo = quotationComparisonRepo;
            _customerRepo = customerRepo;
            _context = context;
            _distributorOps = distributorOps;
            _settings = settings;
        }

        [HttpGet("settings/manual-selection")]
        public async Task<IActionResult> GetManualSelection() =>
            Ok(new { enabled = await _settings.GetBoolAsync(AppSettingsService.ManualSelectionKey) });

        [HttpPut("settings/manual-selection")]
        public async Task<IActionResult> SetManualSelection([FromBody] ToggleRequest request)
        {
            await _settings.SetBoolAsync(AppSettingsService.ManualSelectionKey, request.Enabled);
            return Ok(new { enabled = request.Enabled });
        }

        [HttpGet("top-products")]
        public async Task<IActionResult> GetTopProducts([FromQuery] int count = 5)
        {
            var top = await _context.OrderItems.AsNoTracking()
                .Where(i => i.Order!.Status != "Cancelled")
                .GroupBy(i => new { i.ProductId, Name = i.Product!.Name })
                .Select(g => new { productId = g.Key.ProductId, name = g.Key.Name, unitsSold = g.Sum(i => i.Quantity), revenue = g.Sum(i => i.TotalPrice) })
                .OrderByDescending(p => p.unitsSold)
                .Take(Math.Clamp(count, 1, 20))
                .ToListAsync();
            return Ok(top);
        }

        [HttpGet("distributor-health")]
        public async Task<IActionResult> GetDistributorHealth() => Ok(await _distributorOps.CheckHealthAsync());

        [HttpGet("dashboard-stats")]
        public IActionResult GetDashboardStats()
        {
            try
            {
                var orders = _orderRepo?.GetAllOrders() ?? new List<Model.Order>();
                var products = _productRepo?.GetProducts() ?? new List<Model.Product>();
                var quotations = _quotationComparisonRepo?.GetQuotationComparisons() ?? new List<Model.QuotationComparison>();

                var stats = new
                {
                    success = true,
                    totalOrders = orders.Count,
                    totalProducts = products.Count,
                    totalQuotations = quotations.Count,
                    pendingOrders = orders.Count(o => o.Status == "Pending"),
                    completedOrders = orders.Count(o => o.Status == "Completed"),
                    totalRevenue = orders.Where(o => o.Status == "Completed").Sum(o => o.TotalAmount)
                };

                return Ok(stats);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting dashboard stats");
                return StatusCode(500, new { success = false, message = "Error loading dashboard statistics" });
            }
        }

        [HttpGet("customers")]
        public IActionResult GetCustomers([FromQuery] int? page, [FromQuery] int? pageSize)
        {
            try
            {
                // Get real customer data from database
                var customers = _customerRepo?.GetCustomers(page, pageSize) ?? new List<Model.Customer>();
                
                // Transform to match frontend expectations
                var customerData = customers.Select(c => new
                {
                    customerId = c.Id,
                    id = c.Id,
                    name = $"{c.FirstName} {c.LastName}".Trim(),
                    firstName = c.FirstName,
                    lastName = c.LastName,
                    email = c.Email,
                    phone = c.Phone ?? "",
                    address = c.Address ?? "",
                    city = c.City ?? "",
                    country = c.Country ?? "",
                    createdAt = c.CreatedDate,
                    registrationDate = c.CreatedDate,
                    status = c.IsActive ? "Active" : "Inactive",
                    isActive = c.IsActive,
                    lastLogin = c.LastLogin,
                    totalOrders = c.Orders?.Count ?? 0,
                    totalSpent = c.Orders?.Where(o => o.Status == "Completed").Sum(o => o.TotalAmount) ?? 0m
                }).ToList();

                return Ok(new { success = true, customers = customerData });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting customers");
                return StatusCode(500, new { success = false, message = "Error loading customers" });
            }
        }

        [HttpGet("products")]
        public IActionResult GetProducts([FromQuery] int? page, [FromQuery] int? pageSize)
        {
            try
            {
                var products = _productRepo?.GetProducts(page, pageSize) ?? new List<Model.Product>();
                var productList = products.Select(p => new
                {
                    id = p.Id,
                    name = p.Name,
                    price = 0, // Price now fetched dynamically from distributors
                    stock = 0, // Stock now fetched dynamically from distributors
                    category = p.Category,
                    status = "Dynamic Pricing" // Prices and stock are now dynamic
                }).ToList();

                return Ok(new { success = true, products = productList });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting products");
                return StatusCode(500, new { success = false, message = "Error loading products" });
            }
        }

    }

    public class ToggleRequest
    {
        public bool Enabled { get; set; }
    }
}
