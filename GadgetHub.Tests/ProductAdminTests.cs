using DistributorCore.Data;
using GadgetHubAPI.DTO;
using GadgetHubAPI.Services;
using Microsoft.EntityFrameworkCore;
using DistributorProduct = DistributorCore.Model.Product;

namespace GadgetHub.Tests;

public class ProductAdminTests
{
    private class TestDistributorContext : DistributorDbContext
    {
        public TestDistributorContext() : base(new DbContextOptionsBuilder<TestDistributorContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options) { }
    }

    private static DistributorProduct Values(string name, decimal price, int stock) => new()
    {
        Name = name,
        Description = "desc",
        Price = price,
        Stock = stock,
        Category = "iPhone"
    };

    [Fact]
    public void UpsertProduct_InsertsWithSharedIdThenUpdates()
    {
        using var context = new TestDistributorContext();
        var repo = new ProductRepo(context);

        Assert.True(repo.UpsertProduct(42, Values("iPhone 16", 1000m, 5)));
        Assert.True(repo.UpsertProduct(42, Values("iPhone 16 Pro", 1200m, 3)));

        var product = Assert.Single(context.Products);
        Assert.Equal(42, product.Id);
        Assert.Equal("iPhone 16 Pro", product.Name);
        Assert.Equal(1200m, product.Price);
        Assert.Equal(3, product.Stock);
    }

    private static AdminProductWriteDTO Dto(params DistributorOfferDTO[] offers) => new()
    {
        Name = "iPad Air",
        Description = "Tablet",
        Category = "iPad",
        Offers = offers.ToList()
    };

    [Fact]
    public void Validate_AcceptsStockedAndUnstockedOffers()
    {
        Assert.Null(ProductAdminService.Validate(Dto(
            new DistributorOfferDTO { Distributor = "ElectroCom", Stocked = true, Price = 500m, Stock = 2 },
            new DistributorOfferDTO { Distributor = "TechWorld", Stocked = false })));
    }

    [Fact]
    public void Validate_RejectsBadInput()
    {
        Assert.NotNull(ProductAdminService.Validate(Dto(new DistributorOfferDTO { Distributor = "ElectroCom", Stocked = true, Price = 0m, Stock = 2 })));
        Assert.NotNull(ProductAdminService.Validate(Dto(new DistributorOfferDTO { Distributor = "Unknown", Stocked = false })));
        Assert.NotNull(ProductAdminService.Validate(new AdminProductWriteDTO { Name = " ", Description = "x", Category = "iPad" }));
    }
}
