using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace EndToEnd.Tests;

public class AuthorizationTests
{
    /// Boots the API in its production-default auth posture (no Keycloak configured,
    /// no stub override) and proves that POST /api/orders is rejected with 401.
    /// This is the safety net against "RequireAuth was dropped from the endpoint by
    /// accident" regressions.
    private sealed class NoAuthFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("AuthCheck");
            // Deliberately NOT setting Keycloak:UseStub — AddKeycloakAuth should fall
            // through to FailShutHandler.
        }
    }

    [Fact]
    public async Task POST_orders_returns_401_when_no_auth_scheme_is_configured()
    {
        await using var factory = new NoAuthFactory();
        var http = factory.CreateClient();

        var response = await http.PostAsJsonAsync("/api/orders", new
        {
            BuyerId = Guid.NewGuid(),
            Lines = new[] { new { ProductId = Guid.NewGuid(), Quantity = 1 } },
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Anonymous_endpoints_remain_reachable_without_auth()
    {
        await using var factory = new NoAuthFactory();
        var http = factory.CreateClient();

        (await http.GetAsync("/health")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await http.GetAsync("/")).StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
