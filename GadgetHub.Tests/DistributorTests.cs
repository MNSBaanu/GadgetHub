using DistributorCore;
using Microsoft.AspNetCore.Http;

namespace GadgetHub.Tests;

public class DistributorTests
{
    private static DistributorSettings ElectroCom() => new()
    {
        Name = "ElectroCom",
        Discounts = { (10, 0.95m), (5, 0.98m) },
        DeliveryTiers = { (5, 2), (20, 3) },
        DefaultDeliveryDays = 5
    };

    [Theory]
    [InlineData(1, 100.00)]
    [InlineData(5, 98.00)]
    [InlineData(10, 95.00)]
    public void ApplyDiscount_UsesLargestMatchingTier(int quantity, double expected)
    {
        Assert.Equal((decimal)expected, ElectroCom().ApplyDiscount(100m, quantity));
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(6, 3)]
    [InlineData(21, 5)]
    public void CalculateDeliveryDays_UsesTiersThenDefault(int quantity, int expected)
    {
        Assert.Equal(expected, ElectroCom().CalculateDeliveryDays(quantity));
    }

    private static HttpRequest Request(string method, string? apiKey = null, string path = "/api/order")
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        if (apiKey != null)
            context.Request.Headers["X-Api-Key"] = apiKey;
        return context.Request;
    }

    [Theory]
    [InlineData("/api/product")]
    [InlineData("/api/product/5")]
    [InlineData("/api/Product/search")]
    public void ApiKey_CatalogueReadsArePublic(string path)
    {
        Assert.True(DistributorApiExtensions.IsAllowed(Request("GET", path: path), "secret"));
    }

    [Theory]
    [InlineData("/api/order")]
    [InlineData("/api/order/by-number/GH-1")]
    [InlineData("/api/quotation")]
    [InlineData("/api/productx")]
    public void ApiKey_OrderAndQuotationReadsNeedTheKey(string path)
    {
        Assert.False(DistributorApiExtensions.IsAllowed(Request("GET", path: path), "secret"));
        Assert.False(DistributorApiExtensions.IsAllowed(Request("GET", "wrong", path), "secret"));
        Assert.True(DistributorApiExtensions.IsAllowed(Request("GET", "secret", path), "secret"));
    }

    [Fact]
    public void ApiKey_WritesNeedTheKey()
    {
        Assert.False(DistributorApiExtensions.IsAllowed(Request("POST"), "secret"));
        Assert.False(DistributorApiExtensions.IsAllowed(Request("PUT", path: "/api/product/1"), "secret"));
        Assert.False(DistributorApiExtensions.IsAllowed(Request("POST", "wrong"), "secret"));
        Assert.True(DistributorApiExtensions.IsAllowed(Request("POST", "secret"), "secret"));
    }

    [Fact]
    public void ApiKey_WithoutAConfiguredKeyOnlyDevelopmentIsOpen()
    {
        Assert.False(DistributorApiExtensions.IsAllowed(Request("PUT"), null));
        Assert.False(DistributorApiExtensions.IsAllowed(Request("GET"), ""));
        Assert.True(DistributorApiExtensions.IsAllowed(Request("PUT"), null, isDevelopment: true));
    }

    [Fact]
    public void ApiKey_PreflightIsAllowed()
    {
        Assert.True(DistributorApiExtensions.IsAllowed(Request("OPTIONS"), "secret"));
    }
}
