using LiteDB;
using Trovolve.Domain.Repositories;

namespace Trovolve.Infrastructure.Persistence;

/// <summary>A phone's notification settings, kept in the database with everything else.</summary>
/// <remarks>Each method answers at once; its token is checked first, as nothing it does takes long enough to stop part way.</remarks>
internal sealed class LiteDbNoticeStore : INoticeStore
{
    private const string Key = "notices";
    private readonly ILiteCollection<NoticeDocument> _notices;

    /// <summary>Uses a database that other stores share; the caller disposes it.</summary>
    /// <param name="db">The shared database.</param>
    public LiteDbNoticeStore(LiteDatabase db)
    {
        LiteDbMapping.Prepare<NoticeDocument>();
        _notices = db.GetCollection<NoticeDocument>("notices");
    }

    /// <inheritdoc />
    public Task<NoticeSettings> GetAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult(_notices.FindById(Key) is { } d
            // A record kept before the renewal's reminder had a switch of its own takes the trial's, which stood for both.
            ? new NoticeSettings(d.LowStorage, d.TrialReminder, d.RenewalReminder ?? d.TrialReminder, d.SwipeReminder,
                d.SwipeReminderMinutes is { } m ? TimeOnly.FromTimeSpan(TimeSpan.FromMinutes(m)) : NoticeSettings.SwipeReminderTime,
                d.LastLowStorageUtcTicks is { } t ? new DateTimeOffset(t, TimeSpan.Zero) : null,
                d.HiddenWarnedForUtcTicks is { } w ? new DateTimeOffset(w, TimeSpan.Zero) : null)
            : NoticeSettings.None);
    }

    /// <inheritdoc />
    public Task SaveAsync(NoticeSettings settings, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        _notices.Upsert(new NoticeDocument
        {
            Id = Key, LowStorage = settings.LowStorage, TrialReminder = settings.TrialReminder, RenewalReminder = settings.RenewalReminder,
            SwipeReminder = settings.SwipeReminder, SwipeReminderMinutes = (int)settings.SwipeReminderAt.ToTimeSpan().TotalMinutes,
            LastLowStorageUtcTicks = settings.LastLowStorage?.UtcTicks, HiddenWarnedForUtcTicks = settings.HiddenWarnedFor?.UtcTicks,
        });
        return Task.CompletedTask;
    }

    private sealed class NoticeDocument
    {
        /// <summary>The one record: "notices".</summary>
        [BsonId] public string Id { get; set; } = string.Empty;
        /// <summary>Low-storage alerts are on.</summary>
        public bool LowStorage { get; set; }
        /// <summary>The trial's reminder is on.</summary>
        public bool TrialReminder { get; set; }
        /// <summary>The renewal's reminder is on; null in a record kept before it had a switch of its own.</summary>
        public bool? RenewalReminder { get; set; }
        /// <summary>The daily swipe reminder is on.</summary>
        public bool SwipeReminder { get; set; }
        /// <summary>When the swipe reminder comes, in minutes after midnight; null in a record kept before it had one.</summary>
        public int? SwipeReminderMinutes { get; set; }
        /// <summary>When the last low-storage alert was sent, in UTC ticks.</summary>
        public long? LastLowStorageUtcTicks { get; set; }
        /// <summary>The end of Pro last warned of, that Hidden turns off then, in UTC ticks.</summary>
        public long? HiddenWarnedForUtcTicks { get; set; }
    }
}
