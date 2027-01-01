using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Trovolve.Api;
using Trovolve.Api.About;
using Trovolve.Api.Hosting;
using Trovolve.Application.Accounts;
using Trovolve.Application.Plans;
using Trovolve.Desktop.Imaging;
using Trovolve.Domain.Configuration;
using Trovolve.Domain.Services;
using Trovolve.Infrastructure.Library;
using Trovolve.Infrastructure.Transfer;

namespace Trovolve.Tests.Application;

/// <summary>
/// The person's account on a phone: Google and Apple on the phone's own sign-in page, an account that has no room for one
/// more phone or tablet, and what each phone's app is put together with.
/// </summary>
public sealed class AccountOnAPhoneTests : IDisposable
{
    private const string Self = "0123456789abcdef0123456789abcdef";
    private const string SelfDashed = "01234567-89ab-cdef-0123-456789abcdef";

    private readonly DirectoryInfo _data = Directory.CreateTempSubdirectory("trovolve-phone-account-");
    private readonly FakeAccountServer _server = new();
    private readonly MemoryAccountSecrets _secrets = new();
    private readonly FakeWebSignIn _sheet = new();
    private readonly ListLogger<AccountSignIn> _log = new();
    private readonly TermsAcceptance _terms = TestPlans.Terms();

    /// <inheritdoc />
    public void Dispose() => TestFiles.Remove(_data);

    /// <summary>The account as the phone's app just started has it.</summary>
    private AccountSignIn Started(IWebSignIn? sheet = null, string self = Self) => new(_server, _secrets, new MemoryPairs(self), new AccountDeviceKind("phone", "iPhone"), _terms, _log, sheet ?? _sheet);

    /// <summary>Our server's page handing the phone back to the app, with an answer that opens the account.</summary>
    private void Answers() => _sheet.Back = _ => new Uri($"com.lostcreekforge.trovolve.auth:/account?ticket={_server.Ticket}&neon_auth_session_verifier=answer");

    /// <summary>The account signed in on as many phones and tablets as it may be, and a computer.</summary>
    private void Fill()
    {
        foreach (var (id, kind) in new[] { ("a", "phone"), ("b", "tablet"), ("c", "phone"), ("pc", "computer") })
            _server.Devices[$"key of {id}"] = new AccountDevice(id, kind, $"Jo's {id}", TestClock.Day);
    }

    /// <summary>A sign-in page left open until it is put away.</summary>
    private sealed class OpenSheet : IWebSignIn
    {
        /// <summary>How many were put away.</summary>
        public int PutAway { get; private set; }

        /// <inheritdoc />
        public async Task<Uri> SignInAsync(Uri start, string callbackScheme, CancellationToken ct)
        {
            try { await Task.Delay(Timeout.Infinite, ct); }
            finally { PutAway++; }
            return start;
        }
    }

    /// <summary>A phone that cannot open the page.</summary>
    private sealed class NoSheet : IWebSignIn
    {
        /// <inheritdoc />
        public Task<Uri> SignInAsync(Uri start, string callbackScheme, CancellationToken ct) => throw new IOException("No browser.");
    }

    [Test]
    public async Task Signing_In_Tells_The_Account_The_Day_The_Terms_Were_Accepted(CancellationToken ct)
    {
        await Started().SignInAsync("jo@example.com", "123456", ct);
        await Assert.That(_server.TermsAccepted).IsNull();
        await _terms.HeardAsync(new DateOnly(2026, 11, 23), ct);
        await Started().SignInAsync("jo@example.com", "123456", ct);
        await Assert.That(_server.TermsAccepted).IsEqualTo(new DateOnly(2026, 11, 23));
    }

    [Test]
    public async Task Google_Signs_The_Phone_In_On_Its_Own_Page_Which_Comes_Back_To_The_App(CancellationToken ct)
    {
        Answers();
        var account = Started();
        // The page of the app is not sent anywhere: the phone opens the sign-in page itself.
        await Assert.That(await account.StartBrowserAsync(AccountProvider.Google, 0, ct)).IsEqualTo(new BrowserSignInState(BrowserStage.Waiting));
        await account.Travelling;
        await Assert.That((account.Email, account.Browser)).IsEqualTo(("jo@example.com", new BrowserSignInState(BrowserStage.Done)));
        await Assert.That(_sheet.Opened.Single()).IsEqualTo((new Uri("https://sign-in.example/Google"), "com.lostcreekforge.trovolve.auth"));
        await Assert.That(_server.Asked[0]).IsEqualTo("browser to Google back to the app");
        await Assert.That(_server.Devices.Values.Single().Kind).IsEqualTo("phone");
    }

    [Test]
    public async Task Another_Sign_In_Is_Connected_On_The_Phones_Own_Page(CancellationToken ct)
    {
        Answers();
        var account = Started();
        await account.SignInAsync("jo@example.com", "123456", ct);
        _server.BrowserOpens = "jo.other@example.com";
        await account.StartConnectingAsync(AccountProvider.Apple, 0, ct);
        await account.Travelling;
        await Assert.That((account.Email, account.Browser.Stage, _server.Connected.Single())).IsEqualTo(("jo@example.com", BrowserStage.Done, "jo.other@example.com"));
    }

    [Test]
    public async Task Closing_The_Page_Signs_Nothing_In_And_Is_No_Failure(CancellationToken ct)
    {
        var account = Started();
        await account.StartBrowserAsync(AccountProvider.Apple, 0, ct);
        await account.Travelling;
        await Assert.That((account.Email, account.Browser)).IsEqualTo((null, new BrowserSignInState(BrowserStage.Closed)));
        await Assert.That(_log.Lines).IsEmpty();
    }

    [Test]
    public async Task Giving_Up_Or_Beginning_Another_Puts_The_Page_Away(CancellationToken ct)
    {
        var sheet = new OpenSheet();
        var account = Started(sheet);
        await account.StartBrowserAsync(AccountProvider.Google, 0, ct);
        var first = account.Travelling;
        await account.StartBrowserAsync(AccountProvider.Apple, 0, ct);
        await first;
        // The first one's end says nothing of the second.
        await Assert.That((sheet.PutAway, account.Browser.Stage)).IsEqualTo((1, BrowserStage.Waiting));
        account.CancelBrowser();
        await account.Travelling;
        await Assert.That((sheet.PutAway, account.Browser.Stage)).IsEqualTo((2, BrowserStage.Failed));
    }

    [Test]
    public async Task A_Page_That_Cannot_Be_Opened_Or_Brings_Back_Something_Else_Says_So(CancellationToken ct)
    {
        var account = Started(new NoSheet());
        await account.StartBrowserAsync(AccountProvider.Google, 0, ct);
        await account.Travelling;
        await Assert.That(account.Browser).IsEqualTo(new BrowserSignInState(BrowserStage.Failed, Problem: "The page to sign in with Google could not be opened. Try again, or sign in another way."));
        await Assert.That(_log.Lines.Single().Error).IsTypeOf<IOException>();

        // Another sign-in's ticket, and Google's own no.
        foreach (var (query, words) in new[] { ("ticket=old&neon_auth_session_verifier=answer", "That sign-in is over. Try again."), ("ticket={0}&error=access_denied", "Google did not sign you in. Try again, or sign in another way.") })
        {
            _sheet.Back = _ => new Uri("com.lostcreekforge.trovolve.auth:/account?" + query.Replace("{0}", _server.Ticket));
            account = Started();
            await account.StartBrowserAsync(AccountProvider.Google, 0, ct);
            await account.Travelling;
            await Assert.That((account.Email, account.Browser)).IsEqualTo((null, new BrowserSignInState(BrowserStage.Failed, Problem: words)));
        }
    }

    [Test]
    public async Task With_No_Room_The_Person_Chooses_Which_Phone_Or_Tablet_Is_Signed_Out(CancellationToken ct)
    {
        Fill();
        var account = Started();
        await Assert.That(account.Full).IsNull();
        await account.SignInAsync("jo@example.com", "123456", ct);
        await Assert.That((account.Email, _secrets.Kept)).IsEqualTo((null, null));
        await Assert.That(account.Full!.Select(d => d.Id)).IsEquivalentTo(["a", "b", "c"]);

        await account.MakeRoomAsync("b", ct);
        await Assert.That((account.Email, account.Full)).IsEqualTo(("jo@example.com", null));
        await Assert.That(_server.Devices.Values.Select(d => d.Id)).IsEquivalentTo(["a", "c", "pc", SelfDashed]);
        await Assert.That((await Assert.ThrowsAsync<AccountException>(() => account.MakeRoomAsync("a", ct)))!.Message).IsEqualTo("That sign-in is over. Try again.");
    }

    [Test]
    public async Task With_No_Room_Leaving_Changes_Nothing_And_Ends_The_Session(CancellationToken ct)
    {
        Fill();
        var account = Started();
        await account.SignInAsync("jo@example.com", "123456", ct);
        await account.LeaveFullAsync(ct);
        await Assert.That((account.Email, account.Full, _server.Devices.Count, _server.Sessions.Count)).IsEqualTo((null, null, 4, 0));
        // Left once, there is nothing more to leave.
        _server.Asked.Clear();
        await account.LeaveFullAsync(ct);
        await Assert.That(_server.Asked).IsEmpty();
    }

    [Test]
    public async Task Room_Taken_By_Another_Phone_Meanwhile_Is_Asked_For_Again(CancellationToken ct)
    {
        Fill();
        var account = Started();
        await account.SignInAsync("jo@example.com", "123456", ct);
        _server.Meanwhile = what => { if (what == "add device") _server.Devices["key of d"] = new AccountDevice("d", "phone", "Jo's d", TestClock.Day); };
        await account.MakeRoomAsync("a", ct);
        await Assert.That(account.Email).IsNull();
        await Assert.That(account.Full!.Select(d => d.Id)).IsEquivalentTo(["b", "c", "d"]);
    }

    [Test]
    [Arguments("session")]
    [Arguments("stale")]
    public async Task Too_Long_Choosing_Asks_To_Sign_In_Again(string gone, CancellationToken ct)
    {
        Fill();
        var account = Started();
        await account.SignInAsync("jo@example.com", "123456", ct);
        if (gone == "session") _server.Sessions.Clear();
        else _server.Stale = true;
        await Assert.That((await Assert.ThrowsAsync<AccountException>(() => account.MakeRoomAsync("a", ct)))!.Message).IsEqualTo("Trovolve could not finish signing in. Sign in again.");
        await Assert.That((account.Full, account.Email, _server.Devices.Count)).IsEqualTo((null, null, 4));
    }

    [Test]
    public async Task Out_Of_Reach_While_Choosing_The_Choice_Stays(CancellationToken ct)
    {
        Fill();
        var account = Started();
        await account.SignInAsync("jo@example.com", "123456", ct);
        _server.Fails = "remove";
        await Assert.ThrowsAsync<AccountException>(() => account.MakeRoomAsync("a", ct));
        await Assert.That(account.Full!.Count).IsEqualTo(3);
        _server.Fails = string.Empty;
        await account.MakeRoomAsync("a", ct);
        await Assert.That(account.Email).IsEqualTo("jo@example.com");
    }

    [Test]
    public async Task Signed_Out_From_Another_Device_And_Its_Place_Taken_The_Old_Sign_In_Is_Forgotten(CancellationToken ct)
    {
        var account = Started();
        await account.SignInAsync("jo@example.com", "123456", ct);
        _server.Devices.Clear();
        Fill();
        await account.SignInAsync("jo@example.com", "123456", ct);
        await Assert.That((account.Email, _secrets.Kept, account.Full!.Count)).IsEqualTo((null, null, 3));
    }

    [Test]
    public async Task Installed_Again_With_Its_Sign_In_Kept_By_The_Phone_It_Is_The_Same_Device_As_Before(CancellationToken ct)
    {
        await Started().SignInAsync("jo@example.com", "123456", ct);
        // Trovolve's own data went with the app, and its id with it; the Keychain did not.
        var again = Started(self: "ffffffffffffffffffffffffffffffff");
        var listed = await again.DevicesAsync(ct);
        await Assert.That((listed.Self, listed.Devices.Single().Id)).IsEqualTo((SelfDashed, SelfDashed));
        await again.SignInAsync("jo@example.com", "123456", ct);
        await Assert.That(_server.Devices.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_Sign_In_Kept_Before_The_Id_Was_Written_Down_Still_Opens(CancellationToken ct)
    {
        _secrets.Kept = """{"Email":"jo@example.com","Key":"k","Session":"s"}""";
        _server.Devices["k"] = new AccountDevice(SelfDashed, "phone", "iPhone", TestClock.Day);
        _server.Sessions.Add("s");
        var account = Started();
        await Assert.That((account.Email, (await account.DevicesAsync(ct)).Self)).IsEqualTo(("jo@example.com", SelfDashed));
    }

    private string In(string folder) => Path.Combine(_data.FullName, folder);

    /// <summary>A phone's app as put together, with the account's servers in memory.</summary>
    private ServiceProvider Phone(string kind, PhoneAccount? account)
    {
        var device = new FakeDevice { Kind = kind };
        var s = new ServiceCollection();
        if (kind.StartsWith("Android", StringComparison.Ordinal))
            s.AddTrovolveAndroid(new FakeMediaStore(), new FakePhotoAccess(), MagickPictureDecoder.Analyzer, In("files"), In("cache"), new FakeAdvertiser(), new FakeAppStore(), new FakeCodeScanner(), new FakeComputerFinder(),
                device, new FakeNotifier(), new FakeShareSheet(), new FakeVaultKeys(), new FakeUnlocker(), new FakeWidgets(), new MemoryLocationSecrets(), _sheet, "Pixel 8", In("Phone"), new TcpTransferListener(0), account: account);
        else
            s.AddTrovolvePhone(new FakePhotoLibrary(), new FakePhotoAccess(), MagickPictureDecoder.Analyzer, In("Documents"), In("Caches"), new FakeAdvertiser(), new FakeAppStore(), new FakeCodeScanner(), new FakeComputerFinder(),
                device, new FakeNotifier(), new FakeShareSheet(), new FakeVaultKeys(), new FakeUnlocker(), new FakeWidgets(), new MemoryLocationSecrets(), _sheet, "iPhone", In("Photo Library"), new TcpTransferListener(0), account: account);
        s.AddTrovolveApi().AddSingleton(new ProgramInfo("iphone", "1.2.0.57", () => "notices")).AddStandInStores(pairs: new MemoryPairs(Self));
        if (account is { Servers.Ready: true }) s.AddSingleton<IAccountServer>(_server);
        return s.BuildServiceProvider();
    }

    private static async Task<string> AskAsync(ServiceProvider phone, string method, string address, CancellationToken ct, object? body = null)
    {
        var answer = await phone.GetRequiredService<TrovolveRoutes>().Router.AnswerAsync(method, new Uri("trovolve://app/api/" + address), [new("x-trovolve-client", "phone")],
            body is null ? null : JsonSerializer.SerializeToUtf8Bytes(body), ct);
        await Assert.That(answer.Status).IsEqualTo((int)HttpStatusCode.OK);
        return Encoding.UTF8.GetString(answer.Body);
    }

    [Test]
    [Arguments("iPhone", "phone")]
    [Arguments("iPad", "tablet")]
    [Arguments("Android phone", "phone")]
    [Arguments("Android tablet", "tablet")]
    public async Task Each_Phones_App_Signs_In_As_What_It_Is_And_Asks_The_Person_To_Make_Room(string kind, string listed, CancellationToken ct)
    {
        Fill();
        await using var phone = Phone(kind, new PhoneAccount(_secrets, new AccountOptions { AuthUrl = "https://auth.example", ServerUrl = "https://accounts.example" }));
        var full = await AskAsync(phone, "POST", "account/sign-in", ct, new { email = "jo@example.com", code = "123456" });
        await Assert.That(full).StartsWith("""{"available":true,"email":null,"full":[{"id":"a","kind":"phone","name":"Jo""");
        await Assert.That(await AskAsync(phone, "POST", "account/room/leave", ct)).IsEqualTo("""{"available":true,"email":null}""");

        Answers();
        await Assert.That(await AskAsync(phone, "POST", "account/browser/start", ct, new { provider = "google" })).IsEqualTo("""{"state":"waiting","url":null,"problem":null}""");
        await phone.GetRequiredService<AccountSignIn>().Travelling;
        await Assert.That(await AskAsync(phone, "GET", "account", ct)).Contains("\"full\":[");
        await Assert.That(await AskAsync(phone, "POST", "account/room", ct, new { id = "c" })).IsEqualTo("""{"available":true,"email":"jo@example.com"}""");
        await Assert.That(_server.Devices.Values.Single(d => d.Id is not ("a" or "b" or "pc")).Kind).IsEqualTo(listed);
    }

    [Test]
    public async Task An_App_Built_Without_The_Servers_Has_No_Account(CancellationToken ct)
    {
        foreach (var account in new[] { null, new PhoneAccount(_secrets, new AccountOptions()) })
        {
            await using var phone = Phone("iPhone", account);
            await Assert.That(await AskAsync(phone, "GET", "account", ct)).IsEqualTo("""{"available":false,"email":null}""");
        }
    }
}
