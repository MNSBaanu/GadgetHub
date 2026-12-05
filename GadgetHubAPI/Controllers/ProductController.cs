using Microsoft.AspNetCore.Mvc;
using GadgetHubAPI.Services;
using GadgetHubAPI.DTO;
using GadgetHubAPI.Security;

namespace GadgetHubAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ProductController : ControllerBase
    {
        private readonly ProductService _productService;
        private readonly ProductAdminService _productAdminService;
        private readonly ILogger<ProductController> _logger;

        public ProductController(ProductService productService, ProductAdminService productAdminService, ILogger<ProductController> logger)
        {
            _productService = productService;
            _productAdminService = productAdminService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<ActionResult<List<ProductComparisonDTO>>> GetBestProducts([FromQuery] string category = "all")
        {
            try
            {
                _logger.LogInformation($"Fetching best products for category: {category}");
                
                var products = await _productService.GetBestProductsByCategory(category);
                
                _logger.LogInformation($"Found {products.Count} best products");
                
                return Ok(products);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching best products");
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<ProductComparisonDTO>> GetProductById(int id)
        {
            try
            {
                _logger.LogInformation($"Fetching product with ID: {id}");
                
                var products = await _productService.GetBestProductsByCategory("all");
                var product = products.FirstOrDefault(p => p.ProductId == id);
                
                if (product == null)
                {
                    return NotFound($"Product with ID {id} not found");
                }
                
                _logger.LogInformation($"Found product: {product.Name}");
                
                return Ok(product);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching product by ID");
                return StatusCode(500, "Internal server error");
            }
        }

        [HttpGet("admin")]
        [RequireAdmin]
        public async Task<ActionResult<List<AdminProductDTO>>> GetAdminProducts()
        {
            return Ok(await _productAdminService.GetProductsAsync());
        }

        [HttpPost]
        [RequireAdmin]
        public async Task<IActionResult> CreateProduct([FromBody] AdminProductWriteDTO dto)
        {
            var error = ProductAdminService.Validate(dto);
            if (error != null)
                return BadRequest(new { message = error });

            var (product, results) = await _productAdminService.CreateAsync(dto);
            return Ok(new { id = product.Id, results });
        }

        [HttpPut("{id:int}")]
        [RequireAdmin]
        public async Task<IActionResult> UpdateProduct(int id, [FromBody] AdminProductWriteDTO dto)
        {
            var error = ProductAdminService.Validate(dto);
            if (error != null)
                return BadRequest(new { message = error });

            var (product, results) = await _productAdminService.UpdateAsync(id, dto);
            if (product == null)
                return NotFound();
            return Ok(new { id = product.Id, results });
        }

        [HttpDelete("{id:int}")]
        [RequireAdmin]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            if (await _productAdminService.IsInUseAsync(id))
                return Conflict(new { message = "This product is in existing orders, so it can't be deleted. Untick every distributor to stop selling it instead." });

            var (found, results) = await _productAdminService.DeleteAsync(id);
            if (!found)
                return NotFound();
            if (results.Any(r => !r.Success))
                return StatusCode(502, new { message = "Some distributors could not remove the product, so it was kept.", results });
            return Ok(new { results });
        }

        [HttpGet("categories")]
        public ActionResult<List<string>> GetCategories()
        {
            try
            {
                var categories = new List<string>
                {
                    "iPhone",
                    "Mac", 
                    "iPad",
                    "Apple Watch",
                    "AirPods",
                    "Apple TV",
                    "Accessories"
                };

                return Ok(categories);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error fetching categories");
                return StatusCode(500, "Internal server error");
            }
        }
    }
}