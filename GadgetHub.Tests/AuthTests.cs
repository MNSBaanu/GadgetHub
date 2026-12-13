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

    private static AuthController NewController(GadgetHubDBContext context, LoginThrottle? throttle = null, string? sessionHeader = null)
    {
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("10.0.0.1");
        if (sessionHeader != null)
            http.Request.Headers[SessionValidator.CustomerHeader] = sessionHeader;
        return new AuthController(context, NullLogger<AuthController>.Instance, throttle ?? new LoginThrottle(new MemoryCache(new MemoryCacheOptions())))
        {
            ControllerContext = new ControllerContext { HttpContext = http }
        };
    }

    [Fact]
    public async Task Login_WithLegacyHash_SucceedsAndUpgradesHash()
    {
        using var context = NewContext();
        context.Customers.Add(NewCustomer(LegacyHash("secret123")));
        await context.SaveChangesAsync();
        var controller = NewController(context);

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
        var controller = NewController(context);

        var result = await controller.Login(new LoginRequest { Email = "test@example.com", Password = "wrong" });

        Assert.IsType<UnauthorizedObjectResult>(result);
        Assert.Empty(context.UserSessions);
    }

    [Fact]
    public async Task Login_LocksOutAfterRepeatedFailures()
    {
        using var context = NewContext();
        context.Customers.Add(NewCustomer(LegacyHash("secret123")));
        await context.SaveChangesAsync();
        var controller = NewController(context);

        for (var i = 0; i < LoginThrottle.MaxFailuresPerAccount; i++)
            Assert.IsType<UnauthorizedObjectResult>(await controller.Login(new LoginRequest { Email = "test@example.com", Password = "wrong" }));

        var locked = await controller.Login(new LoginRequest { Email = "test@example.com", Password = "secret123" });
        Assert.Equal(429, Assert.IsType<ObjectResult>(locked).StatusCode);
        Assert.Empty(context.UserSessions);
    }

    [Fact]
    public void LoginThrottle_LimitsOneClientAcrossManyAccounts()
    {
        var throttle = new LoginThrottle(new MemoryCache(new MemoryCacheOptions()));
        for (var i = 0; i < LoginThrottle.MaxFailuresPerClient; i++)
            throttle.RecordFailure($"user{i}@example.com", "1.2.3.4");

        Assert.True(throttle.IsLockedOut("someone-new@example.com", "1.2.3.4"));
        Assert.False(throttle.IsLockedOut("someone-new@example.com", "5.6.7.8"));
    }

    [Theory]
    [InlineData("", "User", "a@example.com", "secret1")]
    [InlineData("Test", "User", "not-an-email", "secret1")]
    [InlineData("Test", "User", "a@example.com", "123")]
    public async Task Register_RejectsInvalidInput(string first, string last, string email, string password)
    {
        using var context = NewContext();
        var result = await NewController(context).Register(new RegisterRequest { FirstName = first, LastName = last, Email = email, Password = password });

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(context.Customers);
    }

    [Fact]
    public async Task Register_SignsTheNewCustomerIn()
    {
        using var context = NewContext();
        var result = await NewController(context).Register(new RegisterRequest { FirstName = "Ada", LastName = "Lovelace", Email = " ada@example.com ", Password = "secret1" });

        var body = Assert.IsType<OkObjectResult>(result).Value!;
        var sessionId = (string)body.GetType().GetProperty("sessionId")!.GetValue(body)!;
        var session = Assert.Single(context.UserSessions);
        Assert.Equal(session.SessionId, sessionId);
        Assert.Equal("ada@example.com", context.Customers.Single().Email);
    }

    [Fact]
    public async Task Login_RemovesTheCustomersExpiredSessions()
    {
        using var context = NewContext();
        var customer = NewCustomer(LegacyHash("secret123"));
        context.Customers.Add(customer);
        await context.SaveChangesAsync();
        context.UserSessions.Add(new UserSession { SessionId = "expired", CustomerId = customer.Id, Email = customer.Email, CreatedAt = DateTime.UtcNow.AddDays(-9), ExpiresAt = DateTime.UtcNow.AddDays(-2) });
        context.UserSessions.Add(new UserSession { SessionId = "still-valid", CustomerId = customer.Id, Email = customer.Email, CreatedAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddDays(3) });
        await context.SaveChangesAsync();

        Assert.IsType<OkObjectResult>(await NewController(context).Login(new LoginRequest { Email = "test@example.com", Password = "secret123" }));

        var remaining = context.UserSessions.Select(s => s.SessionId).ToList();
        Assert.DoesNotContain("expired", remaining);
        Assert.Contains("still-valid", remaining);
        Assert.Equal(2, remaining.Count);
    }

    [Fact]
    public async Task ChangePassword_SignsOutOtherSessions()
    {
        using var context = NewContext();
        var customer = NewCustomer(LegacyHash("secret123"));
        context.Customers.Add(customer);
        await context.SaveChangesAsync();
        foreach (var id in new[] { "current", "other-device" })
            context.UserSessions.Add(new UserSession { SessionId = id, CustomerId = customer.Id, Email = customer.Email, CreatedAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddDays(1) });
        await context.SaveChangesAsync();

        var controller = NewController(context, sessionHeader: "current");
        controller.HttpContext.Items["CustomerId"] = customer.Id;
        var result = await controller.ChangePassword(new ChangePasswordRequest { CurrentPassword = "secret123", NewPassword = "newsecret" });

        Assert.IsType<OkObjectResult>(result);
        Assert.Equal("current", Assert.Single(context.UserSessions).SessionId);
    }

    [Fact]
    public async Task ValidateSession_RejectsInactiveCustomers()
    {
        using var context = NewContext();
        var customer = NewCustomer(LegacyHash("secret123"));
        customer.IsActive = false;
        context.Customers.Add(customer);
        await context.SaveChangesAsync();
        context.UserSessions.Add(new UserSession { SessionId = "s", CustomerId = customer.Id, Email = customer.Email, CreatedAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddDays(1) });
        await context.SaveChangesAsync();

        var result = await NewController(context).ValidateSession(new ValidateSessionRequest { SessionId = "s" });
        Assert.IsType<UnauthorizedObjectResult>(result);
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
