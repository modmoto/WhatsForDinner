using Microsoft.Extensions.DependencyInjection;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.Files;

public static class DependencyInjection
{
    public static IServiceCollection AddRecipeFiles(this IServiceCollection services, FilesOptions options) =>
        services.AddSingleton<IRecipeFiles>(new RecipeFiles(options));
}
