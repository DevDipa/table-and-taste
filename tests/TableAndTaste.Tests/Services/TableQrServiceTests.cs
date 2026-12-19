using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using TableAndTaste.Web.Services;

namespace TableAndTaste.Tests.Services;

public sealed class TableQrServiceTests
{
    [Fact]
    public void BuildPublicUrl_UsesConfiguredBaseUrlAndEscapesToken()
    {
        var service = CreateService("http://192.168.1.50:5228/");

        var url = service.BuildPublicUrl(CreateRequest(), "token value+/");

        Assert.Equal(
            "http://192.168.1.50:5228/Customer/Menu?table=token%20value%2B%2F",
            url);
    }

    [Fact]
    public void BuildPublicUrl_FallsBackToRequestHost()
    {
        var service = CreateService(string.Empty);

        var url = service.BuildPublicUrl(CreateRequest(), "abc");

        Assert.Equal("http://localhost:5228/Customer/Menu?table=abc", url);
    }

    [Fact]
    public void UsesLoopbackBaseUrl_DetectsLocalhostRequest()
    {
        var service = CreateService(string.Empty);

        Assert.True(service.UsesLoopbackBaseUrl(CreateRequest()));
    }

    [Fact]
    public void UsesLoopbackBaseUrl_AcceptsLanBaseUrl()
    {
        var service = CreateService("http://192.168.1.50:5228");

        Assert.False(service.UsesLoopbackBaseUrl(CreateRequest()));
    }

    private static TableQrService CreateService(string publicBaseUrl)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Qr:PublicBaseUrl"] = publicBaseUrl
            })
            .Build();

        return new TableQrService(new EphemeralDataProtectionProvider(), configuration);
    }

    private static HttpRequest CreateRequest()
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "http";
        context.Request.Host = new HostString("localhost:5228");
        return context.Request;
    }
}
