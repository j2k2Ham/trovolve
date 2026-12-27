using System.Net;
using System.Text.Json;
using System.Web;
using Trovolve.Api.Http;
using Trovolve.Application.Accounts;
using Trovolve.Application.Plans;
using Trovolve.Contracts.Accounts;
using Trovolve.Domain.Services;

namespace Trovolve.Api.Endpoints;

/// <summary>The person's Trovolve account: signing in with an emailed code, a password, Google or Apple, the devices signed in, signing out and deleting it.</summary>
/// <param name="account">The account; null in a program that has none.</param>
/// <param name="plan">The plan, which belongs to the account.</param>
internal sealed class AccountEndpoints(AccountSignIn? account, Subscription plan)
{
    private readonly AccountSignIn? _account = account is { Available: true } ? account : null;

    /// <summary>GET /api/account: whether there are accounts here, and the email signed in with. Asks no server.</summary>
    public Task<ApiResponse> GetAsync(ApiRequest req, CancellationToken ct)
        => RequestGuard.Allows(req.Headers) ? StateAsync(req, ct) : Unauthorized(req);

    /// <summary>POST /api/account/code: has a sign-in code emailed; answers with the account as it is.</summary>
    public Task<ApiResponse> CodeAsync(ApiRequest req, CancellationToken ct) => WithAsync(req, async account =>
    {
        await account.SendCodeAsync((await req.ReadJsonAsync<AccountCodeRequest>(ApiJson.Reading, ct))?.Email ?? string.Empty, ct);
        return await StateAsync(req, ct);
    }, ct);

    /// <summary>POST /api/account/sign-in: signs this device in with the code.</summary>
    public Task<ApiResponse> SignInAsync(ApiRequest req, CancellationToken ct) => WithAsync(req, async account =>
    {
        var typed = await req.ReadJsonAsync<AccountSignInRequest>(ApiJson.Reading, ct) ?? new AccountSignInRequest();
        await account.SignInAsync(typed.Email, typed.Code, ct);
        return await StateAsync(req, ct);
    }, ct);

    /// <summary>POST /api/account/password/sign-in: signs this device in with the account's password.</summary>
    public Task<ApiResponse> PasswordSignInAsync(ApiRequest req, CancellationToken ct) => WithAsync(req, async account =>
    {
        var typed = await req.ReadJsonAsync<AccountPasswordRequest>(ApiJson.Reading, ct) ?? new AccountPasswordRequest();
        await account.SignInWithPasswordAsync(typed.Email, typed.Password, ct);
        return await StateAsync(req, ct);
    }, ct);

    /// <summary>POST /api/account/password/code: has a code emailed that sets the account's password; answers with the account as it is.</summary>
    public Task<ApiResponse> PasswordCodeAsync(ApiRequest req, CancellationToken ct) => WithAsync(req, async account =>
    {
        await account.SendPasswordCodeAsync((await req.ReadJsonAsync<AccountCodeRequest>(ApiJson.Reading, ct))?.Email ?? string.Empty, ct);
        return await StateAsync(req, ct);
    }, ct);

    /// <summary>POST /api/account/password/set: sets the password with that code, and signs this device in with it.</summary>
    public Task<ApiResponse> SetPasswordAsync(ApiRequest req, CancellationToken ct) => WithAsync(req, async account =>
    {
        var typed = await req.ReadJsonAsync<AccountNewPasswordRequest>(ApiJson.Reading, ct) ?? new AccountNewPasswordRequest();
        await account.SetPasswordAsync(typed.Email, typed.Code, typed.Password, ct);
        return await StateAsync(req, ct);
    }, ct);

    /// <summary>POST /api/account/room: the account being full, signs one of its phones or tablets out and this device in.</summary>
    public Task<ApiResponse> MakeRoomAsync(ApiRequest req, CancellationToken ct) => WithAsync(req, async account =>
    {
        await account.MakeRoomAsync((await req.ReadJsonAsync<AccountRoomRequest>(ApiJson.Reading, ct))?.Id ?? string.Empty, ct);
        return await StateAsync(req, ct);
    }, ct);

    /// <summary>POST /api/account/room/leave: leaves the full account as it is, and this device signed out.</summary>
    public Task<ApiResponse> LeaveFullAsync(ApiRequest req, CancellationToken ct) => WithAsync(req, async account =>
    {
        await account.LeaveFullAsync(ct);
        return await StateAsync(req, ct);
    }, ct);

    /// <summary>POST /api/account/check: the person came back to Trovolve, so the account's server is asked how it stands; answers with the account then.</summary>
    public Task<ApiResponse> CheckAsync(ApiRequest req, CancellationToken ct) => WithAsync(req, async _ =>
    {
        await plan.CheckAccountAsync(ct);
        return await StateAsync(req, ct);
    }, ct);

    /// <summary>POST /api/account/ended/told: the person has been told that this device was signed out elsewhere.</summary>
    public Task<ApiResponse> EndingToldAsync(ApiRequest req, CancellationToken ct) => WithAsync(req, account =>
    {
        account.EndingTold();
        return StateAsync(req, ct);
    }, ct);

    /// <summary>POST /api/account/browser/start: begins a sign-in with Google or Apple, to sign in here or to connect to the account, and says where to send the browser.</summary>
    public Task<ApiResponse> StartBrowserAsync(ApiRequest req, CancellationToken ct) => WithAsync(req, async account =>
    {
        var asked = await req.ReadJsonAsync<AccountBrowserRequest>(ApiJson.Reading, ct) ?? new AccountBrowserRequest();
        AccountProvider? provider = asked.Provider switch { "google" => AccountProvider.Google, "apple" => AccountProvider.Apple, _ => null };
        if (provider is null) return await Answers.RefuseAsync(req, HttpStatusCode.BadRequest, "Trovolve signs in with Google or Apple.", ct);
        // The browser comes back to the port the page itself reached this program on.
        var begun = asked.Connect ? await account.StartConnectingAsync(provider.Value, req.Url.Port, ct) : await account.StartBrowserAsync(provider.Value, req.Url.Port, ct);
        return await Answers.JsonAsync(req, Shown(begun), ct);
    }, ct);

    /// <summary>GET /api/account/browser: how far that sign-in has got.</summary>
    public Task<ApiResponse> BrowserAsync(ApiRequest req, CancellationToken ct) => WithAsync(req, account => Answers.JsonAsync(req, Shown(account.Browser), ct), ct);

    /// <summary>POST /api/account/browser/cancel: gives it up.</summary>
    public Task<ApiResponse> CancelBrowserAsync(ApiRequest req, CancellationToken ct) => WithAsync(req, account =>
    {
        account.CancelBrowser();
        return Answers.JsonAsync(req, Shown(account.Browser), ct);
    }, ct);

    /// <summary>
    /// GET /api/account/browser/back: the browser, back from Google or Apple. It is a page's own address, so it cannot carry
    /// the header the page sends: the ticket, which only the browser sent out has, stands in for it.
    /// </summary>
    public async Task<ApiResponse> BrowserBackAsync(ApiRequest req, CancellationToken ct)
    {
        if (_account is null) return req.CreateResponse(HttpStatusCode.NotFound);
        try
        {
            var (email, provider, connected) = await _account.ReturnedAsync(req.Url.Query, ct);
            return connected
                ? await PageAsync(req, $"{provider} is connected", $"{email} now opens your Trovolve account too.", ct)
                : await PageAsync(req, "You are signed in", $"Trovolve is signed in as {email}.", ct);
        }
        catch (AccountException ex) { return await PageAsync(req, "That did not work", ex.Message, ct); }
    }

    /// <summary>The page the person's browser ends on.</summary>
    private static async Task<ApiResponse> PageAsync(ApiRequest req, string heading, string words, CancellationToken ct)
    {
        var page = req.CreateResponse();
        page.Headers.Add("Content-Type", "text/html; charset=utf-8");
        page.Headers.Add("Cache-Control", "no-store");
        page.Headers.Add("Referrer-Policy", "no-referrer");
        page.Headers.Add("Content-Security-Policy", "default-src 'none'; style-src 'unsafe-inline'; frame-ancestors 'none'");
        await page.WriteStringAsync($$"""
            <!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>{{heading}} · Trovolve</title>
            <style>:root{color-scheme:light dark}body{font:17px/1.5 system-ui,sans-serif;max-width:32em;margin:18vh auto 0;padding:0 1.5em;overflow-wrap:anywhere}h1{font-size:1.5em}</style></head>
            <body><main><h1>{{heading}}</h1><p>{{HttpUtility.HtmlEncode(words)}}</p><p>You can close this tab and go back to Trovolve.</p></main></body></html>
            """, ct);
        return page;
    }

    private static AccountBrowserDto Shown(BrowserSignInState at) => new() { State = JsonNamingPolicy.CamelCase.ConvertName(at.Stage.ToString()), Url = at.Address, Problem = at.Problem };

    /// <summary>POST /api/account/sign-out: signs this device out.</summary>
    public Task<ApiResponse> SignOutAsync(ApiRequest req, CancellationToken ct) => WithAsync(req, async account =>
        await Answers.JsonAsync(req, new AccountSignedOutDto { Told = await account.SignOutAsync(ct) }, ct), ct);

    /// <summary>GET /api/account/devices: the devices the account is signed in on.</summary>
    public Task<ApiResponse> DevicesAsync(ApiRequest req, CancellationToken ct) => WithAsync(req, async account =>
        await Answers.JsonAsync(req, Listed(await account.DevicesAsync(ct)), ct), ct);

    /// <summary>POST /api/account/devices/{id}/remove: signs another device out, and lists those left.</summary>
    public Task<ApiResponse> RemoveAsync(ApiRequest req, string id, CancellationToken ct) => WithAsync(req, async account =>
        await Answers.JsonAsync(req, Listed(await account.RemoveAsync(id, ct)), ct), ct);

    /// <summary>POST /api/account/delete: deletes the account, once the person signed in within the last minutes.</summary>
    public Task<ApiResponse> DeleteAsync(ApiRequest req, CancellationToken ct) => WithAsync(req, async account =>
    {
        var deleted = await account.DeleteAsync(ct);
        return await Answers.JsonAsync(req, new AccountDeletedDto { State = Name(deleted.Answer), AppleLeft = deleted.AppleLeft }, ct);
    }, ct);

    private Task<ApiResponse> StateAsync(ApiRequest req, CancellationToken ct)
        => Answers.JsonAsync(req, new AccountDto { Available = _account is not null, Email = _account?.Email, EndedElsewhere = _account?.EndedElsewhere is true, Full = _account?.Full is { } full ? [.. full.Select(d => Shown(d, string.Empty))] : null }, ct);

    private async Task<ApiResponse> WithAsync(ApiRequest req, Func<AccountSignIn, Task<ApiResponse>> answer, CancellationToken ct)
    {
        if (!RequestGuard.Allows(req.Headers)) return await Unauthorized(req);
        if (_account is null) return await Answers.RefuseAsync(req, HttpStatusCode.NotFound, "This version of Trovolve has no accounts yet.", ct);
        try { return await answer(_account); }
        catch (AccountException ex) { return await Answers.RefuseAsync(req, HttpStatusCode.Conflict, ex.Message, ct); }
    }

    private static Task<ApiResponse> Unauthorized(ApiRequest req) => Task.FromResult(req.CreateResponse(HttpStatusCode.Unauthorized));

    private static AccountDevicesDto Listed(AccountDevices found) => new()
    {
        State = Name(found.Answer),
        HasPassword = found.Account?.HasPassword,
        SignIns = [.. (found.Account?.SignIns ?? []).Select(s => new AccountSignInDto { Email = s.Email, Password = s.Password, Google = s.Google, Apple = s.Apple })],
        Devices = [.. found.Devices.Select(d => Shown(d, found.Self))],
    };

    private static AccountDeviceDto Shown(AccountDevice d, string self) => new() { Id = d.Id, Kind = d.Kind, Name = d.Name, SeenAt = d.SeenAt, ThisOne = d.Id == self };

    private static string Name(AccountAnswer answer) => JsonNamingPolicy.CamelCase.ConvertName(answer.ToString());
}
