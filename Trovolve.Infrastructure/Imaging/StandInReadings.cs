using System.Text.Json;
using System.Text.Json.Serialization;
using Trovolve.Domain.Services;

namespace Trovolve.Infrastructure.Imaging;

/// <summary>
/// A phone app's half of the lasting check of the decoders (docs/adr/0003): every picture of the public stand-in set read as
/// a scan would, and what was measured written down, for the tests to hold to Magick.NET's readings (LastingCheckTests).
/// </summary>
public static class StandInReadings
{
    /// <summary>The name of the file each app writes among its own.</summary>
    public const string FileName = "stand-in-readings.jsonl";

    /// <summary>How many pictures are read at once: as many as a scan reads.</summary>
    public static int AtOnce { get; } = Math.Clamp(Environment.ProcessorCount - 2, 1, 8);

    /// <summary>Reads every picture in a folder and writes a line of JSON for each, in no order.</summary>
    /// <param name="pictures">What reads and measures them. It need name nothing in them, as the readings hold no names.</param>
    /// <param name="folder">The folder, looked through whole.</param>
    /// <param name="to">The file to write, which is there only once it is whole, so that whoever waits for it never reads part of it.</param>
    /// <param name="ct">Stops it between two pictures.</param>
    /// <returns>How many pictures there were.</returns>
    /// <exception cref="IOException">The folder could not be listed, or the readings written.</exception>
    public static async Task<int> WriteAsync(IImageAnalyzer pictures, string folder, string to, CancellationToken ct)
    {
        var writing = to + ".part";
        var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
        await using (var lines = TextWriter.Synchronized(new StreamWriter(writing)))
        {
            await Parallel.ForEachAsync(files, new ParallelOptions { MaxDegreeOfParallelism = AtOnce, CancellationToken = ct }, async (file, stop) =>
            {
                var reading = await ReadAsync(pictures, file, Path.GetRelativePath(folder, file).Replace('\\', '/'), stop);
                lines.WriteLine(JsonSerializer.Serialize(reading, StandInJson.Default.StandInReading));
            });
        }
        File.Move(writing, to, overwrite: true);
        return files.Length;
    }

    private static async Task<StandInReading> ReadAsync(IImageAnalyzer pictures, string file, string name, CancellationToken ct)
    {
        try
        {
            var read = await pictures.AnalyzeAsync(new MemoryStream(await File.ReadAllBytesAsync(file, ct)), ct);
            return new StandInReading(name, null, read.Width, read.Height, read.PerceptualHash, read.Signature, read.Sharpness, read.ReadBy, null);
        }
        catch (Exception ex) when (ex is UnreadableImageException or IOException or UnauthorizedAccessException)
        {
            return new StandInReading(name, ex.Message, 0, 0, 0, null, null, null, (ex as WaitingPictureException)?.Reason.ToString());
        }
    }
}

/// <summary>What an app measured of one picture of the stand-in set.</summary>
/// <param name="File">The picture's path in the folder.</param>
/// <param name="Unread">Why it could not be read; null when it was.</param>
/// <param name="Width">Its width, the right way up.</param>
/// <param name="Height">Its height, the right way up.</param>
/// <param name="Hash">Its perceptual hash.</param>
/// <param name="Signature">Its grid of colours; null for one matched only as an identical file.</param>
/// <param name="Sharpness">How sharp it is.</param>
/// <param name="ReadBy">The name of the way it was read.</param>
/// <param name="Waits">Why it waits (<see cref="WaitingReason"/>), where that is why it could not be read; null for every other.</param>
internal sealed record StandInReading(string File, string? Unread, int Width, int Height, ulong Hash, byte[]? Signature, double? Sharpness, string? ReadBy, string? Waits);

/// <summary>Writes a reading by code the compiler writes rather than by reflection, which trimming a phone's app could break.</summary>
[JsonSerializable(typeof(StandInReading))]
internal sealed partial class StandInJson : JsonSerializerContext;
