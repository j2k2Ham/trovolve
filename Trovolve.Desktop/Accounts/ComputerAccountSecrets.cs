using System.Runtime.InteropServices;
using System.Text;
using Trovolve.Domain.Services;

namespace Trovolve.Desktop.Accounts;

/// <summary>The systems' own safe places, as calls a test can stand in for.</summary>
/// <param name="Seal">Windows: seals bytes so that only this person, on this computer, can open them.</param>
/// <param name="Open">Windows: opens what was sealed; null when it cannot be.</param>
/// <param name="Find">A Mac: the Keychain's secret under a name; null when there is none.</param>
/// <param name="Keep">A Mac: keeps a secret in the Keychain under a name.</param>
/// <param name="Drop">A Mac: takes the secret under a name out of the Keychain.</param>
public sealed record SystemSafe(Func<byte[], byte[]> Seal, Func<byte[], byte[]?> Open, Func<string, string?> Find, Action<string, string> Keep, Action<string> Drop);

/// <summary>
/// Where a computer keeps the sign-in to a Trovolve account: on Windows a file beside the database, sealed by Windows'
/// data protection for this person; on a Mac the person's Keychain, under that file's name, so that two data folders keep
/// two sign-ins. Linux, which only the checks run on, has none.
/// </summary>
public sealed class ComputerAccountSecrets : IAccountSecrets
{
    private readonly bool _windows;
    private readonly bool _mac;
    private readonly string _file;
    private readonly SystemSafe _safe;

    /// <summary>The safe place of the computer this runs on.</summary>
    /// <param name="folder">The program's data folder.</param>
    public ComputerAccountSecrets(string folder) : this(folder, RuntimeInformation.IsOSPlatform, NativeSafe.Calls) { }

    /// <summary>The safe place as the system that <paramref name="runningOn"/> describes would have it.</summary>
    /// <param name="folder">The program's data folder.</param>
    /// <param name="runningOn">Whether the computer runs a system; a test answers for another computer than its own.</param>
    /// <param name="safe">The system's own calls.</param>
    public ComputerAccountSecrets(string folder, Func<OSPlatform, bool> runningOn, SystemSafe safe)
    {
        _windows = runningOn(OSPlatform.Windows);
        _mac = runningOn(OSPlatform.OSX);
        _file = Path.Combine(folder, "account.sealed");
        _safe = safe;
    }

    /// <inheritdoc />
    public bool Available => _windows || _mac;

    /// <inheritdoc />
    public string? Read()
    {
        if (_mac) return _safe.Find(_file);
        try { return _safe.Open(File.ReadAllBytes(_file)) is { } opened ? Encoding.UTF8.GetString(opened) : null; }
        // No file is the usual case: nobody has signed in. One that cannot be read is no better, and the person signs in again.
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    /// <inheritdoc />
    public void Save(string secret)
    {
        if (_mac) { _safe.Keep(_file, secret); return; }
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        // Written whole beside it first, so that a stop part way leaves the last one as it was.
        var arriving = _file + ".new";
        File.WriteAllBytes(arriving, _safe.Seal(Encoding.UTF8.GetBytes(secret)));
        File.Move(arriving, _file, overwrite: true);
    }

    /// <inheritdoc />
    public void Forget()
    {
        if (_mac) _safe.Drop(_file);
        else if (File.Exists(_file)) File.Delete(_file);
    }
}
