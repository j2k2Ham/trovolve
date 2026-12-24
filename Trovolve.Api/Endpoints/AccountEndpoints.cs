using System.Net;
using System.Text.Json;
using Trovolve.Api.Http;
using Trovolve.Application.Accounts;
using Trovolve.Contracts.Accounts;
using Trovolve.Domain.Services;

namespace Trovolve.Api.Endpoints;

/// <summary>The person's Trovolve account: signing in with an emailed code, the devices signed in, signing out and deleting it.</summary>
/// <param name="account">The account; null in a program that has none yet, as the phones' do.</param>
internal sealed class AccountEndpoints(AccountSignIn? account)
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
        await Answers.JsonAsync(req, new AccountDevicesDto { State = Name(await account.DeleteAsync(ct)) }, ct), ct);

    private Task<ApiResponse> StateAsync(ApiRequest req, CancellationToken ct)
        => Answers.JsonAsync(req, new AccountDto { Available = _account is not null, Email = _account?.Email }, ct);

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
        Devices = [.. found.Devices.Select(d => new AccountDeviceDto { Id = d.Id, Kind = d.Kind, Name = d.Name, SeenAt = d.SeenAt, ThisOne = d.Id == found.Self })],
    };

    private static string Name(AccountAnswer answer) => JsonNamingPolicy.CamelCase.ConvertName(answer.ToString());
}
