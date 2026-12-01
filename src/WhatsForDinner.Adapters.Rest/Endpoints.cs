using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using WhatsForDinner.Application.UseCases;
using WhatsForDinner.Contracts;
using WhatsForDinner.Domain.Greetings;

namespace WhatsForDinner.Adapters.Rest;

internal static class Endpoints
{
    public static void MapApi(this IEndpointRouteBuilder app)
    {
        var api = app.MapGroup("/api");

        api.MapGet("/auth-config", (AuthOptions auth) => new AuthConfigDto(auth.Authority, auth.ClientId,
            ["openid", "profile", "email", "roles", auth.Audience, "offline_access"])); // a refresh token

        var premium = api.MapGroup("").RequireAuthorization(Auth.Premium);

        premium.MapGet("/greetings", async (ListGreetings list, CancellationToken ct) =>
            (await list.ExecuteAsync(ct)).Select(ToDto));

        premium.MapPost("/greetings", async (SayHelloDto body, SayHello sayHello, CancellationToken ct) =>
            ToDto(await sayHello.ExecuteAsync(body.Name, ct)));

        api.MapGet("/me", (ClaimsPrincipal user) => new MeDto(user.Identity?.Name, user.IsInRole(Roles.Admin)))
            .RequireAuthorization();

        // signing out also closes the dashboard in this browser; needs no sign-in, it only takes away
        api.MapDelete("/dashboard-session", async (HttpContext context) =>
        {
            await context.SignOutAsync(Auth.Dashboard);
            return Results.NoContent();
        });

        MapAdmin(api.MapGroup("/admin").RequireAuthorization(Auth.Admin));
    }

    private static void MapAdmin(RouteGroupBuilder admin)
    {
        admin.MapPost("/sync", (RequestGreetingSync request) =>
        {
            request.Execute();
            return Results.Accepted();
        });

        // lets this browser open /hangfire for a while
        admin.MapPost("/dashboard-session", async (HttpContext context) =>
        {
            await context.SignInAsync(Auth.Dashboard, Auth.ForDashboard(context.User));
            return Results.NoContent();
        });
    }

    private static GreetingDto ToDto(Greeting g) => new(g.Id, g.Text, g.Source.ToString(), g.CreatedAt);
}
