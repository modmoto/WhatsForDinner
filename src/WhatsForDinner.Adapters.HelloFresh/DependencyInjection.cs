using Microsoft.Extensions.DependencyInjection;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.HelloFresh;

public static class DependencyInjection
{
    public static IServiceCollection AddHelloFresh(this IServiceCollection services) =>
        services.AddSingleton<IRecipeSource>(new HelloFreshRecipeSource());
}
