using Trovolve.Domain.Entities;
using Trovolve.Domain.Services;

namespace Trovolve.Tests;

/// <summary>The account's servers in memory: one person's account, whose codes are always 123456.</summary>
internal sealed class FakeAccountServer : IAccountServer
{
    private int _made;

    /// <inheritdoc />
    public bool Available { get; set; } = true;
    /// <summary>What each request was, in order.</summary>
    public List<string> Asked { get; } = [];
    /// <summary>The email the account was made with, and what stores know it by.</summary>
    public (string Email, string StoreId) Who { get; set; } = ("jo@example.com", "store-id");
    /// <summary>Another account on the same servers, whose keys and passes are good here too; null when there is none.</summary>
    public FakeAccountServer? Another { get; set; }
    /// <summary>The passes for a computer not used yet, each with the email of the phone it was made for.</summary>
    public Dictionary<string, string> ComputerPasses { get; } = [];
    /// <summary>The devices signed in, each by its key.</summary>
    public Dictionary<string, AccountDevice> Devices { get; } = [];
    /// <summary>The day the last device to sign in said the terms of use were accepted.</summary>
    public DateOnly? TermsAccepted { get; private set; }
    /// <summary>The sessions still good.</summary>
    public HashSet<string> Sessions { get; } = [];
    /// <summary>The account's password; null while it has none.</summary>
    public string? Password { get; set; }
    /// <summary>The person signed in lately enough to delete the account.</summary>
    public bool Fresh { get; set; } = true;
    /// <summary>Passes open nothing any more.</summary>
    public bool Stale { get; set; }
    /// <summary>The most phones and tablets signed in at once.</summary>
    public int Most { get; set; } = 3;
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
        return Task.FromResult(Session(email));
    }

    /// <inheritdoc />
    public Task<AccountSession> SignInWithPasswordAsync(string email, string password, CancellationToken ct)
    {
        Ask("sign in with password", ct);
        return password == Password ? Task.FromResult(Session(email)) : throw new AccountException("Not the password.");
    }

    /// <inheritdoc />
    public Task SendPasswordCodeAsync(string email, CancellationToken ct)
    {
        Ask($"password code to {email}", ct);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task SetPasswordAsync(string email, string code, string password, CancellationToken ct)
    {
        Ask("set password", ct);
        if (code != "123456") throw new AccountException("Not the code.");
        Password = password;
        Devices.Clear();
        Sessions.Clear();
        return Task.CompletedTask;
    }

    /// <summary>The addresses that open the account besides the first, as other sign-ins connected to it.</summary>
    public List<string> Connected { get; } = [];

    /// <inheritdoc />
    public Task<bool> IsFreshAsync(string pass, CancellationToken ct)
    {
        Ask("fresh", ct);
        return Task.FromResult(Fresh);
    }

    /// <inheritdoc />
    public Task<bool> ConnectAsync(string pass, string other, CancellationToken ct)
    {
        Ask($"connect {other} to {pass}", ct);
        if (Fresh) Connected.Add(BrowserOpens);
        return Task.FromResult(Fresh);
    }

    /// <summary>The account Google or Apple opens.</summary>
    public string BrowserOpens { get; set; } = "jo@example.com";
    /// <summary>The ticket of the last sign-in begun in the browser.</summary>
    public string Ticket { get; private set; } = string.Empty;

    /// <inheritdoc />
    public Task<BrowserSignIn> StartBrowserAsync(AccountProvider provider, int? port, string ticket, CancellationToken ct)
    {
        Ask($"browser to {provider} back to {port?.ToString() ?? "the app"}", ct);
        Ticket = ticket;
        return Task.FromResult(new BrowserSignIn($"https://sign-in.example/{provider}", $"secret of {ticket}"));
    }

    /// <inheritdoc />
    public Task<AccountSession> FinishBrowserAsync(string secret, string answer, CancellationToken ct)
    {
        Ask("browser back", ct);
        return secret == $"secret of {Ticket}" && answer == "answer" ? Task.FromResult(Session(BrowserOpens)) : throw new AccountException("Not the answer.");
    }

    private AccountSession Session(string email)
    {
        var session = $"session-{++_made}";
        Sessions.Add(session);
        return new AccountSession(email.ToLowerInvariant(), session);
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
    public Task<DeviceAdded> AddDeviceAsync(string pass, string id, string kind, string name, DateOnly? accepted, CancellationToken ct)
    {
        Ask("add device", ct);
        TermsAccepted = accepted;
        var others = Devices.Values.Where(d => d.Kind != "computer" && d.Id != id).ToList();
        if (kind != "computer" && others.Count >= Most) return Task.FromResult(new DeviceAdded(null, others));
        foreach (var old in Devices.Where(d => d.Value.Id == id).Select(d => d.Key).ToList()) Devices.Remove(old);
        var key = $"key-{++_made}";
        Devices[key] = new AccountDevice(id, kind, name, TestClock.Day);
        return Task.FromResult(new DeviceAdded(key, []));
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
        if (Stale) return Task.FromResult(false);
        foreach (var key in Devices.Where(d => d.Value.Id == id).Select(d => d.Key).ToList()) Devices.Remove(key);
        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public Task<string?> AppleTokenAsync(string session, CancellationToken ct)
    {
        Ask("apple token", ct);
        return Task.FromResult(AppleToken);
    }

    /// <summary>What Apple gave for the person; null when they do not sign in with it.</summary>
    public string? AppleToken { get; set; }
    /// <summary>Another sign-in with Apple is connected to the account, which cannot be told of its end.</summary>
    public bool AppleConnected { get; set; }

    /// <inheritdoc />
    public Task<AccountDeletion> DeleteAccountAsync(string pass, string? appleToken, CancellationToken ct)
    {
        Ask(appleToken is null ? "delete" : $"delete and tell Apple by {appleToken}", ct);
        if (!Fresh) return Task.FromResult(AccountDeletion.SignInAgain);
        Devices.Clear();
        return Task.FromResult(AppleConnected ? AccountDeletion.AppleLeft : AccountDeletion.Deleted);
    }

    /// <inheritdoc />
    public Task<AccountRead?> AccountAsync(string key, CancellationToken ct)
    {
        Ask("opens", ct);
        if (!Devices.ContainsKey(key) && Another is not null) return Another.AccountAsync(key, ct);
        return Task.FromResult(Devices.ContainsKey(key) ? new AccountRead(Password is not null, [new(Who.Email, Password is not null, false, false), .. Connected.Select(e => new AccountWay(e, false, true, false))], Who.StoreId, Plan) : null);
    }

    /// <summary>The account's plan; null while it has none.</summary>
    public BoughtPlan? Plan { get; set; }
    /// <summary>The plan each purchase gives the account, by its proof; one not here is another account's.</summary>
    public Dictionary<string, BoughtPlan> Purchases { get; } = [];

    /// <inheritdoc />
    public Task<bool> LinkAsync(string key, PurchaseProof purchase, CancellationToken ct)
    {
        Ask($"link {purchase.Text}", ct);
        if (!Purchases.TryGetValue(purchase.Text, out var plan)) return Task.FromResult(false);
        Plan = plan;
        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public Task SignOutAsync(string key, CancellationToken ct)
    {
        Ask("sign out", ct);
        return Devices.Remove(key) || Another is null ? Task.CompletedTask : Another.SignOutAsync(key, ct);
    }

    /// <inheritdoc />
    public Task<string?> ComputerPassAsync(string key, CancellationToken ct)
    {
        Ask("computer pass", ct);
        if (!Devices.ContainsKey(key)) return Task.FromResult<string?>(null);
        var pass = $"computer-pass-{++_made}-{Who.StoreId}";
        ComputerPasses[pass] = Who.Email;
        return Task.FromResult<string?>(pass);
    }

    /// <inheritdoc />
    public Task<ComputerAdded?> AddComputerAsync(string pass, string id, string name, DateOnly? accepted, CancellationToken ct)
    {
        Ask("add computer", ct);
        if (!ComputerPasses.Remove(pass, out var email)) return Another is null ? Task.FromResult<ComputerAdded?>(null) : Another.AddComputerAsync(pass, id, name, accepted, ct);
        TermsAccepted = accepted;
        var key = $"key-{++_made}-{Who.StoreId}";
        Devices[key] = new AccountDevice(id, "computer", name, TestClock.Day);
        return Task.FromResult<ComputerAdded?>(new ComputerAdded(email, key));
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
