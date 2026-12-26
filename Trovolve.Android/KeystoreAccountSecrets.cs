using System.Text;
using Android.Content;
using Android.Security.Keystore;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;
using Trovolve.Domain.Services;

namespace Trovolve.AndroidApp;

/// <summary>
/// The sign-in to the person's Trovolve account, sealed by a key the Android Keystore holds and never gives out, in a file
/// of the app's own where Android's backup of the app does not go, so each device signs in for itself.
/// </summary>
internal sealed class KeystoreAccountSecrets(Context context) : IAccountSecrets
{
    private const string Alias = "trovolve-account";
    private const string Store = "AndroidKeyStore";
    private const int NonceSize = 12;

    private string Kept => Path.Combine(context.NoBackupFilesDir!.AbsolutePath, "account.sealed");

    /// <inheritdoc />
    public bool Available => true;

    /// <inheritdoc />
    public string? Read()
    {
        try
        {
            if (!File.Exists(Kept) || File.ReadAllBytes(Kept) is not { Length: > NonceSize } bytes) return null;
            var cipher = Cipher.GetInstance("AES/GCM/NoPadding")!;
            cipher.Init(CipherMode.DecryptMode, Key(), new GCMParameterSpec(128, bytes[..NonceSize]));
            return Encoding.UTF8.GetString(cipher.DoFinal(bytes[NonceSize..])!);
        }
        // One that can no longer be opened is no sign-in, and the person signs in again.
        catch (Exception ex) when (ex is GeneralSecurityException or IOException or UnauthorizedAccessException) { return null; }
    }

    /// <inheritdoc />
    public void Save(string secret)
    {
        byte[] sealedSignIn;
        try
        {
            var cipher = Cipher.GetInstance("AES/GCM/NoPadding")!;
            cipher.Init(CipherMode.EncryptMode, Key());
            sealedSignIn = [.. cipher.GetIV()!, .. cipher.DoFinal(Encoding.UTF8.GetBytes(secret))!];
        }
        catch (GeneralSecurityException ex) { throw new IOException($"The phone would not keep the sign-in: {ex.Message}", ex); }
        // Written whole under another name first, so that a stop part way leaves the last one as it was.
        var writing = Kept + ".writing";
        File.WriteAllBytes(writing, sealedSignIn);
        File.Move(writing, Kept, overwrite: true);
    }

    /// <inheritdoc />
    public void Forget() => File.Delete(Kept);

    // The Keystore's own key, made the first time.
    private static IKey Key()
    {
        var store = KeyStore.GetInstance(Store)!;
        store.Load(null);
        if (store.GetKey(Alias, null) is { } key) return key;
        var maker = KeyGenerator.GetInstance(KeyProperties.KeyAlgorithmAes, Store)!;
        maker.Init(new KeyGenParameterSpec.Builder(Alias, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)
            .SetBlockModes(KeyProperties.BlockModeGcm)
            .SetEncryptionPaddings(KeyProperties.EncryptionPaddingNone)
            .SetKeySize(256)
            .Build());
        return maker.GenerateKey()!;
    }
}
