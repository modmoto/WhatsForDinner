using System.Net;
using Microsoft.Extensions.DependencyInjection;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.Edeka;

public static class DependencyInjection
{
    /// <summary>Shop: address of the merchant's online shop. Empty: Edeka is not compared.</summary>
    public static IServiceCollection AddEdekaPrices(this IServiceCollection services, string? shop) =>
        string.IsNullOrWhiteSpace(shop)
            ? services
            : services.AddSingleton<IPriceSource>(new EdekaPriceSource(
                new SocketsHttpHandler
                {
                    AutomaticDecompression = DecompressionMethods.All,
                    PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                },
                new Uri(shop.Trim())));
}
