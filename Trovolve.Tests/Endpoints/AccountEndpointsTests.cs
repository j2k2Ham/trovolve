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
    public async Task Deleting_Says_When_The_Person_Must_Sign_In_Again_First(CancellationToken ct)
    {
        await PostAsync("account/sign-in", ct, new { email = "jo@example.com", code = "123456" });
        _server.Fresh = false;
        await Assert.That(Devices(await PostAsync("account/delete", ct)).State).IsEqualTo("signInAgain");
        _server.Fresh = true;
        await Assert.That(Devices(await PostAsync("account/delete", ct)).State).IsEqualTo("done");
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
    public async Task Only_The_Page_Is_Answered(CancellationToken ct)
    {
        await Assert.That((await _api.SendAsync(Http.Get("account"), ct)).StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That((await _api.SendAsync(Http.Get("account/devices"), ct)).StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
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
        }
    }
}
