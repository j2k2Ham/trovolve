using Android.Gms.Extensions;
using Android.Graphics;
using Android.Runtime;
using Trovolve.Domain.Services;
using Xamarin.Google.MLKit.Common;
using Xamarin.Google.MLKit.Vision.Common;
using Xamarin.Google.MLKit.Vision.Label;
using Xamarin.Google.MLKit.Vision.Label.Defaults;

namespace Trovolve.AndroidApp;

/// <summary>What is in a picture, named on the phone by Google's ML Kit, with the model Google Play services keeps, for Search.</summary>
public sealed class MlKitLabeler : IPictureLabeler
{
    // Labels ML Kit is less sure of than this are left out: a search that finds the wrong photos is worse than one that misses.
    private const float Sure = 0.7f;

    private static readonly Lazy<IImageLabeler> Labeler = new(() => ImageLabeling.GetClient(ImageLabelerOptions.DefaultOptions));

    /// <summary>
    /// What ML Kit sees in the picture, as words ("dog", "beach"). Null while Google Play services is still fetching its
    /// model, so that the next scan labels the picture; none on a phone where it cannot label at all.
    /// </summary>
    public async Task<IReadOnlyList<string>?> LabelsAsync(DecodedPicture picture, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var pixels = new int[picture.Width * picture.Height];
        for (int i = 0, from = 0; i < pixels.Length; i++, from += 3)
            pixels[i] = 0xFF << 24 | picture.Rgb[from] << 16 | picture.Rgb[from + 1] << 8 | picture.Rgb[from + 2];
        using var image = Bitmap.CreateBitmap(pixels, picture.Width, picture.Height, Bitmap.Config.Argb8888!)!;
        try
        {
            var found = await Labeler.Value.Process(InputImage.FromBitmap(image, 0)).AsAsync<Java.Lang.Object>().WaitAsync(ct);
            if (found is null || JavaList.FromJniHandle(found.Handle, JniHandleOwnership.DoNotTransfer) is not { } list) return [];
            return [.. list.OfType<Java.Lang.Object>().Select(o => o.JavaCast<ImageLabel>()!).Where(l => l.Confidence >= Sure)
                .Select(l => l.Text.ToLowerInvariant()).Distinct()];
        }
        catch (MlKitException e) when (e.ErrorCode == MlKitException.Unavailable) { return null; }
        // ML Kit's other errors (no Google Play services, a model that cannot run): the picture is still found by place and date.
        catch (Java.Lang.Exception) { return []; }
    }
}
