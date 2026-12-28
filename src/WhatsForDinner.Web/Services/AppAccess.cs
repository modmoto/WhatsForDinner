using System.Globalization;
using System.Security.Claims;
using WhatsForDinner.Contracts;

namespace WhatsForDinner.Web.Services;

/// <summary>Whether the signed-in user may use the app. The server decides; the answer is kept for offline.</summary>
public sealed class AppAccess(Api api, Preferences store)
{
    private (string User, Task<DateTimeOffset?> Until)? _asked;

    public async Task<bool> MayUseAsync(ClaimsPrincipal user)
    {
        if (Roles.MayUse(user.IsInRole)) return true;

        var id = user.FindFirst("sub")?.Value ?? "";
        if (_asked?.User != id) _asked = (id, UntilAsync(id));
        var until = await _asked.Value.Until;
        if (until is null) _asked = null; // no answer yet: ask again next time
        return until > DateTimeOffset.UtcNow;
    }

    private async Task<DateTimeOffset?> UntilAsync(string id)
    {
        var key = $"accessUntil.{id}";
        try
        {
            var access = await api.AccessAsync();
            var until = access.MayUse ? access.Until ?? DateTimeOffset.MaxValue : DateTimeOffset.MinValue;
            await store.SetStringAsync(key, until.ToString("O", CultureInfo.InvariantCulture));
            return until;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            return DateTimeOffset.TryParse(await store.GetStringAsync(key), CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out var kept) ? kept : null;
        }
    }
}
