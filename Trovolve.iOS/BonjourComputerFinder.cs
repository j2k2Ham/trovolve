using System.Collections.Concurrent;
using CoreFoundation;
using Network;
using Trovolve.Domain.Services;
using Trovolve.Infrastructure.Transfer;

namespace Trovolve.iOS;

/// <summary>
/// Finds the computers with Trovolve on the iPhone's Wi-Fi through the system's own Bonjour (Network.framework), as an
/// app may not send multicast DNS itself: it browses for a second and a half, reading from each computer's text its id,
/// its name and where it waits, so that nothing more needs asking.
/// </summary>
public sealed class BonjourComputerFinder : IComputerFinder
{
    private static readonly TimeSpan Browse = TimeSpan.FromSeconds(1.5);
    private static readonly DispatchQueue Queue = new("com.lostcreekforge.trovolve.bonjour");
    private static readonly IComputerConnector Connector = new TcpComputerConnector();

    /// <inheritdoc />
    public async Task<IReadOnlyList<FoundComputer>> FindAsync(CancellationToken ct)
    {
        var found = new ConcurrentDictionary<string, FoundComputer>();
        var service = NWBrowserDescriptor.CreateBonjourService("_trovolve-pc._tcp", "local.");
        service.IncludeTxtRecord = true;
        using var browser = new NWBrowser(service);
        // Told of each computer as it comes and goes; one that went is kept, as a computer seen in the last moment is there.
        browser.IndividualChangesDelegate = (_, now) =>
        {
            if (now is not null && Computer(now) is { } computer) found[computer.Id] = computer;
        };
        browser.SetDispatchQueue(Queue);
        browser.Start();
        try { await Task.Delay(Browse, ct); }
        finally { browser.Cancel(); }
        return [.. found.Values];
    }

    // A computer from what Bonjour gave of it while browsing; none when its text does not say where it waits.
    private static FoundComputer? Computer(NWBrowseResult result)
    {
        byte[] text = [];
        result.TxtRecord?.GetRawBytes(bytes => text = bytes.ToArray());
        return Mdns.Computer(text, result.EndPoint.BonjourServiceName ?? "Computer", Connector);
    }
}
