using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using WhatsForDinner.Application.Households;
using WhatsForDinner.Contracts;

namespace WhatsForDinner.Adapters.Rest;

/// <summary>Settings of the identity provider; no secret: the app is a public client with PKCE.</summary>
public sealed class AuthOptions
{
    public string Authority { get; set; } = "";
    public string ClientId { get; set; } = "whats-for-dinner";

    /// <summary>The "aud" our access tokens carry.</summary>
    public string Audience { get; set; } = "whats-for-dinner-api";
}

public static class Auth
{
    /// <summary>Policy: requires the admin role in the access token (API calls).</summary>
    public const string Admin = "admin";

    /// <summary>Policy: the app is for premium users and admins, and for new users during their trial.</summary>
    public const string Premium = "premium";

    /// <summary>
    /// Requires the admin role in the dashboard cookie: a page like /hangfire is opened by the browser itself,
    /// which sends no access token. The cookie is only given to a signed-in admin.
    /// </summary>
    public const string Dashboard = "dashboard";

    private const string NameClaim = "given_name"; // "name" holds the e-mail address at our provider
    private const string RoleClaim = "role";

    public static IServiceCollection AddAppAuth(this IServiceCollection services, AuthOptions options, bool development)
    {
        services.AddSingleton(options);
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(jwt =>
            {
                jwt.Authority = options.Authority;
                jwt.Audience = options.Audience;
                jwt.MapInboundClaims = false;
                // a local identity provider while developing runs without https
                jwt.RequireHttpsMetadata = !(development && options.Authority.StartsWith("http://localhost"));
                jwt.TokenValidationParameters.ValidTypes = ["at+jwt"];
                jwt.TokenValidationParameters.NameClaimType = NameClaim;
                jwt.TokenValidationParameters.RoleClaimType = RoleClaim;
            })
            .AddCookie(Dashboard, cookie =>
            {
                cookie.Cookie.Name = "whatsfordinner.dashboard";
                cookie.Cookie.Path = "/hangfire";
                cookie.Cookie.SameSite = SameSiteMode.Strict;
                cookie.Cookie.SecurePolicy = development ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
                cookie.ExpireTimeSpan = TimeSpan.FromHours(1);
                // not signed in (or no admin): the admin page of the app explains and signs in
                cookie.Events.OnRedirectToLogin = ToAdminPage;
                cookie.Events.OnRedirectToAccessDenied = ToAdminPage;
            });
        services.AddAuthorizationBuilder()
            .AddPolicy(Admin, p => p.RequireRole(Roles.Admin))
            .AddPolicy(Premium, p => p.RequireClaim("sub").AddRequirements(new AccessRequirement()))
            .AddPolicy(Dashboard, p => p.AddAuthenticationSchemes(Dashboard).RequireRole(Roles.Admin));
        services.AddScoped<IAuthorizationHandler, AccessHandler>();
        return services;

        static Task ToAdminPage(RedirectContext<CookieAuthenticationOptions> c)
        {
            c.Response.Redirect("/admin");
            return Task.CompletedTask;
        }
    }

    public static Task<Access> CheckAsync(this CheckAccess access, ClaimsPrincipal user) =>
        access.ExecuteAsync(user.UserId(), Roles.MayUse(user.IsInRole));

    public static string UserId(this ClaimsPrincipal user) => user.FindFirstValue("sub")!;

    public static string? DisplayName(this ClaimsPrincipal user) => user.FindFirstValue(NameClaim);

    /// <summary>The admin's identity as the dashboard cookie carries it.</summary>
    public static ClaimsPrincipal ForDashboard(ClaimsPrincipal admin) =>
        new(new ClaimsIdentity(admin.Claims.Where(c => c.Type is "sub" or NameClaim or RoleClaim), Dashboard,
            NameClaim, RoleClaim));
}

internal sealed class AccessRequirement : IAuthorizationRequirement;

internal sealed class AccessHandler(CheckAccess access) : AuthorizationHandler<AccessRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, AccessRequirement requirement)
    {
        if (context.User.FindFirst("sub") is null) return;
        if ((await access.CheckAsync(context.User)).MayUse) context.Succeed(requirement);
    }
}
