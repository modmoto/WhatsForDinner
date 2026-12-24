using Microsoft.Extensions.DependencyInjection;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.Pdf;

public static class DependencyInjection
{
    public static IServiceCollection AddBookletPrinter(this IServiceCollection services) =>
        services.AddSingleton<IBookletPrinter, BookletPrinter>();
}
