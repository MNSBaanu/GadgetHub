using Microsoft.Extensions.Caching.Memory;
using System.Net;
using System.Net.Http.Json;
using GadgetHubAPI.Configuration;
using GadgetHubAPI.Data;
using GadgetHubAPI.DTO;
using GadgetHubAPI.Model;
using Microsoft.EntityFrameworkCore;

namespace GadgetHubAPI.Services
{
    public class ProductAdminService
    {
        private readonly IMemoryCache _cache;
        public static readonly string[] Distributors = { "ElectroCom", "TechWorld", "GadgetCentral" };

        private readonly GadgetHubDBContext _context;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ServiceUrlsOptions _serviceUrls;
        private readonly ILogger<ProductAdminService> _logger;

        public ProductAdminService(GadgetHubDBContext context, IHttpClientFactory httpClientFactory, ServiceUrlsOptions serviceUrls, ILogger<ProductAdminService> logger, IMemoryCache cache)
        {
            _cache = cache;
            _context = context;
            _httpClientFactory = httpClientFactory;
            _serviceUrls = serviceUrls;
            _logger = logger;
        }

        public async Task<List<AdminProductDTO>> GetProductsAsync()
        {
            var products = await _context.Products.AsNoTracking().OrderBy(p => p.Category).ThenBy(p => p.Name).ToListAsync();
            var catalogs = await Task.WhenAll(Distributors.Select(GetDistributorCatalogAsync));
            var selections = await _context.ProductSelections.AsNoTracking().ToDictionaryAsync(s => s.ProductId);

            return products.Select(p => new AdminProductDTO
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                Category = p.Category,
                Specifications = p.Specifications,
                PinnedDistributor = selections.GetValueOrDefault(p.Id)?.PinnedDistributor,
                IsHidden = selections.GetValueOrDefault(p.Id)?.IsHidden ?? false,
                Offers = Distributors.Select((name, i) =>
                {
                    var catalog = catalogs[i];
                    var item = catalog?.FirstOrDefault(d => d.Id == p.Id);
                    return new DistributorOfferDTO
                    {
                        Distributor = name,
                        Reachable = catalog != null,
                        Stocked = item != null,
                        Price = item?.Price ?? 0,
                        Stock = item?.Stock ?? 0
                    };
                }).ToList()
            }).ToList();
        }

        public static string? Validate(AdminProductWriteDTO dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name) || string.IsNullOrWhiteSpace(dto.Description) || string.IsNullOrWhiteSpace(dto.Category))
                return "Name, description and category are required";
            if (dto.Offers.Any(o => !Distributors.Contains(o.Distributor)))
                return "Unknown distributor";
            if (dto.Offers.Any(o => o.Stocked && (o.Price <= 0 || o.Stock < 0)))
                return "Each stocked distributor needs a price above 0 and stock of 0 or more";
            return null;
        }

        public async Task<(Product Product, List<DistributorSyncResultDTO> Results)> CreateAsync(AdminProductWriteDTO dto)
        {
            var now = DateTime.UtcNow;
            var product = new Product
            {
                Name = dto.Name.Trim(),
                Description = dto.Description.Trim(),
                Category = dto.Category.Trim(),
                Specifications = string.IsNullOrWhiteSpace(dto.Specifications) ? null : dto.Specifications.Trim(),
                CreatedDate = now,
                UpdatedDate = now
            };
            _context.Products.Add(product);
            await _context.SaveChangesAsync();

            return (product, await SyncAsync(product, dto.Offers));
        }

        public async Task<(Product? Product, List<DistributorSyncResultDTO> Results)> UpdateAsync(int id, AdminProductWriteDTO dto)
        {
            var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == id);
            if (product == null)
                return (null, new List<DistributorSyncResultDTO>());

            product.Name = dto.Name.Trim();
            product.Description = dto.Description.Trim();
            product.Category = dto.Category.Trim();
            product.Specifications = string.IsNullOrWhiteSpace(dto.Specifications) ? null : dto.Specifications.Trim();
            product.UpdatedDate = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return (product, await SyncAsync(product, dto.Offers));
        }

        public async Task<bool> IsInUseAsync(int id)
        {
            return await _context.OrderItems.AnyAsync(oi => oi.ProductId == id)
                || await _context.QuotationComparisons.AnyAsync(q => q.ProductId == id);
        }

        public async Task<(bool Found, List<DistributorSyncResultDTO> Results)> DeleteAsync(int id)
        {
            var product = await _context.Products.FirstOrDefaultAsync(p => p.Id == id);
            if (product == null)
                return (false, new List<DistributorSyncResultDTO>());

            var results = (await Task.WhenAll(Distributors.Select(d => RemoveFromDistributorAsync(d, id)))).ToList();
            ProductService.InvalidateCatalogue(_cache);
            if (results.All(r => r.Success))
            {
                _context.Products.Remove(product);
                await _context.SaveChangesAsync();
            }
            return (true, results);
        }

        private async Task<List<DistributorSyncResultDTO>> SyncAsync(Product product, List<DistributorOfferDTO> offers)
        {
            var tasks = Distributors.Select(name =>
            {
                var offer = offers.FirstOrDefault(o => o.Distributor == name);
                return offer is { Stocked: true }
                    ? PushToDistributorAsync(name, product, offer)
                    : RemoveFromDistributorAsync(name, product.Id);
            });
            var results = (await Task.WhenAll(tasks)).ToList();
            ProductService.InvalidateCatalogue(_cache);
            return results;
        }

        private async Task<DistributorSyncResultDTO> PushToDistributorAsync(string distributor, Product product, DistributorOfferDTO offer)
        {
            var body = new
            {
                product.Name,
                product.Description,
                offer.Price,
                offer.Stock,
                product.Category
            };
            return await SendAsync(distributor, client => client.PutAsJsonAsync($"{_serviceUrls.GetDistributorUrl(distributor)}/api/product/sync/{product.Id}", body), "Saved");
        }

        private async Task<DistributorSyncResultDTO> RemoveFromDistributorAsync(string distributor, int productId)
        {
            return await SendAsync(distributor, client => client.DeleteAsync($"{_serviceUrls.GetDistributorUrl(distributor)}/api/product/{productId}"), "Not stocked", HttpStatusCode.NotFound);
        }

        private async Task<DistributorSyncResultDTO> SendAsync(string distributor, Func<HttpClient, Task<HttpResponseMessage>> send, string successMessage, HttpStatusCode? alsoOk = null)
        {
            try
            {
                var client = _httpClientFactory.CreateClient("Distributor");
                client.Timeout = TimeSpan.FromSeconds(15);
                using var response = await send(client);
                if (response.IsSuccessStatusCode || response.StatusCode == alsoOk)
                    return new DistributorSyncResultDTO { Distributor = distributor, Success = true, Message = successMessage };

                var message = response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized => "Rejected: API key mismatch",
                    HttpStatusCode.BadRequest => "Rejected: product may be used by distributor orders",
                    _ => $"Failed ({(int)response.StatusCode})"
                };
                return new DistributorSyncResultDTO { Distributor = distributor, Success = false, Message = message };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Product sync to {Distributor} failed", distributor);
                return new DistributorSyncResultDTO { Distributor = distributor, Success = false, Message = "Unreachable" };
            }
        }

        private async Task<List<ProductReadDTO>?> GetDistributorCatalogAsync(string distributor)
        {
            try
            {
                var client = _httpClientFactory.CreateClient("Distributor");
                client.Timeout = TimeSpan.FromSeconds(15);
                return await client.GetFromJsonAsync<List<ProductReadDTO>>($"{_serviceUrls.GetDistributorUrl(distributor)}/api/product");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not load products from {Distributor}", distributor);
                return null;
            }
        }
    }
}
