using Trovolve.Domain.Services;

namespace Trovolve.Server;

/// <summary>Has the check pictures decoded as the program starts, without holding it up, so that a decoder an update of the system has changed is noticed before the next scan.</summary>
/// <param name="analyzer">What reads pictures here.</param>
internal sealed class CheckDecoder(IImageAnalyzer analyzer) : BackgroundService
{
    /// <summary>Done once they have been read.</summary>
    protected override Task ExecuteAsync(CancellationToken stoppingToken) => analyzer.CheckedAsync(stoppingToken);
}
