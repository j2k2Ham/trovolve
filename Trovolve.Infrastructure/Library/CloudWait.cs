namespace Trovolve.Infrastructure.Library;

/// <summary>
/// Waits for what a phone's photo library fetches from iCloud, for as long as it goes on arriving: a fetch that hears nothing
/// for too long is given up, as the phone may have lost its connection, however long the whole of it takes.
/// </summary>
/// <param name="silence">How long nothing may arrive before it is given up.</param>
/// <param name="time">The clock that is told by.</param>
public sealed class CloudWait(TimeSpan silence, TimeProvider time)
{
    private long _heard = time.GetTimestamp();

    /// <summary>More has arrived: the silence is counted from now. The phone says so on a thread of its own.</summary>
    public void Heard() => Interlocked.Exchange(ref _heard, time.GetTimestamp());

    /// <summary>What the phone answers.</summary>
    /// <param name="answer">The phone's answer, once it has it whole.</param>
    /// <param name="ct">Stops waiting.</param>
    /// <exception cref="IOException">Nothing arrived for too long.</exception>
    public async Task<T> AnswerAsync<T>(Task<T> answer, CancellationToken ct)
    {
        while (true)
        {
            var left = silence - time.GetElapsedTime(Interlocked.Read(ref _heard));
            if (left <= TimeSpan.Zero) throw new IOException("The video stopped arriving from iCloud. Check the phone's connection and try again.");
            try { return await answer.WaitAsync(left, time, ct); }
            // Time is up unless more arrived meanwhile, which the next turn sees.
            catch (TimeoutException) { }
        }
    }
}
