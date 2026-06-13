using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.Web.Auth;

public sealed class FailShutOptions : AuthenticationSchemeOptions { }

/// Default scheme when Keycloak isn't configured. Fails every challenge so endpoints
/// guarded with RequireAuth return 401 instead of silently letting anonymous traffic
/// through. Pair-of-eyes safer than a missing-auth implicit allow.
public sealed class FailShutHandler : AuthenticationHandler<FailShutOptions>
{
    public FailShutHandler(IOptionsMonitor<FailShutOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : base(options, logger, encoder) { }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
        Task.FromResult(AuthenticateResult.Fail(
            "Authentication scheme is not configured. Set Keycloak:Authority to enable real JWT validation, " +
            "or register a stub auth scheme in tests."));
}

/// Test-only handler that admits every request as a fixed test principal. Wire it
/// into the WebApplicationFactory under the scheme name expected by RequireAuth.
public sealed class StubAuthHandler : AuthenticationHandler<FailShutOptions>
{
    public const string TestUserId = "00000000-0000-0000-0000-000000000001";
    public const string TestUserName = "test-buyer";

    public StubAuthHandler(IOptionsMonitor<FailShutOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : base(options, logger, encoder) { }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, TestUserId),
            new Claim("preferred_username", TestUserName),
            new Claim("realm_access.roles", "buyer"),
        };
        var identity = new ClaimsIdentity(claims, KeycloakAuthExtensions.SchemeName);
        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(identity), KeycloakAuthExtensions.SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
