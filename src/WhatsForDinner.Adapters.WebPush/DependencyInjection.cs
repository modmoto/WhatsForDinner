using Microsoft.Extensions.DependencyInjection;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.WebPush;

public static class DependencyInjection
{
    public static IServiceCollection AddWebPush(this IServiceCollection services, WebPushOptions options)
    {
        services.AddSingleton(options);
        services.AddHttpClient<IPushSender, PushSender>();
        return services;
    }
}
