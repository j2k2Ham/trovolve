using System.Buffers;
using System.Runtime.InteropServices;
using Android.Graphics;
using Android.Media;
using Trovolve.Domain.Services;
using Trovolve.Infrastructure.Imaging;

namespace Trovolve.AndroidApp;

/// <summary>
/// The phone's HEVC decoders, as Android's MediaCodec has them: nothing here but what is asked of Android. Which is used,
/// and what is made of one that stalls, is <see cref="CodecHevcDecoder"/>'s to say, tested where every system can test it.
/// </summary>
public sealed class MediaCodecs : IHevcCodecs
{
    private const string Hevc = "video/hevc";

    // Ten bits as they are, two planes at the top of sixteen: Android numbers it alike among codecs' colours (COLOR_FormatYUVP010)
    // and images' formats (YCBCR_P010). By number, as Android names it only from version 13, and what a phone lists is what counts.
    private const int P010 = 54;

    /// <inheritdoc />
    public IReadOnlyList<HevcCodec> Listed
    {
        get
        {
            using var list = new MediaCodecList(MediaCodecListKind.RegularCodecs);
            return [.. (list.GetCodecInfos() ?? []).Where(c => !c.IsEncoder)
                .SelectMany(c => (c.GetSupportedTypes() ?? []).Where(t => t.Equals(Hevc, StringComparison.OrdinalIgnoreCase)).Take(1).Select(t => About(c, t)))];
        }
    }

    // What the phone says of a codec, asked by its own word for HEVC, as Android refuses one written otherwise.
    private static HevcCodec About(MediaCodecInfo codec, string hevc)
    {
        using var able = codec.GetCapabilitiesForType(hevc);
        // Kept as long as the codec's description is, to be asked of each photo's size.
        var video = able?.VideoCapabilities;
        return new HevcCodec(codec.Name, codec.IsAlias)
        {
            IsSoftwareOnly = codec.IsSoftwareOnly,
            IsHardware = codec.IsHardwareAccelerated,
            TakesTenBits = able?.ColorFormats?.Contains(P010) == true
                && able.ProfileLevels?.Any(p => p.Profile == MediaCodecProfileType.Hevcprofilemain10) == true,
            // In whole blocks, the least HEVC is coded in, as a codec says no to a size between them.
            Lists = (width, height) => video?.IsSizeSupported(Whole(width), Whole(height)) == true,
        };

        static int Whole(int side) => (side + 7) & ~7;
    }

    /// <inheritdoc />
    public IHevcCodecRun Start(HevcCodec codec, HevcImage first, int largest) => Asked(() =>
    {
        var run = new Run(MediaCodec.CreateByCodecName(codec.Name));
        var started = false;
        try
        {
            run.Start(first, largest);
            started = true;
            return run;
        }
        finally { if (!started) run.Dispose(); }
    });

    // Android's own errors, for anything a codec refuses or fails at, in the one the rest of Trovolve knows.
    private static T Asked<T>(Func<T> ask)
    {
        try { return ask(); }
        // A codec's own error (MediaCodec.CodecException) is one of the second kind; an Android that cannot show ten bits as an Image throws the fourth.
        catch (Exception ex) when (ex is Java.IO.IOException or Java.Lang.IllegalStateException or Java.Lang.IllegalArgumentException or Java.Lang.UnsupportedOperationException
            or Java.Nio.BufferOverflowException or Java.Lang.OutOfMemoryError)
        {
            throw new FailedDecoderException($"The phone's HEVC decoder failed on the picture. {ex.Message}".TrimEnd(), ex);
        }
    }

    /// <summary>A MediaCodec at work on one file's pictures.</summary>
    /// <param name="codec">The codec, which is this one's to let go of.</param>
    private sealed class Run(MediaCodec codec) : IHevcCodecRun
    {
        private readonly MediaCodec.BufferInfo _about = new();
        private HevcSamples _samples;

        private bool InTenBits => _samples.Bits > 8;

        /// <summary>Tells the codec what comes, and starts it.</summary>
        /// <param name="first">The first picture.</param>
        /// <param name="largest">The bytes of the largest.</param>
        public void Start(HevcImage first, int largest)
        {
            using var format = MediaFormat.CreateVideoFormat(Hevc, first.Width, first.Height);
            using var told = Java.Nio.ByteBuffer.Wrap(first.ParameterSets);
            format.SetByteBuffer("csd-0", told);
            // In memory, and eight bits in whichever order of its numbers the codec likes: an Image says which. Ten bits are asked
            // for as they are, or each maker makes eight of them its own way.
            _samples = first.Samples;
            format.SetInteger(MediaFormat.KeyColorFormat, InTenBits ? P010 : (int)MediaCodecCapabilities.Formatyuv420flexible);
            format.SetInteger(MediaFormat.KeyMaxInputSize, largest);
            codec.Configure(format, null, null, MediaCodecConfigFlags.None);
            codec.Start();
        }

        /// <inheritdoc />
        public bool TryGive(byte[] coded, int place) => Asked(() =>
        {
            var at = codec.DequeueInputBuffer(0);
            if (at < 0) return false;
            using var room = codec.GetInputBuffer(at) ?? throw new Java.Lang.IllegalStateException("No room was given.");
            room.Put(coded);
            // A picture is known again by its time, a thousandth of a second for each.
            codec.QueueInputBuffer(at, 0, coded.Length, place * 1000L, MediaCodecBufferFlags.None);
            return true;
        });

        /// <inheritdoc />
        public bool TryEnd() => Asked(() =>
        {
            var at = codec.DequeueInputBuffer(0);
            if (at >= 0) codec.QueueInputBuffer(at, 0, 0, 0, MediaCodecBufferFlags.EndOfStream);
            return at >= 0;
        });

        /// <inheritdoc />
        public HevcCodecAnswer? Take(TimeSpan wait) => Asked(() =>
        {
            var at = codec.DequeueOutputBuffer(_about, (long)wait.TotalMicroseconds);
            // Below nought for nothing yet, and for word of the pictures' form, which each picture says itself.
            if (at < 0) return null;
            var isLast = _about.Flags.HasFlag(MediaCodecBufferFlags.EndOfStream);
            var place = (int)(_about.PresentationTimeUs / 1000);
            HevcPicture? picture = null;
            if (_about.Size > 0)
            {
                using var image = codec.GetOutputImage(at) ?? throw new Java.Lang.IllegalStateException("The picture was not given.");
                try { picture = Copied(image); }
                finally { image.Close(); }
            }
            codec.ReleaseOutputBuffer(at, render: false);
            return new HevcCodecAnswer(place, picture, isLast);
        });

        /// <inheritdoc />
        /// <remarks>Released and not stopped first, as that is one thing more to ask of a codec that may have stalled.</remarks>
        public void Dispose()
        {
            codec.Release();
            codec.Dispose();
            _about.Dispose();
        }

        // The picture, out of the codec's own memory: what is shown of it, as a codec works in whole blocks.
        private HevcPicture Copied(Image image)
        {
            // Eight bits taken for ten, or ten for eight, would draw another picture.
            if ((int)image.Format != (InTenBits ? P010 : (int)ImageFormatType.Yuv420888)) throw new Java.Lang.IllegalStateException($"The picture came in a form not asked for ({image.Format}).");
            var planes = image.GetPlanes() ?? [];
            var shown = image.CropRect ?? new Rect(0, 0, image.Width, image.Height);
            if (planes.Length != 3) throw new Java.Lang.IllegalStateException("The picture came without its colours.");
            var parts = new byte[3][];
            try
            {
                for (var i = 0; i < 3; i++) parts[i] = Bytes(planes[i]);
                return HevcPicture.FromParts(shown.Width(), shown.Height(), _samples, Plane(0), Plane(1), Plane(2), shown.Left, shown.Top);
            }
            finally
            {
                foreach (var part in parts) if (part is not null) ArrayPool<byte>.Shared.Return(part);
            }

            HevcPlane Plane(int i) => new(parts[i].AsSpan(0, planes[i].Buffer!.Remaining()), planes[i].RowStride, planes[i].PixelStride);
        }

        // All of a plane, in memory lent for the while.
        private static byte[] Bytes(Image.Plane plane)
        {
            var from = plane.Buffer ?? throw new Java.Lang.IllegalStateException("The picture came without its numbers.");
            var bytes = ArrayPool<byte>.Shared.Rent(from.Remaining());
            Marshal.Copy(from.GetDirectBufferAddress() + from.Position(), bytes, 0, from.Remaining());
            return bytes;
        }
    }
}
