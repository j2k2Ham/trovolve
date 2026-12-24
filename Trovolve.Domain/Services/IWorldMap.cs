namespace Trovolve.Domain.Services;

/// <summary>The map of the world built into every program, which the page draws its maps from, so that no map asks anyone else for anything.</summary>
public interface IWorldMap
{
    /// <summary>The map's file (PMTiles), from its start; it can be read from any point. Whoever opens it closes it.</summary>
    Stream Open();
}
