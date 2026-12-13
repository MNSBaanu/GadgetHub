using GadgetHubAPI.Mapping;
using Microsoft.AspNetCore.Mvc;
using GadgetHubAPI.Services;
using GadgetHubAPI.DTO;
using GadgetHubAPI.Data;
using GadgetHubAPI.Security;

namespace GadgetHubAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class OrderController : ControllerBase
    {
        private readonly OrderRepo _orderRepo;
        private readonly QuotationComparisonRepo _quotationComparisonRepo;
        private readonly OrderProcessingService _orderProcessingService;
        private readonly DistributorService _distributorService;
        private readonly ILogger<OrderController> _logger;
        private readonly GadgetHubDBContext _context;
        private readonly DistributorOpsService _distributorOps;

        public OrderController(
            OrderRepo orderRepo,
            QuotationComparisonRepo quotationComparisonRepo,
            OrderProcessingService orderProcessingService,
            DistributorService distributorService,
            ILogger<OrderController> logger,
            GadgetHubDBContext context,
            DistributorOpsService distributorOps)
        {
            _orderRepo = orderRepo;
            _quotationComparisonRepo = quotationComparisonRepo;
            _orderProcessingService = orderProcessingService;
            _distributorService = distributorService;
            _logger = logger;
            _context = context;
            _distributorOps = distributorOps;
        }

        [HttpPost("create")]
        [RequireCustomer]
        public async Task<ActionResult<OrderReadDTO>> CreateOrder([FromBody] OrderCreateDTO orderRequest)
        {
            try
            {
                var sessionCustomerId = HttpContext.CustomerId();
                if (sessionCustomerId != null)
                {
                    orderRequest.CustomerId = sessionCustomerId.Value;
                }
                if (orderRequest.OrderItems.Count == 0 || orderRequest.OrderItems.Any(i => i.Quantity < 1 || i.Quantity > 100))
                {
                    return BadRequest("Order must contain items with a quantity between 1 and 100");
                }

                _logger.LogInformation($"Creating order for customer: {orderRequest.CustomerId}");
                
                // Create a simple order first without complex processing
                var order = orderRequest.ToEntity();
                order.OrderNumber = GenerateOrderNumber();
                order.OrderDate = DateTime.UtcNow;
                order.Status = "Processing";
                order.Notes = "Order created - awaiting quotation processing";
                
                // Get current product prices from ProductService to match what's displayed on frontend
                foreach (var orderItem in order.OrderItems)
                {
                    // Get the current best product price (same as displayed on frontend)
                    var currentPrice = await GetCurrentProductPrice(orderItem.ProductId);
                    if (currentPrice == null)
                    {
                        return BadRequest($"Product {orderItem.ProductId} is not available");
                    }
                    orderItem.UnitPrice = currentPrice.Value;
                    orderItem.TotalPrice = orderItem.UnitPrice * orderItem.Quantity;
                    _logger.LogInformation($"Using current product price: {orderItem.UnitPrice:C} (Product ID: {orderItem.ProductId})");
                }
                
                // Calculate total amount
                order.TotalAmount = order.OrderItems.Sum(oi => oi.TotalPrice);
                _logger.LogInformation($"Order {order.OrderNumber} total amount calculated: {order.TotalAmount:C}");
                
                // Set default dates
                order.ShippedDate = DateTime.UtcNow.AddDays(2);
                order.DeliveredDate = DateTime.UtcNow.AddDays(7);
                
                var success = _orderRepo.AddOrder(order);
                if (!success)
                {
                    throw new Exception("Failed to create order in database");
                }
                
                _logger.LogInformation($"Order {order.OrderNumber} created successfully with total: {order.TotalAmount:C}");
                
                // ENABLED: Automatic quotation request - system will now request quotations from all distributors
                try
                {
                    _logger.LogInformation($"🔄 Starting automatic quotation request for order {order.OrderNumber}");
                    await RequestQuotationsForOrder(order.Id, order.OrderItems);
                    _logger.LogInformation($"✅ Successfully requested quotations for order {order.OrderNumber}");
                }
                catch (Exception quotationEx)
                {
                    _logger.LogWarning(quotationEx, $"⚠️ Quotation request failed for order {order.OrderNumber}, but order was created successfully");
                }
                
                var orderDTO = order.ToReadDto();
                return Ok(orderDTO);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating order");
                return StatusCode(500, "Internal server error");
            }
        }
        
        private List<ProductComparisonDTO>? _bestProducts;

        private bool CanAccess(int customerId) => HttpContext.IsAdmin() || HttpContext.CustomerId() == customerId;

        private string GenerateOrderNumber()
        {
            return $"GH-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..8].ToUpper()}";
        }

        [HttpGet("{id}")]
        [RequireCustomer]
        public ActionResult<OrderReadDTO> GetOrder(int id)
        {
            try
            {
                var order = _orderRepo.GetOrderById(id);
                if (order == null)
                {
                    return NotFound();
                }
                if (!CanAccess(order.CustomerId))
                {
                    return StatusCode(403);
                }

                var orderDTO = order.ToReadDto();
                return Ok(orderDTO);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting order");
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpGet("customer/{customerId}")]
        [RequireCustomer]
        public ActionResult<List<OrderReadDTO>> GetOrdersByCustomer(int customerId)
        {
            if (!CanAccess(customerId))
            {
                return StatusCode(403);
            }
            try
            {
                var orders = _orderRepo.GetOrdersByCustomerId(customerId);
                var orderDTOs = orders.Select(o => o.ToReadDto()).ToList();
                
                return Ok(orderDTOs);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting orders by customer");
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpGet("all")]
        [RequireAdmin]
        public ActionResult<List<OrderReadDTO>> GetAllOrders()
        {
            try
            {
                _logger.LogInformation("🔍 ADMIN DASHBOARD: Getting all orders");
                
                // Test database connection first
                try 
                {
                    var orderCount = _context.Orders.Count();
                    _logger.LogInformation($"🔍 Database has {orderCount} orders");
                }
                catch (Exception dbEx)
                {
                    _logger.LogError(dbEx, "💥 Database connection failed: {Message}", dbEx.Message);
                    return StatusCode(500, $"Database connection failed: {dbEx.Message}");
                }
                
                var orders = _orderRepo.GetAllOrders();
                
                if (orders == null)
                {
                    _logger.LogWarning("⚠️ Orders list is null");
                    return Ok(new List<OrderReadDTO>());
                }
                
                if (!orders.Any())
                {
                    _logger.LogInformation("ℹ️ No orders found in database");
                    return Ok(new List<OrderReadDTO>());
                }
                
                _logger.LogInformation($"✅ Found {orders.Count} orders from repository");
                
                // Simple mapping without AutoMapper to avoid issues
                var orderDTOs = orders.Select(order => new OrderReadDTO
                {
                    Id = order.Id,
                    OrderNumber = order.OrderNumber,
                    CustomerId = order.CustomerId,
                    CustomerName = order.Customer != null ? $"{order.Customer.FirstName} {order.Customer.LastName}" : "Unknown",
                    OrderDate = order.OrderDate,
                    TotalAmount = order.TotalAmount,
                    Status = order.Status,
                    ShippedDate = order.ShippedDate,
                    DeliveredDate = order.DeliveredDate,
                    Notes = order.Notes,
                    OrderItems = order.OrderItems?.Select(oi => new OrderItemReadDTO
                    {
                        Id = oi.Id,
                        ProductId = oi.ProductId,
                        ProductName = oi.Product?.Name ?? "Unknown Product",
                        Quantity = oi.Quantity,
                        UnitPrice = oi.UnitPrice,
                        TotalPrice = oi.TotalPrice
                    }).ToList() ?? new List<OrderItemReadDTO>()
                }).ToList();
                
                _logger.LogInformation($"✅ Successfully created {orderDTOs.Count} order DTOs");
                
                return Ok(orderDTOs);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "💥 CRITICAL ERROR in GetAllOrders: {Message}", ex.Message);
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpPut("{id}/status")]
        [RequireAdmin]
        public ActionResult UpdateOrderStatus(int id, [FromBody] OrderStatusUpdateDTO statusUpdate)
        {
            try
            {
                var order = _orderRepo.GetOrderById(id);
                if (order == null)
                {
                    return NotFound();
                }
                if (!CanAccess(order.CustomerId))
                {
                    return StatusCode(403);
                }

                var previousStatus = order.Status;
                order.Status = statusUpdate.Status;
                
                if (statusUpdate.ShippedDate.HasValue)
                    order.ShippedDate = statusUpdate.ShippedDate.Value;
                if (statusUpdate.DeliveredDate.HasValue)
                    order.DeliveredDate = statusUpdate.DeliveredDate.Value;

                _orderRepo.UpdateOrder(order);
                
                _logger.LogInformation($"Order {order.OrderNumber} status updated from {previousStatus} to {statusUpdate.Status}");
                
                return Ok();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating order status");
                return StatusCode(500, "Internal server error");
            }
        }

        private static readonly string[] DeletableStatuses = { "Cancelled", "Delivered", "Failed" };

        [HttpDelete("{id:int}")]
        [RequireAdmin]
        public IActionResult DeleteOrder(int id)
        {
            var order = _orderRepo.GetOrderById(id);
            if (order == null)
            {
                return NotFound();
            }
            if (!DeletableStatuses.Contains(order.Status, StringComparer.OrdinalIgnoreCase))
            {
                return Conflict(new { message = $"Only cancelled, delivered or failed orders can be deleted. This order is {order.Status}." });
            }
            order.IsDeleted = true;
            _orderRepo.UpdateOrder(order);
            _logger.LogInformation("Order {OrderNumber} deleted by admin", order.OrderNumber);
            return NoContent();
        }

        [HttpPost("delivery-estimate")]
        public async Task<IActionResult> GetCheckoutDeliveryEstimate([FromBody] List<DeliveryEstimateItem> items, [FromServices] ProductService productService)
        {
            if (items == null || items.Count == 0 || items.Count > 100)
            {
                return BadRequest(new { message = "Send between 1 and 100 items." });
            }

            const int preparationDays = 2;
            var catalog = await productService.GetBestProductsByCategory("all");
            var lines = items.Select(item =>
            {
                var product = catalog.FirstOrDefault(p => p.ProductId == item.ProductId);
                return new
                {
                    productId = item.ProductId,
                    name = product?.Name,
                    distributor = product?.DistributorName,
                    available = product != null,
                    inStock = product != null && product.Stock >= item.Quantity,
                    deliveryDays = product == null ? (int?)null : preparationDays + product.DeliveryTime
                };
            }).ToList();

            var days = lines.Where(l => l.deliveryDays.HasValue).Select(l => l.deliveryDays!.Value).ToList();
            var today = DateTime.UtcNow.Date;
            return Ok(new
            {
                items = lines,
                minDays = days.Count > 0 ? days.Min() : (int?)null,
                maxDays = days.Count > 0 ? days.Max() : (int?)null,
                earliestDate = days.Count > 0 ? today.AddDays(days.Min()) : (DateTime?)null,
                latestDate = days.Count > 0 ? today.AddDays(days.Max()) : (DateTime?)null
            });
        }

        private static readonly string[] CancellableStatuses = { "Received", "Processing", "Pending Quotations", "Pending Selection", "Confirmed" };

        [HttpPost("{id}/cancel")]
        [RequireCustomer]
        public async Task<ActionResult> CancelOrder(int id)
        {
            var order = _orderRepo.GetOrderById(id);
            if (order == null)
            {
                return NotFound();
            }
            if (order.CustomerId != HttpContext.CustomerId())
            {
                return StatusCode(403);
            }
            if (!CancellableStatuses.Contains(order.Status, StringComparer.OrdinalIgnoreCase))
            {
                return BadRequest(new { message = $"Orders that are {order.Status} can no longer be cancelled." });
            }

            var distributors = (await _quotationComparisonRepo.GetByOrderId(order.Id))
                .Where(q => q.Status == "Confirmed")
                .Select(q => q.DistributorName)
                .Distinct()
                .ToList();
            var failed = await _distributorOps.CancelOrderAsync(order.OrderNumber, distributors);
            if (failed.Count > 0)
            {
                return StatusCode(502, new { message = $"Could not cancel with {string.Join(", ", failed)}. Please try again or contact support." });
            }

            order.Status = "Cancelled";
            _orderRepo.UpdateOrder(order);
            _logger.LogInformation("Order {OrderNumber} cancelled by customer", order.OrderNumber);
            return Ok(new { status = order.Status });
        }

        [HttpGet("{id}/tracking")]
        [RequireCustomer]
        public async Task<ActionResult<OrderTrackingDTO>> GetOrderTracking(int id)
        {
            try
            {
                var order = _orderRepo.GetOrderById(id);
                if (order == null)
                {
                    return NotFound();
                }
                if (!CanAccess(order.CustomerId))
                {
                    return StatusCode(403);
                }

                var quotations = await _quotationComparisonRepo.GetByOrderId(order.Id);
                var trackingInfo = new OrderTrackingDTO
                {
                    OrderId = order.Id,
                    OrderNumber = order.OrderNumber,
                    Status = order.Status,
                    OrderDate = order.OrderDate,
                    ShippedDate = order.ShippedDate,
                    DeliveredDate = order.DeliveredDate,
                    EstimatedDeliveryDate = CalculateEstimatedDeliveryDate(order, quotations),
                    TrackingDetails = GenerateTrackingDetails(order, quotations),
                    Notes = order.Notes
                };

                return Ok(trackingInfo);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting order tracking information");
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpGet("{id}/delivery-estimate")]
        [RequireCustomer]
        public async Task<ActionResult<DeliveryEstimateDTO>> GetDeliveryEstimate(int id)
        {
            try
            {
                var order = _orderRepo.GetOrderById(id);
                if (order == null)
                {
                    return NotFound();
                }
                if (!CanAccess(order.CustomerId))
                {
                    return StatusCode(403);
                }

                var quotations = await _quotationComparisonRepo.GetByOrderId(order.Id);
                var estimatedDelivery = CalculateEstimatedDeliveryDate(order, quotations);
                var maxDeliveryDays = quotations.Any() ? quotations.Max(q => q.EstimatedDeliveryDays) : 7;

                var estimate = new DeliveryEstimateDTO
                {
                    OrderNumber = order.OrderNumber,
                    EstimatedDeliveryDate = estimatedDelivery,
                    EstimatedDeliveryDays = maxDeliveryDays,
                    Status = order.Status,
                    Distributors = quotations.Select(q => q.DistributorName).Distinct().ToList(),
                    DeliveryNotes = GenerateDeliveryNotes(order, quotations)
                };

                return Ok(estimate);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting delivery estimate");
                return StatusCode(500, "Internal server error");
            }
        }

        private DateTime CalculateEstimatedDeliveryDate(Model.Order order, List<Model.QuotationComparison> quotations)
        {
            if (quotations.Any())
            {
                var maxDeliveryDays = quotations.Max(q => q.EstimatedDeliveryDays);
                return order.OrderDate.AddDays(maxDeliveryDays);
            }
            return order.OrderDate.AddDays(7); // Default 7 days
        }

        private string GenerateDeliveryNotes(Model.Order order, List<Model.QuotationComparison> quotations)
        {
            if (!quotations.Any())
                return "No quotations available for delivery estimate";

            var distributors = quotations.Select(q => q.DistributorName).Distinct();
            var maxDays = quotations.Max(q => q.EstimatedDeliveryDays);
            
            return $"Estimated delivery based on {string.Join(", ", distributors)} quotations. " +
                   $"Maximum delivery time: {maxDays} days from order date.";
        }

        public static List<TrackingDetailDTO> GenerateTrackingDetails(Model.Order order, List<Model.QuotationComparison> quotations)
        {
            var trackingDetails = new List<TrackingDetailDTO>();
            
            // Add order creation tracking detail
            trackingDetails.Add(new TrackingDetailDTO
            {
                Status = "Order Created",
                Date = order.OrderDate,
                Description = $"Order {order.OrderNumber} has been created"
            });
            
            // ShippedDate and DeliveredDate hold estimates until the order really ships or arrives,
            // so only the status decides whether these events have happened.
            var shipped = order.Status is "Shipped" or "Delivered";
            var delivered = order.Status == "Delivered";

            // Add quotation details if available
            if (quotations.Any())
            {
                trackingDetails.Add(new TrackingDetailDTO
                {
                    Status = "Quotations Received",
                    Date = quotations.Min(q => q.CreatedDate),
                    Description = $"Received {quotations.Count} quotations from {quotations.Select(q => q.DistributorName).Distinct().Count()} distributors"
                });
            }

            if (shipped && order.ShippedDate.HasValue)
            {
                trackingDetails.Add(new TrackingDetailDTO
                {
                    Status = "Shipped",
                    Date = order.ShippedDate.Value,
                    Description = $"Order has been shipped"
                });
            }
            
            if (delivered && order.DeliveredDate.HasValue)
            {
                trackingDetails.Add(new TrackingDetailDTO
                {
                    Status = "Delivered",
                    Date = order.DeliveredDate.Value,
                    Description = $"Order has been delivered"
                });
            }

            return trackingDetails;
        }

        private void FixOrderWithQuotations(Model.Order order, List<Model.QuotationComparison> quotations)
        {
            _logger.LogInformation($"Fixing order {order.OrderNumber} using quotation data");
            
            // Use quotation data to set prices
            foreach (var orderItem in order.OrderItems)
            {
                var quotation = quotations.FirstOrDefault(q => q.ProductId == orderItem.ProductId);
                if (quotation != null)
                {
                    orderItem.UnitPrice = quotation.UnitPrice;
                    orderItem.TotalPrice = quotation.UnitPrice * orderItem.Quantity;
                }
            }
            
            // Set dates based on quotations
            var maxDeliveryDays = quotations.Max(q => q.EstimatedDeliveryDays);
            order.ShippedDate = order.OrderDate.AddDays(2);
            order.DeliveredDate = order.OrderDate.AddDays(2 + maxDeliveryDays);
            
            // Update total amount
            order.TotalAmount = order.OrderItems.Sum(oi => oi.TotalPrice);
        }

        private void FixOrderWithDefaults(Model.Order order)
        {
            _logger.LogInformation($"Fixing order {order.OrderNumber} using default values");
            
            // Fix prices with default values
            foreach (var orderItem in order.OrderItems)
            {
                if (orderItem.UnitPrice == 0 || orderItem.TotalPrice == 0)
                {
                    var defaultUnitPrice = 100.00m; // Default price
                    orderItem.UnitPrice = defaultUnitPrice;
                    orderItem.TotalPrice = defaultUnitPrice * orderItem.Quantity;
                }
            }
            
            // Fix dates with default values
            if (!order.ShippedDate.HasValue)
                order.ShippedDate = order.OrderDate.AddDays(3);
            
            if (!order.DeliveredDate.HasValue)
                order.DeliveredDate = order.OrderDate.AddDays(7);
            
            // Update total amount
            order.TotalAmount = order.OrderItems.Sum(oi => oi.TotalPrice);
        }

        private async Task FixOrderWithRealPrices(Model.Order order)
        {
            _logger.LogInformation($"Fixing order {order.OrderNumber} using real product prices with markup");
            
            // Fix prices with real product prices and markup
            foreach (var orderItem in order.OrderItems)
            {
                var product = _orderRepo.GetProductById(orderItem.ProductId);
                if (product != null)
                {
                    // Get the best distributor price and apply 20% markup
                    var distributorPrice = await GetBestDistributorPrice(orderItem.ProductId);
                    orderItem.UnitPrice = distributorPrice * 1.20m;
                    orderItem.TotalPrice = orderItem.UnitPrice * orderItem.Quantity;
                }
                else
                {
                    // Fallback to default price
                    var defaultUnitPrice = 100.00m;
                    orderItem.UnitPrice = defaultUnitPrice;
                    orderItem.TotalPrice = defaultUnitPrice * orderItem.Quantity;
                }
            }
            
            // Fix dates with default values
            if (!order.ShippedDate.HasValue)
                order.ShippedDate = order.OrderDate.AddDays(3);
            
            if (!order.DeliveredDate.HasValue)
                order.DeliveredDate = order.OrderDate.AddDays(7);
            
            // Update total amount
            order.TotalAmount = order.OrderItems.Sum(oi => oi.TotalPrice);
        }

        private async Task<decimal?> GetCurrentProductPrice(int productId)
        {
            try
            {
                _logger.LogInformation($"Getting current product price for product {productId} (same as displayed on frontend)");
                
                // Use ProductService to get the exact same price displayed on frontend
                var productService = HttpContext.RequestServices.GetRequiredService<Services.ProductService>();
                _bestProducts ??= await productService.GetBestProductsByCategory("all");
                var bestProducts = _bestProducts;
                
                var product = bestProducts.FirstOrDefault(p => p.ProductId == productId);
                if (product != null)
                {
                    _logger.LogInformation($"Found product price from ProductService: {product.Price:C}");
                    return product.Price;
                }
                else
                {
                    _logger.LogWarning($"Product {productId} not found in ProductService, using fallback price");
                    return null;
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error getting current product price for product {productId}");
                return null;
            }
        }

        private async Task<decimal> GetBestDistributorPrice(int productId)
        {
            try
            {
                _logger.LogInformation($"Getting best distributor price for product {productId}");
                
                // Create a test quotation request
                var testRequest = new QuotationRequestDTO
                {
                    ProductId = productId,
                    Quantity = 1,
                    Notes = "Price comparison test"
                };
                
                // Get quotations from all distributors
                var quotations = await _distributorService.GetQuotationsFromAllDistributors(new List<QuotationRequestDTO> { testRequest });
                
                if (quotations.Any())
                {
                    // Find the minimum price
                    var bestPrice = quotations.Min(q => q.UnitPrice);
                    _logger.LogInformation($"Best distributor price for product {productId}: {bestPrice:C}");
                    return bestPrice;
                }
                else
                {
                    _logger.LogWarning($"No quotations received for product {productId}, using fallback price");
                    return 100.00m; // Fallback price
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error getting best distributor price for product {productId}");
                return 100.00m; // Fallback price
            }
        }

        private async Task RequestQuotationsForOrder(int orderId, List<Model.OrderItem> orderItems)
        {
            try
            {
                _logger.LogInformation($"Requesting quotations for order {orderId} with {orderItems.Count} items");
                
                // Convert order items to quotation requests
                var quotationRequests = orderItems.Select(item => new QuotationRequestDTO
                {
                    ProductId = item.ProductId,
                    Quantity = item.Quantity,
                    Notes = $"Quotation request for order {orderId}"
                }).ToList();
                
                // Create the quotation request with order ID
                var requestWithOrderId = new QuotationRequestWithOrderId
                {
                    OrderId = orderId,
                    QuotationRequests = quotationRequests
                };
                
                // Get quotations from all distributors
                var quotations = await _distributorService.GetQuotationsFromAllDistributors(requestWithOrderId.QuotationRequests);
                
                // Save quotation comparisons to database
                await _quotationComparisonRepo.SaveQuotationComparisons(quotations, orderId);
                
                _logger.LogInformation($"Successfully requested and saved {quotations.Count} quotations for order {orderId}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error requesting quotations for order {orderId}");
                throw; // Re-throw to be caught by the calling method
            }
        }
    }

    public class DeliveryEstimateItem
    {
        public int ProductId { get; set; }
        public int Quantity { get; set; } = 1;
    }
}
