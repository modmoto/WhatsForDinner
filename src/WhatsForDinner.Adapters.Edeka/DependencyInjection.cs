using System.Net;
using Microsoft.Extensions.DependencyInjection;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.Edeka;

public static class DependencyInjection
{
    // the merchant who delivers to the household; choosing another one is not built yet
    private static readonly Uri Shop = new("https://piston-karlsbad-langensteinbach.edeka.shop");

    public static IServiceCollection AddEdekaPrices(this IServiceCollection services) =>
        services.AddSingleton<IPriceSource>(new EdekaPriceSource(
            new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            },
            Shop));
}
