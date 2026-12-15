using GadgetHubAPI.Configuration;
using GadgetHubAPI.Controllers;
using GadgetHubAPI.Data;
using GadgetHubAPI.DTO;
using GadgetHubAPI.Model;
using GadgetHubAPI.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;

namespace GadgetHub.Tests;

public class AdminAccountTests
{
    private static GadgetHubDBContext NewContext() =>
        new(new DbContextOptionsBuilder<GadgetHubDBContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static LoginThrottle NewThrottle() => new(new MemoryCache(new MemoryCacheOptions()));

    // mainAdmin: signed in as the configured main admin; accountId: signed in as an extra admin account.
    private static AdminAccountController NewController(GadgetHubDBContext context, bool mainAdmin = false, int? accountId = null,
        LoginThrottle? throttle = null, string? sessionHeader = null)
    {
        var http = new DefaultHttpContext();
        http.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("10.0.0.1");
        if (mainAdmin || accountId != null) http.Items["IsAdmin"] = true;
        if (accountId != null) http.Items[SessionValidator.AdminAccountIdKey] = accountId.Value;
        if (sessionHeader != null) http.Request.Headers[SessionValidator.AdminHeader] = sessionHeader;
        return new AdminAccountController(context, throttle ?? NewThrottle(), NullLogger<AdminAccountController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = http }
        };
    }

    private static SessionValidator NewValidator(GadgetHubDBContext context) =>
        new(context, new NoHttpClientFactory(), new MemoryCache(new MemoryCacheOptions()), new ServiceUrlsOptions(), NullLogger<SessionValidator>.Instance);

    private static async Task<int> CreateAdmin(GadgetHubDBContext context, string email = "ops@gadgethub.com", string password = "longpassword")
    {
        var result = await NewController(context, mainAdmin: true)
            .Create(new AdminAccountCreateRequest { Name = "Ops", Email = email, Password = password });
        Assert.IsType<OkObjectResult>(result);
        return (await context.AdminAccounts.SingleAsync(a => a.Email == email)).Id;
    }

    private static string SessionIdFrom(IActionResult result)
    {
        var ok = Assert.IsType<OkObjectResult>(result);
        return (string)ok.Value!.GetType().GetProperty("sessionId")!.GetValue(ok.Value)!;
    }

    private static HttpRequest AdminRequest(string sessionId)
    {
        var http = new DefaultHttpContext();
        http.Request.Headers[SessionValidator.AdminHeader] = sessionId;
        return http.Request;
    }

    [Fact]
    public async Task CreatedAdmin_CanSignIn_AndIsNotTheMainAdmin()
    {
        using var context = NewContext();
        var id = await CreateAdmin(context);
        Assert.NotEqual("longpassword", context.AdminAccounts.Single().PasswordHash);

        var sessionId = SessionIdFrom(await NewController(context).Login(new AdminAccountLoginRequest { Email = "ops@gadgethub.com", Password = "longpassword" }));

        var request = AdminRequest(sessionId);
        Assert.True(await NewValidator(context).IsAdminAsync(request));
        Assert.Equal(id, request.HttpContext.Items[SessionValidator.AdminAccountIdKey]);
        request.HttpContext.Items["IsAdmin"] = true;
        Assert.False(request.HttpContext.IsMainAdmin());
        Assert.NotNull(context.AdminAccounts.Single().LastLoginAt);
    }

    [Fact]
    public async Task OnlyTheMainAdmin_CanManageAdminAccounts()
    {
        using var context = NewContext();
        var id = await CreateAdmin(context);
        var extraAdmin = NewController(context, accountId: id);

        Assert.Equal(403, Assert.IsType<ObjectResult>(await extraAdmin.List()).StatusCode);
        Assert.Equal(403, Assert.IsType<ObjectResult>(await extraAdmin.Create(new AdminAccountCreateRequest { Name = "X", Email = "x@gadgethub.com", Password = "longpassword" })).StatusCode);
        Assert.Equal(403, Assert.IsType<ObjectResult>(await extraAdmin.Delete(id)).StatusCode);
        Assert.IsType<OkObjectResult>(await NewController(context, mainAdmin: true).List());
    }

    [Fact]
    public async Task Create_RejectsShortPasswordsAndDuplicateEmails()
    {
        using var context = NewContext();
        await CreateAdmin(context);
        var main = NewController(context, mainAdmin: true);

        Assert.IsType<BadRequestObjectResult>(await main.Create(new AdminAccountCreateRequest { Name = "Y", Email = "y@gadgethub.com", Password = "short" }));
        Assert.IsType<ConflictObjectResult>(await main.Create(new AdminAccountCreateRequest { Name = "Z", Email = "ops@gadgethub.com", Password = "longpassword" }));
    }

    [Fact]
    public async Task WrongPasswords_LockTheAccount_ButUnknownEmailsDoNotCount()
    {
        using var context = NewContext();
        await CreateAdmin(context);
        var throttle = NewThrottle();

        // Customers signing in hit this endpoint first; they must never be locked out by it.
        for (var i = 0; i < LoginThrottle.MaxFailuresPerClient + 5; i++)
        {
            var result = await NewController(context, throttle: throttle).Login(new AdminAccountLoginRequest { Email = "customer@example.com", Password = "whatever1" });
            Assert.IsType<UnauthorizedObjectResult>(result);
        }

        for (var i = 0; i < LoginThrottle.MaxFailuresPerAccount; i++)
        {
            await NewController(context, throttle: throttle).Login(new AdminAccountLoginRequest { Email = "ops@gadgethub.com", Password = "wrongpassword" });
        }
        var locked = await NewController(context, throttle: throttle).Login(new AdminAccountLoginRequest { Email = "ops@gadgethub.com", Password = "longpassword" });
        Assert.Equal(429, Assert.IsType<ObjectResult>(locked).StatusCode);
    }

    [Fact]
    public async Task DeactivatingAnAdmin_EndsTheirSessions_AndBlocksSignIn()
    {
        using var context = NewContext();
        var id = await CreateAdmin(context);
        var sessionId = SessionIdFrom(await NewController(context).Login(new AdminAccountLoginRequest { Email = "ops@gadgethub.com", Password = "longpassword" }));

        var update = await NewController(context, mainAdmin: true).Update(id, new AdminAccountUpdateRequest { Name = "Ops", IsActive = false });

        Assert.IsType<OkObjectResult>(update);
        Assert.Empty(context.AdminSessions);
        Assert.False(await NewValidator(context).IsAdminAsync(AdminRequest(sessionId)));
        Assert.IsType<UnauthorizedObjectResult>(await NewController(context).Login(new AdminAccountLoginRequest { Email = "ops@gadgethub.com", Password = "longpassword" }));
    }

    [Fact]
    public async Task ResetPassword_SignsTheAdminOut_AndTheNewPasswordWorks()
    {
        using var context = NewContext();
        var id = await CreateAdmin(context);
        await NewController(context).Login(new AdminAccountLoginRequest { Email = "ops@gadgethub.com", Password = "longpassword" });

        await NewController(context, mainAdmin: true).Update(id, new AdminAccountUpdateRequest { Name = "Ops", IsActive = true, Password = "anotherpassword" });

        Assert.Empty(context.AdminSessions);
        Assert.IsType<UnauthorizedObjectResult>(await NewController(context).Login(new AdminAccountLoginRequest { Email = "ops@gadgethub.com", Password = "longpassword" }));
        Assert.IsType<OkObjectResult>(await NewController(context).Login(new AdminAccountLoginRequest { Email = "ops@gadgethub.com", Password = "anotherpassword" }));
    }

    [Fact]
    public async Task Logout_EndsOnlyThatSession()
    {
        using var context = NewContext();
        await CreateAdmin(context);
        var login = new AdminAccountLoginRequest { Email = "ops@gadgethub.com", Password = "longpassword" };
        var first = SessionIdFrom(await NewController(context).Login(login));
        var second = SessionIdFrom(await NewController(context).Login(login));

        await NewController(context, sessionHeader: first).Logout();

        Assert.False(await NewValidator(context).IsAdminAsync(AdminRequest(first)));
        Assert.True(await NewValidator(context).IsAdminAsync(AdminRequest(second)));
    }

    [Fact]
    public async Task DeactivatingACustomer_SignsThemOut_AndActivatingRestoresAccess()
    {
        using var context = NewContext();
        context.Customers.Add(new Customer { Id = 3, FirstName = "A", LastName = "B", Email = "a@b.lk", IsActive = true });
        context.UserSessions.Add(new UserSession { SessionId = "s", CustomerId = 3, Email = "a@b.lk", CreatedAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddDays(1) });
        await context.SaveChangesAsync();
        var controller = new CustomerController(new CustomerRepo(context));

        Assert.IsType<OkObjectResult>(await controller.SetStatus(3, new CustomerStatusDTO { IsActive = false }));
        Assert.False(context.Customers.Single().IsActive);
        Assert.Empty(context.UserSessions);

        Assert.IsType<OkObjectResult>(await controller.SetStatus(3, new CustomerStatusDTO { IsActive = true }));
        Assert.True(context.Customers.Single().IsActive);
        Assert.IsType<NotFoundResult>(await controller.SetStatus(99, new CustomerStatusDTO { IsActive = false }));
    }

    private sealed class NoHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => throw new InvalidOperationException("No HTTP calls expected");
    }
}
