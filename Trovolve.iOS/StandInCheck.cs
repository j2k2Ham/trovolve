using System.Diagnostics;
using System.Text.Json;
using Trovolve.Domain.Services;
using Trovolve.Infrastructure.Imaging;

namespace Trovolve.iOS;

/// <summary>
/// The app's half of the lasting check of the decoders (docs/adr/0003): started with TROVOLVE_STAND_IN_PICTURES naming a
/// folder of the Mac the simulator runs on, it reads every picture there as a scan would, but for naming what is in it. It
/// writes down what it measured, a line of JSON each, in stand-in-readings.jsonl among the app's own files. The tests on
/// the Mac then hold those readings to Magick.NET's (LastingCheckTests).
/// </summary>
public static class StandInCheck
{
    // As many as a scan reads at once.
    private static readonly int AtOnce = Math.Clamp(Environment.ProcessorCount - 2, 1, 8);

    // As PhoneApp.Pictures, but naming nothing in them: no bar is held to that, and Vision's hundreds of pictures one after
    // another once cost GitHub's simulator its graphics service, which ends the app. The self-check's scan runs Vision.
    private static readonly PictureAnalyzer Pictures = new(new ImageIOPictureDecoder(), room: new DecodingRoom(DecodingRoom.OnAPhone));

    /// <summary>Reads the pictures, when the app was started to.</summary>
    public static void Start()
    {
        if (Environment.GetEnvironmentVariable("TROVOLVE_STAND_IN_PICTURES") is { Length: > 0 } folder)
            // Nothing stops it part way but the end of the app: it is the check itself.
            _ = Task.Run(() => ReadAsync(folder, CancellationToken.None));
    }

    private static async Task ReadAsync(string folder, CancellationToken stop)
    {
        try
        {
            await ReadAllAsync(folder, stop);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The app ends, as whoever waits for the readings would otherwise wait for ever.
            Say.Line($"stand-in: stopped. {ex.Message}");
            Environment.Exit(1);
        }
    }

    private static async Task ReadAllAsync(string folder, CancellationToken stop)
    {
        var started = Stopwatch.StartNew();
        // Under another name until it is whole, so that whoever waits for it never reads part of it.
        var whole = Path.Combine(PhoneApp.DataFolder, "stand-in-readings.jsonl");
        var writing = whole + ".part";
        var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
        await using (var to = TextWriter.Synchronized(new StreamWriter(writing)))
        {
            await Parallel.ForEachAsync(files, new ParallelOptions { MaxDegreeOfParallelism = AtOnce, CancellationToken = stop }, async (file, ct) =>
            {
                var reading = await ReadOneAsync(file, Path.GetRelativePath(folder, file), ct);
                to.WriteLine(JsonSerializer.Serialize(reading, IosJson.Default.StandInReading));
            });
        }
        // Said before the file is there to be found, as the app may be ended as soon as it is.
        Say.Line($"stand-in: {files.Length} pictures read in {started.Elapsed.TotalSeconds:0.0} s, {AtOnce} at once");
        File.Move(writing, whole, overwrite: true);
    }

    private static async Task<StandInReading> ReadOneAsync(string file, string name, CancellationToken ct)
    {
        try
        {
            await using var stream = File.OpenRead(file);
            var read = await Pictures.AnalyzeAsync(stream, ct);
            return new StandInReading(name, null, read.Width, read.Height, read.PerceptualHash, read.Signature, read.Sharpness, read.ReadBy);
        }
        catch (Exception ex) when (ex is UnreadableImageException or IOException or UnauthorizedAccessException)
        {
            return new StandInReading(name, ex.Message, 0, 0, 0, null, null, null);
        }
    }
}

/// <summary>What the app measured of one picture of the stand-in set.</summary>
/// <param name="File">The picture's path in the folder.</param>
/// <param name="Unread">Why it could not be read; null when it was.</param>
/// <param name="Width">Its width, the right way up.</param>
/// <param name="Height">Its height, the right way up.</param>
/// <param name="Hash">Its perceptual hash.</param>
/// <param name="Signature">Its grid of colours; null for one matched only as an identical file.</param>
/// <param name="Sharpness">How sharp it is.</param>
/// <param name="ReadBy">The name of the way it was read.</param>
public sealed record StandInReading(string File, string? Unread, int Width, int Height, ulong Hash, byte[]? Signature, double? Sharpness, string? ReadBy);
