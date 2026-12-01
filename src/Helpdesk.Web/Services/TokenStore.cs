using System.Text.Json;
using Helpdesk.Web.Models;
using Microsoft.JSInterop;

namespace Helpdesk.Web.Services;

/// <summary>
/// Stores the session in browser sessionStorage. This is more prudent than
/// localStorage (per-tab, cleared when the tab closes) but it is still readable
/// by JavaScript, so XSS protection remains essential. Tokens are never logged.
/// </summary>
public sealed class TokenStore(IJSRuntime jsRuntime)
{
    private const string StorageKey = "helpdesk.session";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private StoredSession? _cachedSession;
    private bool _loaded;
    private bool _storageUnavailable;

    public async Task<StoredSession?> GetSessionAsync()
    {
        if (_loaded)
        {
            return _cachedSession;
        }

        var json = await ReadAsync();
        _cachedSession = string.IsNullOrWhiteSpace(json) ? null : TryDeserialize(json);
        _loaded = true;
        return _cachedSession;
    }

    public async Task SaveAsync(StoredSession session)
    {
        _cachedSession = session;
        _loaded = true;

        if (_storageUnavailable)
        {
            return;
        }

        try
        {
            await jsRuntime.InvokeVoidAsync(
                "sessionStorage.setItem",
                StorageKey,
                JsonSerializer.Serialize(session, JsonOptions));
        }
        catch (JSException)
        {
            // The app keeps working in memory if browser storage is blocked.
            _storageUnavailable = true;
        }
    }

    public async Task ClearAsync()
    {
        _cachedSession = null;
        _loaded = true;

        if (_storageUnavailable)
        {
            return;
        }

        try
        {
            await jsRuntime.InvokeVoidAsync("sessionStorage.removeItem", StorageKey);
        }
        catch (JSException)
        {
            _storageUnavailable = true;
        }
    }

    public async Task<string?> GetAccessTokenAsync()
        => (await GetSessionAsync())?.AccessToken;

    private async Task<string?> ReadAsync()
    {
        if (_storageUnavailable)
        {
            return null;
        }

        try
        {
            return await jsRuntime.InvokeAsync<string?>("sessionStorage.getItem", StorageKey);
        }
        catch (JSException)
        {
            _storageUnavailable = true;
            return null;
        }
    }

    private static StoredSession? TryDeserialize(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<StoredSession>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
