using System.Diagnostics.CodeAnalysis;
using Trovolve.Domain.Services;

namespace Trovolve.Infrastructure.Map;

/// <summary>The map built into this assembly: OpenStreetMap's, to zoom 6 (see README.md beside this file). It is read where it lies, never whole.</summary>
internal sealed class BuiltInWorldMap : IWorldMap
{
    /// <inheritdoc />
    [ExcludeFromCodeCoverage(Justification = "Only a build that left the map out reaches the refusal, and the tests run on a whole build.")]
    public Stream Open() => typeof(BuiltInWorldMap).Assembly.GetManifestResourceStream("Trovolve.Infrastructure.Map.world.pmtiles")
        ?? throw new InvalidOperationException("The map of the world was not built into Trovolve.");
}
