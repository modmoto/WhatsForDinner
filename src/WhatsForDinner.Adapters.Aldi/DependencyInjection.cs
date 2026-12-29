using System.Net;
using Microsoft.Extensions.DependencyInjection;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.Aldi;

public static class DependencyInjection
{
    // the store in the household's town
    private const string Store = "BF24";

    public static IServiceCollection AddAldiPrices(this IServiceCollection services) =>
        services.AddSingleton<IPriceSource>(new AldiPriceSource(
            new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            },
            Store));
}
