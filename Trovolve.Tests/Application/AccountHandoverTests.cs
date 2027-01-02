using System.Net;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Trovolve.Application.Accounts;
using Trovolve.Application.Organizing;
using Trovolve.Application.Plans;
using Trovolve.Application.Transfer;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Repositories;
using Trovolve.Domain.Services;
using Trovolve.Infrastructure.Transfer;
using Trovolve.Tests.Endpoints;

namespace Trovolve.Tests.Application;

/// <summary>
/// A phone signing the computer it is paired with in to its own Trovolve account (#236): as they pair, when the person signs
/// in on the phone later, and at a backup; what is asked when the computer is on another account; and what forgetting does.
/// </summary>
public sealed class AccountHandoverTests : IDisposable
{
    private const string ComputerId = "cccccccccccccccccccccccccccccccc";
    private const string Jo = "jo@example.com";
    private const string Sam = "sam@example.com";
    private static readonly BoughtPlan Yearly = new(new(PlanTier.Pro, PlanKind.Yearly, TestClock.Day, TestClock.Day.AddYears(1)), "App Store");

    private readonly DirectoryInfo _data = Directory.CreateTempSubdirectory("trovolve-handover-");
    // The phone's account, and the computer's own, on the same servers.
    private readonly FakeAccountServer _phones = new() { Who = (Jo, "account-jo") };
    private readonly FakeAccountServer _computers = new() { Who = (Sam, "account-sam") };
    private readonly MemoryPairs _pairs = new(ComputerId);
    private readonly MemoryAccountSecrets _secrets = new();
    private readonly TestClock _clock = new(TestClock.Day);
    private readonly MemoryBackupStore _kept = new();
    private readonly FakeAdvertiser _telling = new();
    private readonly ListLogger<AccountHandover> _log = new();
    private readonly ListLogger<ComputerPairing> _pairingLog = new();
    private readonly AccountSignIn _account;
    private readonly Subscription _plan;
    private readonly ComputerBackup _backups;
    private readonly ComputerPairing _computer;
    private readonly List<PhoneHere> _all = [];

    public AccountHandoverTests()
    {
        _computers.Another = _phones;
        _account = new(_computers, _secrets, _pairs, new AccountDeviceKind("computer", "Studio iMac"), TestPlans.Terms(), NullLogger<AccountSignIn>.Instance);
        (_plan, var accounts) = Handover(_account, _pairs);
        _backups = TestBackups.Computer(Path.Combine(In("Home"), "Pictures", "Trovolve"), _kept, home: In("Home"), accounts: accounts);
        _computer = Door(accounts);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _computer.StopListening();
        foreach (var phone in _all) phone.Backup.Pause();
        TestFiles.Remove(_data);
    }

    private string In(string folder) => Path.Combine(_data.FullName, folder);

    private ComputerPairing Door(AccountHandover accounts)
        => new(new TcpTransferListener(0), _telling, _pairs, "Studio iMac", () => ["127.0.0.1"], _backups, TimeProvider.System, _pairingLog, accounts);

    // A device's plan and its half of the handing over; told that the other is still there every fifth of a second, not every 20.
    private (Subscription Plan, AccountHandover Accounts) Handover(AccountSignIn? account, MemoryPairs pairs)
    {
        var store = new MemoryPlanStore();
        var plan = TestPlans.Subscription(new PlanParts { Store = store, Account = account is null ? null : new AccountPlan(account, store, _clock, NullLogger<AccountPlan>.Instance, null) });
        return (plan, new AccountHandover(plan, pairs, account, new HurriedClock(100), _log));
    }

    /// <summary>A phone: its account, its pairing and its backup.</summary>
    private sealed record PhoneHere(string Id, MemoryPairs Pairs, AccountSignIn? Account, PhonePairing Pairing, PhoneBackup Backup, FakeCodeScanner Scanner, FakeComputerFinder Finder);

    private PhoneHere Phone(FakeAccountServer? server, char id = 'a', string name = "iPhone")
    {
        var self = new string(id, 32);
        var pairs = new MemoryPairs(self);
        var account = server is null ? null : new AccountSignIn(server, new MemoryAccountSecrets(), pairs, new AccountDeviceKind("phone", name), TestPlans.Terms(), NullLogger<AccountSignIn>.Instance);
        var (plan, accounts) = Handover(account, pairs);
        var (scanner, finder, ledger) = (new FakeCodeScanner(), new FakeComputerFinder(), new MemoryBackupLedger());
        finder.Computers.Add(new FoundComputer(ComputerId, "Studio iMac", ct => Loopback.ConnectAsync(_telling.Telling!.Value.Port, ct)));
        var pictures = Directory.CreateDirectory(In($"Pictures {id}")).FullName;
        var pairing = new PhonePairing(scanner, finder, new TcpComputerConnector(), pairs, ledger, name, TimeProvider.System, TestPlans.Terms(), accounts);
        var backup = new PhoneBackup(ledger, finder, pairs, new TestApi().Services.GetRequiredService<OrganizeLibrary>(), TestFiles.Disk, plan, TestPlans.Removals(), TestPlans.Backups(), new FakeDevice(),
            new FakeFavorites(), name, pictures, TimeProvider.System, new MemoryVaultFiles(), new MemoryLocationStore(), TestPlans.Terms(), NullLogger<PhoneBackup>.Instance, accounts);
        var phone = new PhoneHere(self, pairs, account, pairing, backup, scanner, finder);
        _all.Add(phone);
        return phone;
    }

    private async Task<PhoneHere> SignedInPhoneAsync(CancellationToken ct, char id = 'a', FakeAccountServer? server = null)
    {
        var phone = Phone(server ?? _phones, id);
        await phone.Account!.SignInAsync((server ?? _phones).Who.Email, "123456", ct);
        return phone;
    }

    private Task ComputerSignedInAsync(CancellationToken ct) => _account.SignInAsync(Sam, "123456", ct);

    private async Task ScanAsync(PhoneHere phone, CancellationToken ct)
    {
        phone.Scanner.Sees = (await _computer.OpenAsync(ct)).Link;
        await phone.Pairing.ScanAsync(ct);
    }

    private async Task PairAsync(PhoneHere phone, CancellationToken ct)
    {
        await ScanAsync(phone, ct);
        await phone.Pairing.Running;
        await Until(() => _computer.State.Stage == ComputerPairingStage.Paired, "paired");
    }

    private async Task AskedAsync(PhoneHere phone)
        => await Until(() => _computer.State.Stage == ComputerPairingStage.Choosing && phone.Pairing.State.Stage == PhonePairingStage.Choosing, "asked");

    private static async Task BackUpAsync(PhoneHere phone, CancellationToken ct)
    {
        await phone.Backup.StartAsync(null, ct);
        await phone.Backup.Running;
        await Assert.That((await phone.Backup.StateAsync(ct)).Problem).IsNull();
    }

    private static async Task Until(Func<bool> done, string what)
    {
        for (var waited = 0; !done(); waited++)
        {
            if (waited == 400) throw new TimeoutException($"Not {what} within 20 seconds.");
            await Task.Delay(50);
        }
    }

    // ---- as they pair

    [Test]
    public async Task Pairing_Signs_The_Computer_In_To_The_Phones_Account_With_Nothing_Typed_And_Both_Say_So(CancellationToken ct)
    {
        _phones.Plan = Yearly;
        var phone = await SignedInPhoneAsync(ct);
        await PairAsync(phone, ct);

        await Assert.That((_account.Email, _computer.State.SignedInAs, phone.Pairing.State.SignedInAs)).IsEqualTo((Jo, Jo, Jo));
        // A key of its own: what the computer asks the server with is not the phone's.
        await Assert.That(_phones.Devices.Values.Select(d => (d.Kind, d.Name))).IsEquivalentTo([("phone", "iPhone"), ("computer", "Studio iMac")]);
        await Assert.That((await _plan.CurrentAsync(ct)).Pro).IsTrue();
        await Assert.That(_phones.ComputerPasses).IsEmpty();
        // Seeing the devices asks the person to sign in there first.
        await Assert.That((await _account.DevicesAsync(ct)).Answer).IsEqualTo(AccountAnswer.SignInAgain);
        await Assert.That((await _account.DeleteAsync(ct)).Answer).IsEqualTo(AccountAnswer.SignInAgain);
        await Assert.That(_log.Lines).IsEmpty();
    }

    [Test]
    public async Task A_Computer_And_A_Phone_On_One_Account_Pair_With_Nothing_Asked_Whatever_The_Address_Of_Each(CancellationToken ct)
    {
        _computers.Who = (Sam, "account-jo");
        await ComputerSignedInAsync(ct);
        var phone = await SignedInPhoneAsync(ct);
        await PairAsync(phone, ct);

        await Assert.That((_account.Email, _computer.State.SignedInAs, phone.Pairing.State.SignedInAs)).IsEqualTo((Sam, null, null));
        await Assert.That(_phones.Asked).DoesNotContain("computer pass");
        await Assert.That((await _pairs.GetAsync(phone.Id, ct))!.Account).IsEqualTo("account-jo");
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_Phone_Signed_In_To_Nothing_Pairs_As_Before_And_Leaves_The_Computers_Account_Alone(bool computerSignedIn, CancellationToken ct)
    {
        if (computerSignedIn) await ComputerSignedInAsync(ct);
        var phone = Phone(_phones);
        await PairAsync(phone, ct);

        await Assert.That((_account.Email, _computer.State.SignedInAs, phone.Pairing.State.SignedInAs)).IsEqualTo((computerSignedIn ? Sam : null, null, null));
        await Assert.That((await _pairs.GetAsync(phone.Id, ct))!.MaySignIn).IsEqualTo(!computerSignedIn);
    }

    [Test]
    public async Task A_Build_Without_Accounts_On_Either_Side_Pairs_As_Before(CancellationToken ct)
    {
        // Nothing has been asked, so there is nothing to answer.
        _computer.Choose(PairingAccount.Switch);
        await PairAsync(Phone(null), ct);
        await Assert.That(_account.Email).IsNull();

        _computer.StopListening();
        var none = Door(TestBackups.Accounts(_pairs));
        var phone = await SignedInPhoneAsync(ct, 'b');
        phone.Scanner.Sees = (await none.OpenAsync(ct)).Link;
        await phone.Pairing.ScanAsync(ct);
        await phone.Pairing.Running;
        await Assert.That((phone.Pairing.State.Stage, phone.Pairing.State.SignedInAs, _phones.Asked.Contains("computer pass"))).IsEqualTo((PhonePairingStage.Paired, null, false));
        none.StopListening();
    }

    [Test]
    [Arguments(true, false, true)]
    [Arguments(true, true, false)]
    [Arguments(false, false, false)]
    public async Task On_Different_Accounts_The_Person_Is_Asked_On_The_Computer_Before_Anything_Is_Kept_And_Switching_Needs_Nothing_Typed(bool computerPro, bool phonePro, bool loses, CancellationToken ct)
    {
        if (computerPro) _computers.Plan = Yearly;
        if (phonePro) _phones.Plan = Yearly;
        await ComputerSignedInAsync(ct);
        var phone = await SignedInPhoneAsync(ct);
        await ScanAsync(phone, ct);
        await AskedAsync(phone);

        var asked = _computer.State;
        await Assert.That((asked.Question, asked.Phone)).IsEqualTo((new AccountQuestion(Sam, Jo, loses), "iPhone"));
        await Assert.That(phone.Pairing.State.Computer).IsEqualTo("Studio iMac");
        await Assert.That((_pairs.Paired.Count, phone.Pairs.Paired.Count, _account.Email)).IsEqualTo((0, 0, Sam));

        _computer.Choose(PairingAccount.Switch);
        await phone.Pairing.Running;
        await Until(() => _computer.State.Stage == ComputerPairingStage.Paired, "paired");
        await Assert.That((_account.Email, _computer.State.SignedInAs, phone.Pairing.State.SignedInAs)).IsEqualTo((Jo, Jo, Jo));
        // In to the one before out of the other.
        await Assert.That(_computers.Devices).IsEmpty();
        await Assert.That(_computers.Asked.IndexOf("add computer")).IsLessThan(_computers.Asked.IndexOf("sign out"));
        await Assert.That((await _plan.CurrentAsync(ct)).Pro).IsEqualTo(phonePro);
    }

    [Test]
    public async Task Switching_Is_Finished_Even_When_The_Old_Account_Cannot_Be_Told(CancellationToken ct)
    {
        await ComputerSignedInAsync(ct);
        var phone = await SignedInPhoneAsync(ct);
        await ScanAsync(phone, ct);
        await AskedAsync(phone);
        _computers.Fails = "sign out";
        _computer.Choose(PairingAccount.Switch);
        await phone.Pairing.Running;
        await Assert.That((_account.Email, phone.Pairing.State.Stage)).IsEqualTo((Jo, PhonePairingStage.Paired));
    }

    [Test]
    [Arguments("computer pass")]
    [Arguments("add computer")]
    public async Task A_Switch_That_Fails_Leaves_Both_As_They_Were_A_Pairing_From_Before_Too(string fails, CancellationToken ct)
    {
        await ComputerSignedInAsync(ct);
        var phone = Phone(_phones);
        await PairAsync(phone, ct);
        var before = (Convert.ToHexString(_pairs.Paired.Single().Key), Convert.ToHexString(phone.Pairs.Paired.Single().Key));
        // No computer found: the phone cannot tell it by itself as the person signs in.
        phone.Finder.Computers.Clear();
        await phone.Account!.SignInAsync(Jo, "123456", ct);
        await phone.Backup.TellingSignIn;

        (_phones.Fails, _computers.Fails) = (fails, fails);
        await ScanAsync(phone, ct);
        await AskedAsync(phone);
        _computer.Choose(PairingAccount.Switch);
        await phone.Pairing.Running;
        await Until(() => _computer.State.Stage == ComputerPairingStage.Failed, "stopped");

        const string why = "The computer could not be signed in to the phone's account, so nothing was paired or changed. Check the internet connection on both, then try again.";
        await Assert.That((_computer.State.Problem, phone.Pairing.State.Problem, _computer.State.Question)).IsEqualTo((why, why, null));
        await Assert.That((_account.Email, _computers.Devices.Count)).IsEqualTo((Sam, 1));
        await Assert.That((Convert.ToHexString(_pairs.Paired.Single().Key), Convert.ToHexString(phone.Pairs.Paired.Single().Key))).IsEqualTo(before);
        await Assert.That(_log.Lines.Any(l => l.ToString()!.Contains("example.com", StringComparison.Ordinal) || l.ToString()!.Contains("computer-pass", StringComparison.Ordinal))).IsFalse();
    }

    [Test]
    public async Task Keeping_The_Computers_Account_Pairs_For_Backups_Alone_And_No_Later_Backup_Signs_It_In(CancellationToken ct)
    {
        await ComputerSignedInAsync(ct);
        var phone = await SignedInPhoneAsync(ct);
        await ScanAsync(phone, ct);
        await AskedAsync(phone);
        _computer.Choose(PairingAccount.Keep);
        await phone.Pairing.Running;
        await Assert.That((phone.Pairing.State.Stage, phone.Pairing.State.SignedInAs)).IsEqualTo((PhonePairingStage.Paired, null));

        await BackUpAsync(phone, ct);
        await _account.SignOutAsync(ct);
        await BackUpAsync(phone, ct);
        await Assert.That((_account.Email, _phones.Asked.Contains("computer pass"))).IsEqualTo((null, false));
        // Nothing of the phone's account is kept here.
        var pair = _pairs.Paired.Single();
        await Assert.That((pair.Account, pair.MaySignIn)).IsEqualTo((null, false));
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task No_Or_Closing_Pair_A_Phone_Pairs_Nothing_And_Changes_Neither(bool closed, CancellationToken ct)
    {
        await ComputerSignedInAsync(ct);
        var phone = await SignedInPhoneAsync(ct);
        await ScanAsync(phone, ct);
        await AskedAsync(phone);
        if (closed) _computer.Close();
        else _computer.Choose(PairingAccount.No);
        await phone.Pairing.Running;

        await Assert.That((phone.Pairing.State.Stage, phone.Pairing.State.Problem)).IsEqualTo((PhonePairingStage.Failed, "Nothing was paired, as No was chosen on the computer."));
        if (closed) await Assert.That(_computer.State.Stage).IsEqualTo(ComputerPairingStage.Idle);
        else
        {
            await Until(() => _computer.State.Stage == ComputerPairingStage.Failed, "stopped");
            await Assert.That(_computer.State.Problem).IsEqualTo("Nothing was paired. This computer keeps the account it is signed in to.");
            await Assert.That(_pairingLog.Lines.Count > 0 && !_pairingLog.Lines.Any(l => l.ToString()!.Contains("example.com", StringComparison.Ordinal))).IsTrue();
        }
        await Assert.That((_account.Email, phone.Account!.Email, _pairs.Paired.Count, phone.Pairs.Paired.Count)).IsEqualTo((Sam, Jo, 0, 0));
        // An answer to a question no longer asked is no answer.
        _computer.Choose(PairingAccount.Switch);
        await Assert.That(_account.Email).IsEqualTo(Sam);
    }

    [Test]
    public async Task A_Phone_That_Stops_While_The_Computer_Asks_Puts_The_Question_Away(CancellationToken ct)
    {
        await ComputerSignedInAsync(ct);
        var phone = await SignedInPhoneAsync(ct);
        await ScanAsync(phone, ct);
        await AskedAsync(phone);
        phone.Pairing.Stop();
        await phone.Pairing.Running;

        await Until(() => _computer.State.Stage == ComputerPairingStage.Failed, "put away");
        await Assert.That((_computer.State.Question, _computer.State.Problem, _pairs.Paired.Count, _account.Email)).IsEqualTo((null, "Pairing stopped. Try again.", 0, Sam));
    }

    [Test]
    public async Task Keeping_The_Account_Once_The_Phone_Has_Stopped_Pairs_Nothing_And_An_Older_Pairing_Stands(CancellationToken ct)
    {
        await ComputerSignedInAsync(ct);
        var phone = Phone(_phones);
        await PairAsync(phone, ct);
        var before = Convert.ToHexString(_pairs.Paired.Single().Key);
        phone.Finder.Computers.Clear();
        await phone.Account!.SignInAsync(Jo, "123456", ct);
        await phone.Backup.TellingSignIn;
        await ScanAsync(phone, ct);
        await AskedAsync(phone);
        phone.Pairing.Stop();
        // At once, before this computer has noticed that the phone has gone.
        _computer.Choose(PairingAccount.Keep);
        await Until(() => _computer.State.Stage == ComputerPairingStage.Failed, "stopped");
        await Assert.That((Convert.ToHexString(_pairs.Paired.Single().Key), Convert.ToHexString(phone.Pairs.Paired.Single().Key))).IsEqualTo((before, before));
    }

    [Test]
    public async Task Closed_Before_The_Question_Comes_Up_It_Is_Answered_No(CancellationToken ct)
    {
        await ComputerSignedInAsync(ct);
        var phone = await SignedInPhoneAsync(ct);
        // The phone is asked nothing of its account any more once it has said which it is on, so the closing falls between.
        _phones.Meanwhile = what => { if (what == "opens") _computer.Close(); };
        await ScanAsync(phone, ct);
        await phone.Pairing.Running;
        await Assert.That((phone.Pairing.State.Problem, _computer.State.Stage, _pairs.Paired.Count)).IsEqualTo(("Nothing was paired, as No was chosen on the computer.", ComputerPairingStage.Idle, 0));
    }

    [Test]
    [Arguments("switch", "paired", Jo, Jo)]
    [Arguments("keep", "paired", Sam, null)]
    [Arguments("no", "failed", Sam, null)]
    public async Task The_Page_Is_Given_The_Question_And_Answers_It(string choice, string stage, string account, string? signedInAs, CancellationToken ct)
    {
        _computers.Plan = Yearly;
        await ComputerSignedInAsync(ct);
        var phone = await SignedInPhoneAsync(ct);
        var page = new PairingApi(new TestApi(s => s.AddSingleton(_computer)));
        var onPhone = new PairingApi(new TestApi(s => s.AddSingleton(phone.Pairing)));
        await ScanAsync(phone, ct);
        await AskedAsync(phone);

        var asked = (await page.StateAsync(Http.Get("pairing/state").FromClient(), ct)).Json();
        var question = asked.GetProperty("question");
        await Assert.That((asked.GetProperty("stage").GetString(), question.GetProperty("computer").GetString(), question.GetProperty("phone").GetString(), question.GetProperty("losesPro").GetBoolean()))
            .IsEqualTo(("choosing", Sam, Jo, true));
        foreach (var body in new[] { "not json", "{\"choice\":\"maybe\"}" })
        {
            var refused = await page.AccountAsync(Http.Post("pairing/account", body).FromClient(), ct);
            await Assert.That((refused.StatusCode, refused.Text())).IsEqualTo((HttpStatusCode.BadRequest, "Choose which account this computer uses."));
        }
        await Assert.That((await onPhone.AccountAsync(Http.Post("pairing/account", "{\"choice\":\"no\"}").FromClient(), ct)).StatusCode).IsEqualTo(HttpStatusCode.NotFound);

        await Assert.That((await page.AccountAsync(Http.Post("pairing/account", $"{{\"choice\":\"{choice}\"}}").FromClient(), ct)).StatusCode).IsEqualTo(HttpStatusCode.OK);
        await phone.Pairing.Running;
        await Until(() => _computer.State.Stage is ComputerPairingStage.Paired or ComputerPairingStage.Failed, "answered");
        foreach (var side in new[] { page, onPhone })
        {
            var state = (await side.StateAsync(Http.Get("pairing/state").FromClient(), ct)).Json();
            await Assert.That((state.GetProperty("stage").GetString(), state.GetProperty("signedInAs").GetString())).IsEqualTo((stage, signedInAs));
        }
        await Assert.That(_account.Email).IsEqualTo(account);
    }

    [Test]
    public async Task By_The_Code_Typed_It_Goes_The_Same_Way(CancellationToken ct)
    {
        await ComputerSignedInAsync(ct);
        var phone = await SignedInPhoneAsync(ct);
        phone.Pairing.EnterCode((await _computer.OpenAsync(ct)).Code!);
        await Until(() => _computer.State.Stage == ComputerPairingStage.Comparing && phone.Pairing.State.Stage == PhonePairingStage.Comparing, "comparing");
        _computer.Confirm(true);
        phone.Pairing.Confirm(true);
        await AskedAsync(phone);
        await Assert.That(_computer.State.Check).IsNull();
        _computer.Choose(PairingAccount.Switch);
        await phone.Pairing.Running;
        await Assert.That((phone.Pairing.State.Stage, _account.Email)).IsEqualTo((PhonePairingStage.Paired, Jo));
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task The_Person_Signing_In_On_The_Computer_While_The_Phone_Fetches_A_Pass_Stands(bool pairing, CancellationToken ct)
    {
        var phone = pairing ? await SignedInPhoneAsync(ct) : Phone(_phones);
        if (!pairing) await PairAsync(phone, ct);
        // In the middle of the phone's asking for the pass; the computer's own servers answer at once.
        _phones.Meanwhile = what => { if (what == "computer pass" && _account.Email is null) ComputerSignedInAsync(CancellationToken.None).Wait(CancellationToken.None); };
        if (pairing) await PairAsync(phone, ct);
        else
        {
            await phone.Account!.SignInAsync(Jo, "123456", ct);
            await phone.Backup.TellingSignIn;
        }
        await Assert.That((_account.Email, _account.SignedInBy, _computers.Asked.Contains("sign out"))).IsEqualTo((Sam, null, false));
        // Signed out again on purpose, no backup signs it in.
        _phones.Meanwhile = _ => { };
        await _account.SignOutAsync(ct);
        await BackUpAsync(phone, ct);
        await Assert.That(_account.Email).IsNull();
    }

    [Test]
    public async Task A_Second_Phone_That_Brings_The_Question_Takes_The_Place_Of_The_First_Which_Is_Told_No(CancellationToken ct)
    {
        await ComputerSignedInAsync(ct);
        var (first, second) = (await SignedInPhoneAsync(ct), await SignedInPhoneAsync(ct, 'b'));
        var code = (await _computer.OpenAsync(ct)).Link;
        (first.Scanner.Sees, second.Scanner.Sees) = (code, code);
        await first.Pairing.ScanAsync(ct);
        await AskedAsync(first);
        await second.Pairing.ScanAsync(ct);
        await first.Pairing.Running;
        await Assert.That(first.Pairing.State.Stage).IsEqualTo(PhonePairingStage.Failed);
        await AskedAsync(second);
        _computer.Choose(PairingAccount.Keep);
        await second.Pairing.Running;
        await Until(() => _computer.State.Stage == ComputerPairingStage.Paired, "paired");
        await Assert.That(_pairs.Paired.Single().Id).IsEqualTo(second.Id);
    }

    [Test]
    public async Task Closed_While_The_Computer_Is_Signed_In_The_Window_Opened_Next_Says_Nothing_Of_It(CancellationToken ct)
    {
        var phone = await SignedInPhoneAsync(ct);
        _phones.Meanwhile = what => { if (what == "computer pass") _computer.Close(); };
        await ScanAsync(phone, ct);
        await phone.Pairing.Running;
        await Assert.That((phone.Pairing.State.Stage, _computer.State.Stage, _account.Email)).IsEqualTo((PhonePairingStage.Paired, ComputerPairingStage.Idle, Jo));
    }

    // ---- with no internet

    [Test]
    [Arguments("computer pass")]
    [Arguments("add computer")]
    public async Task With_No_Internet_A_Computer_Signed_Out_Pairs_And_Is_Signed_In_At_The_Next_Backup(string fails, CancellationToken ct)
    {
        var phone = await SignedInPhoneAsync(ct);
        (_phones.Fails, _computers.Fails) = (fails, fails);
        await PairAsync(phone, ct);
        await Assert.That((_account.Email, _computer.State.SignedInAs, phone.Pairing.State.SignedInAs)).IsEqualTo((null, null, null));

        (_phones.Fails, _computers.Fails) = ("", "");
        await BackUpAsync(phone, ct);
        await Assert.That((_account.Email, _account.SignedInBy)).IsEqualTo((Jo, phone.Id));
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task With_No_Internet_And_An_Account_Not_Known_Yet_Nothing_Is_Paired(bool onThePhone, CancellationToken ct)
    {
        await ComputerSignedInAsync(ct);
        var phone = await SignedInPhoneAsync(ct);
        (onThePhone ? _phones : _computers).Fails = "opens";
        await ScanAsync(phone, ct);
        await phone.Pairing.Running;
        await Assert.That((phone.Pairing.State.Problem, _pairs.Paired.Count, _account.Email))
            .IsEqualTo(("Trovolve could not tell whether both are on the same account, so nothing was paired. Check the internet connection on both, then try again.", 0, Sam));
    }

    [Test]
    public async Task A_Phone_Whose_Account_Is_Not_Known_Yet_Signs_The_Computer_In_All_The_Same(CancellationToken ct)
    {
        var phone = await SignedInPhoneAsync(ct);
        _phones.Fails = "opens";
        await PairAsync(phone, ct);
        await Assert.That((_account.Email, (await _pairs.GetAsync(phone.Id, ct))!.Account)).IsEqualTo((Jo, null));
        // Which account both are on is noted once it is known.
        await BackUpAsync(phone, ct);
        await Assert.That((await _pairs.GetAsync(phone.Id, ct))!.Account).IsNull();
        _phones.Fails = "";
        // The account is asked for again a minute after it could not be.
        _clock.Now = TestClock.Day.AddMinutes(2);
        await BackUpAsync(phone, ct);
        await Assert.That((await _pairs.GetAsync(phone.Id, ct))!.Account).IsEqualTo("account-jo");
        // Not known for want of a connection, it stays noted.
        _phones.Fails = "opens";
        await phone.Account!.SignInAsync(Jo, "123456", ct);
        await phone.Backup.TellingSignIn;
        await Assert.That((await _pairs.GetAsync(phone.Id, ct))!.Account).IsEqualTo("account-jo");
    }

    [Test]
    public async Task A_Paired_Phone_Whose_Account_Is_Not_Known_Signs_In_A_Computer_Waiting_For_Any_Account_But_Not_One_Waiting_For_A_Certain_One(CancellationToken ct)
    {
        var first = Phone(_phones);
        await PairAsync(first, ct);
        _phones.Fails = "opens";
        await first.Account!.SignInAsync(Jo, "123456", ct);
        await first.Backup.TellingSignIn;
        await Assert.That((_account.Email, (await _pairs.GetAsync(first.Id, ct))!.Account)).IsEqualTo((Jo, null));

        _phones.Fails = "";
        _clock.Now = TestClock.Day.AddMinutes(2);
        var second = await SignedInPhoneAsync(ct, 'b');
        await PairAsync(second, ct);
        await _backups.ForgetAsync(first.Id, ct);
        _phones.Fails = "opens";
        await second.Account!.SignOutAsync(ct);
        await second.Account.SignInAsync(Jo, "123456", ct);
        await second.Backup.TellingSignIn;
        await Assert.That((_account.Email, _account.SignedInBy)).IsEqualTo((null, null));
    }

    // ---- what another device says that makes no sense

    // The two ends of a pairing, for a test that speaks for one of them.
    private static async Task<(SecureChannel Phone, SecureChannel Computer)> ChannelsAsync(CancellationToken ct)
    {
        var (near, far) = await Loopback.PairAsync(ct);
        static Task<bool> Yes(string check, Device other, CancellationToken stop) => Task.FromResult(true);
        var phone = Pairing.PhoneAsync(near, new Device("phone", "iPhone"), new MemoryPairs("phone"), Yes, null, ct);
        var computer = Pairing.ComputerAsync(far, new Device(ComputerId, "Studio iMac"), new MemoryPairs(ComputerId), Yes, null, true, ct);
        return ((await phone).Channel, (await computer).Channel);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task A_Phone_With_No_Account_Has_No_Pass_To_Give_Whatever_The_Computer_Asks_Or_Says(bool accounts, CancellationToken ct)
    {
        var (near, far) = await ChannelsAsync(ct);
        using (near) using (far)
        {
            var (_, mine) = Handover(accounts ? new AccountSignIn(_phones, new MemoryAccountSecrets(), _pairs, new AccountDeviceKind("phone", "iPhone"), TestPlans.Terms(), NullLogger<AccountSignIn>.Instance) : null, _pairs);
            var telling = mine.TellAsync(near, null, ct, "met");
            await Assert.That((bool)(await far.ReceiveAsync(ct, "account"))["signedIn"]!).IsFalse();
            await far.SendAsync(new JsonObject { ["t"] = "asking" }, ct);
            await far.SendAsync(new JsonObject { ["t"] = "pass" }, ct);
            await Assert.That((await far.ReceiveAsync(ct, "pass"))["pass"]).IsNull();
            await far.SendAsync(new JsonObject { ["t"] = "met" }, ct);
            await telling;
            await Assert.That((mine.Email, _phones.Devices.Count)).IsEqualTo((null, 0));
        }
    }

    [Test]
    [Arguments("""{"signedIn":"yes","id":"account-jo","email":"jo@example.com"}""")]
    [Arguments("""{"signedIn":{},"id":"account-jo","email":"jo@example.com"}""")]
    [Arguments("""{"signedIn":true,"id":{},"email":"jo@example.com"}""")]
    [Arguments("""{"signedIn":true,"id":5,"email":"jo@example.com"}""")]
    [Arguments("""{"signedIn":true,"id":"account-jo"}""")]
    public async Task A_Phone_That_Says_No_Account_Clearly_Changes_Nothing_On_A_Computer_Signed_In(string said, CancellationToken ct)
    {
        await ComputerSignedInAsync(ct);
        await PairAsync(Phone(_phones), ct);
        var (near, far) = await ChannelsAsync(ct);
        using (near) using (far)
        {
            var (_, accounts) = Handover(_account, _pairs);
            await accounts.MeetAsync(far, new Device(_all[0].Id, "iPhone"), (JsonObject)JsonNode.Parse(said)!, ct);
        }
        await Assert.That((_account.Email, _pairs.Paired.Single().Account)).IsEqualTo((Sam, null));
    }

    [Test]
    [Arguments(null)]
    [Arguments("yes")]
    public async Task A_Computer_That_Does_Not_Say_It_Was_Signed_In_Is_Not_Said_To_Be(string? signedIn, CancellationToken ct)
    {
        var phone = await SignedInPhoneAsync(ct);
        var (near, far) = await Loopback.PairAsync(ct);
        phone.Finder.Computers.Clear();
        phone.Finder.Computers.Add(new FoundComputer(ComputerId, "Studio iMac", _ => Task.FromResult(near)));
        phone.Pairing.EnterCode("482913");
        var linked = await Pairing.ComputerAsync(far, new Device(ComputerId, "Studio iMac"), new MemoryPairs(ComputerId), (_, _, _) => { _ = ConfirmAsync(); return Task.FromResult(true); },
            new PairingInvitation("482913", new byte[32]), true, ct);
        async Task ConfirmAsync()
        {
            await Until(() => phone.Pairing.State.Stage == PhonePairingStage.Comparing, "comparing");
            phone.Pairing.Confirm(true);
        }
        using var channel = linked.Channel;
        await channel.ReceiveAsync(ct, "account");
        await channel.SendAsync(new JsonObject { ["t"] = "paired", ["folder"] = "Pictures", ["signedIn"] = signedIn }, ct);
        await phone.Pairing.Running;
        await Assert.That((phone.Pairing.State.Stage, phone.Pairing.State.SignedInAs)).IsEqualTo((PhonePairingStage.Paired, null));
    }

    // ---- after pairing

    [Test]
    public async Task Signing_In_On_A_Paired_Phone_Signs_The_Computer_In_At_Once(CancellationToken ct)
    {
        var phone = Phone(_phones);
        await PairAsync(phone, ct);
        await phone.Account!.SignInAsync(Jo, "123456", ct);
        await Assert.That(await phone.Backup.TellingSignIn).IsTrue();
        await Assert.That((_account.Email, _account.SignedInBy)).IsEqualTo((Jo, phone.Id));
    }

    [Test]
    public async Task A_Computer_Not_Reached_Then_Is_Signed_In_At_The_Next_Backup_Even_A_Paused_One(CancellationToken ct)
    {
        var phone = Phone(_phones);
        await PairAsync(phone, ct);
        var found = phone.Finder.Computers.ToList();
        phone.Finder.Computers.Clear();
        await phone.Account!.SignInAsync(Jo, "123456", ct);
        await Assert.That((await phone.Backup.TellingSignIn, _account.Email)).IsEqualTo((false, null));

        phone.Finder.Computers.AddRange(found);
        await _backups.PauseAsync(phone.Id, true, ct);
        await phone.Backup.StartAsync(null, ct);
        await phone.Backup.Running;
        await Assert.That(_account.Email).IsEqualTo(Jo);
    }

    [Test]
    public async Task A_Computer_Signed_Out_On_Purpose_Or_On_Another_Account_Is_Left_Alone(CancellationToken ct)
    {
        var phone = await SignedInPhoneAsync(ct);
        await PairAsync(phone, ct);
        await _account.SignOutAsync(ct);
        await BackUpAsync(phone, ct);
        await phone.Account!.SignInAsync(Jo, "123456", ct);
        await phone.Backup.TellingSignIn;
        await Assert.That(_account.Email).IsNull();

        await ComputerSignedInAsync(ct);
        await BackUpAsync(phone, ct);
        await Assert.That((_account.Email, (await _pairs.GetAsync(phone.Id, ct))!.Account)).IsEqualTo((Sam, null));
    }

    [Test]
    public async Task Forgetting_The_Phone_That_Signed_The_Computer_In_Signs_It_Out_And_Another_On_The_Same_Account_Signs_It_In_Again(CancellationToken ct)
    {
        _phones.Plan = Yearly;
        var first = await SignedInPhoneAsync(ct);
        await PairAsync(first, ct);
        var second = await SignedInPhoneAsync(ct, 'b');
        await PairAsync(second, ct);
        var api = new BackupApi(new TestApi(s => s.AddSingleton(_backups)));
        var listed = (await api.PhonesAsync(Http.Get("backup/phones").FromClient(), ct)).Json().EnumerateArray().ToDictionary(p => p.GetProperty("id").GetString()!, p => p.GetProperty("signedIn").GetBoolean());
        await Assert.That((listed[first.Id], listed[second.Id])).IsEqualTo((true, false));

        // The other did not sign it in, so forgetting that one leaves it signed in.
        await _backups.ForgetAsync(first.Id, ct);
        await Assert.That((_account.Email, await _plan.CurrentAsync(ct))).IsEqualTo((null, Entitlement.Free));
        await Assert.That(_phones.Devices.Values.Any(d => d.Kind == "computer")).IsFalse();

        await BackUpAsync(second, ct);
        await Assert.That((_account.Email, _account.SignedInBy, (await _plan.CurrentAsync(ct)).Pro)).IsEqualTo((Jo, second.Id, true));
    }

    [Test]
    public async Task Each_Phone_On_The_Account_Signs_The_Computer_In_Again_However_Many_Were_Forgotten_Before_It(CancellationToken ct)
    {
        foreach (var id in "abc") await PairAsync(await SignedInPhoneAsync(ct, id), ct);
        await _backups.ForgetAsync(_all[0].Id, ct);
        await BackUpAsync(_all[1], ct);
        await _backups.ForgetAsync(_all[1].Id, ct);
        await Assert.That(_account.Email).IsNull();
        await BackUpAsync(_all[2], ct);
        await Assert.That((_account.Email, _account.SignedInBy)).IsEqualTo((Jo, _all[2].Id));
    }

    [Test]
    public async Task After_Such_A_Forgetting_A_Phone_Gone_To_Another_Account_Does_Not_Sign_The_Computer_In(CancellationToken ct)
    {
        var first = await SignedInPhoneAsync(ct);
        await PairAsync(first, ct);
        var second = await SignedInPhoneAsync(ct, 'b');
        await PairAsync(second, ct);
        await _backups.ForgetAsync(first.Id, ct);
        _phones.Who = (Jo, "account-other");
        await second.Account!.SignOutAsync(ct);
        await second.Account.SignInAsync(Jo, "123456", ct);
        await second.Backup.TellingSignIn;
        await Assert.That(_account.Email).IsNull();
    }

    [Test]
    public async Task Forgetting_A_Phone_Leaves_A_Sign_In_The_Person_Made_On_The_Computer(CancellationToken ct)
    {
        var phone = await SignedInPhoneAsync(ct);
        await PairAsync(phone, ct);
        // Signed in by hand since, to the same account: it is the person's own sign-in now.
        _computers.Who = (Jo, "account-jo");
        await _account.SignInAsync(Jo, "123456", ct);
        await _backups.ForgetAsync(phone.Id, ct);
        await Assert.That((_account.Email, _pairs.Paired.Count)).IsEqualTo((Jo, 0));
    }

    [Test]
    public async Task Forgetting_The_Computer_On_The_Phone_Signs_It_Out_Too_Once_It_Hears(CancellationToken ct)
    {
        var phone = await SignedInPhoneAsync(ct);
        await PairAsync(phone, ct);
        var (_, told) = await phone.Backup.ForgetComputerAsync(ct);
        await Assert.That((told, _account.Email, _pairs.Paired.Count)).IsEqualTo((true, null, 0));
    }

    [Test]
    public async Task A_Computer_That_Will_Not_Forget_Its_Sign_In_Forgets_No_Phone_And_Says_Why(CancellationToken ct)
    {
        var phone = await SignedInPhoneAsync(ct);
        await PairAsync(phone, ct);
        _secrets.Refuses = new IOException("The Keychain is locked.");
        var answer = await new BackupApi(new TestApi(s => s.AddSingleton(_backups))).ForgetPhoneAsync(Http.Post("backup/phones/x/forget").FromClient(), phone.Id, ct);
        await Assert.That((answer.StatusCode, _pairs.Paired.Count, _account.Email)).IsEqualTo((HttpStatusCode.Conflict, 1, Jo));
    }

    [Test]
    public async Task A_Computer_That_Will_Not_Keep_A_Sign_In_Is_Paired_Without_It(CancellationToken ct)
    {
        _secrets.Refuses = new UnauthorizedAccessException("No.");
        var phone = await SignedInPhoneAsync(ct);
        await PairAsync(phone, ct);
        await Assert.That((_account.Email, phone.Pairing.State.SignedInAs)).IsEqualTo((null, null));
    }

    [Test]
    public async Task A_Pass_Works_Once_And_Another_Account_Has_None(CancellationToken ct)
    {
        var phone = await SignedInPhoneAsync(ct);
        var pass = await phone.Account!.ComputerPassAsync(ct);
        await Assert.That(await _account.SignInByPhoneAsync(pass!, phone.Id, null, null, ct)).IsEqualTo(Jo);
        await _account.SignOutAsync(ct);
        await Assert.That(await _account.SignInByPhoneAsync(pass!, phone.Id, null, null, ct)).IsNull();
        await Assert.That(await Phone(_phones, 'b').Account!.ComputerPassAsync(ct)).IsNull();
    }

    // ---- two phones of one name

    [Test]
    public async Task Phones_Of_One_Name_Each_Have_A_Folder_Of_Their_Own_One_Forgotten_And_Paired_Again_Its_Old_One(CancellationToken ct)
    {
        foreach (var id in "abc") await PairAsync(Phone(_phones, id), ct);
        async Task<string[]> Folders() => [.. (await _kept.PhonesAsync(ct)).OrderBy(p => p.Id, StringComparer.Ordinal).Select(p => Path.GetFileName(p.Folder))];
        await Assert.That(await Folders()).IsEquivalentTo(["iPhone", "iPhone 2", "iPhone 3"], CollectionOrdering.Matching);

        await _backups.ForgetAsync(_all[0].Id, ct);
        await PairAsync(Phone(_phones, 'd'), ct);
        await PairAsync(_all[0], ct);
        await Assert.That(await Folders()).IsEquivalentTo(["iPhone", "iPhone 2", "iPhone 3", "iPhone 4"], CollectionOrdering.Matching);
    }
}
