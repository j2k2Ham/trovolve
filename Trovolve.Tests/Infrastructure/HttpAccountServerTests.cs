using System.Net;
using System.Reflection;
using Trovolve.Domain.Configuration;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Services;
using Trovolve.Infrastructure.Accounts;

namespace Trovolve.Tests.Infrastructure;

/// <summary>The account's servers over HTTPS, answered as Neon Auth and the accounts server were seen to (2026-12-24).</summary>
public sealed class HttpAccountServerTests
{
    private const string Auth = "https://auth.example/neondb/auth";
    private const string Server = "https://accounts.example";

    private readonly FakeNetwork _network = new();

    private HttpAccountServer Accounts(FakeNetwork? network = null) => new(new HttpClient(network ?? _network), new AccountOptions { AuthUrl = Auth, ServerUrl = Server + "/" });

    /// <summary>A network that never answers, until the request is given up.</summary>
    private sealed class SilentNetwork : HttpMessageHandler
    {
        /// <inheritdoc />
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    private static HttpResponseMessage SignedIn(params string[] cookies)
    {
        var answer = FakeNetwork.Json("""{"token":"t","user":{"name":"","email":"jo@example.com","id":"1"}}""");
        foreach (var cookie in cookies) answer.Headers.Add("Set-Cookie", cookie);
        return answer;
    }

    [Test]
    [Arguments("https://a.example", "https://b.example", true)]
    [Arguments("http://localhost:1", "http://127.0.0.1:2", true)]
    [Arguments("", "https://b.example", false)]
    [Arguments("https://a.example", "", false)]
    [Arguments("http://a.example", "https://b.example", false)]
    [Arguments("ftp://a.example", "https://b.example", false)]
    public async Task Both_Addresses_Are_Needed_And_Neither_May_Be_Plain_Http_Elsewhere(string auth, string server, bool ready, CancellationToken ct)
        => await Assert.That(new HttpAccountServer(new HttpClient(_network), new AccountOptions { AuthUrl = auth, ServerUrl = server }).Available).IsEqualTo(ready);

    [Test]
    public async Task A_Code_Is_Asked_For_And_Typed_And_The_Session_Is_The_Cookie_That_Comes_Back(CancellationToken ct)
    {
        _network.On($"{Auth}/email-otp/send-verification-otp", """{"success":true}""")
            .On(HttpMethod.Post, $"{Auth}/sign-in/email-otp", _ => SignedIn("other=1; Path=/", "__Secure-neon-auth.session_token=abc.d%2F; Max-Age=604800; Path=/; HttpOnly"));
        var accounts = Accounts();
        await accounts.SendCodeAsync("jo@example.com", ct);
        await Assert.That(await accounts.SignInAsync("jo@example.com", "123456", ct)).IsEqualTo(new AccountSession("jo@example.com", "__Secure-neon-auth.session_token=abc.d%2F"));

        await Assert.That(_network.Asked.Select(a => a.Body)).IsEquivalentTo(["""{"email":"jo@example.com","type":"sign-in"}""", """{"email":"jo@example.com","otp":"123456"}"""], CollectionOrdering.Matching);
        // Neon answers only an origin it trusts: our server's own address.
        await Assert.That(_network.Asked.All(a => a.Headers["Origin"] == Server && a.Headers["Content-Type"] == "application/json")).IsTrue();
    }

    [Test]
    public async Task A_Password_Is_Set_With_A_Code_And_Signs_In(CancellationToken ct)
    {
        _network.On($"{Auth}/", """{"success":true}""").On(HttpMethod.Post, $"{Auth}/sign-in/email", _ => SignedIn("neon-auth.session_token=abc; Path=/"));
        var accounts = Accounts();
        await accounts.SendPasswordCodeAsync("jo@example.com", ct);
        await accounts.SendPasswordCodeAsync("jo@example.com", ct);
        await accounts.SetPasswordAsync("jo@example.com", "123456", "long enough", ct);
        await Assert.That(await accounts.SignInWithPasswordAsync("jo@example.com", "long enough", ct)).IsEqualTo(new AccountSession("jo@example.com", "neon-auth.session_token=abc"));

        string[] ways = ["sign-up/email", "email-otp/send-verification-otp"];
        await Assert.That(_network.Asked.Select(a => a.Url[(Auth.Length + 1)..])).IsEquivalentTo([.. ways, .. ways, "email-otp/reset-password", "sign-in/email"], CollectionOrdering.Matching);
        await Assert.That(new[] { 1, 4, 5 }.Select(i => _network.Asked[i].Body)).IsEquivalentTo(["""{"email":"jo@example.com","type":"forget-password"}""",
            """{"email":"jo@example.com","otp":"123456","password":"long enough"}""", """{"email":"jo@example.com","password":"long enough"}"""], CollectionOrdering.Matching);
        // The password an account is made with is nobody's: long, and another each time.
        await Assert.That(_network.Asked[0].Body!.Length).IsGreaterThan(100);
        await Assert.That(_network.Asked[0].Body).IsNotEqualTo(_network.Asked[2].Body);
    }

    [Test]
    [Arguments(AccountProvider.Google, "google")]
    [Arguments(AccountProvider.Apple, "apple")]
    public async Task The_Browser_Is_Sent_Out_By_Way_Of_Our_Own_Page_And_Its_Answer_Opens_A_Session_With_The_Secret(AccountProvider provider, string name, CancellationToken ct)
    {
        _network.On(HttpMethod.Post, $"{Auth}/sign-in/social", _ =>
        {
            var begun = FakeNetwork.Json("""{"url":"https://sign-in.example/x","redirect":false}""");
            foreach (var cookie in new[] { "n.session_challenge=a; Max-Age=600; HttpOnly", "n.session_challange=b; Path=/" }) begun.Headers.Add("Set-Cookie", cookie);
            return begun;
        }).On(HttpMethod.Get, $"{Auth}/get-session", _ => SignedIn("n.session_token=abc; Path=/"));
        var begun = await Accounts().StartBrowserAsync(provider, 7071, "ticket", ct);
        await Assert.That(begun).IsEqualTo(new BrowserSignIn("https://sign-in.example/x", "n.session_challenge=a; n.session_challange=b"));
        await Assert.That(await Accounts().FinishBrowserAsync(begun.Secret, "a+b", ct)).IsEqualTo(new AccountSession("jo@example.com", "n.session_token=abc"));

        await Assert.That(_network.Asked[0].Body.Replace("\\u0026", "&")).IsEqualTo($$"""{"provider":"{{name}}","callbackURL":"{{Server}}/return?port=7071&ticket=ticket","disableRedirect":true}""");
        await Assert.That((_network.Asked[1].Url, _network.Asked[1].Headers["Cookie"])).IsEqualTo(($"{Auth}/get-session?neon_auth_session_verifier=a%2Bb", begun.Secret));
    }

    [Test]
    public async Task A_Browser_Is_Sent_Nowhere_But_To_A_Safe_Page_And_An_Answer_Refused_Signs_Nothing_In(CancellationToken ct)
    {
        foreach (var (said, status) in new[] { ("""{"url":"javascript:alert(1)"}""", HttpStatusCode.OK), ("""{"code":"PROVIDER_NOT_SUPPORTED"}""", HttpStatusCode.BadRequest) })
        {
            _network.On($"{Auth}/sign-in/social", said, status);
            await Assert.ThrowsAsync<AccountException>(() => Accounts().StartBrowserAsync(AccountProvider.Google, 7071, "ticket", ct));
        }
        foreach (var (said, status) in new[] { ("null", HttpStatusCode.OK), ("""{"code":"SESSION_CHALLENGE_COOKIE_NOT_FOUND"}""", HttpStatusCode.BadRequest) })
        {
            _network.On($"{Auth}/get-session", said, status);
            await Assert.ThrowsAsync<AccountException>(() => Accounts().FinishBrowserAsync("s=1", "a", ct));
        }
    }

    [Test]
    public async Task A_Password_Code_Neon_Will_Not_Send_Is_Said(CancellationToken ct)
    {
        _network.On($"{Auth}/sign-up/email", """{"success":true}""").On($"{Auth}/email-otp", "", HttpStatusCode.TooManyRequests);
        await Assert.That((await Assert.ThrowsAsync<AccountException>(() => Accounts().SendPasswordCodeAsync("jo@example.com", ct)))!.Message).StartsWith("Too many tries.");
    }

    [Test]
    public async Task The_Session_Gives_A_Pass_While_It_Lasts_And_Can_Be_Ended(CancellationToken ct)
    {
        _network.On($"{Auth}/token", """{"token":"pass"}""").On($"{Auth}/sign-out", """{"success":true}""");
        await Assert.That(await Accounts().PassAsync("c=1", ct)).IsEqualTo("pass");
        await Accounts().EndSessionAsync("c=1", ct);
        await Assert.That(_network.Asked.All(a => a.Headers["Cookie"] == "c=1")).IsTrue();
        _network.On($"{Auth}/token", """{"code":"UNAUTHORIZED"}""", HttpStatusCode.Unauthorized);
        await Assert.That(await Accounts().PassAsync("c=1", ct)).IsNull();
    }

    [Test]
    public async Task A_Device_Is_Signed_In_Listed_Removed_And_Signed_Out(CancellationToken ct)
    {
        _network.On(HttpMethod.Post, $"{Server}/devices", _ => FakeNetwork.Json("""{"key":"k"}""", HttpStatusCode.Created))
            .On(HttpMethod.Get, $"{Server}/devices", _ => FakeNetwork.Json("""{"devices":[{"id":"i","kind":"phone","name":"Jo's iPhone","seenAt":"2026-12-24T10:00:00.000Z"}]}"""))
            .On(HttpMethod.Delete, $"{Server}/", _ => FakeNetwork.Status(HttpStatusCode.NoContent))
            .On(HttpMethod.Delete, $"{Server}/account", _ => FakeNetwork.Json("""{"appleLeft":false}"""))
            .On(HttpMethod.Get, $"{Server}/account", _ => FakeNetwork.Json("""{"storeId":"s","plan":null,"email":"jo@example.com","hasPassword":true,"signIns":[{"email":"jo@example.com","password":true,"google":false,"apple":true}]}"""));
        var accounts = Accounts();
        var added = await accounts.AddDeviceAsync("pass", "id", "computer", "PC", new DateOnly(2026, 11, 23), ct);
        await Assert.That((added.Key, added.Full.Count)).IsEqualTo(("k", 0));
        await Assert.That((await accounts.DevicesAsync("pass", ct))!.Single()).IsEqualTo(new AccountDevice("i", "phone", "Jo's iPhone", new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero)));
        await Assert.That(await accounts.RemoveDeviceAsync("pass", "a/b", ct)).IsTrue();
        await Assert.That(await accounts.DeleteAccountAsync("pass", null, ct)).IsEqualTo(AccountDeletion.Deleted);
        var account = await accounts.AccountAsync("key", ct);
        await Assert.That((account!.HasPassword, account.SignIns.Single())).IsEqualTo((true, new AccountWay("jo@example.com", true, false, true)));
        await accounts.SignOutAsync("key", ct);
        await Assert.That(_network.Asked.Select(a => $"{a.Method} {a.Url[Server.Length..]} {a.Headers["Authorization"]}")).IsEquivalentTo(
            ["POST /devices Bearer pass", "GET /devices Bearer pass", "DELETE /devices/a%2Fb Bearer pass", "DELETE /account Bearer pass", "GET /account Bearer key", "DELETE /device Bearer key"], CollectionOrdering.Matching);
        await Assert.That(_network.Asked[0].Body).IsEqualTo("""{"id":"id","kind":"computer","name":"PC","accepted":"2026-11-23"}""");
    }

    [Test]
    public async Task A_Phone_Asks_For_A_Pass_With_Its_Own_Key_And_A_Computer_Signs_In_With_It(CancellationToken ct)
    {
        _network.On(HttpMethod.Post, $"{Server}/computers", _ => FakeNetwork.Json("""{"key":"k","email":"jo@example.com"}""", HttpStatusCode.Created))
            .On(HttpMethod.Post, $"{Server}/computers/pass", _ => FakeNetwork.Json("""{"pass":"once"}""", HttpStatusCode.Created));
        var accounts = Accounts();
        await Assert.That(await accounts.ComputerPassAsync("phone's key", ct)).IsEqualTo("once");
        await Assert.That(await accounts.AddComputerAsync("once", "id", "Studio iMac", new DateOnly(2026, 11, 23), ct)).IsEqualTo(new ComputerAdded("jo@example.com", "k"));
        await Assert.That(_network.Asked.Select(a => $"{a.Method} {a.Url[Server.Length..]} {a.Headers["Authorization"]}")).IsEquivalentTo(
            ["POST /computers/pass Bearer phone's key", "POST /computers Bearer once"], CollectionOrdering.Matching);
        await Assert.That(_network.Asked[1].Body).IsEqualTo("""{"id":"id","kind":"computer","name":"Studio iMac","accepted":"2026-11-23"}""");

        foreach (var (status, says) in new[] { (HttpStatusCode.Unauthorized, false), (HttpStatusCode.Forbidden, true), (HttpStatusCode.ServiceUnavailable, true) })
        {
            var refusing = Accounts(new FakeNetwork().On("https://", """{"error":"signed_out"}""", status));
            if (says)
            {
                await Assert.ThrowsAsync<AccountException>(() => refusing.ComputerPassAsync("k", ct));
                await Assert.ThrowsAsync<AccountException>(() => refusing.AddComputerAsync("p", "id", "PC", null, ct));
            }
            else await Assert.That((await refusing.ComputerPassAsync("k", ct), await refusing.AddComputerAsync("p", "id", "PC", null, ct))).IsEqualTo((null, null));
        }
        await Assert.ThrowsAsync<AccountException>(() => Accounts(new FakeNetwork().On("https://", "{}")).AddComputerAsync("p", "id", "PC", null, ct));
    }

    [Test]
    public async Task Apples_Token_Is_Asked_For_By_Neons_Id_And_Goes_With_The_Deletion(CancellationToken ct)
    {
        _network.On($"{Auth}/list-accounts", """[{"id":"1","providerId":"credential","accountId":"x"},{"id":"2","providerId":"apple","accountId":"y"}]""")
            .On($"{Auth}/get-access-token", """{"accessToken":"theirs","scopes":[]}""")
            .On($"{Server}/account", """{"appleLeft":true}""");
        var accounts = Accounts();
        await Assert.That(await accounts.AppleTokenAsync("c=1", ct)).IsEqualTo("theirs");
        await Assert.That(await accounts.DeleteAccountAsync("pass", "theirs", ct)).IsEqualTo(AccountDeletion.AppleLeft);
        await Assert.That(_network.Asked.Take(2).All(a => a.Headers["Cookie"] == "c=1")).IsTrue();
        await Assert.That(_network.Asked.Skip(1).Select(a => a.Body)).IsEquivalentTo(["""{"accountId":"2"}""", """{"apple":"theirs"}"""], CollectionOrdering.Matching);

        _network.On($"{Auth}/get-access-token", """{"code":"FAILED_TO_GET_ACCESS_TOKEN"}""", HttpStatusCode.BadRequest);
        await Assert.ThrowsAsync<AccountException>(() => accounts.AppleTokenAsync("c=1", ct));
        _network.On($"{Auth}/list-accounts", """[{"id":"1","providerId":"google","accountId":"x"}]""");
        await Assert.That(await accounts.AppleTokenAsync("c=1", ct)).IsNull();
    }

    [Test]
    public async Task An_Account_With_No_Room_Says_Which_Phones_And_Tablets_It_Is_Signed_In_On(CancellationToken ct)
    {
        _network.On($"{Server}/devices", """{"error":"too_many_devices","devices":[{"id":"i","kind":"tablet","name":"Jo's iPad","seenAt":"2026-12-24T10:00:00.000Z"}]}""", HttpStatusCode.Conflict);
        var added = await Accounts().AddDeviceAsync("pass", "id", "phone", "iPhone", null, ct);
        await Assert.That((added.Key, added.Full.Single())).IsEqualTo((null, new AccountDevice("i", "tablet", "Jo's iPad", new DateTimeOffset(2026, 12, 24, 10, 0, 0, TimeSpan.Zero))));
    }

    [Test]
    public async Task On_A_Phone_The_Page_Comes_Back_To_The_App_And_Not_To_A_Port(CancellationToken ct)
    {
        _network.On($"{Auth}/sign-in/social", """{"url":"https://sign-in.example/x"}""");
        await Accounts().StartBrowserAsync(AccountProvider.Google, null, "ticket", ct);
        await Assert.That(_network.Asked[0].Body).Contains($"\"callbackURL\":\"{Server}/return?ticket=ticket\"");
    }

    [Test]
    public async Task A_Phone_Has_The_Servers_It_Was_Built_With_And_Without_Them_None(CancellationToken ct)
    {
        AssemblyMetadataAttribute[] said = [new("Accounts:AuthUrl", Auth), new("Accounts:ServerUrl", Server), new("Other", "x")];
        var built = AccountOptions.BuiltIn(said);
        await Assert.That((built.AuthUrl, built.ServerUrl, built.Ready)).IsEqualTo((Auth, Server, true));
        foreach (var none in new AssemblyMetadataAttribute[][] { [], [new("Accounts:AuthUrl", null), new("Accounts:ServerUrl", "")] })
            await Assert.That(AccountOptions.BuiltIn(none).Ready).IsFalse();
    }

    [Test]
    public async Task Another_Sign_In_Is_Connected_By_Its_Own_Pass(CancellationToken ct)
    {
        _network.On(HttpMethod.Get, $"{Server}/fresh", _ => FakeNetwork.Status(HttpStatusCode.NoContent))
            .On(HttpMethod.Post, $"{Server}/sign-ins", _ => FakeNetwork.Status(HttpStatusCode.NoContent));
        var accounts = Accounts();
        await Assert.That((await accounts.IsFreshAsync("mine", ct), await accounts.ConnectAsync("mine", "theirs", ct))).IsEqualTo((true, true));
        await Assert.That(_network.Asked.Select(a => $"{a.Method} {a.Headers["Authorization"]} {a.Body}")).IsEquivalentTo(["GET Bearer mine ", """POST Bearer mine {"pass":"theirs"}"""], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_Sign_In_With_A_Plan_Of_Its_Own_Is_Not_Connected_And_Says_Why(CancellationToken ct)
    {
        _network.On($"{Server}/sign-ins", """{"error":"has_plan"}""", HttpStatusCode.Conflict);
        await Assert.That((await Assert.ThrowsAsync<AccountException>(() => Accounts().ConnectAsync("mine", "theirs", ct)))!.Message).StartsWith("That sign-in has a Trovolve account with a plan of its own");
    }

    [Test]
    [Arguments("trial", "\"yearly\"", "\"apple\"", PlanTier.Trial, PlanKind.Yearly, "App Store")]
    [Arguments("pro", "\"monthly\"", "\"google\"", PlanTier.Pro, PlanKind.Monthly, "Google Play")]
    [Arguments("family", "\"family\"", "\"apple\"", PlanTier.Family, PlanKind.Family, "App Store")]
    [Arguments("family", "\"familyMonthly\"", "\"apple\"", PlanTier.Family, PlanKind.FamilyMonthly, "App Store")]
    [Arguments("pro", "null", "null", PlanTier.Pro, PlanKind.None, null)]
    public async Task The_Accounts_Plan_Is_Read_With_The_Store_It_Was_Bought_In(string tier, string kind, string store, PlanTier isTier, PlanKind isKind, string? boughtIn, CancellationToken ct)
    {
        _network.On($"{Server}/account", $$$"""{"storeId":"s","hasPassword":false,"signIns":[],"plan":{"tier":"{{{tier}}}","kind":{{{kind}}},"store":{{{store}}},"started":null,"until":"2027-12-24T10:00:00.000Z","renews":false}}""");
        var read = await Accounts().AccountAsync("key", ct);
        await Assert.That((read!.StoreId, read.Plan)).IsEqualTo(("s", new BoughtPlan(new Entitlement(isTier, isKind, null, new DateTimeOffset(2027, 12, 24, 10, 0, 0, TimeSpan.Zero), Renews: false), boughtIn)));
    }

    [Test]
    [Arguments("gold", "yearly")]
    [Arguments("pro", "weekly")]
    public async Task A_Plan_This_Version_Does_Not_Know_Is_No_Answer(string tier, string kind, CancellationToken ct)
    {
        _network.On($"{Server}/account", $$$"""{"storeId":"s","hasPassword":false,"signIns":[],"plan":{"tier":"{{{tier}}}","kind":"{{{kind}}}","store":"apple","started":null,"until":"2027-12-24T10:00:00.000Z","renews":true}}""");
        await Assert.ThrowsAsync<AccountException>(() => Accounts().AccountAsync("key", ct));
    }

    [Test]
    public async Task A_Purchase_Is_Given_With_Its_Proof_And_Refused_When_It_Is_Another_Accounts(CancellationToken ct)
    {
        _network.On($"{Server}/purchases", string.Empty, HttpStatusCode.NoContent);
        await Assert.That(await Accounts().LinkAsync("key", new("apple", "signed", "renewal"), ct)).IsTrue();
        await Assert.That((_network.Asked[0].Headers["Authorization"], _network.Asked[0].Body)).IsEqualTo(("Bearer key", """{"store":"apple","proof":"signed","renewal":"renewal"}"""));
        _network.On($"{Server}/purchases", """{"error":"linked_elsewhere"}""", HttpStatusCode.Conflict);
        await Assert.That(await Accounts().LinkAsync("key", new("google", "token"), ct)).IsFalse();
        _network.On($"{Server}/purchases", """{"error":"bad_proof"}""", HttpStatusCode.BadRequest);
        await Assert.ThrowsAsync<AccountException>(() => Accounts().LinkAsync("key", new("google", "token"), ct));
    }

    [Test]
    public async Task What_Opens_Nothing_Any_More_Is_Told_Apart_From_A_Failure(CancellationToken ct)
    {
        _network.On($"{Server}/", """{"error":"signed_out"}""", HttpStatusCode.Unauthorized);
        var accounts = Accounts();
        await Assert.That((await accounts.DevicesAsync("p", ct) is null, await accounts.RemoveDeviceAsync("p", "i", ct), await accounts.DeleteAccountAsync("p", null, ct), await accounts.AccountAsync("k", ct) is null))
            .IsEqualTo((true, false, AccountDeletion.SignInAgain, true));
        _network.On($"{Server}/account", """{"error":"sign_in_again"}""", HttpStatusCode.Forbidden);
        await Assert.That((await accounts.DeleteAccountAsync("p", null, ct), await accounts.IsFreshAsync("p", ct))).IsEqualTo((AccountDeletion.SignInAgain, false));
    }

    [Test]
    [Arguments("""{"code":"INVALID_OTP"}""", 400, "That code does not work.")]
    [Arguments("""{"code":"OTP_EXPIRED"}""", 400, "That code is too old")]
    [Arguments("""{"code":"TOO_MANY_ATTEMPTS"}""", 403, "That code was typed wrong too many times")]
    [Arguments("""{"code":"INVALID_EMAIL_OR_PASSWORD"}""", 401, "That password does not go with that email address.")]
    [Arguments("""{"code":"EMAIL_NOT_VERIFIED"}""", 403, "That email address is not confirmed yet.")]
    [Arguments("""{"code":"INVALID_EMAIL"}""", 400, "Type a whole email address")]
    [Arguments("", 429, "Too many tries.")]
    [Arguments("<html>", 502, "Trovolve could not reach your account just now.")]
    [Arguments("null", 500, "Trovolve could not reach your account just now.")]
    public async Task Each_Refusal_Says_What_To_Do(string said, int status, string words, CancellationToken ct)
    {
        _network.On("https://", said, (HttpStatusCode)status);
        var accounts = Accounts();
        foreach (var asking in new Func<Task>[]
        {
            () => accounts.SendCodeAsync("jo@example.com", ct), () => accounts.SignInAsync("jo@example.com", "123456", ct),
            () => accounts.SignInWithPasswordAsync("jo@example.com", "p", ct), () => accounts.SendPasswordCodeAsync("jo@example.com", ct), () => accounts.SetPasswordAsync("jo@example.com", "123456", "p", ct),
            () => accounts.EndSessionAsync("s", ct), () => accounts.AddDeviceAsync("p", "i", "computer", "PC", null, ct), () => accounts.SignOutAsync("k", ct),
        })
            await Assert.That((await Assert.ThrowsAsync<AccountException>(asking))!.Message).StartsWith(words);
    }

    [Test]
    public async Task A_Server_Down_Late_Or_Answering_Something_Else_Is_Said_As_Out_Of_Reach(CancellationToken ct)
    {
        _network.On("https://", "down", HttpStatusCode.ServiceUnavailable);
        var accounts = Accounts();
        foreach (var asking in new Func<Task>[] { () => accounts.PassAsync("s", ct), () => accounts.DevicesAsync("p", ct), () => accounts.RemoveDeviceAsync("p", "i", ct), () => accounts.DeleteAccountAsync("p", null, ct), () => accounts.AppleTokenAsync("s", ct), () => accounts.IsFreshAsync("p", ct), () => accounts.AccountAsync("k", ct) })
            await Assert.That((await Assert.ThrowsAsync<AccountException>(asking))!.Message).StartsWith("Trovolve could not reach your account just now.");

        // An answer without the part it is asked for, and a sign-in with no cookie, or none of ours.
        foreach (var said in new[] { "{}", "null", "hello" })
        {
            _network.On($"{Auth}/token", said);
            await Assert.ThrowsAsync<AccountException>(() => accounts.PassAsync("s", ct));
        }
        foreach (var cookies in new string[][] { [], ["other=1"] })
        {
            _network.On(HttpMethod.Post, $"{Auth}/sign-in", _ => SignedIn(cookies));
            await Assert.ThrowsAsync<AccountException>(() => accounts.SignInAsync("jo@example.com", "123456", ct));
        }

        _network.Down = true;
        await Assert.That((await Assert.ThrowsAsync<AccountException>(() => accounts.AccountAsync("k", ct)))!.Message).StartsWith("Trovolve could not reach your account. Check the internet");
    }

    [Test]
    public async Task A_Server_That_Never_Answers_Is_Given_Up_But_A_Caller_Who_Stops_Is_Not_Told_It_Failed(CancellationToken ct)
    {
        var options = new AccountOptions { AuthUrl = Auth, ServerUrl = Server };
        using (var http = new HttpClient(new SilentNetwork()) { Timeout = TimeSpan.FromMilliseconds(50) })
            await Assert.ThrowsAsync<AccountException>(() => new HttpAccountServer(http, options).AccountAsync("k", ct));
        using (var http = new HttpClient(new SilentNetwork()))
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
            stop.CancelAfter(TimeSpan.FromMilliseconds(50));
            await Assert.ThrowsAsync<OperationCanceledException>(() => new HttpAccountServer(http, options).AccountAsync("k", stop.Token));
        }
    }
}
