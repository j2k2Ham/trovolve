using System.Diagnostics;
using Android.Content;
using Android.Util;
using Microsoft.Extensions.DependencyInjection;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;
using Trovolve.Infrastructure.Imaging;

namespace Trovolve.AndroidApp;

/// <summary>
/// The app's half of the lasting check of the decoders (docs/adr/0003): started with the extra "standin" naming a folder
/// of the phone's, as GitHub's emulators start it, it reads every picture there as a scan would and writes down what it
/// measured, a line of JSON each, among the app's files on the phone's storage (<see cref="StandInReadings"/>). The tests
/// then hold those readings to Magick.NET's (LastingCheckTests).
/// </summary>
public static class StandInCheck
{
    // A HEIC the phone's codec is known to read. Just after the phone has started Android 17 fails on good ones for a while.
    private const string Known = "originals/IMG_3043.HEIC";
    private const int Tries = 60;
    private static readonly TimeSpan Between = TimeSpan.FromSeconds(5);

    // Decoded and measured as PhoneApp.Pictures does it, with nothing named in them: the readings hold no names.
    private static readonly TenBitRoute Codecs = AndroidPictureDecoder.Codecs(TimeProvider.System);
    private static readonly AndroidPictures Decoder = AndroidPictureDecoder.WithTrovolvesHeic(Codecs);
    private static readonly PictureAnalyzer Pictures = new(Decoder, room: new DecodingRoom(PhoneApp.Tried(), DecodingRoom.OnAPhone * 2), secondTry: TimeProvider.System, waits: PicturesThatWait.OnAndroid);

    private static int _started;

    /// <summary>Reads the pictures, when the app was started to: once, however often its screen is made again.</summary>
    public static void Start(Context app, Intent? intent)
    {
        if (intent?.GetStringExtra("standin") is not { Length: > 0 } folder || Interlocked.Exchange(ref _started, 1) != 0) return;
        var to = Path.Combine(app.GetExternalFilesDir(null)!.AbsolutePath, StandInReadings.FileName);
        // Nothing stops it part way but the end of the app: it is the check itself.
        _ = Task.Run(() => ReadAsync(folder, to, CancellationToken.None));
    }

    private static async Task ReadAsync(string folder, string to, CancellationToken stop)
    {
        try
        {
            await WaitForTheDecoderAsync(Path.Combine(folder, Known), stop);
            await SayTenBitsAsync(stop);
            var started = Stopwatch.StartNew();
            // The app may be ended as soon as the readings are there to be found, so they take their name once this is said.
            var files = await StandInReadings.WriteAsync(Pictures, folder, to + ".read", stop);
            Say($"{files} pictures read in {started.Elapsed.TotalSeconds:0.0} s, {StandInReadings.AtOnce} at once");
            try { await KeepTheLogAsync(Path.GetDirectoryName(to)!, stop); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Say($"the app's log could not be kept. {ex.Message}"); }
            File.Move(to + ".read", to, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or UnreadableImageException or Java.Lang.Throwable)
        {
            // The app ends, as whoever waits for the readings would otherwise wait for ever.
            Say($"stopped. {ex.Message}");
            Environment.Exit(1);
        }
    }

    private static async Task WaitForTheDecoderAsync(string known, CancellationToken stop)
    {
        var picture = await File.ReadAllBytesAsync(known, stop);
        for (var tried = 1; ; tried++)
        {
            try
            {
                await Decoder.DecodeAsync(picture, PictureFormat.Heic, stop);
                Say($"a known HEIC was decoded at try {tried}");
                return;
            }
            catch (UnreadableImageException) when (tried < Tries) { await Task.Delay(Between, stop); }
        }
    }

    // How far this phone's hardware reads the ten-bit check picture from the phones measured: the app itself says so only when it is too far.
    private static async Task SayTenBitsAsync(CancellationToken stop)
    {
        if (!Codecs.IsThere) { Say("ten bits: no decoder in hardware takes them"); return; }
        try { Say(FormattableString.Invariant($"ten bits: the check picture reads {await Codecs.ApartAsync(stop):0.0000} from the phones measured")); }
        catch (UnreadableImageException ex) { Say($"ten bits: the check picture could not be read. {ex.Message}"); }
    }

    // The app's own log, once its check of the decoders is done, where it can be fetched from a phone nobody can look into.
    private static async Task KeepTheLogAsync(string to, CancellationToken stop)
    {
        var pictures = PhoneApp.Services.GetRequiredService<IImageAnalyzer>();
        await pictures.CheckedAsync(stop);
        Say($"the app reads pictures as: {string.Join(" | ", pictures.DecoderNames)}");
        var logs = Path.Combine(PhoneApp.DataFolder(Android.App.Application.Context), "logs");
        if (!Directory.Exists(logs)) { Say("the app has written no log"); return; }
        foreach (var log in Directory.GetFiles(logs))
        {
            // The app still has the day's file open to write.
            await using var from = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            await using var copy = File.Create(Path.Combine(to, Path.GetFileName(log)));
            await from.CopyToAsync(copy, stop);
        }
    }

    private static void Say(string text) => Log.Info("Trovolve", "stand-in: " + text);
}
