using System.IO.Compression;
using System.Text.Json;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Tests.LastingCheck;

/// <summary>One picture of the stand-in set, as the yardstick keeps it.</summary>
/// <param name="File">Its path in the set ("originals/IMG_3043.HEIC").</param>
/// <param name="Sha256">The checksum of the very bytes Magick.NET read, in hex.</param>
/// <param name="Format">What its first bytes say it is.</param>
/// <param name="TakenOn">When it was taken, as a scan reads it from the file; null when the file does not say.</param>
/// <param name="Magick">Magick.NET's reading of it.</param>
internal sealed record StandInPicture(string File, string Sha256, PictureFormat Format, DateTime? TakenOn, Reading Magick);

/// <summary>
/// Magick.NET's readings of every picture of the stand-in set, kept beside the tests so that a system's decoder is held to
/// them without Magick.NET reading the set again. Made again, by <see cref="LastingCheckTests.Make_The_Yardstick_Again"/>,
/// whenever the set, a measure or the way of reducing a picture changes.
/// </summary>
internal static class Yardstick
{
    /// <summary>The file's name, beside this one.</summary>
    public const string FileName = "yardstick.jsonl.br";

    /// <summary>The readings kept with the tests.</summary>
    public static IReadOnlyList<StandInPicture> Kept()
        => Read(typeof(Yardstick).Assembly.GetManifestResourceStream(FileName)!);

    /// <summary>Reads what <see cref="Write"/> wrote.</summary>
    public static IReadOnlyList<StandInPicture> Read(Stream packed)
    {
        using var lines = new StreamReader(new BrotliStream(packed, CompressionMode.Decompress));
        var pictures = new List<StandInPicture>();
        while (lines.ReadLine() is { } line) pictures.Add(JsonSerializer.Deserialize<StandInPicture>(line)!);
        return pictures;
    }

    /// <summary>Writes the readings, a line of JSON for each picture, packed.</summary>
    public static void Write(Stream to, IEnumerable<StandInPicture> pictures)
    {
        using var lines = new StreamWriter(new BrotliStream(to, CompressionLevel.SmallestSize)) { NewLine = "\n" };
        foreach (var picture in pictures) lines.WriteLine(JsonSerializer.Serialize(picture));
    }
}
