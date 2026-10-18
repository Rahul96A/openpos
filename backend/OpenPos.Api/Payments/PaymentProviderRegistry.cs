namespace OpenPos.Api.Payments;

/// <summary>
/// Resolves an <see cref="IPaymentProvider"/> by its name. Register one or
/// more providers in DI; the registry picks the one a request asks for, or
/// the configured default.
/// </summary>
public class PaymentProviderRegistry
{
    private readonly IReadOnlyDictionary<string, IPaymentProvider> _providers;
    private readonly string _default;

    public PaymentProviderRegistry(IEnumerable<IPaymentProvider> providers, IConfiguration config)
    {
        _providers = providers.ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        _default = config["Payments:DefaultProvider"] ?? "sandbox";
    }

    public IEnumerable<string> Available => _providers.Keys;

    public IPaymentProvider Resolve(string? name)
    {
        var key = string.IsNullOrWhiteSpace(name) ? _default : name;
        if (_providers.TryGetValue(key, out var provider))
            return provider;

        throw new InvalidOperationException(
            $"Payment provider '{key}' is not registered. Available: {string.Join(", ", _providers.Keys)}.");
    }
}
