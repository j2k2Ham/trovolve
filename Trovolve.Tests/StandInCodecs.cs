using Trovolve.Domain.Services;
using Trovolve.Infrastructure.Imaging;

namespace Trovolve.Tests;

/// <summary>A clock that stands still but for what a stand-in codec waits by it.</summary>
internal sealed class CodecClock : TimeProvider
{
    /// <summary>How long has passed.</summary>
    public TimeSpan Passed { get; set; }

    /// <inheritdoc />
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <inheritdoc />
    public override long GetTimestamp() => Passed.Ticks;
}

/// <summary>
/// Stands in for a phone's HEVC codecs: hands back a picture of one brightness for each it is given, its place in the file and
/// one, and notes what became of each run. Everything a real one does wrong is a property to set.
/// </summary>
/// <param name="clock">The clock its waits go by.</param>
internal sealed class StandInCodecs(CodecClock clock) : IHevcCodecs
{
    /// <summary>A phone's own decoder, in software.</summary>
    public static HevcCodec Software { get; } = new("software", IsAlias: false) { IsSoftwareOnly = true, Lists = UpTo(4096, 4096) };

    /// <summary>A maker's decoder, in hardware, for eight bits alone.</summary>
    public static HevcCodec Hardware { get; } = new("hardware", IsAlias: false) { IsHardware = true, Lists = UpTo(4096, 4096) };

    /// <summary>Says of a picture whether it is no wider and no higher than this.</summary>
    public static Func<int, int, bool> UpTo(int widest, int highest) => (width, height) => width <= widest && height <= highest;

    /// <inheritdoc />
    public IReadOnlyList<HevcCodec> Listed { get; set; } = [Hardware, Software];

    /// <summary>Every run there was, in order.</summary>
    public List<Run> Runs { get; } = [];

    /// <summary>What a run answers for the picture at a place; one of that place's own when null.</summary>
    public Func<int, HevcCodecAnswer?>? Answers { get; set; }

    /// <summary>How many pictures a run takes before it hands any back.</summary>
    public int Holds { get; set; } = 3;

    /// <summary>Whether it takes what it is given at all.</summary>
    public bool TakesNone { get; set; }

    /// <summary>How long a picture takes it.</summary>
    public TimeSpan Slow { get; set; }

    /// <inheritdoc />
    public IHevcCodecRun Start(HevcCodec codec, HevcImage first, int largest)
    {
        var run = new Run(this, codec, first, largest);
        Runs.Add(run);
        return run;
    }

    /// <summary>One file's pictures decoded, and what was done with the codec.</summary>
    /// <param name="codecs">The phone's codecs, which say how it behaves.</param>
    /// <param name="codec">The codec.</param>
    /// <param name="first">The first picture, whose settings it was told.</param>
    /// <param name="largest">The bytes of the largest it was to be ready for.</param>
    internal sealed class Run(StandInCodecs codecs, HevcCodec codec, HevcImage first, int largest) : IHevcCodecRun
    {
        private readonly Queue<int> _held = [];
        private bool _ended;

        /// <summary>The codec.</summary>
        public HevcCodec Codec => codec;

        /// <summary>The first picture, whose settings it was told.</summary>
        public HevcImage First => first;

        /// <summary>The bytes of the largest picture it was to be ready for.</summary>
        public int Largest => largest;

        /// <summary>What it was given, in order.</summary>
        public List<byte[]> Given { get; } = [];

        /// <summary>How often it was let go of.</summary>
        public int LetGo { get; private set; }

        /// <summary>Whether anything was asked of it after it was let go of, which would end a real app.</summary>
        public bool TouchedAfter { get; private set; }

        /// <inheritdoc />
        public bool TryGive(byte[] coded, int place)
        {
            TouchedAfter |= LetGo > 0;
            if (codecs.TakesNone || _held.Count >= codecs.Holds) return false;
            Given.Add(coded);
            _held.Enqueue(place);
            return true;
        }

        /// <inheritdoc />
        public bool TryEnd()
        {
            TouchedAfter |= LetGo > 0;
            if (_held.Count >= codecs.Holds) return false;
            return _ended = true;
        }

        /// <inheritdoc />
        public HevcCodecAnswer? Take(TimeSpan wait)
        {
            TouchedAfter |= LetGo > 0;
            // As a real one, it keeps the last few until it is told that no more come.
            if (_held.Count == 0 || (_held.Count < codecs.Holds && !_ended))
            {
                codecs.Pass(wait);
                return null;
            }
            var place = _held.Peek();
            var answer = codecs.Answers is { } own ? own(place) : new HevcCodecAnswer(place, Picture(first, place), IsLast: false);
            if (answer is null) codecs.Pass(wait);
            else
            {
                _held.Dequeue();
                codecs.Pass(codecs.Slow);
            }
            return answer;
        }

        /// <inheritdoc />
        public void Dispose() => LetGo++;
    }

    /// <summary>What the picture at a place decodes to.</summary>
    public static HevcPicture Picture(HevcImage image, int place) => StandInHevc.Even(image.Width, image.Height, place + 1, 128, 128);

    private void Pass(TimeSpan time) => clock.Passed += time;
}
