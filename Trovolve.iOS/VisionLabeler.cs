using CoreGraphics;
using Vision;
using Trovolve.Domain.Services;

namespace Trovolve.iOS;

/// <summary>What is in a picture, named on the phone by Apple's Vision, for Search.</summary>
public sealed class VisionLabeler : IPictureLabeler
{
    // Vision's own advice for labels that are seldom wrong: those it is 90% sure of at even a low recall.
    private const float Recall = 0.01f, Precision = 0.9f;

    /// <summary>
    /// What Vision sees in the picture, as words ("dog", "sport ball"). None where it cannot run, as on a simulator without
    /// the phone's neural engine: the picture is still found by place and date.
    /// </summary>
    public Task<IReadOnlyList<string>?> LabelsAsync(DecodedPicture picture, CancellationToken ct) => Task.Run<IReadOnlyList<string>?>(() =>
    {
        using var colours = CGColorSpace.CreateSrgb();
        using var pixels = new CGDataProvider(picture.Rgb);
        using var image = new CGImage(picture.Width, picture.Height, 8, 24, picture.Width * 3, colours, CGBitmapFlags.None, pixels, null, false, CGColorRenderingIntent.Default);
        using var request = new VNClassifyImageRequest((VNRequestCompletionHandler?)null);
        using var handler = new VNImageRequestHandler(image, new VNImageOptions());
        if (!handler.Perform([request], out _) || request.Results is not { } seen) return [];
        return [.. seen.Where(o => o.HasPrecisionRecallCurve ? o.HasMinimumRecall(Recall, Precision) : o.Confidence >= Precision)
            .Select(o => o.Identifier.Replace('_', ' ').ToLowerInvariant()).Distinct()];
    }, ct);
}
