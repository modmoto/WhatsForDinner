using System.Security.Claims;
using WhatsForDinner.Application.Households;

namespace WhatsForDinner.Adapters.Rest;

/// <summary>
/// The household of the signed-in user, never taken from what the client sends. The first request of a user creates
/// it. Endpoints that work on household data take it as a parameter.
/// </summary>
internal sealed record CurrentHousehold(Guid Id)
{
    public static async ValueTask<CurrentHousehold?> BindAsync(HttpContext context)
    {
        // asked by the parameter binding and by the filter: look it up once per request
        if (context.Features.Get<CurrentHousehold>() is { } known) return known;
        var household = await context.RequestServices.GetRequiredService<EnterHousehold>()
            .ExecuteAsync(context.User.UserId(), context.User.DisplayName(), context.RequestAborted);
        var current = new CurrentHousehold(household.Id);
        context.Features.Set(current);
        return current;
    }

    /// <summary>Endpoint filter: also endpoints without the parameter create the household.</summary>
    public static async ValueTask<object?> EnterAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        await BindAsync(context.HttpContext);
        return await next(context);
    }
}
