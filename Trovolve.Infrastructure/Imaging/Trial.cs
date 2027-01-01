using System.Diagnostics;

namespace Trovolve.Infrastructure.Imaging;

/// <summary>Issue #189, research only: which of the quicker ways of reading JPEGs is tried, and how long each step of it takes.</summary>
public static class Trial
{
    /// <summary>What is tried: "room" and megapixels, "once" for one pass, "half" for Android's own halving, joined by "-".</summary>
    public static string What { get; set; } = "";
    /// <summary>The pixels decoded at once.</summary>
    public static long Room => What.Split('-').FirstOrDefault(w => w.StartsWith("room")) is { } room ? long.Parse(room[4..]) * 1_000_000 : 50_000_000;
    /// <summary>One pass.</summary>
    public static bool Once => What.Contains("once");
    /// <summary>Android's own halving.</summary>
    public static bool Half => What.Contains("half");
    private static readonly string[] Steps = ["read", "room", "decode", "reduce", "label", "rest"];
    private static readonly long[] Ticks = new long[6];
    private static int _pictures;
    /// <summary>Adds the time since a stamp to a step, and gives the stamp for the next.</summary>
    public static long Add(int step, long since) { var now = Stopwatch.GetTimestamp(); Interlocked.Add(ref Ticks[step], now - since); if (step == 5) Interlocked.Increment(ref _pictures); return now; }
    /// <summary>Milliseconds a picture in each step.</summary>
    public static string Said => $"{What} pictures {_pictures}, ms each: " + string.Join(", ", Steps.Select((s, i) => $"{s} {Ticks[i] * 1000.0 / Stopwatch.Frequency / Math.Max(1, _pictures):0}"));
}
