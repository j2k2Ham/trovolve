using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Trovolve.Api;
using Trovolve.Api.About;
using Trovolve.Api.Hosting;
using Trovolve.Api.Http;
using Trovolve.Application.Plans;
using Trovolve.Domain.Configuration;
using Trovolve.Domain.Repositories;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;
using Trovolve.Infrastructure.Library;
using Trovolve.Infrastructure.Transfer;
using Trovolve.Tests.Endpoints;

namespace Trovolve.Tests.Application;

/// <summary>
/// A phone's notifications: off until turned on, which asks the phone's own question; the low-storage alert, at most once
/// a week, saying what Free up space would free; and the reminder two days before a free trial ends.
/// </summary>
public sealed class NoticesTests : IDisposable
{
    private readonly DirectoryInfo _data = Directory.CreateTempSubdirectory("trovolve-notices-");
    private readonly string _root = Path.Combine(Path.GetTempPath(), "trovolve-notices-library-" + Guid.NewGuid().ToString("N"), "Photo Library");
    private readonly FakePhotoLibrary _library = new();
    private readonly FakeAppStore _app = new();
    private readonly FakeNotifier _notifier = new();
    private readonly SettableProductSettings _settings = new();
    private readonly FakeDevice _device = new() { Storage = new DeviceStorage(128_000_000_000, 6_400_000_000) };
    private readonly TestClock _clock = new();
    private readonly ServiceProvider _phone;
    private readonly ApiRouter _router;

    public NoticesTests()
    {
        _phone = new ServiceCollection()
            .AddTrovolvePhone(_library, new FakePhotoAccess(), MagickPictureDecoder.Analyzer, In("Documents"), In("Caches"), new FakeAdvertiser(), _app, new FakeCodeScanner(),
                new FakeComputerFinder(), _device, _notifier, new FakeShareSheet(), new FakeVaultKeys(), new FakeUnlocker(), new FakeWidgets(), new MemoryLocationSecrets(), new FakeWebSignIn(), "Jamie's iPhone", _root, new TcpTransferListener(0))
            .AddSingleton<IProductSettingsSource>(_settings)
            .AddTrovolveApi()
            .AddSingleton(new ProgramInfo("iphone", "1.2.0.57", () => "notices"))
            .AddStandInStores()
            .AddSingleton<TimeProvider>(_clock)
            .BuildServiceProvider();
        _router = _phone.GetRequiredService<TrovolveRoutes>().Router;
    }

    public void Dispose()
    {
        _phone.Dispose();
        TestFiles.Remove(_data);
    }

    private string In(string folder) => Path.Combine(_data.FullName, folder);

    private PhoneNotices Notices => _phone.GetRequiredService<PhoneNotices>();

    private async Task<(HttpStatusCode Status, string Text)> AskAsync(string method, string path, CancellationToken ct, object? body = null, bool asPage = true)
    {
        var answer = await _router.AnswerAsync(method, new Uri("app://trovolve/api/" + path), asPage ? [new("x-trovolve-client", "phone")] : [],
            body is null ? null : JsonSerializer.SerializeToUtf8Bytes(body), ct);
        return ((HttpStatusCode)answer.Status, Encoding.UTF8.GetString(answer.Body));
    }

    private async Task<JsonElement> PhoneAsync(string method, string path, CancellationToken ct, object? body = null)
    {
        var (status, text) = await AskAsync(method, path, ct, body);
        await Assert.That(status).IsEqualTo(HttpStatusCode.OK).Because(text);
        return JsonDocument.Parse(text).RootElement;
    }

    private static (bool, bool, bool) State(JsonElement s)
        => (s.GetProperty("lowStorage").GetBoolean(), s.GetProperty("trialReminder").GetBoolean(), s.GetProperty("allowed").GetBoolean());

    private async Task ScanAsync(CancellationToken ct)
    {
        await Assert.That((await AskAsync("POST", "scan/start", ct, new { primaryLocation = _root, recursive = true })).Status).IsEqualTo(HttpStatusCode.Accepted);
        for (var waited = 0; (await PhoneAsync("GET", "scan/status", ct)).GetProperty("completed").ValueKind == JsonValueKind.Null; waited++)
        {
            if (waited == 600) throw new TimeoutException("The scan did not finish.");
            await Task.Delay(50, ct);
        }
    }

    /// <summary>Two screenshots and a copy of a picture: what Free up space would free.</summary>
    private async Task SomethingToFreeAsync(CancellationToken ct)
    {
        _library.Add("AAAAAAAA-1", (LibraryFileKind.Photo, "Screenshot 2026-11-17.png", MediaSamples.Picture("SHOT-1")));
        _library.Add("BBBBBBBB-2", (LibraryFileKind.Photo, "Screenshot 2026-11-18.png", MediaSamples.Picture("SHOT-2")));
        _library.Add("CCCCCCCC-3", (LibraryFileKind.Photo, "IMG_0003.JPG", MediaSamples.Picture("THREE")));
        _library.Add("DDDDDDDD-4", (LibraryFileKind.Photo, "IMG_0003 (1).JPG", MediaSamples.Picture("THREE")));
        await ScanAsync(ct);
    }

    // What Free up space shows: the duplicates' copies, the screenshots and the blurry shots, each photo once.
    private async Task<long> FreeUpSpaceShowsAsync(CancellationToken ct)
    {
        var seen = new Dictionary<Guid, long>();
        foreach (var kind in new[] { "duplicates", "screenshots", "blurry" })
            foreach (var photo in (await PhoneAsync("GET", $"cleanup/categories/{kind}", ct)).EnumerateArray())
                seen[photo.GetProperty("id").GetGuid()] = photo.GetProperty("fileSizeBytes").GetInt64();
        return seen.Values.Sum();
    }

    [Test]
    public async Task Notifications_Are_Off_Until_Turned_On_And_Turning_One_On_Asks_The_Phone_Once(CancellationToken ct)
    {
        await Assert.That(State(await PhoneAsync("GET", "notices", ct))).IsEqualTo((false, false, false));
        await Assert.That(State(await PhoneAsync("POST", "notices", ct, new { lowStorage = true }))).IsEqualTo((true, false, true));
        await Assert.That(State(await PhoneAsync("POST", "notices", ct, new { trialReminder = true }))).IsEqualTo((true, true, true));
        await Assert.That(State(await PhoneAsync("POST", "notices", ct, new { lowStorage = false }))).IsEqualTo((false, true, true));
        await Assert.That(_notifier.Asked).IsEqualTo(1);
        await Assert.That(State(await PhoneAsync("GET", "notices", ct))).IsEqualTo((false, true, true));
    }

    [Test]
    public async Task Refused_By_The_Person_A_Notification_Stays_Off_And_Turning_One_Off_Asks_Nothing(CancellationToken ct)
    {
        _notifier.Answer = false;
        await Assert.That(State(await PhoneAsync("POST", "notices", ct, new { trialReminder = false }))).IsEqualTo((false, false, false));
        await Assert.That(_notifier.Asked).IsEqualTo(0);
        await Assert.That(State(await PhoneAsync("POST", "notices", ct, new { lowStorage = true, trialReminder = true }))).IsEqualTo((false, false, false));
        await Assert.That(_notifier.Asked).IsEqualTo(1);
        foreach (var each in new object[] { new { renewalReminder = true }, new { swipeReminder = true } })
        {
            var state = await PhoneAsync("POST", "notices", ct, each);
            await Assert.That((state.GetProperty("renewalReminder").GetBoolean(), state.GetProperty("swipeReminder").GetBoolean())).IsEqualTo((false, false));
        }
        await Assert.That(_notifier.Asked).IsEqualTo(3);
        // A time alone asks nothing.
        await Assert.That((await PhoneAsync("POST", "notices", ct, new { swipeReminderAt = "08:15" })).GetProperty("swipeReminderAt").GetString()).IsEqualTo("08:15");
        await Assert.That(_notifier.Asked).IsEqualTo(3);
        await Assert.That(await AskAsync("POST", "notices", ct, new { swipeReminderAt = "7pm" })).IsEqualTo((HttpStatusCode.BadRequest, "Say the time as hours and minutes, such as 19:00."));
        await Assert.That(await AskAsync("POST", "notices", ct, new { })).IsEqualTo((HttpStatusCode.BadRequest, "Say which notifications to turn on or off."));
        await Assert.That(await AskAsync("POST", "notices", ct)).IsEqualTo((HttpStatusCode.BadRequest, "Say which notifications to turn on or off."));
    }

    [Test]
    public async Task Low_Storage_Is_Alerted_Once_A_Week_With_What_Free_Up_Space_Shows(CancellationToken ct)
    {
        await SomethingToFreeAsync(ct);
        // Off, nothing is sent.
        await Assert.That(await Notices.CheckStorageAsync(ct)).IsFalse();
        await PhoneAsync("POST", "notices", ct, new { lowStorage = true });

        await Assert.That(await Notices.CheckStorageAsync(ct)).IsTrue();
        var bytes = await FreeUpSpaceShowsAsync(ct);
        await Assert.That(bytes).IsGreaterThan(0);
        await Assert.That(_notifier.Shown.Single())
            .IsEqualTo(new Notice(Trovolve.Domain.Services.Notices.LowStorage, "iPhone storage is 95% full", $"Trovolve found {Sizes.Of(bytes)} you can free.", Trovolve.Domain.Services.Notices.FreeUpSpace));

        // Not again the same week; again a week on.
        _clock.Now += TimeSpan.FromDays(6);
        await Assert.That(await Notices.CheckStorageAsync(ct)).IsFalse();
        _clock.Now += TimeSpan.FromDays(1);
        await Assert.That(await Notices.CheckStorageAsync(ct)).IsTrue();
        await Assert.That(_notifier.Shown.Count).IsEqualTo(2);
    }

    [Test]
    public async Task No_Alert_With_Room_To_Spare_Nothing_To_Free_Or_Notifications_Turned_Off_In_The_Phones_Settings(CancellationToken ct)
    {
        await PhoneAsync("POST", "notices", ct, new { lowStorage = true });
        // Nothing to free yet.
        await Assert.That(await Notices.CheckStorageAsync(ct)).IsFalse();
        await SomethingToFreeAsync(ct);

        _device.Storage = new DeviceStorage(128_000_000_000, 12_800_000_000);
        await Assert.That(await Notices.CheckStorageAsync(ct)).IsFalse();
        _device.Storage = new DeviceStorage(0, 0);
        await Assert.That(await Notices.CheckStorageAsync(ct)).IsFalse();
        _device.Storage = new DeviceStorage(128_000_000_000, 1_000_000_000);
        _notifier.Allowed = false;
        await Assert.That(await Notices.CheckStorageAsync(ct)).IsFalse();
        await Assert.That(_notifier.Shown).IsEmpty();
    }

    [Test]
    public async Task An_Android_Phone_Or_Tablet_Starts_The_Alert_With_Its_Own_Word(CancellationToken ct)
    {
        await SomethingToFreeAsync(ct);
        await PhoneAsync("POST", "notices", ct, new { lowStorage = true });
        _device.Kind = "Android tablet";
        await Notices.CheckStorageAsync(ct);
        await Assert.That(_notifier.Shown.Single().Title).IsEqualTo("Tablet storage is 95% full");
    }

    [Test]
    public async Task The_Trial_Is_Reminded_Of_As_Many_Days_Before_It_Ends_As_Product_Json_Says_With_The_Price_After(CancellationToken ct)
    {
        var end = TestClock.Day.AddDays(7);
        _app.Purchases.Add(new StorePurchase(PlanProducts.Yearly, TestClock.Day, end, Trial: true));
        await PhoneAsync("POST", "notices", ct, new { trialReminder = true });
        var (notice, at) = _notifier.Scheduled[Trovolve.Domain.Services.Notices.TrialReminder];
        await Assert.That((notice.Title, notice.Body, notice.Opens, at))
            .IsEqualTo(("Your free trial ends in 2 days", "Then $29.99 a year, unless you cancel. Cancel any time in Settings.", Trovolve.Domain.Services.Notices.Subscription, end.AddDays(-2)));

        // The store out of reach for an hour, the price is not said.
        (_app.Unreachable, _clock.Now) = (true, _clock.Now.AddHours(1));
        await Notices.RemindAsync(ct);
        await Assert.That(_notifier.Scheduled[Trovolve.Domain.Services.Notices.TrialReminder].Notice.Body)
            .IsEqualTo("Then it renews as the yearly plan, unless you cancel. Cancel any time in Settings.");
        _app.Unreachable = false;

        // Within two days of its end, or turned off, it is taken back.
        _clock.Now = end.AddDays(-2);
        await Notices.RemindAsync(ct);
        await Assert.That(_notifier.Scheduled).IsEmpty();
        _clock.Now = TestClock.Day;
        await Notices.RemindAsync(ct);
        await PhoneAsync("POST", "notices", ct, new { trialReminder = false });
        await Assert.That(_notifier.Scheduled).IsEmpty();

        // One day before, said as one; more days than the trial has left, none at all, its time having passed.
        await PhoneAsync("POST", "notices", ct, new { trialReminder = true });
        _settings.Settings = _settings.Settings with { TrialReminderDays = 1 };
        await Notices.RemindAsync(ct);
        (notice, at) = _notifier.Scheduled[Trovolve.Domain.Services.Notices.TrialReminder];
        await Assert.That((notice.Title, at)).IsEqualTo(("Your free trial ends in 1 day", end.AddDays(-1)));
        _settings.Settings = _settings.Settings with { TrialReminderDays = 10 };
        await Notices.RemindAsync(ct);
        await Assert.That(_notifier.Scheduled).IsEmpty();
    }

    [Test]
    public async Task No_Reminder_Is_Set_On_The_Free_Plan_Nor_For_A_Plan_The_Store_Gives_No_End(CancellationToken ct)
    {
        await PhoneAsync("POST", "notices", ct, new { trialReminder = true, renewalReminder = true });
        await Assert.That(_notifier.Scheduled).IsEmpty();
        _app.Purchases.Add(new StorePurchase(PlanProducts.Monthly, TestClock.Day, null, Trial: false));
        await Notices.RemindAsync(ct);
        await Assert.That(_notifier.Scheduled).IsEmpty();
    }

    [Test]
    public async Task The_Monthly_Plan_Is_Reminded_Of_As_Many_Days_Before_It_Renews_As_Product_Json_Says_For_It_With_Its_Price(CancellationToken ct)
    {
        var renews = TestClock.Day.AddMonths(1);
        _app.Purchases.Add(new StorePurchase(PlanProducts.Monthly, TestClock.Day, renews, Trial: false));
        // The trial's reminder alone sets none for a renewal; the renewal's has its own switch.
        await PhoneAsync("POST", "notices", ct, new { trialReminder = true });
        await Assert.That(_notifier.Scheduled.ContainsKey(Trovolve.Domain.Services.Notices.RenewalReminder)).IsFalse();
        await PhoneAsync("POST", "notices", ct, new { renewalReminder = true });
        var (notice, at) = _notifier.Scheduled[Trovolve.Domain.Services.Notices.RenewalReminder];
        await Assert.That((notice.Title, notice.Body, notice.Opens, at))
            .IsEqualTo(("Trovolve Pro renews in 5 days", "It renews at $2.99 a month, unless you cancel. Cancel any time in Settings.", Trovolve.Domain.Services.Notices.Subscription, renews.AddDays(-5)));
        await Assert.That(_notifier.Scheduled.ContainsKey(Trovolve.Domain.Services.Notices.TrialReminder)).IsFalse();

        // The store out of reach for an hour, the price is not said; within five days of renewing, it is taken back.
        (_app.Unreachable, _clock.Now) = (true, _clock.Now.AddHours(1));
        await Notices.RemindAsync(ct);
        await Assert.That(_notifier.Scheduled[Trovolve.Domain.Services.Notices.RenewalReminder].Notice.Body)
            .IsEqualTo("It renews, unless you cancel. Cancel any time in Settings.");
        _app.Unreachable = false;
        _clock.Now = renews.AddDays(-5);
        await Notices.RemindAsync(ct);
        await Assert.That(_notifier.Scheduled).IsEmpty();
    }

    [Test]
    public async Task The_Yearly_And_Family_Plans_Are_Reminded_Of_By_The_Days_Product_Json_Gives_A_Yearly_Plan_One_Said_As_One(CancellationToken ct)
    {
        await PhoneAsync("POST", "notices", ct, new { renewalReminder = true });
        _settings.Settings = _settings.Settings with { YearlyReminderDays = 1 };
        var renews = TestClock.Day.AddYears(1);
        _app.Purchases.Add(new StorePurchase(PlanProducts.Yearly, TestClock.Day, renews, Trial: false));
        await Notices.RemindAsync(ct);
        var (notice, at) = _notifier.Scheduled[Trovolve.Domain.Services.Notices.RenewalReminder];
        await Assert.That((notice.Title, notice.Body, at))
            .IsEqualTo(("Trovolve Pro renews in 1 day", "It renews at $29.99 a year, unless you cancel. Cancel any time in Settings.", renews.AddDays(-1)));
        _app.Purchases.Clear();
        _app.Purchases.Add(new StorePurchase(PlanProducts.Family, TestClock.Day, renews, Trial: false));
        await Notices.RemindAsync(ct);
        notice = _notifier.Scheduled[Trovolve.Domain.Services.Notices.RenewalReminder].Notice;
        await Assert.That((notice.Title, notice.Body))
            .IsEqualTo(("Trovolve Family renews in 1 day", "It renews at $39.99 a year, unless you cancel. Cancel any time in Settings."));
        // Family paid every month is reminded of as the monthly plan is.
        _app.Purchases.Clear();
        _app.Purchases.Add(new StorePurchase(PlanProducts.FamilyMonthly, TestClock.Day, TestClock.Day.AddMonths(1), Trial: false));
        await Notices.RemindAsync(ct);
        (notice, at) = _notifier.Scheduled[Trovolve.Domain.Services.Notices.RenewalReminder];
        await Assert.That((notice.Title, notice.Body, at))
            .IsEqualTo(("Trovolve Family renews in 5 days", "It renews at $3.99 a month, unless you cancel. Cancel any time in Settings.", TestClock.Day.AddMonths(1).AddDays(-5)));
    }

    [Test]
    public async Task A_Trial_Become_A_Paid_Plan_Takes_Its_Reminder_Back_For_The_Renewals(CancellationToken ct)
    {
        var end = TestClock.Day.AddDays(7);
        _app.Purchases.Add(new StorePurchase(PlanProducts.Yearly, TestClock.Day, end, Trial: true));
        await PhoneAsync("POST", "notices", ct, new { trialReminder = true, renewalReminder = true });
        await Assert.That(_notifier.Scheduled.Keys.ToList()).IsEquivalentTo([Trovolve.Domain.Services.Notices.TrialReminder]);
        _app.Purchases.Clear();
        _app.Purchases.Add(new StorePurchase(PlanProducts.Yearly, TestClock.Day, end.AddYears(1), Trial: false));
        await Notices.RemindAsync(ct);
        await Assert.That(_notifier.Scheduled.Keys.ToList()).IsEquivalentTo([Trovolve.Domain.Services.Notices.RenewalReminder]);
    }

    /// <summary>Pictures hidden in the vault, turned on with Pro.</summary>
    private async Task HiddenAsync(CancellationToken ct, params string[] names)
    {
        _app.Purchases.Add(new StorePurchase(PlanProducts.Yearly, TestClock.Day, TestClock.Day.AddYears(1), Trial: false));
        foreach (var name in names) _library.Add(name.ToUpperInvariant() + "-ID", (LibraryFileKind.Photo, name, MediaSamples.Picture(name)));
        await PhoneAsync("POST", "vault/on", ct);
        var files = await _phone.GetRequiredService<Trovolve.Application.Organizing.OrganizeLibrary>().ListAsync(_root, ct);
        await PhoneAsync("POST", "vault/hide", ct, new { ids = files.Where(f => names.Contains(f.Name)).Select(f => f.Id).ToArray() });
        _app.Purchases.Clear();
    }

    private static string Day(DateTimeOffset at) => TimeZoneInfo.ConvertTime(at, TimeZoneInfo.Local).ToString("MMMM d", System.Globalization.CultureInfo.InvariantCulture);

    [Test]
    public async Task A_Cancelled_Plan_Is_Reminded_Of_As_Ending_Not_Renewing(CancellationToken ct)
    {
        var end = TestClock.Day.AddDays(7);
        _app.Purchases.Add(new StorePurchase(PlanProducts.Yearly, TestClock.Day, end, Trial: true, Renews: false));
        await PhoneAsync("POST", "notices", ct, new { trialReminder = true, renewalReminder = true });
        var notice = _notifier.Scheduled[Trovolve.Domain.Services.Notices.TrialReminder].Notice;
        await Assert.That((notice.Title, notice.Body)).IsEqualTo(("Your free trial ends in 2 days", "Then you are on the free plan. Subscribe any time in Settings."));

        _app.Purchases.Clear();
        _app.Purchases.Add(new StorePurchase(PlanProducts.Monthly, TestClock.Day, end, Trial: false, Renews: false));
        await Notices.RemindAsync(ct);
        notice = _notifier.Scheduled[Trovolve.Domain.Services.Notices.RenewalReminder].Notice;
        await Assert.That((notice.Title, notice.Body)).IsEqualTo(("Trovolve Pro ends in 5 days", "Then you are on the free plan. Keep Pro in Settings."));
        // Nothing hidden: no word of Hidden.
        await Assert.That((_notifier.Scheduled.ContainsKey(Trovolve.Domain.Services.Notices.HiddenEnding), _notifier.Shown.Count)).IsEqualTo((false, 0));
    }

    [Test]
    public async Task While_Hidden_Holds_Items_A_Cancelled_Plan_Warns_Once_At_Once_And_Again_Before_It_Ends_Whatever_The_Switches(CancellationToken ct)
    {
        await HiddenAsync(ct, "IMG_0001.JPG");
        var end = TestClock.Day.AddMonths(1);
        _app.Purchases.Add(new StorePurchase(PlanProducts.Monthly, TestClock.Day, end, Trial: false, Renews: false));

        // The phone not letting Trovolve send notifications: only the one set ahead.
        await Notices.RemindAsync(ct);
        var (notice, at) = _notifier.Scheduled[Trovolve.Domain.Services.Notices.HiddenEnding];
        await Assert.That((notice.Title, notice.Body, notice.Opens, at)).IsEqualTo(("Trovolve Pro ends in 5 days",
            "Hidden then turns off, and its 1 item goes back to your library. Keep Pro in Settings to keep it hidden.", Trovolve.Domain.Services.Notices.Hidden, end.AddDays(-5)));
        await Assert.That(_notifier.Shown).IsEmpty();

        // Let to, it is said at once, once for each end; the renewal's reminder gives way to it.
        _notifier.Allowed = true;
        await PhoneAsync("POST", "notices", ct, new { renewalReminder = true });
        await Notices.RemindAsync(ct);
        await Assert.That(_notifier.Shown.Count).IsEqualTo(1);
        var said = _notifier.Shown[0];
        await Assert.That((said.Id, said.Title, said.Body, said.Opens)).IsEqualTo((Trovolve.Domain.Services.Notices.HiddenCancelled, "Trovolve Pro will not renew",
            $"When it ends on {Day(end)}, Hidden turns off, and its 1 item goes back to your library.", (string?)Trovolve.Domain.Services.Notices.Hidden));
        await Assert.That(_notifier.Scheduled.ContainsKey(Trovolve.Domain.Services.Notices.RenewalReminder)).IsFalse();

        // Within the days, nothing is set ahead any more.
        _clock.Now = end.AddDays(-4);
        await Notices.RemindAsync(ct);
        await Assert.That(_notifier.Scheduled.ContainsKey(Trovolve.Domain.Services.Notices.HiddenEnding)).IsFalse();

        // A trial cancelled, with two hidden: told again, of its own end.
        _clock.Now = TestClock.Day;
        _library.Add("IMG_0002.JPG-ID", (LibraryFileKind.Photo, "IMG_0002.JPG", MediaSamples.Picture("TWO")));
        _app.Purchases.Clear();
        _app.Purchases.Add(new StorePurchase(PlanProducts.Yearly, TestClock.Day, TestClock.Day.AddYears(1), Trial: false));
        var files = await _phone.GetRequiredService<Trovolve.Application.Organizing.OrganizeLibrary>().ListAsync(_root, ct);
        await PhoneAsync("POST", "vault/hide", ct, new { ids = files.Where(f => f.Name == "IMG_0002.JPG").Select(f => f.Id).ToArray() });
        var trialEnd = TestClock.Day.AddDays(7);
        _app.Purchases.Clear();
        _app.Purchases.Add(new StorePurchase(PlanProducts.Yearly, TestClock.Day, trialEnd, Trial: true, Renews: false));
        await Notices.RemindAsync(ct);
        (notice, at) = _notifier.Scheduled[Trovolve.Domain.Services.Notices.HiddenEnding];
        await Assert.That((notice.Title, notice.Body, at)).IsEqualTo(("Your free trial ends in 2 days",
            "Hidden then turns off, and its 2 items go back to your library. Keep Pro in Settings to keep them hidden.", trialEnd.AddDays(-2)));
        await Assert.That(_notifier.Shown[^1].Title).IsEqualTo("Your free trial will not renew");

        // Renewing again: the warnings are taken back, the plan's own reminder in their place.
        _app.Purchases.Clear();
        _app.Purchases.Add(new StorePurchase(PlanProducts.Yearly, TestClock.Day, trialEnd, Trial: true));
        await Notices.RemindAsync(ct);
        await Assert.That(_notifier.Scheduled.ContainsKey(Trovolve.Domain.Services.Notices.HiddenEnding)).IsFalse();
        await Assert.That(_notifier.Shown.Count).IsEqualTo(2);
    }

    [Test]
    public async Task What_The_Page_Says_Of_A_Cancellation_Is_No_Notification_Beside_It_Nor_After(CancellationToken ct)
    {
        var end = TestClock.Day.AddMonths(1);
        void Bought(bool renews) { _app.Purchases.Clear(); _app.Purchases.Add(new StorePurchase(PlanProducts.Monthly, TestClock.Day, end, Trial: false, renews)); }
        _notifier.Allowed = true;

        // Cancelled with nothing hidden, and said: a notification about Hidden is still to come, should something be hidden.
        Bought(renews: true);
        await Notices.RemindOpenAsync(ct);
        Bought(renews: false);
        await PhoneAsync("POST", "plan/cancelled/told", ct);
        await Assert.That((await _phone.GetRequiredService<INoticeStore>().GetAsync(ct)).HiddenWarnedFor).IsNull();

        // Cancelled again with something hidden: as Trovolve opens the page says it, so no notification does.
        await HiddenAsync(ct, "IMG_0001.JPG");
        Bought(renews: true);
        await Notices.RemindOpenAsync(ct);
        await PhoneAsync("POST", "plan/cancelled/told", ct);
        Bought(renews: false);
        await Notices.RemindOpenAsync(ct);
        await Assert.That(_notifier.Shown).IsEmpty();
        // The one before the end is set all the same.
        await Assert.That(_notifier.Scheduled.ContainsKey(Trovolve.Domain.Services.Notices.HiddenEnding)).IsTrue();

        await PhoneAsync("POST", "plan/cancelled/told", ct);
        await Notices.RemindAsync(ct);
        await Assert.That(_notifier.Shown).IsEmpty();
    }

    [Test]
    public async Task A_Cancellation_Learned_Of_While_Trovolve_Is_Closed_Is_A_Notification_And_Still_Said_By_The_Page(CancellationToken ct)
    {
        await HiddenAsync(ct, "IMG_0001.JPG");
        _notifier.Allowed = true;
        _app.Purchases.Add(new StorePurchase(PlanProducts.Monthly, TestClock.Day, TestClock.Day.AddMonths(1), Trial: false));
        await Notices.RemindAsync(ct);
        _app.Purchases.Clear();
        _app.Purchases.Add(new StorePurchase(PlanProducts.Monthly, TestClock.Day, TestClock.Day.AddMonths(1), Trial: false, Renews: false));
        await Notices.RemindAsync(ct);

        await Assert.That(_notifier.Shown.Single().Title).IsEqualTo("Trovolve Pro will not renew");
        await Assert.That((await PhoneAsync("GET", "plan", ct)).GetProperty("tellCancelled").GetBoolean()).IsTrue();
    }

    [Test]
    public async Task A_Notification_Tapped_Opens_What_It_Is_About_Once(CancellationToken ct)
    {
        _notifier.Opened = Trovolve.Domain.Services.Notices.FreeUpSpace;
        await Assert.That((await PhoneAsync("GET", "notices/opened", ct)).GetProperty("opens").GetString()).IsEqualTo("free-up-space");
        await Assert.That((await PhoneAsync("GET", "notices/opened", ct)).GetProperty("opens").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    public async Task Only_A_Phone_Sends_Notifications_And_Only_The_Page_May_Ask(CancellationToken ct)
    {
        await Assert.That((await AskAsync("GET", "notices", ct, asPage: false)).Status).IsEqualTo(HttpStatusCode.Unauthorized);
        var computer = new TestApi();
        foreach (var (method, path) in new[] { ("GET", "notices"), ("POST", "notices"), ("GET", "notices/opened") })
        {
            var refused = await computer.SendAsync((method == "GET" ? Http.Get(path) : Http.Post(path)).FromClient(), ct, path);
            await Assert.That((refused.StatusCode, refused.Text())).IsEqualTo((HttpStatusCode.NotFound, "Only a phone sends notifications."));
        }
    }

    [Test]
    public async Task The_Settings_Are_Kept_In_The_Database(CancellationToken ct)
    {
        using var db = new LiteDB.LiteDatabase(new MemoryStream());
        var store = db.Notices();
        await Assert.That(await store.GetAsync(ct)).IsEqualTo(NoticeSettings.None);
        var sent = new DateTimeOffset(2026, 11, 17, 9, 41, 0, TimeSpan.Zero);
        await store.SaveAsync(new NoticeSettings(true, false, true, true, new TimeOnly(8, 15), sent, sent.AddDays(30)), ct);
        await Assert.That(await db.Notices().GetAsync(ct)).IsEqualTo(new NoticeSettings(true, false, true, true, new TimeOnly(8, 15), sent, sent.AddDays(30)));
        await store.SaveAsync(new NoticeSettings(false, true, false, false, new TimeOnly(19, 0), null), ct);
        await Assert.That(await store.GetAsync(ct)).IsEqualTo(new NoticeSettings(false, true, false, false, new TimeOnly(19, 0), null));

        // Kept before the renewal and the swipe had switches of their own: the trial's stood for the renewal's too.
        db.GetCollection("notices").Upsert(new LiteDB.BsonDocument { ["_id"] = "notices", ["LowStorage"] = false, ["TrialReminder"] = true, ["SwipeReminder"] = false });
        await Assert.That(await store.GetAsync(ct)).IsEqualTo(new NoticeSettings(false, true, true, false, NoticeSettings.SwipeReminderTime, null));
    }

    // Noon by the phone's own clock, wherever the test runs, so that 19:00 is later today and 09:00 earlier; the test clock
    // tells the time in UTC.
    private DateOnly AtNoon()
    {
        var noon = new DateTime(2026, 10, 15, 12, 0, 0);
        _clock.Now = new DateTimeOffset(noon, _clock.LocalTimeZone.GetUtcOffset(noon)).ToUniversalTime();
        return DateOnly.FromDateTime(noon);
    }

    private DateTimeOffset Local(DateOnly day, int hour, int minute = 0)
    {
        var at = day.ToDateTime(new TimeOnly(hour, minute));
        return new DateTimeOffset(at, _clock.LocalTimeZone.GetUtcOffset(at));
    }

    private (Notice Notice, DateTimeOffset At) Swipe(int day) => _notifier.Scheduled[Trovolve.Domain.Services.Notices.SwipeReminder + day];

    [Test]
    public async Task The_Swipe_Reminder_Comes_Each_Day_At_The_Time_Chosen_A_Week_Ahead_Unless_Swiped_That_Day(CancellationToken ct)
    {
        var today = AtNoon();
        var on = await PhoneAsync("POST", "notices", ct, new { swipeReminder = true });
        await Assert.That((on.GetProperty("swipeReminder").GetBoolean(), on.GetProperty("swipeReminderAt").GetString())).IsEqualTo((true, "19:00"));
        await Assert.That(_notifier.Scheduled.Count).IsEqualTo(Trovolve.Domain.Services.Notices.SwipeDaysAhead);
        await Assert.That((Swipe(0).Notice.Title, Swipe(0).Notice.Body, Swipe(0).Notice.Opens, Swipe(0).At))
            .IsEqualTo(("Swipe to clean", "Today's set is ready. Keep or delete a few photos and videos in a minute.", Trovolve.Domain.Services.Notices.Swipe, Local(today, 19)));
        await Assert.That(Swipe(6).At).IsEqualTo(Local(today.AddDays(6), 19));

        // A time already gone today starts tomorrow.
        await PhoneAsync("POST", "notices", ct, new { swipeReminderAt = "09:00" });
        await Assert.That((Swipe(0).At, Swipe(6).At)).IsEqualTo((Local(today.AddDays(1), 9), Local(today.AddDays(7), 9)));

        // Swiped today, today's goes; its Undo, nothing swiped any more, brings it back.
        await PhoneAsync("POST", "notices", ct, new { swipeReminderAt = "20:30" });
        _library.Add("AAAAAAAA-1", (LibraryFileKind.Photo, "IMG_0001.JPG", MediaSamples.Picture("SWIPE")));
        var id = (await PhoneAsync("GET", "swipe", ct)).GetProperty("set")[0].GetProperty("id").GetString();
        await Assert.That(Swipe(0).At).IsEqualTo(Local(today, 20, 30));
        await PhoneAsync("POST", "swipe/decide", ct, new { id, delete = false });
        await Assert.That(Swipe(0).At).IsEqualTo(Local(today.AddDays(1), 20, 30));
        await PhoneAsync("POST", "swipe/undo", ct);
        await Assert.That(Swipe(0).At).IsEqualTo(Local(today, 20, 30));

        // The next day, what was swiped yesterday does not count: today's comes today.
        _clock.Now += TimeSpan.FromDays(1);
        await PhoneAsync("POST", "swipe/decide", ct, new { id, delete = false });
        _clock.Now += TimeSpan.FromDays(1);
        await Notices.RemindToSwipeAsync(ct);
        await Assert.That(Swipe(0).At).IsEqualTo(Local(today.AddDays(2), 20, 30));

        // Set again as the app starts or is woken; turned off, none is left.
        _notifier.Scheduled.Clear();
        await Notices.RemindAsync(ct);
        await Assert.That(_notifier.Scheduled.Count).IsEqualTo(Trovolve.Domain.Services.Notices.SwipeDaysAhead);
        await PhoneAsync("POST", "notices", ct, new { swipeReminder = false });
        await Assert.That(_notifier.Scheduled).IsEmpty();
    }

    [Test]
    public async Task Today_Is_Done_With_Once_Its_Set_Holds_Nothing_To_Swipe(CancellationToken ct)
    {
        var today = AtNoon();
        await PhoneAsync("GET", "swipe", ct);
        await PhoneAsync("POST", "notices", ct, new { swipeReminder = true });
        await Assert.That(Swipe(0).At).IsEqualTo(Local(today.AddDays(1), 19));
    }
}
