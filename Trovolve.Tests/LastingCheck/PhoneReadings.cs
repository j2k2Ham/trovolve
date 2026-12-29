using System.Text.Json;
using Trovolve.Domain.Services;

namespace Trovolve.Tests.LastingCheck;

/// <summary>What a phone's app read of the stand-in set, as it writes it down: a line of JSON for each picture (<c>StandInCheck</c> in the iPhone app).</summary>
internal static class PhoneReadings
{
    // A picture's reading, or why there is none.
    private sealed record Line(string File, string? Unread, int Width, int Height, ulong Hash, byte[]? Signature, double? Sharpness, string? ReadBy, string? Waits);

    /// <summary>Each file nothing read, and why it waits: null for one the app only calls unreadable.</summary>
    public static Dictionary<string, WaitingReason?> NotRead(IEnumerable<string> lines)
        => lines.Select(l => JsonSerializer.Deserialize<Line>(l)!).Where(l => l.Unread is not null)
            .ToDictionary(l => l.File, l => l.Waits is { } why ? Enum.Parse<WaitingReason>(why) : (WaitingReason?)null);

    /// <summary>The app's readings by file, and why each other file has none.</summary>
    public static (Dictionary<string, Reading> Readings, Dictionary<string, string> Unread) Of(IEnumerable<string> lines)
    {
        var readings = new Dictionary<string, Reading>();
        var unread = new Dictionary<string, string>();
        foreach (var line in lines)
        {
            var read = JsonSerializer.Deserialize<Line>(line)!;
            if (read.Unread is not null) unread[read.File] = read.Unread;
            else if (read.Signature is null) unread[read.File] = $"Read by {read.ReadBy}, and so matched only as an identical file.";
            else readings[read.File] = new Reading(read.Width, read.Height, read.Hash, read.Signature, read.Sharpness!.Value) { ReadBy = read.ReadBy };
        }
        return (readings, unread);
    }
}
