using Microsoft.Extensions.DependencyInjection;
using WhatsForDinner.Application.Ports;

namespace WhatsForDinner.Adapters.Files;

public static class DependencyInjection
{
    public static IServiceCollection AddRecipeFiles(this IServiceCollection services, FilesOptions options)
    {
        var files = new RecipeFiles(options);
        return services.AddSingleton<IRecipeFiles>(files).AddSingleton<IRecipePictures>(files)
            .AddSingleton<ILinkKey>(files);
    }

    public static IServiceCollection AddRemoteRecipeFiles(this IServiceCollection services, UploadOptions options) =>
        services.AddSingleton<IRecipeFiles>(new RemoteRecipeFiles(
            new HttpClient(new RetryWhileAwayHandler()) { Timeout = RetryWhileAwayHandler.LongestWait }, options));
}
