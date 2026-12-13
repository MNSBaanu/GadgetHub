using System.Collections.Concurrent;
using System.Net;
using System.Text;
using GadgetHubAPI.Configuration;
using GadgetHubAPI.Data;
using GadgetHubAPI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace GadgetHub.Tests;

public class ProductCatalogueCacheTests
{
    // Answers GET {distributor}/api/product with one product, counting calls per host.
    private sealed class FakeDistributors : HttpMessageHandler
    {
        public readonly ConcurrentDictionary<string, int> Calls = new();
        public readonly HashSet<string> Down = new();
        public decimal Price = 100m;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var host = request.RequestUri!.Host;
            Calls.AddOrUpdate(host, 1, (_, n) => n + 1);
            if (Down.Contains(host))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
            var json = $"[{{\"id\":1,\"name\":\"iPhone 15\",\"description\":\"d\",\"price\":{Price},\"stock\":5,\"category\":\"iphone\"}}]";
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
        }
    }

    private static readonly ServiceUrlsOptions Urls = new()
    {
        ElectroCom = "http://electrocom",
        TechWorld = "http://techworld",
        GadgetCentral = "http://gadgetcentral"
    };

    private static ProductService NewService(FakeDistributors handler, IMemoryCache cache)
    {
        var context = new GadgetHubDBContext(new DbContextOptionsBuilder<GadgetHubDBContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        return new ProductService(new HttpClient(handler), NullLogger<ProductService>.Instance, Urls, new CatalogSelectionService(context), cache);
    }

    [Fact]
    public async Task Catalogue_IsFetchedOncePerDistributorWhileCached()
    {
        var handler = new FakeDistributors();
        var cache = new MemoryCache(new MemoryCacheOptions());

        Assert.Single(await NewService(handler, cache).GetBestProductsByCategory("all"));
        Assert.Single(await NewService(handler, cache).GetBestProductsByCategory("iphone"));

        Assert.Equal(new[] { 1, 1, 1 }, new[] { "electrocom", "techworld", "gadgetcentral" }.Select(h => handler.Calls.GetValueOrDefault(h)));
    }

    [Fact]
    public async Task Catalogue_IsReloadedAfterInvalidation()
    {
        var handler = new FakeDistributors();
        var cache = new MemoryCache(new MemoryCacheOptions());
        var first = await NewService(handler, cache).GetBestProductsByCategory();

        handler.Price = 200m;
        ProductService.InvalidateCatalogue(cache);
        var second = await NewService(handler, cache).GetBestProductsByCategory();

        Assert.Equal(2, handler.Calls["electrocom"]);
        Assert.True(second.Single().OriginalPrice > first.Single().OriginalPrice);
    }

    [Fact]
    public async Task FailedDistributor_IsNotCached()
    {
        var handler = new FakeDistributors();
        handler.Down.Add("techworld");
        var cache = new MemoryCache(new MemoryCacheOptions());

        await NewService(handler, cache).GetBestProductsByCategory();
        handler.Down.Clear();
        await NewService(handler, cache).GetBestProductsByCategory();

        Assert.Equal(2, handler.Calls["techworld"]);
        Assert.Equal(1, handler.Calls["electrocom"]);
    }

    [Fact]
    public async Task CallersCannotChangeTheCachedCatalogue()
    {
        var handler = new FakeDistributors();
        var cache = new MemoryCache(new MemoryCacheOptions());

        var first = await NewService(handler, cache).GetBestProductsByCategory();
        first.Single().Name = "changed by a caller";
        first.Single().Specifications = "changed";

        var second = await NewService(handler, cache).GetBestProductsByCategory();
        Assert.Equal("iPhone 15", second.Single().Name);
        Assert.Null(second.Single().Specifications);
    }
}
