using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Infrastructure.Web.Auth;

public static class KeycloakAuthExtensions
{
    public const string SchemeName = "Keycloak";

    /// Configures JwtBearer to accept tokens from a Keycloak realm. The validation
    /// settings are deliberately strict in production (validate issuer, audience,
    /// signing key, and lifetime) so a misconfigured realm fails closed.
    ///
    /// Mode is driven by config:
    ///   Keycloak:UseStub=true  → StubAuthHandler (always authenticated). Test/dev only.
    ///   Keycloak:Authority=URL → real JwtBearer against the Keycloak realm.
    ///   neither               → FailShutHandler (every request rejected at RequireAuth).
    public static IServiceCollection AddKeycloakAuth(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var authority = configuration.GetValue<string>("Keycloak:Authority");
        var audience = configuration.GetValue<string>("Keycloak:Audience") ?? "ecommerce-api";
        var useStub = configuration.GetValue<bool>("Keycloak:UseStub");

        var authBuilder = services.AddAuthentication(SchemeName);

        if (useStub)
        {
            authBuilder.AddScheme<FailShutOptions, StubAuthHandler>(SchemeName, _ => { });
        }
        else if (!string.IsNullOrWhiteSpace(authority))
        {
            authBuilder.AddJwtBearer(SchemeName, o =>
            {
                o.Authority = authority;
                o.Audience = audience;
                o.RequireHttpsMetadata = !authority.StartsWith("http://");
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = "preferred_username",
                    RoleClaimType = "realm_access.roles",
                };
            });
        }
        else
        {
            authBuilder.AddScheme<FailShutOptions, FailShutHandler>(SchemeName, _ => { });
        }

        services.AddAuthorization(o =>
            o.AddPolicy(AuthPolicies.RequireAuth,
                p => p.RequireAuthenticatedUser().AddAuthenticationSchemes(SchemeName)));

        return services;
    }
}

public static class AuthPolicies
{
    /// Endpoints decorated with this policy require a valid Keycloak JWT bearer.
    public const string RequireAuth = "RequireAuth";
}
