using System.Runtime.InteropServices;
using System.Text;
using Trovolve.Desktop.Accounts;

namespace Trovolve.Tests.Infrastructure;

/// <summary>Where a computer keeps the sign-in: a sealed file on Windows, the Keychain on a Mac.</summary>
public sealed class ComputerAccountSecretsTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("trovolve-account-");
    private readonly Dictionary<string, string> _keychain = [];
    // A seal a test can see through: the bytes backwards, and nothing opened that does not end as a seal does.
    private readonly SystemSafe _safe;

    /// <summary>A Mac's Keychain in memory, and a seal of the test's own.</summary>
    public ComputerAccountSecretsTests() => _safe = new(
        bytes => [.. bytes.Reverse(), 7], bytes => bytes is [.., 7] ? [.. bytes[..^1].Reverse()] : null,
        name => _keychain.GetValueOrDefault(name), (name, secret) => _keychain[name] = secret, name => _keychain.Remove(name));

    public void Dispose() => TestFiles.Remove(_root);

    private string Folder => Path.Combine(_root.FullName, "not-there-yet");
    private ComputerAccountSecrets On(OSPlatform system) => new(Folder, p => p == system, _safe);

    [Test]
    public async Task On_Windows_It_Is_A_Sealed_File_In_The_Data_Folder(CancellationToken ct)
    {
        var secrets = On(OSPlatform.Windows);
        await Assert.That((secrets.Available, secrets.Read())).IsEqualTo((true, null));
        secrets.Forget();
        secrets.Save("first");
        secrets.Save("the key");
        var file = Directory.GetFiles(Folder).Single();
        await Assert.That(Encoding.UTF8.GetString(await File.ReadAllBytesAsync(file, ct))).DoesNotContain("the key");
        await Assert.That(On(OSPlatform.Windows).Read()).IsEqualTo("the key");

        // One this person cannot open, as from another computer, is nobody signed in.
        await File.WriteAllTextAsync(file, "sealed elsewhere", ct);
        await Assert.That(secrets.Read()).IsNull();
        secrets.Forget();
        await Assert.That((secrets.Read(), File.Exists(file))).IsEqualTo((null, false));
    }

    [Test]
    public async Task On_A_Mac_It_Is_In_The_Keychain_Under_The_Data_Folders_Name_And_Linux_Has_None(CancellationToken ct)
    {
        var secrets = On(OSPlatform.OSX);
        secrets.Save("the key");
        await Assert.That((secrets.Available, secrets.Read(), Directory.Exists(Folder))).IsEqualTo((true, "the key", false));
        await Assert.That(new ComputerAccountSecrets(_root.FullName, p => p == OSPlatform.OSX, _safe).Read()).IsNull();
        secrets.Forget();
        await Assert.That(secrets.Read()).IsNull();
        await Assert.That(On(OSPlatform.Linux).Available).IsFalse();
    }

    [Test]
    public async Task This_Computers_Own_System_Really_Keeps_It(CancellationToken ct)
    {
        var secrets = new ComputerAccountSecrets(Folder);
        await Assert.That(secrets.Available).IsEqualTo(OperatingSystem.IsWindows() || OperatingSystem.IsMacOS());
        // A Mac's Keychain is a person's own, so it is written to on GitHub's machines only; Windows' seal leaves nothing behind.
        if (!OperatingSystem.IsWindows() && !(OperatingSystem.IsMacOS() && Environment.GetEnvironmentVariable("GITHUB_ACTIONS") is not null)) return;
        await Assert.That(secrets.Read()).IsNull();
        secrets.Save("first");
        secrets.Save("the key é");
        await Assert.That(new ComputerAccountSecrets(Folder).Read()).IsEqualTo("the key é");
        secrets.Forget();
        secrets.Forget();
        await Assert.That(secrets.Read()).IsNull();
    }
}
