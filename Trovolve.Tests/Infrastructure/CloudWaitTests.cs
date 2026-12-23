using Trovolve.Infrastructure.Library;

namespace Trovolve.Tests.Infrastructure;

/// <summary>Waiting for a video from iCloud, for as long as it goes on arriving.</summary>
public class CloudWaitTests
{
    // A clock that stands still until a wait's time runs out: it then moves on by that time, after what the test does first.
    private sealed class WaitingClock(Action<WaitingClock, int> beforeTimeIsUp) : TimeProvider
    {
        private long _now;
        private int _waits;

        /// <summary>Moves the clock on.</summary>
        public void Pass(TimeSpan by) => _now += by.Ticks;

        /// <inheritdoc />
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        /// <inheritdoc />
        public override long GetTimestamp() => _now;

        /// <inheritdoc />
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var ends = _now + dueTime.Ticks;
            beforeTimeIsUp(this, ++_waits);
            _now = Math.Max(_now, ends);
            return System.CreateTimer(callback, state, TimeSpan.Zero, Timeout.InfiniteTimeSpan);
        }
    }

    [Test]
    public async Task Goes_On_While_More_Arrives_However_Long_And_Gives_Up_After_A_Minutes_Silence(CancellationToken ct)
    {
        var never = new TaskCompletionSource<int>();
        CloudWait? wait = null;
        var waits = 0;
        // More arrives half a minute into each of the first three waits, then nothing.
        var clock = new WaitingClock((c, n) =>
        {
            waits = n;
            if (n > 3) return;
            c.Pass(TimeSpan.FromSeconds(30));
            wait!.Heard();
        });
        wait = new CloudWait(TimeSpan.FromMinutes(1), clock);
        var given = await Assert.ThrowsAsync<IOException>(() => wait.AnswerAsync(never.Task, ct));
        await Assert.That(given!.Message).IsEqualTo("The video stopped arriving from iCloud. Check the phone's connection and try again.");
        // Four waits; what arrived last came at two minutes, and a minute of silence followed.
        await Assert.That((waits, clock.GetElapsedTime(0))).IsEqualTo((4, TimeSpan.FromMinutes(3)));
    }

    [Test]
    public async Task Gives_What_The_Phone_Answers_Its_Own_Error_Among_Them_And_Stops_When_Asked(CancellationToken ct)
    {
        var wait = new CloudWait(TimeSpan.FromMinutes(1), TimeProvider.System);
        await Assert.That(await wait.AnswerAsync(Task.FromResult(7), ct)).IsEqualTo(7);
        await Assert.That((await Assert.ThrowsAsync<IOException>(() => wait.AnswerAsync(Task.FromException<int>(new IOException("Gone.")), ct)))!.Message).IsEqualTo("Gone.");
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var waiting = wait.AnswerAsync(new TaskCompletionSource<int>().Task, stop.Token);
        await stop.CancelAsync();
        await Assert.ThrowsAsync<OperationCanceledException>(() => waiting);
    }
}
