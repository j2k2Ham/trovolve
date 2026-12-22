using Trovolve.Domain.Configuration;

namespace Trovolve.Tests;

/// <summary>The product's settings, as a test changes them: those of the bundled product.json to start with.</summary>
internal sealed class SettableProductSettings : IProductSettingsSource
{
    /// <summary>The settings as they are now.</summary>
    public ProductSettings Settings { get; set; } = new(10, 10, 2, 5, 10, 10, 50);

    /// <inheritdoc />
    public ValueTask<ProductSettings> GetAsync(CancellationToken ct) => ValueTask.FromResult(Settings);
}
