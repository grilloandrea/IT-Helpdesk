using Microsoft.JSInterop;

namespace Helpdesk.WebTests.Infrastructure;

public sealed record JsInvocation(string Identifier, object?[] Args);

public sealed class FakeJsRuntime : IJSRuntime
{
    private readonly Dictionary<string, string> _storage = new(StringComparer.Ordinal);
    private readonly List<JsInvocation> _invocations = [];

    public bool Blocked { get; set; }

    public IReadOnlyList<JsInvocation> Invocations => _invocations;

    public string? this[string key]
    {
        get => _storage.TryGetValue(key, out var value) ? value : null;
        set
        {
            if (value is null)
            {
                _storage.Remove(key);
            }
            else
            {
                _storage[key] = value;
            }
        }
    }

    public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        => InvokeAsync<TValue>(identifier, CancellationToken.None, args);

    public ValueTask<TValue> InvokeAsync<TValue>(
        string identifier,
        CancellationToken cancellationToken,
        object?[]? args)
    {
        var arguments = args ?? [];
        _invocations.Add(new JsInvocation(identifier, arguments.ToArray()));

        if (Blocked)
        {
            throw new JSException($"JavaScript interop blocked: {identifier}");
        }

        switch (identifier)
        {
            case "sessionStorage.getItem":
                _storage.TryGetValue((string)arguments[0]!, out var stored);
                return ValueTask.FromResult((TValue)(object?)stored!);
            case "sessionStorage.setItem":
                _storage[(string)arguments[0]!] = (string)arguments[1]!;
                return ValueTask.FromResult(default(TValue)!);
            case "sessionStorage.removeItem":
                _storage.Remove((string)arguments[0]!);
                return ValueTask.FromResult(default(TValue)!);
            default:
                return ValueTask.FromResult(default(TValue)!);
        }
    }
}
