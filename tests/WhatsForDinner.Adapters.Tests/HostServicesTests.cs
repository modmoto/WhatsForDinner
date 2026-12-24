using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using WhatsForDinner.Adapters.Rest;
using WhatsForDinner.Adapters.Sync;

namespace WhatsForDinner.Adapters.Tests;

public sealed class HostServicesTests
{
    [Fact]
    public async Task The_api_has_all_its_services() => await BuildAsync(b => b.AddApiServices());

    [Fact]
    public async Task The_sync_process_has_all_its_services() => await BuildAsync(b => b.AddSyncServices());

    /// <summary>In Development, building checks that every registered service can be created.</summary>
    private static async Task BuildAsync(Action<WebApplicationBuilder> register)
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { EnvironmentName = Environments.Development });
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["Mongo:ConnectionString"] = "mongodb://127.0.0.1:1" }); // never asked
        register(builder);

        await using var app = builder.Build();
    }
}
