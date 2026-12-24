using Microsoft.Extensions.DependencyInjection;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.Rewe;

public static class DependencyInjection
{
    public static IServiceCollection AddRewe(this IServiceCollection services) =>
        services.AddSingleton<IBasketHandover, ReweBasket>();
}
