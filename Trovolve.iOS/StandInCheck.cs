using System.Diagnostics;
using System.Runtime.InteropServices;
using Trovolve.Infrastructure.Imaging;

namespace Trovolve.iOS;

/// <summary>
/// The app's half of the lasting check of the decoders (docs/adr/0003): started with TROVOLVE_STAND_IN_PICTURES naming a
/// folder of the Mac the simulator runs on, or on a real iPhone one among the app's own files, it reads every picture there
/// as a scan would and writes down what it measured, a line of JSON each, among those files (<see cref="StandInReadings"/>).
/// The tests on the Mac then hold those readings to Magick.NET's (LastingCheckTests).
/// </summary>
public static class StandInCheck
{
    // Decoded and measured as PhoneApp.Pictures does it, but with nothing named in them: the readings hold no names, and in
    // a simulator Apple's Vision draws through the Mac's graphics service, whose loss part way ends the whole app.
    // The page beside it asks for nothing that names either: a preview is made without (IImageAnalyzer.PreviewAsync).
    private static readonly PictureAnalyzer Pictures = new(new ImageIOPictureDecoder(), room: new DecodingRoom(DecodingRoom.OnAPhone), waits: PicturesThatWait.OnAnIPhone);

    /// <summary>Reads the pictures, when the app was started to.</summary>
    public static void Start()
    {
        if (Environment.GetEnvironmentVariable("TROVOLVE_STAND_IN_PICTURES") is { Length: > 0 } folder)
        {
            // An iPhone left alone locks itself, and the app is then stopped part way.
            UIApplication.SharedApplication.IdleTimerDisabled = true;
            // Nothing stops it part way but the end of the app: it is the check itself. A whole path, as a simulator is
            // given, stands as it is; a real iPhone's app sees none of the Mac's folders, and is given one of its own by name.
            _ = Task.Run(() => ReadAsync(Path.Combine(PhoneApp.DataFolder, folder), CancellationToken.None));
        }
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
        // The app may be ended as soon as the readings are there to be found, so they take their name once this is said.
        var whole = Path.Combine(PhoneApp.DataFolder, StandInReadings.FileName);
        var read = whole + ".read";
        var least = MemoryLeft();
        int files;
        await using (new Timer(_ => least = Math.Min(least, MemoryLeft()), null, TimeSpan.Zero, TimeSpan.FromMilliseconds(20)))
            files = await StandInReadings.WriteAsync(Pictures, folder, read, stop);
        Say.Line($"stand-in: {files} pictures read in {started.Elapsed.TotalSeconds:0.0} s, {StandInReadings.AtOnce} at once{(least > 0 ? $", with {least / 1_000_000} MB or more left to the app" : "")}");
        File.Move(read, whole, overwrite: true);
    }

    // How much more memory iOS lets the app take before it ends it, in bytes; nought in a simulator, which has no limit.
    private static long MemoryLeft() => (long)os_proc_available_memory();

    [DllImport("libSystem")] private static extern nuint os_proc_available_memory();
}
