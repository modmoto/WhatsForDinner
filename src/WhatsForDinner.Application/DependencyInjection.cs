using Microsoft.Extensions.DependencyInjection;
using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Application.UseCases;

namespace WhatsForDinner.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddSingleton<IClock, SystemClock>();
        services.AddSingleton<RecipeFileLinks>();
        services.AddScoped<EnterHousehold>();
        services.AddScoped<GetHousehold>();
        services.AddScoped<ChangeHouseholdSettings>();
        services.AddScoped<SayHello>();
        services.AddScoped<ListGreetings>();
        services.AddScoped<RequestGreetingSync>();
        return services;
    }

    /// <summary>Only for the sync process, which has the sources.</summary>
    public static IServiceCollection AddSync(this IServiceCollection services)
    {
        services.AddScoped<SyncGreetings>();
        return services;
    }
}
