using GadgetHubAPI.Data;
using GadgetHubAPI.Model;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace GadgetHub.Tests;

public class SoftDeleteTests
{
    private static GadgetHubDBContext CreateContext() =>
        new(new DbContextOptionsBuilder<GadgetHubDBContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    [Fact]
    public void DeletedOrders_AreHiddenFromQueries()
    {
        using var context = CreateContext();
        context.Orders.AddRange(
            new Order { Id = 1, CustomerId = 1, OrderNumber = "A", Status = "Delivered" },
            new Order { Id = 2, CustomerId = 1, OrderNumber = "B", Status = "Cancelled", IsDeleted = true });
        context.SaveChanges();

        Assert.Equal(new[] { "A" }, context.Orders.Select(o => o.OrderNumber).ToArray());
        Assert.Null(new OrderRepo(context).GetOrderById(2));
    }

    [Fact]
    public async Task Anonymize_ErasesDetailsAndHidesCustomerFromList()
    {
        using var context = CreateContext();
        var customer = new Customer { Id = 5, FirstName = "Ann", LastName = "Lee", Email = "ann@example.com", Phone = "077", Address = "1 Road", City = "Kandy", Country = "LK", Password = "hash", IsActive = true };
        context.Customers.Add(customer);
        context.UserSessions.Add(new UserSession { SessionId = "s1", CustomerId = 5, Email = "ann@example.com", ExpiresAt = DateTime.UtcNow.AddDays(1) });
        context.SaveChanges();

        var repo = new CustomerRepo(context);
        await repo.AnonymizeAsync(customer);

        Assert.False(customer.IsActive);
        Assert.Null(customer.Password);
        Assert.Equal("deleted-5" + CustomerRepo.DeletedEmailDomain, customer.Email);
        Assert.Empty(context.UserSessions);
        Assert.Empty(repo.GetCustomers());
    }
}
