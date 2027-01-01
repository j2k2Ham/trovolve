using Trovolve.Application.Organizing;
using Trovolve.Application.Removal;
using Trovolve.Application.Vault;
using Trovolve.Domain.Configuration;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Repositories;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Application.Plans;

/// <summary>A phone's notifications as they stand: which are on, when the swipe reminder comes, and whether the person lets Trovolve send any.</summary>
/// <param name="LowStorage">Low-storage alerts are on.</param>
/// <param name="TrialReminder">The reminder before a free trial ends is on.</param>
/// <param name="RenewalReminder">The reminder before a paid plan renews is on.</param>
/// <param name="SwipeReminder">The daily reminder to swipe today's set is on.</param>
/// <param name="SwipeReminderAt">When in the day the swipe reminder comes.</param>
/// <param name="Allowed">The phone lets Trovolve send notifications.</param>
public sealed record NoticeState(bool LowStorage, bool TrialReminder, bool RenewalReminder, bool SwipeReminder, TimeOnly SwipeReminderAt, bool Allowed);

/// <summary>What to change of the notifications; null leaves one as it is.</summary>
/// <param name="LowStorage">Low-storage alerts on or off.</param>
/// <param name="TrialReminder">The trial's reminder on or off.</param>
/// <param name="RenewalReminder">The renewal's reminder on or off.</param>
/// <param name="SwipeReminder">The daily swipe reminder on or off.</param>
/// <param name="SwipeReminderAt">When in the day the swipe reminder comes.</param>
public sealed record NoticeChange(bool? LowStorage = null, bool? TrialReminder = null, bool? RenewalReminder = null, bool? SwipeReminder = null, TimeOnly? SwipeReminderAt = null);

/// <summary>
/// The notifications a phone sends: the low-storage alert, when less than a tenth of the storage is free, at most once a
/// week, saying what Free up space would free; the reminders before a free trial ends and before a paid plan renews, as many
/// days before as product.json says for each; and a reminder to swipe each day at the time chosen, unless something was
/// swiped that day. Each is set ahead on the phone, so it comes while Trovolve is closed. All are off until the person
/// turns them on, which asks the phone's own question the first time. While Hidden holds items and Pro will not renew,
/// the person is warned that Hidden then turns off, once Trovolve learns it and again as many days before as the plan's
/// reminder, whatever the switches, whenever the phone lets Trovolve send notifications.
/// </summary>
public sealed class PhoneNotices
{
    /// <summary>The least time between two low-storage alerts.</summary>
    public static readonly TimeSpan AlertEvery = TimeSpan.FromDays(7);

    /// <summary>The share of the storage free below which it is low.</summary>
    public const double LowBelow = 0.10;

    private readonly INoticeStore _store;
    private readonly INotifier _notifier;
    private readonly IDeviceStatus _device;
    private readonly CleanUpCategories _categories;
    private readonly Subscription _subscription;
    private readonly IProductSettingsSource _settings;
    private readonly SwipeToClean _swipe;
    private readonly TimeProvider _time;
    private readonly HiddenVault _vault;

    /// <summary>The phone's notifications, sent through <paramref name="notifier"/>.</summary>
    /// <param name="store">Which are on, and when the last alert went.</param>
    /// <param name="notifier">The phone's own notifications.</param>
    /// <param name="device">The phone, for its storage and what it is called.</param>
    /// <param name="categories">Clean up's categories, for what Free up space would free.</param>
    /// <param name="subscription">The plan, for when a trial ends or a plan renews, and the price.</param>
    /// <param name="settings">The product's settings, for how many days before a trial ends, or a plan renews, its reminder comes.</param>
    /// <param name="swipe">Swipe to clean, for whether today's set was swiped.</param>
    /// <param name="time">The clock, and the phone's time zone.</param>
    /// <param name="vault">The hidden vault, for how many items it holds.</param>
    public PhoneNotices(INoticeStore store, INotifier notifier, IDeviceStatus device, CleanUpCategories categories, Subscription subscription, IProductSettingsSource settings, SwipeToClean swipe, TimeProvider time,
        HiddenVault vault)
    {
        _vault = vault;
        _store = store;
        _notifier = notifier;
        _device = device;
        _categories = categories;
        _subscription = subscription;
        _settings = settings;
        _swipe = swipe;
        _time = time;
    }

    /// <summary>Which notifications are on, and whether the phone lets Trovolve send any.</summary>
    public async Task<NoticeState> StateAsync(CancellationToken ct) => StateOf(await _store.GetAsync(ct), await _notifier.AllowedAsync(ct));

    /// <summary>
    /// Turns notifications on or off, and sets when the swipe reminder comes; what <paramref name="change"/> leaves null
    /// stays as it is. Turning one on asks the phone's own question when the person has not let Trovolve send
    /// notifications; refused, it stays off.
    /// </summary>
    public async Task<NoticeState> ChangeAsync(NoticeChange change, CancellationToken ct)
    {
        var settings = await _store.GetAsync(ct);
        var allowed = await _notifier.AllowedAsync(ct);
        if (!allowed && (change.LowStorage == true || change.TrialReminder == true || change.RenewalReminder == true || change.SwipeReminder == true))
            allowed = await _notifier.AskAsync(ct);
        settings = settings with
        {
            LowStorage = On(change.LowStorage, settings.LowStorage, allowed),
            TrialReminder = On(change.TrialReminder, settings.TrialReminder, allowed),
            RenewalReminder = On(change.RenewalReminder, settings.RenewalReminder, allowed),
            SwipeReminder = On(change.SwipeReminder, settings.SwipeReminder, allowed),
            SwipeReminderAt = change.SwipeReminderAt ?? settings.SwipeReminderAt,
        };
        await _store.SaveAsync(settings, ct);
        await RemindAsync(settings, open: true, ct);
        await RemindToSwipeAsync(settings, ct);
        return StateOf(settings, allowed);
    }

    // Turned on only where the phone lets Trovolve send; asked nothing of, it stays as it was.
    private static bool On(bool? asked, bool now, bool allowed) => asked is { } on ? on && allowed : now;

    private static NoticeState StateOf(NoticeSettings s, bool allowed) => new(s.LowStorage, s.TrialReminder, s.RenewalReminder, s.SwipeReminder, s.SwipeReminderAt, allowed);

    /// <summary>
    /// Sends the low-storage alert when it is due: alerts on and allowed, less than a tenth of the storage free, none sent
    /// in the last week, and something to free. The phone checks when the app starts or comes back, and in the background.
    /// </summary>
    /// <returns>Whether an alert was sent.</returns>
    public async Task<bool> CheckStorageAsync(CancellationToken ct)
    {
        var settings = await _store.GetAsync(ct);
        var storage = _device.Storage;
        var now = _time.GetUtcNow();
        if (!settings.LowStorage || storage.Total <= 0 || storage.Free >= storage.Total * LowBelow) return false;
        if (settings.LastLowStorage is { } last && now - last < AlertEvery) return false;
        if (!await _notifier.AllowedAsync(ct)) return false;
        var (_, bytes) = await _categories.FreeUpSpaceAsync(ct);
        if (bytes <= 0) return false;
        var full = (int)Math.Round((storage.Total - storage.Free) * 100d / storage.Total, MidpointRounding.AwayFromZero);
        _notifier.Show(new Notice(Notices.LowStorage, $"{DeviceWord(_device.Kind)} storage is {full}% full", $"Trovolve found {Sizes.Of(bytes)} you can free.", Notices.FreeUpSpace));
        // Sent: noted whatever happens now, so that it is not sent twice in a week.
        await _store.SaveAsync(settings with { LastLowStorage = now }, CancellationToken.None);
        return true;
    }

    /// <summary>
    /// Sets the plan's reminder by the plan now, or takes it back, and the swipe reminders for the days ahead; the phone
    /// does this when it is woken in the background.
    /// </summary>
    public Task RemindAsync(CancellationToken ct) => RemindAsync(open: false, ct);

    /// <summary>
    /// As <see cref="RemindAsync(CancellationToken)"/>, as the app starts or is come back to: a cancellation the page is
    /// about to tell of, with what becomes of Hidden, is then not a notification at the same moment.
    /// </summary>
    public Task RemindOpenAsync(CancellationToken ct) => RemindAsync(open: true, ct);

    private async Task RemindAsync(bool open, CancellationToken ct)
    {
        var settings = await _store.GetAsync(ct);
        await RemindAsync(settings, open, ct);
        await RemindToSwipeAsync(settings, ct);
    }

    /// <summary>The page has told the person that the plan was cancelled, and what becomes of Hidden: no notification says it again for the same end.</summary>
    public async Task HiddenToldAsync(CancellationToken ct)
    {
        var plan = await _subscription.CurrentAsync(ct);
        if (plan.Ending && _vault.Held > 0) await _store.SaveAsync(await _store.GetAsync(ct) with { HiddenWarnedFor = plan.Until }, ct);
    }

    /// <summary>
    /// Sets the daily swipe reminders afresh, for the next <see cref="Notices.SwipeDaysAhead"/> days at the time chosen;
    /// today's only while its time is still to come and nothing was swiped today. A swipe, or its Undo, does this.
    /// </summary>
    public async Task RemindToSwipeAsync(CancellationToken ct) => await RemindToSwipeAsync(await _store.GetAsync(ct), ct);

    // Set a week ahead, as nothing on the phone can skip a day at the moment it comes: each swipe moves them on, and a
    // week without Trovolve opened has one a day still (Jamie, 2026-12-22: daily, unless swiped that day).
    private async Task RemindToSwipeAsync(NoticeSettings settings, CancellationToken ct)
    {
        for (var i = 0; i < Notices.SwipeDaysAhead; i++) _notifier.Cancel(Notices.SwipeReminder + i);
        if (!settings.SwipeReminder) return;
        var now = _time.GetLocalNow();
        var later = now.TimeOfDay < settings.SwipeReminderAt.ToTimeSpan() && !await _swipe.SwipedTodayAsync(ct) ? 0 : 1;
        var today = DateOnly.FromDateTime(now.DateTime);
        for (var i = 0; i < Notices.SwipeDaysAhead; i++)
        {
            var local = today.AddDays(later + i).ToDateTime(settings.SwipeReminderAt);
            _notifier.Schedule(new Notice(Notices.SwipeReminder + i, "Swipe to clean", "Today's set is ready. Keep or delete a few photos and videos in a minute.", Notices.Swipe),
                new DateTimeOffset(local, _time.LocalTimeZone.GetUtcOffset(local)));
        }
    }

    /// <summary>What the last notification tapped asked to open, once: <see cref="Notices.FreeUpSpace"/> or <see cref="Notices.Subscription"/>.</summary>
    public string? TakeOpened() => _notifier.TakeOpened();

    // A trial is reminded of before it ends, a paid plan before each renewal, each as many days before as product.json says
    // (Jamie, 2026-12-22: 2 for a trial, 5 for the monthly plan, 10 for a yearly one); a reminder whose time has passed is not sent.
    // A plan cancelled is reminded of as ending, not renewing; while Hidden holds items, the warning about Hidden takes its place.
    private async Task RemindAsync(NoticeSettings settings, bool open, CancellationToken ct)
    {
        var plan = await _subscription.CurrentAsync(ct);
        // Asked whatever follows, as this also notes that the plan renews.
        var pageTells = await _subscription.CancelledAsync(plan, ct) && open;
        var product = await _settings.GetAsync(ct);
        var trial = plan.Tier == PlanTier.Trial;
        var days = trial ? product.TrialReminderDays : product.RenewalReminderDays(plan.Kind);
        var at = plan.Until - TimeSpan.FromDays(days);
        var hidden = plan.Ending ? _vault.Held : 0;
        if (hidden > 0) await WarnOfHiddenAsync(settings, plan, plan.Until!.Value, hidden, days, pageTells, ct);
        else _notifier.Cancel(Notices.HiddenEnding);
        var due = (trial ? settings.TrialReminder : settings.RenewalReminder) && plan.Pro && hidden == 0 && at > _time.GetUtcNow();
        if (!due || !trial) _notifier.Cancel(Notices.TrialReminder);
        if (!due || trial) _notifier.Cancel(Notices.RenewalReminder);
        if (!due) return;
        var kind = trial ? PlanKind.Yearly : plan.Kind;
        var price = (await _subscription.OffersAsync(ct)).FirstOrDefault(o => o.Kind == kind)?.Product.Price;
        var every = kind.PaidMonthly() ? "a month" : "a year";
        var inDays = InDays(days);
        var notice = (trial, plan.Renews) switch
        {
            (true, true) => new Notice(Notices.TrialReminder, $"Your free trial ends in {inDays}", $"{(price is null ? "Then it renews as the yearly plan" : $"Then {price} a year")}, unless you cancel. Cancel any time in Settings.", Notices.Subscription),
            (true, false) => new Notice(Notices.TrialReminder, $"Your free trial ends in {inDays}", "Then you are on the free plan. Subscribe any time in Settings.", Notices.Subscription),
            (false, true) => new Notice(Notices.RenewalReminder, $"{PlanName(plan)} renews in {inDays}", $"{(price is null ? "It renews" : $"It renews at {price} {every}")}, unless you cancel. Cancel any time in Settings.", Notices.Subscription),
            _ => new Notice(Notices.RenewalReminder, $"{PlanName(plan)} ends in {inDays}", "Then you are on the free plan. Keep Pro in Settings.", Notices.Subscription),
        };
        _notifier.Schedule(notice, at!.Value);
    }

    // While Hidden holds items and Pro will not renew (Jamie, 2026-12-22): told once as soon as Trovolve learns it, and again
    // as many days before the end as the plan's reminder, whatever the switches say, as the items leave Hidden then.
    private async Task WarnOfHiddenAsync(NoticeSettings settings, Entitlement plan, DateTimeOffset end, int hidden, int days, bool pageTells, CancellationToken ct)
    {
        var at = end - TimeSpan.FromDays(days);
        var items = hidden == 1 ? "its 1 item goes" : $"its {hidden:N0} items go";
        var them = hidden == 1 ? "it" : "them";
        var ends = plan.Tier == PlanTier.Trial ? "Your free trial" : PlanName(plan);
        if (at > _time.GetUtcNow())
            _notifier.Schedule(new Notice(Notices.HiddenEnding, $"{ends} ends in {InDays(days)}", $"Hidden then turns off, and {items} back to your library. Keep Pro in Settings to keep {them} hidden.", Notices.Hidden), at);
        else _notifier.Cancel(Notices.HiddenEnding);
        if (pageTells || settings.HiddenWarnedFor.Equals(end) || !await _notifier.AllowedAsync(ct)) return;
        var day = TimeZoneInfo.ConvertTime(end, _time.LocalTimeZone).ToString("MMMM d", System.Globalization.CultureInfo.InvariantCulture);
        _notifier.Show(new Notice(Notices.HiddenCancelled, $"{ends} will not renew", $"When it ends on {day}, Hidden turns off, and {items} back to your library.", Notices.Hidden));
        // Sent: noted whatever happens now, so that it is not sent again for the same end.
        await _store.SaveAsync(settings with { HiddenWarnedFor = end }, CancellationToken.None);
    }

    private static string PlanName(Entitlement plan) => plan.Tier == PlanTier.Family ? "Trovolve Family" : "Trovolve Pro";

    private static string InDays(int days) => $"{days} day{(days == 1 ? "" : "s")}";

    // "iPhone" and "iPad" as Apple writes them; an Android "phone" or "tablet" starts the sentence.
    private static string DeviceWord(string kind)
    {
        var word = kind.StartsWith("Android ", StringComparison.Ordinal) ? kind["Android ".Length..] : kind;
        return word.StartsWith('i') ? word : char.ToUpperInvariant(word[0]) + word[1..];
    }
}
