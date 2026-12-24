namespace Trovolve.Domain.Repositories;

/// <summary>Which notifications the person turned on, when the swipe reminder comes, and when the last low-storage alert was sent.</summary>
/// <param name="LowStorage">Low-storage alerts are on.</param>
/// <param name="TrialReminder">The reminder before a free trial ends is on.</param>
/// <param name="RenewalReminder">The reminder before a paid plan renews is on.</param>
/// <param name="SwipeReminder">The daily reminder to swipe today's set is on.</param>
/// <param name="SwipeReminderAt">When in the day, by the phone's clock, the swipe reminder comes.</param>
/// <param name="LastLowStorage">When the last low-storage alert was sent; null before the first.</param>
/// <param name="HiddenWarnedFor">The end of Pro the person was last warned of, that Hidden turns off then; null before any.</param>
public sealed record NoticeSettings(bool LowStorage, bool TrialReminder, bool RenewalReminder, bool SwipeReminder, TimeOnly SwipeReminderAt, DateTimeOffset? LastLowStorage, DateTimeOffset? HiddenWarnedFor = null)
{
    /// <summary>When the swipe reminder comes until the person chooses: 7 in the evening.</summary>
    public static TimeOnly SwipeReminderTime { get; } = new(19, 0);

    /// <summary>Nothing turned on, and nothing sent: notifications are off until the person turns them on.</summary>
    public static NoticeSettings None { get; } = new(false, false, false, false, SwipeReminderTime, null);
}

/// <summary>What a phone keeps of its notifications.</summary>
public interface INoticeStore
{
    /// <summary>The settings kept, or <see cref="NoticeSettings.None"/> before any were.</summary>
    Task<NoticeSettings> GetAsync(CancellationToken ct);

    /// <summary>Keeps <paramref name="settings"/> in place of those before.</summary>
    Task SaveAsync(NoticeSettings settings, CancellationToken ct);
}
