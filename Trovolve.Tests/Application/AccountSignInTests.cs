using Microsoft.Extensions.Logging;
using Trovolve.Application.Accounts;
using Trovolve.Domain.Services;

namespace Trovolve.Tests.Application;

/// <summary>The person's account on this device: signed in with an emailed code or a password, kept, listed, signed out and deleted.</summary>
public sealed class AccountSignInTests
{
    private const string Self = "0123456789abcdef0123456789abcdef";
    private const string SelfDashed = "01234567-89ab-cdef-0123-456789abcdef";

    private readonly FakeAccountServer _server = new();
    private readonly MemoryAccountSecrets _secrets = new();
    private readonly MemoryPairs _self = new(Self);
    private readonly ListLogger<AccountSignIn> _log = new();

    /// <summary>The account as a program just started has it.</summary>
    private AccountSignIn Started() => new(_server, _secrets, _self, new AccountDeviceKind("computer", "DESKTOP-1"), TestPlans.Terms(), _log);

    /// <summary>What the browser's address brings back.</summary>
    private static string Back(string? ticket, string? answer, string? refusal)
        => "?" + string.Join('&', new[] { ("ticket", ticket), ("neon_auth_session_verifier", answer), ("error", refusal) }.Where(p => p.Item2 is not null).Select(p => $"{p.Item1}={Uri.EscapeDataString(p.Item2!)}"));

    private async Task<AccountSignIn> SignedInAsync(CancellationToken ct)
    {
        var account = Started();
        await account.SignInAsync("Jo@Example.com", "123456", ct);
        return account;
    }

    [Test]
    public async Task A_Code_Signs_This_Device_In_Under_Its_Own_Id_And_Name_And_It_Stays_So_After_A_Restart(CancellationToken ct)
    {
        var account = Started();
        await Assert.That((account.Available, account.Email)).IsEqualTo((true, null));
        await account.SendCodeAsync("  Jo@Example.com ", ct);
        // Typed as the email shows it, with a space.
        await account.SignInAsync(" Jo@Example.com", "123 456", ct);

        await Assert.That(account.Email).IsEqualTo("jo@example.com");
        await Assert.That(_server.Asked).IsEquivalentTo(["code to Jo@Example.com", "sign in", "pass", "add device"], CollectionOrdering.Matching);
        await Assert.That(_server.Devices.Values.Single()).IsEqualTo(new AccountDevice(SelfDashed, "computer", "DESKTOP-1", TestClock.Day));

        var again = Started();
        await Assert.That((again.Email, again.Email)).IsEqualTo(("jo@example.com", "jo@example.com"));
        // Asked of the system once a run, and never written to the log.
        await Assert.That(_secrets.Reads).IsEqualTo(2);
        await Assert.That(_log.Lines.Any(l => l.ToString()!.Contains("example.com", StringComparison.OrdinalIgnoreCase))).IsFalse();
    }

    [Test]
    public async Task The_Name_The_Person_Gave_The_Computer_Is_The_One_Listed(CancellationToken ct)
    {
        await _self.SaveSelfNameAsync("Study PC", ct);
        var found = await (await SignedInAsync(ct)).DevicesAsync(ct);
        await Assert.That((found.Answer, found.Self, found.Devices.Single().Name)).IsEqualTo((AccountAnswer.Done, SelfDashed, "Study PC"));
    }

    [Test]
    [Arguments("")]
    [Arguments("jo")]
    [Arguments("@example.com")]
    [Arguments("jo@example")]
    [Arguments("jo@example.")]
    [Arguments("jo@a@example.com")]
    [Arguments("jo smith@example.com")]
    public async Task What_Cannot_Be_An_Address_Is_Sent_To_No_Server(string email, CancellationToken ct)
    {
        var refused = await Assert.ThrowsAsync<AccountException>(() => Started().SendCodeAsync(email, ct));
        await Assert.That(refused!.Message).IsEqualTo("Type a whole email address, such as name@example.com.");
        await Assert.ThrowsAsync<AccountException>(() => Started().SignInAsync(email, "123456", ct));
        await Assert.That(_server.Asked).IsEmpty();
    }

    [Test]
    public async Task A_Code_Too_Short_Is_Not_Tried_And_A_Wrong_One_Signs_Nothing_In(CancellationToken ct)
    {
        var account = Started();
        var refused = await Assert.ThrowsAsync<AccountException>(() => account.SignInAsync("jo@example.com", "12345", ct));
        await Assert.That(refused!.Message).IsEqualTo("Type the 6 digits of the code in the email.");
        await Assert.That(_server.Asked).IsEmpty();
        var wrong = await Assert.ThrowsAsync<AccountException>(() => account.SignInAsync("jo@example.com", "654321", ct));
        await Assert.That((wrong!.Message, account.Email, _secrets.Kept)).IsEqualTo(("Not the code.", null, null));
    }

    [Test]
    public async Task Signed_In_Already_It_Signs_In_Again_To_The_Same_Account_Only(CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        var refused = await Assert.ThrowsAsync<AccountException>(() => account.SignInAsync("sam@example.com", "123456", ct));
        await Assert.That(refused!.Message).IsEqualTo("Sign out first, then sign in with another email address.");
        await account.SignInAsync("JO@example.com", "123456", ct);
        await Assert.That((await account.DevicesAsync(ct)).Devices.Count).IsEqualTo(1);
    }

    [Test]
    [Arguments("add device")]
    [Arguments("pass")]
    public async Task A_Right_Code_That_Could_Not_Be_Finished_Says_To_Ask_For_Another(string fails, CancellationToken ct)
    {
        _server.Fails = fails;
        var account = Started();
        var stopped = await Assert.ThrowsAsync<AccountException>(() => account.SignInAsync("jo@example.com", "123456", ct));
        await Assert.That(stopped!.Message).IsEqualTo("The code was right, but Trovolve could not finish signing in. Ask for another code and try again.");
        await Assert.That(account.Email).IsNull();
    }

    [Test]
    public async Task A_Session_That_Gives_No_Pass_Or_A_System_That_Will_Not_Keep_The_Sign_In_Leaves_It_Signed_Out(CancellationToken ct)
    {
        _server.Meanwhile = what => { if (what == "pass") _server.Sessions.Clear(); };
        await Assert.ThrowsAsync<AccountException>(() => Started().SignInAsync("jo@example.com", "123456", ct));
        _server.Meanwhile = _ => { };
        foreach (var refusal in new Exception[] { new IOException("Full."), new UnauthorizedAccessException("No.") })
        {
            _secrets.Refuses = refusal;
            var account = Started();
            await Assert.ThrowsAsync<AccountException>(() => account.SignInAsync("jo@example.com", "123456", ct));
            await Assert.That(account.Email).IsNull();
        }
    }

    [Test]
    public async Task Once_The_Code_Is_Used_Signing_In_Is_Finished_Even_If_The_Page_Has_Gone(CancellationToken ct)
    {
        using var gone = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _server.Meanwhile = what => { if (what == "pass") gone.Cancel(); };
        var account = Started();
        await account.SignInAsync("jo@example.com", "123456", gone.Token);
        await Assert.That(account.Email).IsEqualTo("jo@example.com");
    }

    [Test]
    public async Task A_Password_Set_With_A_Code_Signs_This_Device_In_And_Every_Other_Out(CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        _server.Devices["phone"] = new AccountDevice("phone-id", "phone", "Jo's iPhone", TestClock.Day);
        await Assert.That((await account.DevicesAsync(ct)).Account!.HasPassword).IsFalse();
        _server.Asked.Clear();
        await account.SendPasswordCodeAsync(" jo@example.com ", ct);
        await account.SetPasswordAsync("jo@example.com", "123 456", " Eight ch 1! ", ct);
        await Assert.That(_server.Asked).IsEquivalentTo(["password code to jo@example.com", "set password", "sign in with password", "pass", "add device"], CollectionOrdering.Matching);
        // Kept exactly as typed, spaces and all.
        await Assert.That(_server.Password).IsEqualTo(" Eight ch 1! ");
        var found = await account.DevicesAsync(ct);
        await Assert.That((found.Answer, found.Account!.HasPassword, found.Devices.Single().Id)).IsEqualTo((AccountAnswer.Done, true, SelfDashed));

        await account.SignOutAsync(ct);
        await account.SignInWithPasswordAsync("Jo@example.com", " Eight ch 1! ", ct);
        await Assert.That(Started().Email).IsEqualTo("jo@example.com");
        // Its session over, the account's password is known all the same, as signing in again asks for it.
        _server.Sessions.Clear();
        found = await account.DevicesAsync(ct);
        await Assert.That((found.Answer, found.Account!.HasPassword)).IsEqualTo((AccountAnswer.SignInAgain, true));
        await Assert.That(_log.Lines.Any(l => l.ToString()!.Contains("Eight", StringComparison.Ordinal))).IsFalse();
    }

    [Test]
    [Arguments("12345", "Long enough 1!", "Type the 6 digits of the code in the email.")]
    [Arguments("123456", "Nine ch1!", "Use a password of at least 10 characters, with a capital letter, a number and a special character such as ! or ?.")]
    [Arguments("123456", "no capital 1!", "Use a password of at least 10 characters, with a capital letter, a number and a special character such as ! or ?.")]
    [Arguments("123456", "No Number !!", "Use a password of at least 10 characters, with a capital letter, a number and a special character such as ! or ?.")]
    [Arguments("123456", "No Special 11", "Use a password of at least 10 characters, with a capital letter, a number and a special character such as ! or ?.")]
    [Arguments("123456", "129", "Use a password of at most 128 characters.")]
    public async Task What_Cannot_Set_A_Password_Uses_No_Code(string code, string password, string words, CancellationToken ct)
    {
        var typed = password == "129" ? "A1!" + new string('x', 126) : password;
        var refused = await Assert.ThrowsAsync<AccountException>(() => Started().SetPasswordAsync("jo@example.com", code, typed, ct));
        await Assert.That(refused!.Message).IsEqualTo(words);
        await Assert.That(_server.Asked).IsEmpty();
    }

    [Test]
    public async Task A_Password_Not_Typed_Is_Not_Tried_And_A_Wrong_One_Or_Another_Account_Signs_Nothing_In(CancellationToken ct)
    {
        var account = Started();
        await Assert.That((await Assert.ThrowsAsync<AccountException>(() => account.SignInWithPasswordAsync("jo@example.com", "", ct)))!.Message).IsEqualTo("Type your password.");
        await Assert.That(_server.Asked).IsEmpty();
        await Assert.That((await Assert.ThrowsAsync<AccountException>(() => account.SignInWithPasswordAsync("jo@example.com", "wrong", ct)))!.Message).IsEqualTo("Not the password.");
        account = await SignedInAsync(ct);
        _server.Asked.Clear();
        foreach (var other in new Func<Task>[] { () => account.SignInWithPasswordAsync("sam@example.com", "password", ct), () => account.SetPasswordAsync("sam@example.com", "123456", "Long enough 1!", ct) })
            await Assert.That((await Assert.ThrowsAsync<AccountException>(other))!.Message).IsEqualTo("Sign out first, then sign in with another email address.");
        // Asked only whether that address opens this account too.
        await Assert.That(_server.Asked).IsEquivalentTo(["opens", "opens"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("sign in with password")]
    [Arguments("add device")]
    public async Task A_Password_Set_But_Not_Signed_In_With_Says_So_And_Leaves_This_Device_Signed_Out(string fails, CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        _server.Fails = fails;
        var stopped = await Assert.ThrowsAsync<AccountException>(() => account.SetPasswordAsync("jo@example.com", "123456", "Long enough 1!", ct));
        await Assert.That(stopped!.Message).IsEqualTo("Your password was set, but Trovolve could not finish signing in. Sign in with your new password.");
        // Its key ended with the password: kept, it would say that another device had signed this one out.
        await Assert.That((account.Email, _secrets.Kept)).IsEqualTo((null, null));
        await Assert.That((await Assert.ThrowsAsync<AccountException>(() => { _server.Fails = "add device"; return account.SignInWithPasswordAsync("jo@example.com", "Long enough 1!", ct); }))!.Message)
            .IsEqualTo("The password was right, but Trovolve could not finish signing in. Try again.");
    }

    [Test]
    public async Task A_Wrong_Code_Sets_No_Password_And_Keeps_This_Device_Signed_In(CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        await Assert.ThrowsAsync<AccountException>(() => account.SetPasswordAsync("jo@example.com", "654321", "Long enough 1!", ct));
        await Assert.That((account.Email, _server.Password)).IsEqualTo(("jo@example.com", null));
    }

    [Test]
    public async Task Another_Device_Is_Removed_And_Those_Left_Are_Listed(CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        _server.Devices["phone"] = new AccountDevice("phone-id", "phone", "Jo's iPhone", TestClock.Day);
        await Assert.That((await account.DevicesAsync(ct)).Devices.Select(d => d.Name)).IsEquivalentTo(["DESKTOP-1", "Jo's iPhone"]);
        var left = await account.RemoveAsync("phone-id", ct);
        await Assert.That((left.Answer, left.Devices.Single().Name)).IsEqualTo((AccountAnswer.Done, "DESKTOP-1"));
    }

    [Test]
    public async Task A_Session_That_Has_Ended_Keeps_This_Device_Signed_In_But_Asks_To_Sign_In_Again(CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        _server.Devices["phone"] = new AccountDevice("phone-id", "phone", "Jo's iPhone", TestClock.Day);
        _server.Sessions.Clear();
        await Assert.That((await account.DevicesAsync(ct)).Answer).IsEqualTo(AccountAnswer.SignInAgain);
        await Assert.That((await account.RemoveAsync("phone-id", ct)).Answer).IsEqualTo(AccountAnswer.SignInAgain);
        await Assert.That(await account.DeleteAsync(ct)).IsEqualTo(new AccountDeleted(AccountAnswer.SignInAgain));
        await Assert.That((account.Email, _server.Devices.Count)).IsEqualTo(("jo@example.com", 2));
    }

    [Test]
    public async Task Signing_In_Again_Or_Out_Here_Is_Not_Being_Signed_Out_From_Another_Device(CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        _server.Devices.Clear();
        await account.DevicesAsync(ct);
        await account.SignInAsync("jo@example.com", "123456", ct);
        await Assert.That(account.EndedElsewhere).IsFalse();
        await account.SignOutAsync(ct);
        await Assert.That(account.EndedElsewhere).IsFalse();
    }

    [Test]
    public async Task The_Account_And_The_Pass_Are_Asked_For_At_The_Same_Time(CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        _server.Asked.Clear();
        _server.Fails = "opens";
        await Assert.ThrowsAsync<AccountException>(() => account.DevicesAsync(ct));
        // One after the other, no pass would have been asked for once the account had failed.
        await Assert.That(_server.Asked).IsEquivalentTo(["opens", "pass"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Removed_From_Another_Device_This_One_Forgets_Its_Sign_In_When_It_Next_Asks(CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        _server.Devices.Clear();
        await Assert.That((await account.DevicesAsync(ct)).Answer).IsEqualTo(AccountAnswer.SignedOut);
        await Assert.That((account.Email, _secrets.Kept)).IsEqualTo((null, null));
        // Said until the person has been told, or signs in again.
        await Assert.That(account.EndedElsewhere).IsTrue();
        account.EndingTold();
        await Assert.That(account.EndedElsewhere).IsFalse();
        // Signed out, no server is asked.
        _server.Asked.Clear();
        await Assert.That((await account.DevicesAsync(ct)).Answer).IsEqualTo(AccountAnswer.SignedOut);
        await Assert.That((await account.RemoveAsync("x", ct)).Answer).IsEqualTo(AccountAnswer.SignedOut);
        await Assert.That(await account.DeleteAsync(ct)).IsEqualTo(new AccountDeleted(AccountAnswer.SignedOut));
        await Assert.That(await account.SignOutAsync(ct)).IsTrue();
        await Assert.That(_server.Asked).IsEmpty();
    }

    [Test]
    public async Task Out_Of_Reach_The_Account_Stays_Signed_In(CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        _server.Fails = "opens";
        await Assert.ThrowsAsync<AccountException>(() => account.DevicesAsync(ct));
        await Assert.That(account.Email).IsEqualTo("jo@example.com");
    }

    [Test]
    public async Task Signing_Out_Ends_The_Key_And_The_Session_And_Out_Of_Reach_Signs_Out_Here_All_The_Same(CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        await Assert.That(await account.SignOutAsync(ct)).IsTrue();
        await Assert.That((account.Email, _secrets.Kept, _server.Devices.Count, _server.Sessions.Count)).IsEqualTo((null, null, 0, 0));

        account = await SignedInAsync(ct);
        _server.Fails = "sign out";
        await Assert.That(await account.SignOutAsync(ct)).IsFalse();
        await Assert.That((account.Email, _secrets.Kept, _server.Devices.Count)).IsEqualTo((null, null, 1));
    }

    [Test]
    public async Task A_System_That_Will_Not_Forget_Leaves_It_Signed_In_And_Says_So(CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        foreach (var refusal in new Exception[] { new IOException("In use."), new UnauthorizedAccessException("No.") })
        {
            _secrets.Refuses = refusal;
            var refused = await Assert.ThrowsAsync<AccountException>(() => account.SignOutAsync(ct));
            await Assert.That((refused!.Message, account.Email)).IsEqualTo(("This device would not forget your sign-in. Try again.", "jo@example.com"));
        }
    }

    [Test]
    public async Task Deleting_The_Account_Needs_A_Late_Sign_In_And_Leaves_This_Device_Signed_Out(CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        _server.Fresh = false;
        await Assert.That((await account.DeleteAsync(ct), account.Email)).IsEqualTo((new AccountDeleted(AccountAnswer.SignInAgain), "jo@example.com"));
        _server.Fresh = true;
        await Assert.That((await account.DeleteAsync(ct), account.Email, _secrets.Kept)).IsEqualTo((new AccountDeleted(AccountAnswer.Done), null, null));
        await Assert.That(_log.Lines.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task Deleting_The_Account_Tells_Apple_And_Says_When_Apple_Still_Lists_Trovolve(CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        _server.AppleToken = "token";
        await Assert.That(await account.DeleteAsync(ct)).IsEqualTo(new AccountDeleted(AccountAnswer.Done));
        await Assert.That(_server.Asked).Contains("delete and tell Apple by token");
        await Assert.That(_log.Lines.Any(l => l.Message.Contains("token"))).IsFalse();

        account = await SignedInAsync(ct);
        _server.AppleConnected = true;
        await Assert.That(await account.DeleteAsync(ct)).IsEqualTo(new AccountDeleted(AccountAnswer.Done, AppleLeft: true));
    }

    [Test]
    public async Task An_Apple_Out_Of_Reach_Does_Not_Stop_An_Account_From_Being_Deleted(CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        _server.Fails = "apple token";
        await Assert.That((await account.DeleteAsync(ct)).Answer).IsEqualTo(AccountAnswer.Done);
        await Assert.That((account.Email, _server.Asked[^1])).IsEqualTo((null, "delete"));
    }

    [Test]
    [Arguments("not json")]
    [Arguments("null")]
    public async Task Something_Trovolve_Did_Not_Write_Counts_As_Signed_Out(string kept, CancellationToken ct)
    {
        _secrets.Kept = kept;
        await Assert.That(Started().Email).IsNull();
    }

    [Test]
    public async Task There_Is_No_Account_Without_Servers_Or_A_Safe_Place(CancellationToken ct)
    {
        _secrets.Available = false;
        await Assert.That(Started().Available).IsFalse();
        (_secrets.Available, _server.Available) = (true, false);
        await Assert.That(Started().Available).IsFalse();
    }

    [Test]
    [Arguments(AccountProvider.Google)]
    [Arguments(AccountProvider.Apple)]
    public async Task The_Browser_Coming_Back_Signs_This_Device_In_Once(AccountProvider provider, CancellationToken ct)
    {
        var account = Started();
        var begun = await account.StartBrowserAsync(provider, 7071, ct);
        await Assert.That(begun).IsEqualTo(new BrowserSignInState(BrowserStage.Waiting, $"https://sign-in.example/{provider}"));
        await Assert.That(account.Browser).IsEqualTo(begun);
        await Assert.That(_server.Asked).IsEquivalentTo([$"browser to {provider} back to 7071"]);

        await Assert.That(await account.ReturnedAsync(Back(_server.Ticket, "answer", null), ct)).IsEqualTo(new BrowserReturned("jo@example.com", provider, false));
        await Assert.That((account.Email, account.Browser)).IsEqualTo(("jo@example.com", new BrowserSignInState(BrowserStage.Done)));
        // The same address loaded again, as by the Back button, asks nothing and changes nothing.
        var asked = _server.Asked.Count;
        await Assert.That((await Assert.ThrowsAsync<AccountException>(() => account.ReturnedAsync(Back(_server.Ticket, "answer", null), ct)))!.Message).IsEqualTo("That sign-in is over. Try again.");
        await Assert.That((_server.Asked.Count, account.Browser.Stage, account.Email)).IsEqualTo((asked, BrowserStage.Done, "jo@example.com"));
    }

    [Test]
    public async Task A_Browser_Trovolve_Did_Not_Send_Out_Is_Not_Listened_To(CancellationToken ct)
    {
        var account = Started();
        await Assert.That(account.Browser).IsEqualTo(new BrowserSignInState(BrowserStage.Failed, Problem: "That sign-in is over. Try again."));
        await Assert.ThrowsAsync<AccountException>(() => account.ReturnedAsync(Back(null, "answer", null), ct));
        await account.StartBrowserAsync(AccountProvider.Google, 7071, ct);
        var first = _server.Ticket;
        await Assert.That(first.Length).IsEqualTo(32);
        await Assert.ThrowsAsync<AccountException>(() => account.ReturnedAsync(Back("another", "answer", "access_denied"), ct));
        await Assert.That(account.Browser.Stage).IsEqualTo(BrowserStage.Waiting);

        // Begun again, only the newest counts; given up, none does.
        await account.StartBrowserAsync(AccountProvider.Google, 7071, ct);
        await Assert.That(_server.Ticket).IsNotEqualTo(first);
        await Assert.ThrowsAsync<AccountException>(() => account.ReturnedAsync(Back(first, "answer", null), ct));
        account.CancelBrowser();
        await Assert.ThrowsAsync<AccountException>(() => account.ReturnedAsync(Back(_server.Ticket, "answer", null), ct));
        await Assert.That((account.Email, _server.Asked.Contains("browser back"))).IsEqualTo((null, false));
    }

    [Test]
    [Arguments(null, "access_denied", "Google did not sign you in. Try again, or sign in another way.", "access_denied")]
    [Arguments("", null, "Google did not sign you in. Try again, or sign in another way.", "nothing it knows")]
    [Arguments(null, "", "Google did not sign you in. Try again, or sign in another way.", "nothing it knows")]
    [Arguments(null, "jo@example.com", "Google did not sign you in. Try again, or sign in another way.", "nothing it knows")]
    [Arguments(null, "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "Google did not sign you in. Try again, or sign in another way.", "nothing it knows")]
    [Arguments(null, "account_not_linked", "Your email address has a Trovolve account that is not confirmed yet. Sign in with an emailed code once; after that, Google works too.", "account_not_linked")]
    public async Task Back_With_No_Answer_It_Says_Why_And_Logs_Only_A_Word_Neon_Could_Have_Said(string? answer, string? refusal, string words, string logged, CancellationToken ct)
    {
        var account = Started();
        await account.StartBrowserAsync(AccountProvider.Google, 7071, ct);
        await Assert.That((await Assert.ThrowsAsync<AccountException>(() => account.ReturnedAsync(Back(_server.Ticket, answer, refusal), ct)))!.Message).IsEqualTo(words);
        await Assert.That((account.Browser, account.Email)).IsEqualTo((new BrowserSignInState(BrowserStage.Failed, Problem: words), null));
        await Assert.That(_log.Lines.Single().Error!.Message).IsEqualTo($"The browser brought back {logged}.");
    }

    [Test]
    [Arguments("")]
    [Arguments("end session")]
    public async Task Another_Account_Is_Not_Signed_In_Over_This_One_And_Its_Session_Is_Ended(string fails, CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        (_server.BrowserOpens, _server.Fails) = ("sam@example.com", fails);
        await account.StartBrowserAsync(AccountProvider.Apple, 7071, ct);
        var refused = await Assert.ThrowsAsync<AccountException>(() => account.ReturnedAsync(Back(_server.Ticket, "answer", null), ct));
        await Assert.That(refused!.Message).IsEqualTo("With Apple you signed in as sam@example.com, which is another Trovolve account. Choose the one for jo@example.com, or sign out here first.");
        await Assert.That((account.Email, _server.Devices.Count, _server.Sessions.Count)).IsEqualTo(("jo@example.com", 1, fails.Length == 0 ? 1 : 2));
        await Assert.That(_log.Lines.Any(l => l.ToString()!.Contains("example.com", StringComparison.OrdinalIgnoreCase))).IsFalse();

        // The same account, however its address is written, signs in again.
        (_server.BrowserOpens, _server.Fails) = ("JO@example.com", string.Empty);
        await account.StartBrowserAsync(AccountProvider.Apple, 7071, ct);
        await account.ReturnedAsync(Back(_server.Ticket, "answer", null), ct);
        await Assert.That(account.Browser.Stage).IsEqualTo(BrowserStage.Done);
    }

    [Test]
    public async Task A_Browser_Sign_In_That_Cannot_Begin_Or_Be_Finished_Says_So(CancellationToken ct)
    {
        var account = Started();
        _server.Fails = "browser to Google back to 7071";
        await Assert.ThrowsAsync<AccountException>(() => account.StartBrowserAsync(AccountProvider.Google, 7071, ct));
        await account.StartBrowserAsync(AccountProvider.Apple, 7071, ct);
        _server.Fails = "add device";
        var stopped = await Assert.ThrowsAsync<AccountException>(() => account.ReturnedAsync(Back(_server.Ticket, "answer", null), ct));
        await Assert.That(stopped!.Message).IsEqualTo("Apple signed you in, but Trovolve could not finish. Try again.");
        await Assert.That((account.Browser.Problem, account.Email)).IsEqualTo((stopped.Message, null));
    }

    [Test]
    public async Task Given_Up_As_The_Browser_Comes_Back_It_Stays_Given_Up_And_The_Answer_Is_Used_Whoever_Has_Gone(CancellationToken ct)
    {
        using var gone = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var account = Started();
        await account.StartBrowserAsync(AccountProvider.Google, 7071, ct);
        _server.Meanwhile = what => { if (what == "browser back") { account.CancelBrowser(); gone.Cancel(); } };
        await account.ReturnedAsync(Back(_server.Ticket, "answer", null), gone.Token);
        await Assert.That((account.Email, account.Browser.Stage)).IsEqualTo(("jo@example.com", BrowserStage.Failed));
        await Assert.ThrowsAsync<OperationCanceledException>(() => account.ReturnedAsync(Back(_server.Ticket, "answer", null), gone.Token));
    }

    /// <summary>The address another sign-in has, connected here by the browser.</summary>
    private async Task<AccountSignIn> ConnectedAsync(CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        _server.BrowserOpens = "jo.other@example.com";
        await account.StartConnectingAsync(AccountProvider.Google, 7071, ct);
        await account.ReturnedAsync(Back(_server.Ticket, "answer", null), ct);
        return account;
    }

    [Test]
    public async Task Google_With_Another_Address_Is_Connected_And_This_Device_Stays_Signed_In_As_It_Was(CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        _server.BrowserOpens = "jo.other@example.com";
        _server.Asked.Clear();
        await Assert.That(await account.StartConnectingAsync(AccountProvider.Google, 7071, ct)).IsEqualTo(new BrowserSignInState(BrowserStage.Waiting, "https://sign-in.example/Google"));
        var kept = _secrets.Kept;
        await Assert.That(await account.ReturnedAsync(Back(_server.Ticket, "answer", null), ct)).IsEqualTo(new BrowserReturned("jo.other@example.com", AccountProvider.Google, true));

        // Each sign-in proves itself, and the other's session ends, as it is not kept here.
        await Assert.That(_server.Asked).IsEquivalentTo(
            ["pass", "fresh", "browser to Google back to 7071", "browser back", "pass", "pass", "connect pass of session-3 to pass of session-1", "end session"], CollectionOrdering.Matching);
        await Assert.That((account.Email, _secrets.Kept, account.Browser.Stage, _server.Sessions.Single())).IsEqualTo(("jo@example.com", kept, BrowserStage.Done, "session-1"));
        await Assert.That((await account.DevicesAsync(ct)).Account!.SignIns.Select(s => s.Email)).IsEquivalentTo(["jo@example.com", "jo.other@example.com"]);
        await Assert.That(_log.Lines.Any(l => l.ToString()!.Contains("example.com", StringComparison.OrdinalIgnoreCase))).IsFalse();
    }

    [Test]
    public async Task Any_Sign_In_Connected_To_The_Account_Signs_In_Again_Here(CancellationToken ct)
    {
        var account = await ConnectedAsync(ct);
        await account.StartBrowserAsync(AccountProvider.Google, 7071, ct);
        await account.ReturnedAsync(Back(_server.Ticket, "answer", null), ct);
        await Assert.That(account.Email).IsEqualTo("jo.other@example.com");
        await account.SignInAsync("JO@example.com", "123456", ct);
        await Assert.That(account.Email).IsEqualTo("jo@example.com");
        await Assert.ThrowsAsync<AccountException>(() => account.SignInAsync("sam@example.com", "123456", ct));
        // Signed out from another device, this one is signed in to none, so any address may sign in.
        _server.Devices.Clear();
        await account.SignInAsync("sam@example.com", "123456", ct);
        await Assert.That(account.Email).IsEqualTo("sam@example.com");
    }

    [Test]
    public async Task Connecting_Needs_This_Device_Signed_In_And_Lately(CancellationToken ct)
    {
        await Assert.That((await Assert.ThrowsAsync<AccountException>(() => Started().StartConnectingAsync(AccountProvider.Apple, 7071, ct)))!.Message).IsEqualTo("Sign in here first, then connect Apple.");
        var account = await SignedInAsync(ct);
        _server.Fresh = false;
        await Assert.That(await account.StartConnectingAsync(AccountProvider.Apple, 7071, ct)).IsEqualTo(new BrowserSignInState(BrowserStage.SignInAgain));
        _server.Fresh = true;
        _server.Sessions.Clear();
        await Assert.That((await account.StartConnectingAsync(AccountProvider.Apple, 7071, ct)).Stage).IsEqualTo(BrowserStage.SignInAgain);
        await Assert.That(_server.Ticket).IsEmpty();
    }

    [Test]
    [Arguments("stale")]
    [Arguments("mine")]
    [Arguments("theirs")]
    public async Task Too_Long_At_Google_Connects_Nothing_And_Says_So(string gone, CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        await account.StartConnectingAsync(AccountProvider.Google, 7071, ct);
        if (gone == "stale") _server.Fresh = false;
        if (gone == "mine") _server.Sessions.Clear();
        if (gone == "theirs") _server.Meanwhile = what => { if (what == "pass") _server.Sessions.Clear(); };
        var stopped = await Assert.ThrowsAsync<AccountException>(() => account.ReturnedAsync(Back(_server.Ticket, "answer", null), ct));
        await Assert.That(stopped!.Message).IsEqualTo("It is too long since you signed in here, so nothing was connected. Press Connect Google again.");
        await Assert.That((account.Browser.Problem, _server.Connected.Count, account.Email, _server.Asked[^1])).IsEqualTo((stopped.Message, 0, "jo@example.com", "end session"));
    }

    [Test]
    [Arguments(null)]
    [Arguments("sam@example.com")]
    public async Task Signed_Out_Or_In_To_Another_Account_Meanwhile_Nothing_Is_Connected(string? now, CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        await account.StartConnectingAsync(AccountProvider.Google, 7071, ct);
        await account.SignOutAsync(ct);
        if (now is not null) await account.SignInAsync(now, "123456", ct);
        await Assert.That((await Assert.ThrowsAsync<AccountException>(() => account.ReturnedAsync(Back(_server.Ticket, "answer", null), ct)))!.Message).IsEqualTo("That sign-in is over. Try again.");
        await Assert.That((account.Email, _server.Connected.Count)).IsEqualTo((now, 0));
    }

    [Test]
    [Arguments("access_denied", "Google did not sign you in, so nothing was connected. Try again.")]
    [Arguments("account_not_linked", "The email address of that Google Account has a Trovolve account that is not confirmed yet. Sign out, sign in once with a code emailed to that address, then sign in here again and connect it.")]
    public async Task Refused_While_Connecting_It_Says_What_To_Do(string refusal, string words, CancellationToken ct)
    {
        var account = await SignedInAsync(ct);
        await account.StartConnectingAsync(AccountProvider.Google, 7071, ct);
        await Assert.That((await Assert.ThrowsAsync<AccountException>(() => account.ReturnedAsync(Back(_server.Ticket, null, refusal), ct)))!.Message).IsEqualTo(words);
    }
}
