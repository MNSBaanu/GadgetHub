using DistributorCore.Mapping;
using Microsoft.AspNetCore.Mvc;
using DistributorCore.Model;
using DistributorCore.DTO;
using DistributorCore.Data;

namespace DistributorCore.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ProductController : ControllerBase
    {
        private readonly ProductRepo _productRepo;

        public ProductController(ProductRepo productRepo)
        {
            _productRepo = productRepo;
        }

        [HttpGet]
        public ActionResult<List<ProductReadDTO>> GetProducts()
        {
            var products = _productRepo.GetProducts();
            return Ok(products.Select(p => p.ToReadDto()).ToList());
        }

        [HttpGet("{id}")]
        public ActionResult<ProductReadDTO> GetProduct(int id)
        {
            var product = _productRepo.GetProductById(id);
            if (product == null)
                return NotFound();

            return Ok(product.ToReadDto());
        }

        [HttpPost]
        public ActionResult AddProduct(ProductWriteDTO productDto)
        {
            var product = productDto.ToEntity();
            if (_productRepo.AddProduct(product))
                return Ok();
            return BadRequest();
        }

        [HttpPut("sync/{id:int}")]
        public ActionResult SyncProduct(int id, ProductWriteDTO productDto)
        {
            var values = productDto.ToEntity();
            if (_productRepo.UpsertProduct(id, values))
                return Ok();
            return StatusCode(500);
        }

        [HttpPut("{id}")]
        public ActionResult UpdateProduct(int id, ProductWriteDTO productDto)
        {
            var product = productDto.ToEntity();
            product.Id = id;
            if (_productRepo.UpdateProduct(product))
                return Ok();
            return NotFound();
        }

        [HttpDelete("{id}")]
        public ActionResult DeleteProduct(int id)
        {
            var product = _productRepo.GetProductById(id);
            if (product == null)
                return NotFound();

            if (_productRepo.DeleteProduct(product))
                return Ok();
            return BadRequest();
        }

        [HttpGet("category/{category}")]
        public ActionResult<List<ProductReadDTO>> GetProductsByCategory(string category)
        {
            var products = _productRepo.GetProductsByCategory(category);
            return Ok(products.Select(p => p.ToReadDto()).ToList());
        }

        [HttpGet("search")]
        public ActionResult<List<ProductReadDTO>> SearchProducts([FromQuery] string term)
        {
            var products = _productRepo.SearchProducts(term);
            return Ok(products.Select(p => p.ToReadDto()).ToList());
        }
    }
}
