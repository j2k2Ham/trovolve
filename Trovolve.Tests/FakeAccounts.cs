using Trovolve.Domain.Services;

namespace Trovolve.Tests;

/// <summary>The account's servers in memory: one person's account, whose code is always 123456.</summary>
internal sealed class FakeAccountServer : IAccountServer
{
    private int _made;

    /// <inheritdoc />
    public bool Available { get; set; } = true;
    /// <summary>What each request was, in order.</summary>
    public List<string> Asked { get; } = [];
    /// <summary>The devices signed in, each by its key.</summary>
    public Dictionary<string, AccountDevice> Devices { get; } = [];
    /// <summary>The sessions still good.</summary>
    public HashSet<string> Sessions { get; } = [];
    /// <summary>The person signed in lately enough to delete the account.</summary>
    public bool Fresh { get; set; } = true;
    /// <summary>The request that fails, by its name here; none when empty.</summary>
    public string Fails { get; set; } = string.Empty;
    /// <summary>Run as a request is asked, for a test that acts in the middle of one.</summary>
    public Action<string> Meanwhile { get; set; } = _ => { };

    private void Ask(string what, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Asked.Add(what);
        Meanwhile(what);
        if (Fails == what) throw new AccountException("The account is out of reach.");
    }

    /// <inheritdoc />
    public Task SendCodeAsync(string email, CancellationToken ct)
    {
        Ask($"code to {email}", ct);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<AccountSession> SignInAsync(string email, string code, CancellationToken ct)
    {
        Ask("sign in", ct);
        if (code != "123456") throw new AccountException("Not the code.");
        var session = $"session-{++_made}";
        Sessions.Add(session);
        return Task.FromResult(new AccountSession(email.ToLowerInvariant(), session));
    }

    /// <inheritdoc />
    public Task<string?> PassAsync(string session, CancellationToken ct)
    {
        Ask("pass", ct);
        return Task.FromResult(Sessions.Contains(session) ? $"pass of {session}" : null);
    }

    /// <inheritdoc />
    public Task EndSessionAsync(string session, CancellationToken ct)
    {
        Ask("end session", ct);
        Sessions.Remove(session);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<string> AddDeviceAsync(string pass, string id, string kind, string name, CancellationToken ct)
    {
        Ask("add device", ct);
        foreach (var old in Devices.Where(d => d.Value.Id == id).Select(d => d.Key).ToList()) Devices.Remove(old);
        var key = $"key-{++_made}";
        Devices[key] = new AccountDevice(id, kind, name, TestClock.Day);
        return Task.FromResult(key);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<AccountDevice>?> DevicesAsync(string pass, CancellationToken ct)
    {
        Ask("devices", ct);
        return Task.FromResult<IReadOnlyList<AccountDevice>?>([.. Devices.Values]);
    }

    /// <inheritdoc />
    public Task<bool> RemoveDeviceAsync(string pass, string id, CancellationToken ct)
    {
        Ask("remove", ct);
        foreach (var key in Devices.Where(d => d.Value.Id == id).Select(d => d.Key).ToList()) Devices.Remove(key);
        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public Task<bool> DeleteAccountAsync(string pass, CancellationToken ct)
    {
        Ask("delete", ct);
        if (Fresh) Devices.Clear();
        return Task.FromResult(Fresh);
    }

    /// <inheritdoc />
    public Task<bool> OpensAsync(string key, CancellationToken ct)
    {
        Ask("opens", ct);
        return Task.FromResult(Devices.ContainsKey(key));
    }

    /// <inheritdoc />
    public Task SignOutAsync(string key, CancellationToken ct)
    {
        Ask("sign out", ct);
        Devices.Remove(key);
        return Task.CompletedTask;
    }
}

/// <summary>A device's safe place for its sign-in, in memory.</summary>
internal sealed class MemoryAccountSecrets : IAccountSecrets
{
    /// <summary>What is kept; null for nothing.</summary>
    public string? Kept { get; set; }
    /// <summary>How many times it was read.</summary>
    public int Reads { get; private set; }
    /// <summary>What the system refuses with; null while it does not.</summary>
    public Exception? Refuses { get; set; }

    /// <inheritdoc />
    public bool Available { get; set; } = true;

    /// <inheritdoc />
    public string? Read()
    {
        Reads++;
        return Kept;
    }

    /// <inheritdoc />
    public void Save(string secret)
    {
        if (Refuses is not null) throw Refuses;
        Kept = secret;
    }

    /// <inheritdoc />
    public void Forget()
    {
        if (Refuses is not null) throw Refuses;
        Kept = null;
    }
}
