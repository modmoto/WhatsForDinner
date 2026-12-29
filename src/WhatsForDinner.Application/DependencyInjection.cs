using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WhatsForDinner.Application.Households;
using WhatsForDinner.Application.Notifications;
using WhatsForDinner.Application.Pantry;
using WhatsForDinner.Application.Planning;
using WhatsForDinner.Application.Ports;
using WhatsForDinner.Application.Prices;
using WhatsForDinner.Application.Recipes;
using WhatsForDinner.Application.Shopping;

namespace WhatsForDinner.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services, ArchiveOptions? archive = null)
    {
        services.AddSingleton(archive ?? new ArchiveOptions());
        services.AddSingleton<IClock, SystemClock>();
        services.TryAddSingleton<ILinkKey, RandomLinkKey>();
        services.AddSingleton<RecipeFileLinks>();
        services.AddScoped<CheckAccess>();
        services.AddScoped<EnterHousehold>();
        services.AddScoped<GetHousehold>();
        services.AddScoped<InviteToHousehold>();
        services.AddScoped<JoinHousehold>();
        services.AddScoped<RemoveMember>();
        services.AddScoped<GetRecipeRecords>();
        services.AddScoped<GetRecipeBadges>();
        services.AddScoped<GiveFeedback>();
        services.AddScoped<GetFavoriteRecipes>();
        services.AddScoped<GetBlockedRecipes>();
        services.AddScoped<ChangeHouseholdSettings>();
        services.AddScoped<ChangeDietProfile>();
        services.AddScoped<RequestWeekMenuSync>();
        services.AddScoped<GetLatestSyncRun>();
        services.AddScoped<StartArchiveSync>();
        services.AddScoped<StopArchiveSync>();
        services.AddScoped<ResumeArchiveSync>();
        services.AddScoped<GetArchiveStatus>();
        services.AddScoped<GetUnknownIngredients>();
        services.AddScoped<GetIngredients>();
        services.AddScoped<GetIngredientFilters>();
        services.AddScoped<GetRecipe>();
        services.AddSingleton<RecipeShelf>();
        services.AddScoped<SearchRecipes>();
        services.AddScoped<OwnRecipes>();
        services.AddScoped<GetIngredientPictures>();
        services.AddSingleton<IngredientPictureCache>();
        services.AddScoped<RecipePdfs>();
        services.AddScoped<LoadPantry>();
        services.AddScoped<GetPantry>();
        services.AddScoped<GetMerges>();
        services.AddScoped<PreviewMerge>();
        services.AddScoped<MergeIngredients>();
        services.AddScoped<SplitIngredient>();
        services.AddScoped<ChangePantry>();
        services.AddScoped<GetBasics>();
        services.AddScoped<GetSpiceRack>();
        services.AddScoped<ChangeBasics>();
        services.AddScoped<TickRecipeIngredient>();
        services.AddScoped<OpenWeekPlan>();
        services.AddScoped<GetOpenWeeks>();
        services.AddScoped<GetWeekPlan>();
        services.AddScoped<PlanDish>();
        services.AddScoped<SkipDish>();
        services.AddScoped<ChangeMixOfWeek>();
        services.AddScoped<GetShoppingList>();
        services.AddScoped<GetPriceComparison>();
        services.AddScoped<RequestPriceComparison>();
        services.AddScoped<TickShoppingItem>();
        services.AddScoped<AddBasicToList>();
        services.AddScoped<SubscribeToReminders>();
        services.AddScoped<UnsubscribeFromReminders>();
        services.AddScoped<MarkWeekSeen>();
        return services;
    }

    /// <summary>Only for the API, which has a shop.</summary>
    public static IServiceCollection AddBasket(this IServiceCollection services)
    {
        services.AddScoped<HandOverToBasket>();
        return services;
    }

    /// <summary>Only for the API, which has a printer.</summary>
    public static IServiceCollection AddBooklet(this IServiceCollection services)
    {
        services.AddScoped<PrintBooklet>();
        return services;
    }

    /// <summary>Only for the sync process, which has the push sender.</summary>
    public static IServiceCollection AddReminders(this IServiceCollection services)
    {
        services.AddScoped<SendWeekReminders>();
        return services;
    }

    /// <summary>Only for the sync process, which has the sources.</summary>
    public static IServiceCollection AddSync(this IServiceCollection services)
    {
        services.AddScoped<RecipeImport>();
        services.AddScoped<SyncWeekMenus>();
        services.AddScoped<SyncArchive>();
        services.TryAddSingleton(new PriceSyncOptions(TimeSpan.FromSeconds(2)));
        services.AddScoped<SyncPrices>();
        return services;
    }
}
