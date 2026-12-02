// Issue #63: WIC's colour transform held to Windows' own colour engine (mscms) at each rendering intent, from the picture's
// own values and its embedded profile to sRGB. Whichever intent gives WIC's pixels is the one WIC uses.
#if WINDOWS
using System.Runtime.InteropServices;
using Trovolve.Domain.ValueObjects;

namespace StandInProbe;

static class Intents
{
    [StructLayout(LayoutKind.Sequential)] struct Profile { public int Type; public IntPtr Data; public int Size; }
    [DllImport("mscms.dll", SetLastError = true)] static extern IntPtr OpenColorProfileW(ref Profile p, int access, int share, int creation);
    [DllImport("mscms.dll", SetLastError = true)] static extern IntPtr CreateMultiProfileTransform(IntPtr[] profiles, int n, int[] intents, int nIntents, int flags, int cmm);
    [DllImport("mscms.dll", SetLastError = true)] static extern bool TranslateBitmapBits(IntPtr t, byte[] src, int fmt, int w, int h, int stride, byte[] dst, int dfmt, int dstride, IntPtr cb, IntPtr data);
    [DllImport("mscms.dll")] static extern bool DeleteColorTransform(IntPtr t);
    [DllImport("mscms.dll")] static extern bool CloseColorProfile(IntPtr p);

    static IntPtr Open(byte[] bytes, GCHandle pin)
    {
        var p = new Profile { Type = 2, Data = pin.AddrOfPinnedObject(), Size = bytes.Length }; // PROFILE_MEMBUFFER
        var h = OpenColorProfileW(ref p, 1, 1, 3); // PROFILE_READ, FILE_SHARE_READ, OPEN_EXISTING
        if (h == IntPtr.Zero) throw new InvalidOperationException($"OpenColorProfile {Marshal.GetLastWin32Error()}");
        return h;
    }

    public static async Task RunAsync(string[] files)
    {
        var srgb = await File.ReadAllBytesAsync(@"C:\Windows\System32\spool\drivers\color\sRGB Color Space Profile.icm");
        string[] names = ["perceptual", "relative", "saturation", "absolute"];
        Console.WriteLine("| Picture | " + string.Join(" | ", names.Select(n => $"WIC vs {n}")) + " | own vs relative |\n|---|---|---|---|---|---|");
        foreach (var path in files)
        {
            var bytes = await File.ReadAllBytesAsync(path);
            var icc = WicProbe.IccOf(bytes) ?? throw new InvalidOperationException("no profile");
            var wic = await new WicProbe("wic8").DecodeAsync(bytes, PictureFormat.Jpeg, default);
            var own = await new WicProbe("wicown").DecodeAsync(bytes, PictureFormat.Jpeg, default);
            var raw = await new WicProbe("wicraw").DecodeAsync(bytes, PictureFormat.Jpeg, default);
            var bgr = (byte[])raw.Rgb.Clone();
            for (var i = 0; i < bgr.Length; i += 3) (bgr[i], bgr[i + 2]) = (bgr[i + 2], bgr[i]);
            var row = new List<string>();
            byte[]? relative = null;
            for (var intent = 0; intent < 4; intent++)
            {
                GCHandle a = GCHandle.Alloc(icc, GCHandleType.Pinned), b = GCHandle.Alloc(srgb, GCHandleType.Pinned);
                IntPtr pa = Open(icc, a), pb = Open(srgb, b);
                var t = CreateMultiProfileTransform([pa, pb], 2, [intent, intent], 2, Convert.ToInt32(Environment.GetEnvironmentVariable("MSCMS_FLAGS") ?? "3", 16), 0);
                if (t == IntPtr.Zero) throw new InvalidOperationException($"CreateMultiProfileTransform {Marshal.GetLastWin32Error()}");
                var stride = (raw.Width * 3 + 3) & ~3;
                var src = new byte[stride * raw.Height]; var dst = new byte[src.Length];
                for (var y = 0; y < raw.Height; y++) Buffer.BlockCopy(bgr, y * raw.Width * 3, src, y * stride, raw.Width * 3);
                var fmt = int.Parse(Environment.GetEnvironmentVariable("MSCMS_FMT") ?? "4"); if (!TranslateBitmapBits(t, src, fmt, raw.Width, raw.Height, stride, dst, fmt, stride, IntPtr.Zero, IntPtr.Zero))
                    throw new InvalidOperationException($"TranslateBitmapBits {Marshal.GetLastWin32Error()}");
                DeleteColorTransform(t); CloseColorProfile(pa); CloseColorProfile(pb); a.Free(); b.Free();
                var rgb = new byte[bgr.Length];
                for (var y = 0; y < raw.Height; y++) Buffer.BlockCopy(dst, y * stride, rgb, y * raw.Width * 3, raw.Width * 3);
                for (var i = 0; i < rgb.Length; i += 3) (rgb[i], rgb[i + 2]) = (rgb[i + 2], rgb[i]);
                if (intent == 1) relative = rgb;
                row.Add($"{Mean(wic.Rgb, rgb):0.000}");
            }
            Console.WriteLine($"| {Path.GetFileName(path)} | {string.Join(" | ", row)} | {Mean(own.Rgb, relative!):0.000} |");
        }
    }

    // The mean difference per channel, in grey levels.
    static double Mean(byte[] x, byte[] y) { long s = 0; for (var i = 0; i < x.Length; i++) s += Math.Abs(x[i] - y[i]); return (double)s / x.Length; }
}
#endif
