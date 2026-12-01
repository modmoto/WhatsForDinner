using Microsoft.JSInterop;

namespace WhatsForDinner.Web.Services;

/// <summary>Per-device values, stored in the browser.</summary>
public sealed class Preferences(IJSRuntime js)
{
    private const string Prefix = "whatsfordinner.";

    public async Task<string?> GetStringAsync(string key)
    {
        try { return await js.InvokeAsync<string?>("localStorage.getItem", Prefix + key); }
        catch (JSException) { return null; }
    }

    public async Task SetStringAsync(string key, string value)
    {
        try { await js.InvokeVoidAsync("localStorage.setItem", Prefix + key, value); }
        catch (JSException) { /* storage unavailable: the value lasts for this page only */ }
    }

    public async Task<bool> GetAsync(string key) => await GetStringAsync(key) == "1";

    public Task SetAsync(string key, bool value) => SetStringAsync(key, value ? "1" : "0");
}
