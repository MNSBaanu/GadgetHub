using DistributorCore.Mapping;
using GadgetHubAPI.Mapping;
using DC = DistributorCore;
using GH = GadgetHubAPI;

namespace GadgetHub.Tests;

// The rules the hand-written mappings must keep from the AutoMapper profiles they replaced.
public class MappingTests
{
    private static GH.Model.Customer Customer() => new()
    {
        FirstName = "Ada",
        LastName = "Lovelace",
        Email = "ada@example.com",
        Phone = "0771234567",
        Address = "1 Main St",
        City = " ",
        Country = "LK"
    };

    [Fact]
    public void OrderReadDto_FlattensCustomerAndFallsBackToProfileAddress()
    {
        var order = new GH.Model.Order
        {
            Id = 3,
            CustomerId = 9,
            OrderNumber = "GH-1",
            Customer = Customer(),
            OrderItems = { new GH.Model.OrderItem { Id = 1, ProductId = 5, Quantity = 2, Product = new GH.Model.Product { Name = "iPad" } } }
        };

        var dto = order.ToReadDto();

        Assert.Equal("Ada Lovelace", dto.CustomerName);
        Assert.Equal("ada@example.com", dto.CustomerEmail);
        Assert.Equal("1 Main St, LK", dto.ShippingAddress);
        Assert.Equal("0771234567", dto.ShippingPhone);
        Assert.Equal("iPad", Assert.Single(dto.OrderItems).ProductName);
    }

    [Fact]
    public void OrderReadDto_PrefersCheckoutDetailsAndCopesWithMissingRelations()
    {
        var order = new GH.Model.Order
        {
            ShippingAddress = "Checkout address",
            ShippingPhone = "011",
            Customer = Customer(),
            OrderItems = { new GH.Model.OrderItem { ProductId = 5 } }
        };
        var dto = order.ToReadDto();
        Assert.Equal("Checkout address", dto.ShippingAddress);
        Assert.Equal("011", dto.ShippingPhone);
        Assert.Equal(string.Empty, dto.OrderItems[0].ProductName);

        var bare = new GH.Model.Order { OrderItems = null! }.ToReadDto();
        Assert.Equal(string.Empty, bare.CustomerName);
        Assert.Equal(string.Empty, bare.CustomerEmail);
        Assert.Null(bare.ShippingAddress);
        Assert.Null(bare.ShippingPhone);
        Assert.Empty(bare.OrderItems);
    }

    [Fact]
    public void OrderCreateDto_ToEntity_KeepsOrderDefaultsAndZeroesPrices()
    {
        var order = new GH.DTO.OrderCreateDTO
        {
            CustomerId = 4,
            ShippingAddress = "Addr",
            OrderItems = { new GH.DTO.OrderItemDTO { ProductId = 7, Quantity = 3, UnitPrice = 999m } }
        }.ToEntity();

        Assert.Equal(4, order.CustomerId);
        Assert.Equal("Pending", order.Status);
        Assert.Equal(string.Empty, order.OrderNumber);
        Assert.Equal(0, order.Id);
        var item = Assert.Single(order.OrderItems);
        Assert.Equal((7, 3, 0m, 0m), (item.ProductId, item.Quantity, item.UnitPrice, item.TotalPrice));
    }

    [Fact]
    public void DistributorOrder_ToEntity_IgnoresServerControlledFields()
    {
        var order = new DC.DTO.OrderCreateDTO
        {
            OrderNumber = "GH-2",
            CustomerName = "Ada",
            OrderDate = new DateTime(2001, 1, 1),
            OrderItems = { new DC.DTO.OrderItemCreateDTO { ProductId = 1, Quantity = 2, UnitPrice = 10m, TotalPrice = 20m } }
        }.ToEntity();

        Assert.Equal("Pending", order.Status);
        Assert.Equal(default, order.OrderDate);
        Assert.Equal(20m, Assert.Single(order.OrderItems).TotalPrice);
    }

    [Fact]
    public void DistributorResponses_UseProductNameOrEmpty()
    {
        var quotation = new DC.Model.Quotation { Id = 1, Product = new DC.Model.Product { Name = "Watch" } };
        Assert.Equal("Watch", quotation.ToResponseDto().ProductName);
        quotation.Product = null;
        Assert.Equal(string.Empty, quotation.ToResponseDto().ProductName);

        var order = new DC.Model.Order { OrderItems = { new DC.Model.OrderItem { Quantity = 1 } } };
        Assert.Equal(string.Empty, order.ToResponseDto().OrderItems[0].ProductName);
    }
}
