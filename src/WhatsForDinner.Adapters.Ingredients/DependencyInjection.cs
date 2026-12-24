using Microsoft.Extensions.DependencyInjection;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.Ingredients;

public static class DependencyInjection
{
    /// <summary>Reads the seed file at once: with a broken one the process does not start.</summary>
    public static IServiceCollection AddIngredients(this IServiceCollection services) =>
        services.AddSingleton<IIngredientRepository>(new IngredientRepository(IngredientFile.ReadShipped()));
}
