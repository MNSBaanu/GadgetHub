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

    private static HttpRequest Request(string method, string? apiKey = null)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        if (apiKey != null)
            context.Request.Headers["X-Api-Key"] = apiKey;
        return context.Request;
    }

    [Fact]
    public void ApiKey_ReadsAreAlwaysAllowed()
    {
        Assert.True(DistributorApiExtensions.IsAllowed(Request("GET"), "secret"));
    }

    [Fact]
    public void ApiKey_WritesNeedTheKeyWhenConfigured()
    {
        Assert.False(DistributorApiExtensions.IsAllowed(Request("POST"), "secret"));
        Assert.False(DistributorApiExtensions.IsAllowed(Request("POST", "wrong"), "secret"));
        Assert.True(DistributorApiExtensions.IsAllowed(Request("POST", "secret"), "secret"));
    }

    [Fact]
    public void ApiKey_WritesAreAllowedWhenNoKeyConfigured()
    {
        Assert.True(DistributorApiExtensions.IsAllowed(Request("PUT"), null));
    }
}
