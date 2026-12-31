using Trovolve.Domain.Imaging;
using Trovolve.Domain.Matching;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Infrastructure.Imaging;

/// <summary>
/// A phone's HEVC codecs, from which photos in ten bits can be kept (<see cref="IsShut"/>): only a maker's hardware reads
/// those, and a chip nobody has measured may read them wrongly.
/// </summary>
/// <param name="codecs">The phone's codecs.</param>
/// <param name="clock">The clock to wait by before the check picture is tried once more, as a codec can fail just after the phone has started.</param>
public sealed class TenBitRoute(IHevcDecoder codecs, TimeProvider clock) : IHevcDecoder, ITenBitRoute
{
    // The check picture is one tile of so many pixels each way.
    private const int Tile = 512;

    // Read as any photo is, but whether the way is shut or not.
    private readonly PictureAnalyzer _reader = new(new ReaderAlone(codecs), secondTry: clock);

    /// <inheritdoc />
    public SystemPart? Missing => codecs.Missing;

    /// <inheritdoc />
    public bool IsThere => codecs.Takes(new HevcSamples(ChromaSampling.TwoByTwo, 10), Tile, Tile);

    /// <inheritdoc />
    public bool IsShut { get; set; }

    /// <inheritdoc />
    public bool Takes(HevcSamples samples, int width, int height) => !(IsShut && samples.Bits > 8) && codecs.Takes(samples, width, height);

    /// <inheritdoc />
    public IEnumerable<HevcPicture> Decode(IEnumerable<HevcImage> images, CancellationToken ct) => codecs.Decode(images, ct);

    /// <inheritdoc />
    public async Task<double> ApartAsync(CancellationToken ct)
        => PhotoMatcher.LumaDifference((await _reader.MeasureAsync(new MemoryStream(CheckPictures.TenBits), ct)).Signature!, CheckPictures.TenBitsReading);

    /// <summary>Trovolve's HEIC reader with nothing to fall back on.</summary>
    /// <param name="codecs">What decodes the HEVC inside.</param>
    private sealed class ReaderAlone(IHevcDecoder codecs) : IPictureDecoder
    {
        private readonly HeifReader _heic = new(codecs);

        /// <inheritdoc />
        public IReadOnlyList<string> Names { get; } = ["Ten bits"];

        /// <inheritdoc />
        public Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct)
            => Task.Run(() => _heic.Read(picture, ct) ?? throw new UnreadableImageException("The phone has no HEVC decoder for ten bits."), ct);
    }
}
