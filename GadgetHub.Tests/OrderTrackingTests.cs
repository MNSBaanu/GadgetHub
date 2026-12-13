using GadgetHubAPI.Configuration;
using GadgetHubAPI.Controllers;
using GadgetHubAPI.Data;
using GadgetHubAPI.Model;
using GadgetHubAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace GadgetHub.Tests;

public class OrderTrackingTests
{
    private static readonly DateTime Now = new(2026, 12, 13, 10, 0, 0, DateTimeKind.Utc);

    private static GadgetHubDBContext NewContext() =>
        new(new DbContextOptionsBuilder<GadgetHubDBContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static QuotationManagementController Controller(GadgetHubDBContext context) =>
        new(null!, new QuotationComparisonRepo(context), null!, NullLogger<QuotationManagementController>.Instance, null!, new ServiceUrlsOptions(), context);

    private static Order NewOrder(string status = "Processing") => new()
    {
        Id = 1,
        OrderNumber = "GH-20261213-ABCD1234",
        Status = status,
        OrderDate = Now.AddDays(-1),
        TotalAmount = 500m,
        // Estimates written at checkout; the order has not shipped.
        ShippedDate = Now.AddDays(1),
        DeliveredDate = Now.AddDays(6),
        Customer = new Customer { Id = 1, FirstName = "Ada", LastName = "Lovelace", Email = "ada@example.com" },
        OrderItems = { new OrderItem { ProductId = 5, Quantity = 2, Product = new Product { Id = 5, Name = "iPad" } } }
    };

    private static QuotationComparison Confirmed(string distributor, string delivery, string orderId = "77") => new()
    {
        OrderId = 1,
        ProductId = 5,
        DistributorName = distributor,
        Status = "Confirmed",
        UnitPrice = 250m,
        TotalPrice = 500m,
        CreatedDate = Now.AddHours(-20),
        Notes = $"Order ID: {orderId} | Delivery: {delivery}"
    };

    [Fact]
    public void Build_ReportsDistributorLinesAndLatestDelivery()
    {
        var result = PublicOrderTracking.Build(NewOrder("Confirmed"),
            new[] { Confirmed("ElectroCom", "2026-12-15", "77"), Confirmed("TechWorld", "2026-12-18", "91") }, Now);

        Assert.Equal("2026-12-18", result.EstimatedDeliveryDate);
        Assert.Equal(5, result.EstimatedDeliveryDays);
        Assert.Equal(new[] { "ElectroCom", "TechWorld" }, result.ConfirmedDistributors);
        var line = result.DeliveryInfo[0];
        Assert.Equal(("ElectroCom", "77", "iPad", 2, 2), (line.Distributor, line.DistributorOrderId, line.ProductName, line.Quantity, line.DeliveryDays));
    }

    [Fact]
    public void Build_NeverExposesPersonalDetails()
    {
        var names = typeof(PublicOrderTracking.Result).GetProperties().Select(p => p.Name.ToLowerInvariant())
            .Concat(typeof(PublicOrderTracking.DeliveryLine).GetProperties().Select(p => p.Name.ToLowerInvariant()));
        Assert.DoesNotContain(names, n => n.Contains("customer") || n.Contains("email") || n.Contains("phone") || n.Contains("address"));
    }

    [Fact]
    public void Build_WithoutConfirmedQuotations_UsesTheOrderEstimate()
    {
        var result = PublicOrderTracking.Build(NewOrder(), Array.Empty<QuotationComparison>(), Now);
        Assert.Equal("2026-12-19", result.EstimatedDeliveryDate);
        Assert.Equal(6, result.EstimatedDeliveryDays);

        var noEstimate = NewOrder();
        noEstimate.DeliveredDate = null;
        result = PublicOrderTracking.Build(noEstimate, Array.Empty<QuotationComparison>(), Now);
        Assert.Null(result.EstimatedDeliveryDate);
        Assert.Null(result.EstimatedDeliveryDays);
        Assert.Contains("will be confirmed", result.Message);
    }

    [Fact]
    public void Build_CancelledAndDeliveredOrdersSayWhatHappened()
    {
        var cancelled = PublicOrderTracking.Build(NewOrder("Cancelled"), Array.Empty<QuotationComparison>(), Now);
        Assert.Null(cancelled.EstimatedDeliveryDate);
        Assert.Contains("cancelled", cancelled.Message);

        var deliveredOrder = NewOrder("Delivered");
        deliveredOrder.DeliveredDate = Now.AddDays(-1);
        var delivered = PublicOrderTracking.Build(deliveredOrder, Array.Empty<QuotationComparison>(), Now);
        Assert.Equal("2026-12-12", delivered.EstimatedDeliveryDate);
        Assert.Null(delivered.EstimatedDeliveryDays);
        Assert.Contains("delivered on 2026-12-12", delivered.Message);
    }

    [Fact]
    public void TrackingDetails_DoNotClaimShippingBeforeItHappens()
    {
        var quotations = new List<QuotationComparison> { Confirmed("ElectroCom", "2026-12-15") };

        var processing = OrderController.GenerateTrackingDetails(NewOrder(), quotations).Select(d => d.Status).ToList();
        Assert.Equal(new[] { "Order Created", "Quotations Received" }, processing);

        var shipped = OrderController.GenerateTrackingDetails(NewOrder("Shipped"), quotations).Select(d => d.Status).ToList();
        Assert.Equal(new[] { "Order Created", "Quotations Received", "Shipped" }, shipped);

        var details = OrderController.GenerateTrackingDetails(NewOrder("Delivered"), quotations);
        Assert.Equal("Delivered", details.Last().Status);
        Assert.Equal(quotations[0].CreatedDate, details.Single(d => d.Status == "Quotations Received").Date);
    }

    [Fact]
    public async Task OrderTrackingEndpoint_FindsOrdersWithoutQuotations()
    {
        using var context = NewContext();
        context.Orders.Add(NewOrder());
        await context.SaveChangesAsync();

        var result = Controller(context).GetOrderTracking("GH-20261213-ABCD1234");
        var body = Assert.IsType<PublicOrderTracking.Result>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal("Processing", body.Status);
        Assert.Empty(body.DeliveryInfo);

        Assert.IsType<NotFoundObjectResult>(Controller(context).GetOrderTracking("GH-NOPE"));
    }

    [Fact]
    public async Task CompletedOrdersEndpoint_ListsOnlyConfirmedQuotations()
    {
        using var context = NewContext();
        context.Orders.Add(NewOrder("Confirmed"));
        var pending = NewOrder();
        pending.Id = 2;
        pending.OrderNumber = "GH-2";
        pending.Customer = null;
        pending.CustomerId = 1;
        pending.OrderItems = new();
        context.Orders.Add(pending);
        context.QuotationComparisons.Add(Confirmed("ElectroCom", "2026-12-15"));
        context.QuotationComparisons.Add(new QuotationComparison { OrderId = 1, ProductId = 5, DistributorName = "TechWorld", Status = "Cancelled" });
        context.QuotationComparisons.Add(new QuotationComparison { OrderId = 2, ProductId = 5, DistributorName = "TechWorld", Status = "Pending" });
        await context.SaveChangesAsync();

        var result = Controller(context).GetCompletedOrdersWithSelectedQuotations();
        var orders = Assert.IsAssignableFrom<IEnumerable<CompletedOrderQuotationDTO>>(Assert.IsType<OkObjectResult>(result.Result).Value).ToList();

        var order = Assert.Single(orders);
        Assert.Equal("Ada Lovelace", order.CustomerName);
        var quotation = Assert.Single(order.SelectedQuotations);
        Assert.Equal(("ElectroCom", "iPad"), (quotation.DistributorName, quotation.ProductName));
    }

    [Fact]
    public async Task OrderQuotationsEndpoint_ListsTheOrderItems()
    {
        using var context = NewContext();
        context.Orders.Add(NewOrder("Pending Selection"));
        context.QuotationComparisons.Add(new QuotationComparison { OrderId = 1, ProductId = 5, DistributorName = "TechWorld", Status = "Pending", UnitPrice = 240m });
        await context.SaveChangesAsync();

        var result = await Controller(context).GetOrderQuotations(1);
        var dto = Assert.IsType<QuotationManagementDTO>(Assert.IsType<OkObjectResult>(result.Result).Value);
        var product = Assert.Single(dto.ProductQuotations);
        Assert.Equal("iPad", product.ProductName);
        Assert.Equal("TechWorld", Assert.Single(product.DistributorQuotations).DistributorName);
    }
}
