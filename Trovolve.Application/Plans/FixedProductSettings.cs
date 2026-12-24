using Trovolve.Domain.Configuration;

namespace Trovolve.Application.Plans;

/// <summary>
/// The product's settings as given once, from product.json where only those who make Trovolve change them. A
/// configuration service such as AWS AppConfig or Azure App Configuration can take its place by registering another
/// <see cref="IProductSettingsSource"/>.
/// </summary>
/// <param name="settings">The settings, which never change while the program runs.</param>
public sealed class FixedProductSettings(ProductSettings settings) : IProductSettingsSource
{
    /// <inheritdoc />
    public ValueTask<ProductSettings> GetAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return ValueTask.FromResult(settings);
    }
}
