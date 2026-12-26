using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;
using System.Text;

namespace Trovolve.Desktop.Accounts;

/// <summary>Windows' data protection (DPAPI) and a Mac's Keychain, called directly, as neither needs a package.</summary>
[ExcludeFromCodeCoverage(Justification = "The operating systems' own safe places, which only a run on Windows or a Mac reaches; a test that runs there (ComputerAccountSecretsTests) calls them, and ComputerAccountSecrets decides when.")]
internal static class NativeSafe
{
    /// <summary>The calls of the system this runs on.</summary>
    public static SystemSafe Calls { get; } = new(Seal, Open, Find, Keep, Drop);

    // ---- Windows: CryptProtectData, for the person signed in to Windows.

    [StructLayout(LayoutKind.Sequential)]
    private struct Blob
    {
        public int Length;
        public IntPtr Data;
    }

    // Asks the person nothing; refused instead.
    private const int UiForbidden = 0x1;

    [DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CryptProtectData(ref Blob from, string? about, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob to);

    [DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CryptUnprotectData(ref Blob from, IntPtr about, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob to);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);

    private static byte[] Seal(byte[] bytes)
        => Handed(bytes, (ref Blob from, out Blob to) => CryptProtectData(ref from, null, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, UiForbidden, out to))
            ?? throw new IOException($"Windows would not seal the sign-in (error {Marshal.GetLastPInvokeError()}).");

    private static byte[]? Open(byte[] bytes)
        => Handed(bytes, (ref Blob from, out Blob to) => CryptUnprotectData(ref from, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, UiForbidden, out to));

    private delegate bool Turn(ref Blob from, out Blob to);

    private static byte[]? Handed(byte[] bytes, Turn turn)
    {
        var held = GCHandle.Alloc(bytes, GCHandleType.Pinned);
        try
        {
            var from = new Blob { Length = bytes.Length, Data = held.AddrOfPinnedObject() };
            if (!turn(ref from, out var to)) return null;
            try
            {
                var made = new byte[to.Length];
                Marshal.Copy(to.Data, made, 0, made.Length);
                return made;
            }
            finally { LocalFree(to.Data); }
        }
        finally { held.Free(); }
    }

    // ---- A Mac: a generic password in the person's login Keychain. These calls are the older ones, which Apple still
    // supports; the newer keep a program's items apart by a signature this one does not have yet.

    private const string Security = "/System/Library/Frameworks/Security.framework/Security";
    private const string CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const int NotFound = -25300;
    private static readonly byte[] Service = Encoding.UTF8.GetBytes("com.lostcreekforge.trovolve.account");

    [DllImport(Security)]
    private static extern int SecKeychainFindGenericPassword(IntPtr keychain, uint serviceLength, byte[] service, uint accountLength, byte[] account, out uint length, out IntPtr data, out IntPtr item);

    [DllImport(Security)]
    private static extern int SecKeychainAddGenericPassword(IntPtr keychain, uint serviceLength, byte[] service, uint accountLength, byte[] account, uint length, byte[] data, IntPtr item);

    [DllImport(Security)]
    private static extern int SecKeychainItemModifyAttributesAndData(IntPtr item, IntPtr attributes, uint length, byte[] data);

    [DllImport(Security)]
    private static extern int SecKeychainItemDelete(IntPtr item);

    [DllImport(Security)]
    private static extern int SecKeychainItemFreeContent(IntPtr attributes, IntPtr data);

    [DllImport(CoreFoundation)]
    private static extern void CFRelease(IntPtr thing);

    private static string? Find(string name) => With(name, (item, secret) => secret);

    private static void Keep(string name, string secret)
    {
        var data = Encoding.UTF8.GetBytes(secret);
        var account = Encoding.UTF8.GetBytes(name);
        var changed = With(name, (item, _) => (int?)SecKeychainItemModifyAttributesAndData(item, IntPtr.Zero, (uint)data.Length, data));
        Check(changed ?? SecKeychainAddGenericPassword(IntPtr.Zero, (uint)Service.Length, Service, (uint)account.Length, account, (uint)data.Length, data, IntPtr.Zero));
    }

    private static void Drop(string name)
    {
        if (With(name, (item, _) => (int?)SecKeychainItemDelete(item)) is { } answer) Check(answer);
    }

    /// <summary>What <paramref name="then"/> makes of the item under a name and its secret; nothing when there is none, or the person kept Trovolve from it.</summary>
    private static T? With<T>(string name, Func<IntPtr, string, T> then)
    {
        var account = Encoding.UTF8.GetBytes(name);
        if (SecKeychainFindGenericPassword(IntPtr.Zero, (uint)Service.Length, Service, (uint)account.Length, account, out var length, out var data, out var item) != 0) return default;
        try { return then(item, Marshal.PtrToStringUTF8(data, (int)length)); }
        finally
        {
            _ = SecKeychainItemFreeContent(IntPtr.Zero, data);
            CFRelease(item);
        }
    }

    private static void Check(int answer)
    {
        if (answer is not (0 or NotFound)) throw new IOException($"The Mac's Keychain refused (error {answer}).");
    }
}
