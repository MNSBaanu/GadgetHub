using GadgetHubAPI.Security;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace GadgetHub.Tests;

public class DistributorPortalTests
{
    private static DistributorSessionStore CreateStore() => new(
        new MemoryCache(new MemoryCacheOptions()),
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DistributorPortal:Passwords:ElectroCom"] = "secret-pass"
        }).Build());

    [Fact]
    public void Login_IssuesSessionOnlyForCorrectPassword()
    {
        var store = CreateStore();

        Assert.Null(store.Login("ElectroCom", "wrong", "1.1.1.1"));
        var session = store.Login("ElectroCom", "secret-pass", "1.1.1.1");

        Assert.NotNull(session);
        Assert.Equal("ElectroCom", store.GetDistributor(session));
        Assert.Null(store.GetDistributor("made-up-session"));
    }

    [Fact]
    public void Login_IsRefusedWhenPasswordNotConfigured()
    {
        var store = CreateStore();

        Assert.False(store.IsConfigured("TechWorld"));
        Assert.Null(store.Login("TechWorld", "", "1.1.1.1"));
    }

    [Fact]
    public void Login_LocksOutAfterRepeatedFailures()
    {
        var store = CreateStore();

        for (var i = 0; i < 5; i++) store.Login("ElectroCom", "wrong", "2.2.2.2");

        Assert.True(store.IsLockedOut("ElectroCom", "2.2.2.2"));
        Assert.False(store.IsLockedOut("ElectroCom", "3.3.3.3"));
    }

    [Fact]
    public void Logout_EndsTheSession()
    {
        var store = CreateStore();
        var session = store.Login("ElectroCom", "secret-pass", "1.1.1.1");

        store.Logout(session);

        Assert.Null(store.GetDistributor(session));
    }
}
