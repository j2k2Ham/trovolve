using System.Reflection;
using CoreFoundation;
using Microsoft.Extensions.DependencyInjection;
using Network;
using Trovolve.Api;
using Trovolve.Api.About;
using Trovolve.Api.Http;
using Trovolve.Application.Changes;
using Trovolve.Application.Locations;
using Trovolve.Application.Plans;
using Trovolve.Application.Scanning.Interfaces;
using Trovolve.Application.Transfer;
using Trovolve.Application.Usage;
using Trovolve.Domain.Configuration;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Repositories;
using Trovolve.Domain.Services;
using Trovolve.Infrastructure.Imaging;
using Trovolve.Infrastructure.Library;

namespace Trovolve.iOS;

/// <summary>Trovolve's services as the app runs them, made once.</summary>
public static class PhoneApp
{
    // A Debug build, as made to try the app, offers plans for testing; a Release build, as sent to the store, never does.
#if DEBUG
    private static readonly DevMode Dev = new(true);
#else
    private static readonly DevMode Dev = DevMode.Off;
#endif

    /// <summary>
    /// Pictures decoded by the phone itself and measured in the code every device shares, so that the same copies are found
    /// here as on a computer. Only what is in each, for Search, is the phone's own to say.
    /// </summary>
    public static IImageAnalyzer Pictures { get; } = new PictureAnalyzer(new ImageIOPictureDecoder(), new VisionLabeler(), new DecodingRoom(DecodingRoom.OnAPhone), waits: PicturesThatWait.OnAnIPhone);

    private static readonly Lazy<ServiceProvider> Built = new(() => new ServiceCollection()
        .AddTrovolvePhone(new PhotoKitLibrary(DataFolder), new PhotoKitAccess(), Pictures, DataFolder, Folder(NSSearchPathDirectory.CachesDirectory), new BonjourAdvertiser(), new StoreKitStore(),
            new CameraCodeScanner(), new BonjourComputerFinder(), new IosDevice(), IosNotifier.Shared, new IosShareSheet(), new KeychainVaultKeys(), new DeviceUnlocker(),
            new IosWidgets(), new KeychainLocationSecrets(), new WebSignIn(), UIDevice.CurrentDevice.Name,
            account: new(new KeychainAccountSecrets(), AccountOptions.BuiltIn(typeof(PhoneApp).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>())))
        .AddTrovolveApi()
        .AddSingleton(ProgramInfo.From(typeof(PhoneApp).Assembly, "iphone"))
        .AddSingleton(Dev)
        .BuildServiceProvider());

    private static Task? _ready;

    /// <summary>The app's services, once it has started.</summary>
    public static IServiceProvider Services => Built.Value;

    /// <summary>The service's addresses, which answer the page's requests.</summary>
    public static ApiRouter Router => Services.GetRequiredService<TrovolveRoutes>().Router;

    /// <summary>Where the app keeps what it records, which the phone backs up with it.</summary>
    public static string DataFolder => Folder(NSSearchPathDirectory.DocumentDirectory);

    /// <summary>Done once a change that a stop of the app cut short has been put back; nothing is answered before.</summary>
    public static Task Ready => _ready ?? Task.CompletedTask;

    /// <summary>Puts back, off the main thread, the changes a stop of the app cut short, then hands the home screen widgets how things stand.</summary>
    public static void PutBackUnfinishedChanges()
    {
        _ready = Task.Run(async () =>
        {
            var log = Services.GetRequiredService<IScanLogSink>();
            // Putting back runs once, at start, until it is done: nothing stops it part way.
            foreach (var sentence in await Services.GetRequiredService<FileChanges>().RecoverAsync(CancellationToken.None)) log.Log("audit", "Warning", sentence);
            // The plan's reminders follow the plan, and the swipe reminders are set for the week ahead.
            await Services.GetRequiredService<PhoneNotices>().RemindOpenAsync(CancellationToken.None);
        });
        // Not part of being ready, which every request of the page waits for: working out what the widgets show reads the
        // whole library, minutes on a real phone's, and the page stayed blank meanwhile.
        _ = RefreshWidgetsAsync();
        _ = CheckDecoderAsync();
    }

    // Whether iOS still reads pictures as it did before its last update: found out once the app is ready, as nothing but a scan waits for it.
    private static async Task CheckDecoderAsync()
    {
        await Ready;
        // Nothing stops it part way: it reads two small pictures and writes down what it made of them.
        await Services.GetRequiredService<IImageAnalyzer>().CheckedAsync(CancellationToken.None);
    }

    /// <summary>Sends a low-storage alert if one is due, and sets the swipe reminders for the week ahead, once the app is ready.</summary>
    /// <param name="open">The app is on screen, so that what its page is about to say is not a notification too.</param>
    public static async Task CheckStorageAsync(bool open)
    {
        await Ready;
        // Nothing stops a check part way: it reads the storage and sends one notification at most, and sets the reminders,
        // the plan's following a cancellation made in the App Store meanwhile.
        var notices = Services.GetRequiredService<PhoneNotices>();
        await notices.CheckStorageAsync(CancellationToken.None);
        await (open ? notices.RemindOpenAsync(CancellationToken.None) : notices.RemindAsync(CancellationToken.None));
    }

    /// <summary>Hands the home screen widgets how things stand, once the app is ready.</summary>
    public static async Task RefreshWidgetsAsync()
    {
        await Ready;
        // Nothing stops it part way: it reads what Trovolve knows and writes one small file.
        await Services.GetRequiredService<PhoneWidgets>().RefreshAsync(CancellationToken.None);
    }

    /// <summary>How the phone backs up by itself, once the app is ready: whether iOS is to be asked to wake it to back up, and whether only while charging.</summary>
    public static async Task<BackupSettings> BackupSettingsAsync()
    {
        await Ready;
        // Answered at once from what the phone keeps.
        return await Services.GetRequiredService<IBackupLedger>().SettingsAsync(CancellationToken.None);
    }

    /// <summary>
    /// What iOS's background processing task runs, as Android's hourly work does: a backup to the computer when one is
    /// due, then to the other locations, unless the phone is on mobile data or a hotspot; then the storage check and the
    /// widgets. Stopped when iOS's time is up, a backup going on pauses, and carries on the next time.
    /// </summary>
    public static async Task BackUpInBackgroundAsync(CancellationToken stop)
    {
        try
        {
            await Ready;
            if (await OnWifiAsync(stop))
            {
                var backup = Services.GetRequiredService<PhoneBackup>();
                using (stop.Register(backup.Pause)) if (await backup.AutomaticAsync(stop)) await backup.Running;
                // Then the other locations: cloud storage and those Connect to server added.
                var locations = Services.GetRequiredService<BackupLocations>();
                using (stop.Register(locations.Pause)) if (await locations.AutomaticAsync(stop)) await locations.Running;
            }
            else Say.Line("automatic backup waits for Wi-Fi");
            await Services.GetRequiredService<PhoneNotices>().CheckStorageAsync(stop);
            // A week of swipe reminders ahead again, as Trovolve may not be opened before they run out, and the plan's, which
            // warn of Hidden turning off once Pro is cancelled.
            await Services.GetRequiredService<PhoneNotices>().RemindAsync(stop);
            await Services.GetRequiredService<PhoneWidgets>().RefreshAsync(stop);
            // And the uses of Trovolve's features go to the usage server, when usage metrics are on and they are due.
            await Services.GetRequiredService<UsageMetrics>().SendDueAsync(stop);
        }
        // Stopped by iOS, no network to be had, or the backup could not start: it is tried again next time, and the app shows why.
        catch (Exception ex) when (ex is OperationCanceledException or TimeoutException or IOException or InvalidOperationException)
        {
            Say.Line($"automatic backup did not run: {ex.Message}");
        }
    }

    // Whether the phone is on a network not charged by use: backups with the app closed go over Wi-Fi only, as on Android.
    private static async Task<bool> OnWifiAsync(CancellationToken ct)
    {
        var monitor = new NWPathMonitor();
        var now = new TaskCompletionSource<NWPath>(TaskCreationOptions.RunContinuationsAsynchronously);
        monitor.SnapshotHandler = path => now.TrySetResult(path);
        monitor.SetQueue(DispatchQueue.DefaultGlobalQueue);
        monitor.Start();
        try
        {
            // The monitor says how the network is as soon as it starts.
            var path = await now.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
            return path.Status == NWPathStatus.Satisfied && !path.IsExpensive;
        }
        finally
        {
            monitor.Cancel();
        }
    }

    private static string Folder(NSSearchPathDirectory which) => NSFileManager.DefaultManager.GetUrls(which, NSSearchPathDomain.User)[0].Path!;
}
