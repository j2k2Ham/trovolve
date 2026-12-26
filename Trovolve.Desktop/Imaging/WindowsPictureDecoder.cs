using Trovolve.Domain.Imaging;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Desktop.Imaging;

/// <summary>
/// Decodes pictures on Windows: a HEIC by Trovolve's own reader (<see cref="HeifReader"/>), with only the HEVC inside it
/// left to Windows, and everything else by Windows Imaging Component. Both give a photo the pixels every other decoder
/// does, so an iPhone's HEIC is found to be the same photo as the JPEG made from it (docs/adr/0003). A HEIC the reader does
/// not read goes to Windows Imaging Component too, whose HEIC is only compared with its own.
/// </summary>
/// <param name="hevc">Windows' HEVC decoder.</param>
/// <param name="others">Windows Imaging Component.</param>
public sealed class WindowsPictureDecoder(IHevcDecoder hevc, IPictureDecoder others) : IPictureDecoder
{
    private readonly HeifReader _heic = new(hevc);

    // Not a name used before, as pictures were recorded when Windows read their HEIC, or converted their colours too: those
    // are read again. One left to Windows was named its own HEIC until Trovolve read cameras' files too.
    private const string Main = "Windows, Trovolve's HEIC and colours", WindowsHeif = "Windows, its own HEIF";

    /// <inheritdoc />
    public IReadOnlyList<string> Names { get; } = [Main, WindowsHeif, .. others.Names.Skip(1)];

    /// <inheritdoc />
    public SystemPart? Missing => hevc.Missing;

    /// <inheritdoc />
    public async Task<DecodedPicture> DecodeAsync(byte[] picture, PictureFormat format, CancellationToken ct)
    {
        if (format != PictureFormat.Heic) return await others.DecodeAsync(picture, format, ct);
        if (await Task.Run(() => _heic.Read(picture, ct), ct) is { } read) return read;
        try
        {
            var windows = await others.DecodeAsync(picture, format, ct);
            return windows with { ReadBy = windows.ReadBy ?? WindowsHeif };
        }
        // Windows' reader needs the same decoder. Its error codes do not say which part is missing, so they are not asked.
        catch (UnreadableImageException ex) when (hevc.Missing is { } missing)
        {
            throw new WaitingPictureException(missing, ex);
        }
    }
}
