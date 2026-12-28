using Trovolve.Domain.Services;

namespace Trovolve.Infrastructure.Imaging;

/// <summary>
/// Decodes the HEVC in a HEIC by a phone's own codec (<see cref="IHevcCodecs"/>), as the Android app does: chosen by what
/// each says of itself, given several tiles at a time, and given up when it stalls (docs/adr/0003).
/// </summary>
/// <param name="codecs">The phone's codecs.</param>
/// <param name="clock">The clock a stall is told by.</param>
public sealed class CodecHevcDecoder(IHevcCodecs codecs, TimeProvider clock) : IHevcDecoder
{
    /// <summary>How long a codec may take to hand back the next picture before it is taken to have stalled: several times what a whole photo takes one.</summary>
    public static readonly TimeSpan StalledAfter = TimeSpan.FromSeconds(10);

    // How long it is waited for at a time, between which it is given more and may be stopped.
    private static readonly TimeSpan Wait = TimeSpan.FromMilliseconds(10);

    private HevcCodec? _chosen;

    // Looked for until there is one, as a phone just started may list none yet.
    private HevcCodec? Chosen => _chosen ??= Choose(codecs.Listed);

    /// <inheritdoc />
    /// <remarks>
    /// Eight bits in 4:2:0 alone, as phones save photos: no phone's codec reads 4:2:2 or 4:4:4, and some stall on them.
    /// Every Android has a codec for that, so one that lists none yet has failed, and is asked again.
    /// </remarks>
    public bool Takes(HevcSamples samples) => samples == HevcSamples.Usual;

    /// <inheritdoc />
    public IEnumerable<HevcPicture> Decode(IEnumerable<HevcImage> images, CancellationToken ct)
    {
        // Every one taken from the file first, so that damage is found before anything is decoded, and the largest is known.
        var all = images.ToList();
        if (all.Count == 0) yield break;
        var codec = Chosen ?? throw new FailedDecoderException("The phone has no HEVC decoder ready.");
        using var run = codecs.Start(codec, all[0], all.Max(i => i.ParameterSets.Length + i.Picture.Length));
        var told = all[0].ParameterSets;
        int given = 0, taken = 0;
        var since = clock.GetTimestamp();
        while (taken < all.Count)
        {
            ct.ThrowIfCancellationRequested();
            // As many as it has room for, and then that there are no more, or it would keep the last few back.
            while (given <= all.Count && TryGive()) given++;
            // Held here and not awaited: a photo is put together tile by tile on a thread of its own (IHevcDecoder).
            var answer = run.Take(Wait);
            if (answer?.Picture is { } picture)
            {
                // One left out would put every tile after it in the wrong place.
                if (answer.Place != taken) throw new FailedDecoderException("The phone's HEVC decoder left out a part of the photo.");
                taken++;
                yield return picture;
                since = clock.GetTimestamp();
            }
            else if (clock.GetElapsedTime(since) >= StalledAfter)
                throw new FailedDecoderException($"The phone's HEVC decoder handed nothing back for {StalledAfter.TotalSeconds:0} seconds.");
            if (answer is { IsLast: true } && taken < all.Count) throw new FailedDecoderException("The phone's HEVC decoder ended before the whole photo was decoded.");
        }

        bool TryGive()
        {
            if (given == all.Count) return run.TryEnd();
            var next = all[given];
            var isNew = !next.ParameterSets.AsSpan().SequenceEqual(told);
            if (!run.TryGive(isNew ? [.. next.ParameterSets, .. next.Picture] : next.Picture, given)) return false;
            told = next.ParameterSets;
            return true;
        }
    }

    // Android's own, in software, reads a photo alike on every phone; a maker's is used only where there is none.
    private static HevcCodec? Choose(IReadOnlyList<HevcCodec> listed)
    {
        var real = listed.Where(c => !c.IsAlias).ToList();
        return real.FirstOrDefault(c => c.IsSoftwareOnly) ?? real.FirstOrDefault();
    }
}
