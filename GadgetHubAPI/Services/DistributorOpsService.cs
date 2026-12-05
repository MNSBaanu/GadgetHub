using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using GadgetHubAPI.Configuration;

namespace GadgetHubAPI.Services
{
    public class DistributorHealthDTO
    {
        public string Distributor { get; set; } = string.Empty;
        public bool Online { get; set; }
        public long ResponseMs { get; set; }
        public int? ProductCount { get; set; }
    }

    public class DistributorOpsService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ServiceUrlsOptions _serviceUrls;
        private readonly ILogger<DistributorOpsService> _logger;

        public DistributorOpsService(IHttpClientFactory httpClientFactory, ServiceUrlsOptions serviceUrls, ILogger<DistributorOpsService> logger)
        {
            _httpClientFactory = httpClientFactory;
            _serviceUrls = serviceUrls;
            _logger = logger;
        }

        public async Task<List<DistributorHealthDTO>> CheckHealthAsync()
        {
            var results = await Task.WhenAll(ProductAdminService.Distributors.Select(CheckOneAsync));
            return results.ToList();
        }

        public async Task<List<string>> CancelOrderAsync(string orderNumber, IEnumerable<string> distributors)
        {
            var failed = new List<string>();
            await Task.WhenAll(distributors.Select(async distributor =>
            {
                if (!await CancelAtAsync(distributor, orderNumber))
                {
                    lock (failed) failed.Add(distributor);
                }
            }));
            return failed;
        }

        public async Task<string?> GetOrderStatusAsync(string distributor, string orderNumber)
        {
            try
            {
                var order = await CreateClient().GetFromJsonAsync<JsonElement>($"{_serviceUrls.GetDistributorUrl(distributor)}/api/order/by-number/{Uri.EscapeDataString(orderNumber)}");
                return order.TryGetProperty("status", out var status) ? status.GetString() : null;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not read order {OrderNumber} from {Distributor}", orderNumber, distributor);
                return null;
            }
        }

        private async Task<DistributorHealthDTO> CheckOneAsync(string distributor)
        {
            var result = new DistributorHealthDTO { Distributor = distributor };
            var watch = Stopwatch.StartNew();
            try
            {
                var client = CreateClient();
                var products = await client.GetFromJsonAsync<List<JsonElement>>($"{_serviceUrls.GetDistributorUrl(distributor)}/api/product");
                result.Online = true;
                result.ProductCount = products?.Count;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Health check failed for {Distributor}", distributor);
            }
            result.ResponseMs = watch.ElapsedMilliseconds;
            return result;
        }

        private async Task<bool> CancelAtAsync(string distributor, string orderNumber)
        {
            try
            {
                var client = CreateClient();
                var baseUrl = _serviceUrls.GetDistributorUrl(distributor);
                using var lookup = await client.GetAsync($"{baseUrl}/api/order/by-number/{Uri.EscapeDataString(orderNumber)}");
                if (lookup.StatusCode == System.Net.HttpStatusCode.NotFound) return true;
                if (!lookup.IsSuccessStatusCode) return false;

                var order = await lookup.Content.ReadFromJsonAsync<JsonElement>();
                var id = order.GetProperty("id").GetInt32();
                using var update = await client.PutAsJsonAsync($"{baseUrl}/api/order/{id}/status", new { Status = "Cancelled", Notes = "Cancelled by customer via GadgetHub" });
                return update.IsSuccessStatusCode;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Cancelling order {OrderNumber} at {Distributor} failed", orderNumber, distributor);
                return false;
            }
        }

        private HttpClient CreateClient()
        {
            var client = _httpClientFactory.CreateClient("Distributor");
            client.Timeout = TimeSpan.FromSeconds(10);
            return client;
        }
    }
}
