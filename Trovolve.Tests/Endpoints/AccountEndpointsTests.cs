using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Trovolve.Api.Http;
using Trovolve.Application.Accounts;
using Trovolve.Contracts.Accounts;
using Trovolve.Domain.Services;

namespace Trovolve.Tests.Endpoints;

/// <summary>The addresses of the person's account, as the page asks them.</summary>
public sealed class AccountEndpointsTests
{
    private readonly FakeAccountServer _server = new();
    private readonly MemoryAccountSecrets _secrets = new();
    private readonly TestApi _api;

    /// <summary>Addresses over an account in memory, with servers and a safe place unless a test says otherwise.</summary>
    public AccountEndpointsTests() => _api = Api();

    /// <summary>A computer's addresses, which note as they are made whether there are accounts.</summary>
    private TestApi Api() => new(s => s.AddSingleton<IAccountServer>(_server).AddSingleton<IAccountSecrets>(_secrets)
        .AddSingleton<Trovolve.Domain.Repositories.IPairingStore>(new MemoryPairs("0123456789abcdef0123456789abcdef"))
        .AddSingleton(new AccountDeviceKind("computer", "PC")).AddSingleton<AccountSignIn>());

    private Task<ApiResponse> PostAsync(string address, CancellationToken ct, object? body = null) => _api.SendAsync(Http.Post(address, body is null ? null : JsonSerializer.Serialize(body)).FromClient(), ct);
    private Task<ApiResponse> GetAsync(string address, CancellationToken ct) => _api.SendAsync(Http.Get(address).FromClient(), ct);

    private static AccountDevicesDto Devices(ApiResponse answer) => JsonSerializer.Deserialize<AccountDevicesDto>(answer.Text())!;

    [Test]
    public async Task Signs_In_Lists_Removes_And_Signs_Out_And_Never_Sends_The_Page_A_Secret(CancellationToken ct)
    {
        await Assert.That((await PostAsync("account/code", ct, new { email = "jo@example.com" })).Text()).IsEqualTo("""{"available":true,"email":null}""");
        var signedIn = await PostAsync("account/sign-in", ct, new { email = "jo@example.com", code = "123456" });
        await Assert.That(signedIn.Text()).IsEqualTo("""{"available":true,"email":"jo@example.com"}""");

        _server.Devices["k"] = new AccountDevice("phone-id", "phone", "Jo's iPhone", TestClock.Day);
        var listed = Devices(await GetAsync("account/devices", ct));
        await Assert.That((listed.State, string.Join(",", listed.Devices.Select(d => $"{d.Kind} {d.Name} {d.ThisOne} {d.SeenAt == TestClock.Day}")))).IsEqualTo(("done", "computer PC True True,phone Jo's iPhone False True"));
        var left = Devices(await PostAsync("account/devices/phone-id/remove", ct));
        await Assert.That(left.Devices.Single().ThisOne).IsTrue();

        await Assert.That((await PostAsync("account/sign-out", ct)).Text()).IsEqualTo("""{"told":true}""");
        await Assert.That((await GetAsync("account", ct)).Text()).IsEqualTo("""{"available":true,"email":null}""");
        await Assert.That(Devices(await GetAsync("account/devices", ct)).State).IsEqualTo("signedOut");
    }

    [Test]
    public async Task A_Password_Is_Set_With_A_Code_And_Signs_In_And_Is_Never_Sent_Back(CancellationToken ct)
    {
        await Assert.That((await PostAsync("account/password/code", ct, new { email = "jo@example.com" })).Text()).IsEqualTo("""{"available":true,"email":null}""");
        const string signedIn = """{"available":true,"email":"jo@example.com"}""";
        await Assert.That((await PostAsync("account/password/set", ct, new { email = "jo@example.com", code = "123456", password = "Long enough 1!" })).Text()).IsEqualTo(signedIn);
        await Assert.That(Devices(await GetAsync("account/devices", ct)).HasPassword).IsTrue();
        await PostAsync("account/sign-out", ct);
        await Assert.That((await PostAsync("account/password/sign-in", ct, new { email = "jo@example.com", password = "Long enough 1!" })).Text()).IsEqualTo(signedIn);
    }

    [Test]
    public async Task Google_And_Apple_Sign_In_Through_The_Browser_Which_Ends_On_A_Page_Of_Ours(CancellationToken ct)
    {
        await Assert.That((await PostAsync("account/browser/start", ct, new { provider = "google" })).Text()).IsEqualTo("""{"state":"waiting","url":"https://sign-in.example/Google","problem":null}""");
        await PostAsync("account/browser/start", ct, new { provider = "apple" });
        await Assert.That((await GetAsync("account/browser", ct)).Text()).IsEqualTo("""{"state":"waiting","url":"https://sign-in.example/Apple","problem":null}""");
        // Back to the port the page asks this program on.
        await Assert.That(_server.Asked[0]).EndsWith($"back to {Http.Get("account").Url.Port}");

        // The browser itself comes back, without the header only the page sends.
        var back = await _api.SendAsync(Http.Get($"account/browser/back?ticket={_server.Ticket}&neon_auth_session_verifier=answer"), ct);
        await Assert.That((back.StatusCode, back.Headers.GetValues("Content-Type").Single(), back.Headers.GetValues("Cache-Control").Single())).IsEqualTo((HttpStatusCode.OK, "text/html; charset=utf-8", "no-store"));
        await Assert.That(back.Text()).Contains("<h1>You are signed in</h1><p>Trovolve is signed in as jo@example.com.</p>");
        await Assert.That((await GetAsync("account/browser", ct)).Text()).IsEqualTo("""{"state":"done","url":null,"problem":null}""");
        await Assert.That((await GetAsync("account", ct)).Text()).IsEqualTo("""{"available":true,"email":"jo@example.com"}""");
    }

    [Test]
    public async Task Google_Is_Connected_Through_The_Browser_And_Listed_And_A_Late_Sign_In_Is_Asked_For(CancellationToken ct)
    {
        await PostAsync("account/sign-in", ct, new { email = "jo@example.com", code = "123456" });
        (_server.BrowserOpens, _server.Fresh) = ("jo.other@example.com", false);
        await Assert.That((await PostAsync("account/browser/start", ct, new { provider = "google", connect = true })).Text()).IsEqualTo("""{"state":"signInAgain","url":null,"problem":null}""");
        _server.Fresh = true;
        await Assert.That((await PostAsync("account/browser/start", ct, new { provider = "google", connect = true })).Text()).IsEqualTo("""{"state":"waiting","url":"https://sign-in.example/Google","problem":null}""");
        var back = await _api.SendAsync(Http.Get($"account/browser/back?ticket={_server.Ticket}&neon_auth_session_verifier=answer"), ct);
        await Assert.That(back.Text()).Contains("<h1>Google is connected</h1><p>jo.other@example.com now opens your Trovolve account too.</p>");
        await Assert.That((await GetAsync("account/devices", ct)).Text()).Contains("""
            "hasPassword":false,"signIns":[{"email":"jo@example.com","password":false,"google":false,"apple":false},{"email":"jo.other@example.com","password":false,"google":true,"apple":false}],
            """.Trim());
    }

    [Test]
    public async Task A_Browser_That_Did_Not_Sign_In_Is_Told_Why_And_Nothing_It_Carries_Is_Run(CancellationToken ct)
    {
        _server.BrowserOpens = "<b>@example.com";
        await PostAsync("account/sign-in", ct, new { email = "jo@example.com", code = "123456" });
        await PostAsync("account/browser/start", ct, new { provider = "google" });
        var other = (await _api.SendAsync(Http.Get($"account/browser/back?ticket={_server.Ticket}&neon_auth_session_verifier=answer"), ct)).Text();
        await Assert.That(other).Contains("<h1>That did not work</h1><p>With Google you signed in as &lt;b&gt;@example.com, which is another Trovolve account.");
        await Assert.That((await _api.SendAsync(Http.Get("account/browser/back?ticket=%3Cscript%3E&error=%3Cscript%3E"), ct)).Text()).Contains("That sign-in is over.").And.DoesNotContain("<script>");

        await PostAsync("account/browser/start", ct, new { provider = "google" });
        await Assert.That((await PostAsync("account/browser/cancel", ct)).Text()).IsEqualTo("""{"state":"failed","url":null,"problem":"That sign-in is over. Try again."}""");
        foreach (var body in new object?[] { null, new { provider = "nobody" } })
            await Assert.That((await PostAsync("account/browser/start", ct, body)).StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task Deleting_Says_When_The_Person_Must_Sign_In_Again_First(CancellationToken ct)
    {
        await PostAsync("account/sign-in", ct, new { email = "jo@example.com", code = "123456" });
        _server.Fresh = false;
        await Assert.That(Devices(await PostAsync("account/delete", ct)).State).IsEqualTo("signInAgain");
        _server.Fresh = true;
        _server.AppleConnected = true;
        var deleted = JsonSerializer.Deserialize<AccountDeletedDto>((await PostAsync("account/delete", ct)).Text())!;
        await Assert.That((deleted.State, deleted.AppleLeft)).IsEqualTo(("done", true));
    }

    [Test]
    public async Task Signed_Out_From_Another_Device_The_Page_Is_Told_Until_The_Person_Is(CancellationToken ct)
    {
        await PostAsync("account/sign-in", ct, new { email = "jo@example.com", code = "123456" });
        _server.Devices.Clear();
        await Assert.That(Devices(await GetAsync("account/devices", ct)).State).IsEqualTo("signedOut");
        await Assert.That((await GetAsync("account", ct)).Text()).IsEqualTo("""{"available":true,"email":null,"endedElsewhere":true}""");
        await Assert.That((await PostAsync("account/ended/told", ct)).Text()).IsEqualTo("""{"available":true,"email":null}""");
        await Assert.That((await GetAsync("account", ct)).Text()).IsEqualTo("""{"available":true,"email":null}""");
    }

    [Test]
    public async Task Coming_Back_To_Trovolve_Finds_Out_That_This_Device_Was_Signed_Out(CancellationToken ct)
    {
        await PostAsync("account/sign-in", ct, new { email = "jo@example.com", code = "123456" });
        _server.Devices.Clear();
        await Assert.That((await PostAsync("account/check", ct)).Text()).IsEqualTo("""{"available":true,"email":null,"endedElsewhere":true}""");
    }

    [Test]
    public async Task What_Went_Wrong_Is_Said_In_Words_And_Nothing_Typed_Is_Not_An_Address(CancellationToken ct)
    {
        foreach (var address in new[] { "account/code", "account/sign-in", "account/password/code", "account/password/sign-in", "account/password/set" })
        {
            var refused = await PostAsync(address, ct);
            await Assert.That((refused.StatusCode, refused.Text())).IsEqualTo((HttpStatusCode.Conflict, "Type a whole email address, such as name@example.com."));
        }
    }

    [Test]
    public async Task Room_Is_Made_Only_For_Somebody_Who_Waits_For_It(CancellationToken ct)
    {
        foreach (var body in new object?[] { null, new { id = "phone-id" } })
        {
            var refused = await PostAsync("account/room", ct, body);
            await Assert.That((refused.StatusCode, refused.Text())).IsEqualTo((HttpStatusCode.Conflict, "That sign-in is over. Try again."));
        }
        await Assert.That((await PostAsync("account/room/leave", ct)).Text()).IsEqualTo("""{"available":true,"email":null}""");
    }

    [Test]
    public async Task Only_The_Page_Is_Answered(CancellationToken ct)
    {
        await Assert.That((await _api.SendAsync(Http.Get("account"), ct)).StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That((await _api.SendAsync(Http.Get("account/devices"), ct)).StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That((await _api.SendAsync(Http.Post("account/browser/start"), ct)).StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That((await _api.SendAsync(Http.Post("account/delete"), ct)).StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_Program_With_No_Accounts_Or_No_Servers_Set_Says_There_Are_None(CancellationToken ct)
    {
        _server.Available = false;
        foreach (var api in new[] { new TestApi(), Api() })
        {
            await Assert.That((await api.SendAsync(Http.Get("account").FromClient(), ct)).Text()).IsEqualTo("""{"available":false,"email":null}""");
            await Assert.That((await api.SendAsync(Http.Post("account/code").FromClient(), ct)).StatusCode).IsEqualTo(HttpStatusCode.NotFound);
            await Assert.That((await api.SendAsync(Http.Get("account/browser/back"), ct)).StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        }
    }
}
