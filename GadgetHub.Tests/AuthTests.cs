using System.Security.Cryptography;
using System.Text;
using GadgetHubAPI.Configuration;
using GadgetHubAPI.Controllers;
using GadgetHubAPI.Data;
using GadgetHubAPI.Model;
using GadgetHubAPI.Security;
using GadgetHubWeb.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace GadgetHub.Tests;

public class AuthTests
{
    private static GadgetHubDBContext NewContext() =>
        new(new DbContextOptionsBuilder<GadgetHubDBContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static string LegacyHash(string password) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(password)));

    private static Customer NewCustomer(string? passwordHash) => new()
    {
        FirstName = "Test",
        LastName = "User",
        Email = "test@example.com",
        Phone = "000",
        Address = "Street",
        City = "City",
        Country = "LK",
        Password = passwordHash,
        IsActive = true
    };

    [Fact]
    public async Task Login_WithLegacyHash_SucceedsAndUpgradesHash()
    {
        using var context = NewContext();
        context.Customers.Add(NewCustomer(LegacyHash("secret123")));
        await context.SaveChangesAsync();
        var controller = new AuthController(context, NullLogger<AuthController>.Instance);

        var result = await controller.Login(new LoginRequest { Email = "test@example.com", Password = "secret123" });

        Assert.IsType<OkObjectResult>(result);
        var stored = context.Customers.Single().Password;
        Assert.NotEqual(LegacyHash("secret123"), stored);
        Assert.Single(context.UserSessions);

        var secondLogin = await controller.Login(new LoginRequest { Email = "test@example.com", Password = "secret123" });
        Assert.IsType<OkObjectResult>(secondLogin);
    }

    [Fact]
    public async Task Login_WithWrongPassword_ReturnsUnauthorized()
    {
        using var context = NewContext();
        context.Customers.Add(NewCustomer(LegacyHash("secret123")));
        await context.SaveChangesAsync();
        var controller = new AuthController(context, NullLogger<AuthController>.Instance);

        var result = await controller.Login(new LoginRequest { Email = "test@example.com", Password = "wrong" });

        Assert.IsType<UnauthorizedObjectResult>(result);
        Assert.Empty(context.UserSessions);
    }

    [Fact]
    public async Task SessionValidator_ReturnsCustomerOnlyForLiveSessions()
    {
        using var context = NewContext();
        context.Customers.Add(new Customer { Id = 7, Email = "a@b.c", IsActive = true });
        context.Customers.Add(new Customer { Id = 9, Email = "d@e.f", IsActive = false });
        context.UserSessions.Add(new UserSession { SessionId = "inactive", CustomerId = 9, Email = "d@e.f", CreatedAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddDays(1) });
        context.UserSessions.Add(new UserSession { SessionId = "live", CustomerId = 7, Email = "a@b.c", CreatedAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddDays(1) });
        context.UserSessions.Add(new UserSession { SessionId = "old", CustomerId = 8, Email = "a@b.c", CreatedAt = DateTime.UtcNow.AddDays(-9), ExpiresAt = DateTime.UtcNow.AddDays(-1) });
        await context.SaveChangesAsync();
        var validator = new SessionValidator(context, new NoHttpClientFactory(), new MemoryCache(new MemoryCacheOptions()), new ServiceUrlsOptions(), NullLogger<SessionValidator>.Instance);

        Assert.Equal(7, await validator.GetCustomerIdAsync(RequestWith(SessionValidator.CustomerHeader, "live")));
        Assert.Null(await validator.GetCustomerIdAsync(RequestWith(SessionValidator.CustomerHeader, "old")));
        Assert.Null(await validator.GetCustomerIdAsync(RequestWith(SessionValidator.CustomerHeader, "inactive")));
        Assert.Null(await validator.GetCustomerIdAsync(new DefaultHttpContext().Request));
        Assert.False(await validator.IsAdminAsync(new DefaultHttpContext().Request));
    }

    [Fact]
    public void AdminSessionStore_OnlyAcceptsIssuedSessions()
    {
        var store = new AdminSessionStore();
        var sessionId = store.Create();

        Assert.True(store.IsValid(sessionId));
        Assert.False(store.IsValid(Guid.NewGuid().ToString()));
        Assert.False(store.IsValid(""));

        store.Remove(sessionId);
        Assert.False(store.IsValid(sessionId));
    }

    private static HttpRequest RequestWith(string header, string value)
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[header] = value;
        return context.Request;
    }

    private sealed class NoHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new InvalidOperationException("No HTTP calls expected");
    }
}
