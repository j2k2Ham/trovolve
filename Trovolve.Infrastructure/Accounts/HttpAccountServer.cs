using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Trovolve.Domain.Configuration;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Services;

namespace Trovolve.Infrastructure.Accounts;

/// <summary>
/// Accounts over HTTPS: Neon Auth says who a person is, and the accounts server (<c>Trovolve.Accounts</c>) keeps the
/// devices signed in. Neon's session is a cookie, kept and sent by hand, so <paramref name="http"/> must keep none itself.
/// </summary>
/// <param name="http">One client for every request, keeping no cookies; a request is stopped by its time limit or its token.</param>
/// <param name="options">The two addresses.</param>
public sealed class HttpAccountServer(HttpClient http, AccountOptions options) : IAccountServer
{
    private const string Unreachable = "Trovolve could not reach your account. Check the internet connection, then try again.";
    private const string Later = "Trovolve could not reach your account just now. Try again in a few minutes.";

    /// <inheritdoc />
    public bool Available => options.Ready;

    /// <inheritdoc />
    public async Task SendCodeAsync(string email, CancellationToken ct)
    {
        using var answer = await AuthAsync(HttpMethod.Post, "email-otp/send-verification-otp", null, Body(new CodeWanted(email, "sign-in"), HttpAccountJson.Default.CodeWanted), ct);
        if (!answer.IsSuccessStatusCode) throw await RefusedAsync(answer, ct);
    }

    /// <inheritdoc />
    public async Task<AccountSession> SignInAsync(string email, string code, CancellationToken ct)
    {
        using var answer = await AuthAsync(HttpMethod.Post, "sign-in/email-otp", null, Body(new CodeTyped(email, code), HttpAccountJson.Default.CodeTyped), ct);
        return await SessionAsync(answer, ct);
    }

    /// <inheritdoc />
    public async Task<AccountSession> SignInWithPasswordAsync(string email, string password, CancellationToken ct)
    {
        using var answer = await AuthAsync(HttpMethod.Post, "sign-in/email", null, Body(new PasswordTyped(email, password), HttpAccountJson.Default.PasswordTyped), ct);
        return await SessionAsync(answer, ct);
    }

    /// <inheritdoc />
    public async Task SendPasswordCodeAsync(string email, CancellationToken ct)
    {
        // Neon sends this code only to an account there is, and answers the same when there is none. Signing up makes one
        // and changes none, under a password nobody knows: the code then confirms the address and sets the person's own.
        var unknown = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        using (var made = await AuthAsync(HttpMethod.Post, "sign-up/email", null, Body(new NewPerson(email, unknown, string.Empty), HttpAccountJson.Default.NewPerson), ct))
            if (!made.IsSuccessStatusCode) throw await RefusedAsync(made, ct);
        using var answer = await AuthAsync(HttpMethod.Post, "email-otp/send-verification-otp", null, Body(new CodeWanted(email, "forget-password"), HttpAccountJson.Default.CodeWanted), ct);
        if (!answer.IsSuccessStatusCode) throw await RefusedAsync(answer, ct);
    }

    /// <inheritdoc />
    public async Task SetPasswordAsync(string email, string code, string password, CancellationToken ct)
    {
        using var answer = await AuthAsync(HttpMethod.Post, "email-otp/reset-password", null, Body(new PasswordChosen(email, code, password), HttpAccountJson.Default.PasswordChosen), ct);
        if (!answer.IsSuccessStatusCode) throw await RefusedAsync(answer, ct);
    }

    /// <inheritdoc />
    public async Task<BrowserSignIn> StartBrowserAsync(AccountProvider provider, int? port, string ticket, CancellationToken ct)
    {
        // Neon returns only to a web address it trusts, so our server's own page hands the browser on to this computer, or to the phone's app.
        var back = $"{options.ServerUrl.TrimEnd('/')}/return?{(port is null ? "" : $"port={port}&")}ticket={ticket}";
        var wanted = new BrowserWanted(provider == AccountProvider.Google ? "google" : "apple", back, DisableRedirect: true);
        using var answer = await AuthAsync(HttpMethod.Post, "sign-in/social", null, Body(wanted, HttpAccountJson.Default.BrowserWanted), ct);
        if (!answer.IsSuccessStatusCode) throw await RefusedAsync(answer, ct);
        var begun = await ReadAsync(answer, HttpAccountJson.Default.BrowserBegun, ct);
        // The person's browser is sent there, so it is a web page or nothing.
        if (!AccountOptions.Safe(begun.Url)) throw new AccountException(Later);
        return new BrowserSignIn(begun.Url, string.Join("; ", Cookies(answer)));
    }

    /// <inheritdoc />
    public async Task<AccountSession> FinishBrowserAsync(string secret, string answer, CancellationToken ct)
    {
        using var signedIn = await AuthAsync(HttpMethod.Get, $"get-session?neon_auth_session_verifier={Uri.EscapeDataString(answer)}", secret, null, ct);
        return await SessionAsync(signedIn, ct);
    }

    /// <summary>The cookies an answer sets, each as "name=value".</summary>
    private static IEnumerable<string> Cookies(HttpResponseMessage answer)
        => answer.Headers.TryGetValues("Set-Cookie", out var set) ? set.Select(c => c.Split(';')[0]) : [];

    /// <summary>The session a sign-in answered with.</summary>
    private static async Task<AccountSession> SessionAsync(HttpResponseMessage answer, CancellationToken ct)
    {
        if (!answer.IsSuccessStatusCode) throw await RefusedAsync(answer, ct);
        var person = await ReadAsync(answer, HttpAccountJson.Default.SignedInPerson, ct);
        // Its name, with what comes before it, is Neon's to choose, so the cookie is kept as "name=value".
        var session = Cookies(answer).FirstOrDefault(c => c.Contains("session_token=", StringComparison.Ordinal));
        return session is null ? throw new AccountException(Later) : new AccountSession(person.User.Email, session);
    }

    /// <inheritdoc />
    public async Task<string?> PassAsync(string session, CancellationToken ct)
    {
        using var answer = await AuthAsync(HttpMethod.Get, "token", session, null, ct);
        if (answer.StatusCode == HttpStatusCode.Unauthorized) return null;
        if (!answer.IsSuccessStatusCode) throw await RefusedAsync(answer, ct);
        return (await ReadAsync(answer, HttpAccountJson.Default.PassGiven, ct)).Token;
    }

    /// <inheritdoc />
    public async Task EndSessionAsync(string session, CancellationToken ct)
    {
        using var answer = await AuthAsync(HttpMethod.Post, "sign-out", session, new StringContent("{}", MediaTypeHeaderValue.Parse("application/json")), ct);
        if (!answer.IsSuccessStatusCode) throw await RefusedAsync(answer, ct);
    }

    /// <inheritdoc />
    public async Task<DeviceAdded> AddDeviceAsync(string pass, string id, string kind, string name, DateOnly? accepted, CancellationToken ct)
    {
        using var answer = await ServerAsync(HttpMethod.Post, "devices", pass, Body(new NewDevice(id, kind, name, accepted), HttpAccountJson.Default.NewDevice), ct);
        // The one refusal that comes with a list: the phones and tablets signed in already.
        if (answer.StatusCode == HttpStatusCode.Conflict) return new(null, (await ReadAsync(answer, HttpAccountJson.Default.DeviceList, ct)).Devices);
        if (!answer.IsSuccessStatusCode) throw await RefusedAsync(answer, ct);
        return new((await ReadAsync(answer, HttpAccountJson.Default.KeyGiven, ct)).Key, []);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AccountDevice>?> DevicesAsync(string pass, CancellationToken ct)
    {
        using var answer = await ServerAsync(HttpMethod.Get, "devices", pass, null, ct);
        if (answer.StatusCode == HttpStatusCode.Unauthorized) return null;
        if (!answer.IsSuccessStatusCode) throw await RefusedAsync(answer, ct);
        return (await ReadAsync(answer, HttpAccountJson.Default.DeviceList, ct)).Devices;
    }

    /// <inheritdoc />
    public async Task<bool> RemoveDeviceAsync(string pass, string id, CancellationToken ct)
    {
        using var answer = await ServerAsync(HttpMethod.Delete, $"devices/{Uri.EscapeDataString(id)}", pass, null, ct);
        if (answer.StatusCode == HttpStatusCode.Unauthorized) return false;
        return answer.IsSuccessStatusCode ? true : throw await RefusedAsync(answer, ct);
    }

    /// <inheritdoc />
    public Task<bool> IsFreshAsync(string pass, CancellationToken ct) => ProvenAsync(HttpMethod.Get, "fresh", pass, null, ct);

    /// <inheritdoc />
    public Task<bool> ConnectAsync(string pass, string other, CancellationToken ct)
        => ProvenAsync(HttpMethod.Post, "sign-ins", pass, Body(new OtherSignIn(other), HttpAccountJson.Default.OtherSignIn), ct);

    /// <inheritdoc />
    public async Task<string?> AppleTokenAsync(string session, CancellationToken ct)
    {
        using var listed = await AuthAsync(HttpMethod.Get, "list-accounts", session, null, ct);
        if (!listed.IsSuccessStatusCode) throw await RefusedAsync(listed, ct);
        if ((await ReadAsync(listed, HttpAccountJson.Default.IReadOnlyListWayIn, ct)).FirstOrDefault(w => w.ProviderId == "apple") is not { } apple) return null;
        using var given = await AuthAsync(HttpMethod.Post, "get-access-token", session, Body(new TokenWanted(apple.Id), HttpAccountJson.Default.TokenWanted), ct);
        if (!given.IsSuccessStatusCode) throw await RefusedAsync(given, ct);
        return (await ReadAsync(given, HttpAccountJson.Default.TokenGiven, ct)).AccessToken;
    }

    /// <inheritdoc />
    public async Task<AccountDeletion> DeleteAccountAsync(string pass, string? appleToken, CancellationToken ct)
    {
        var body = appleToken is null ? null : Body(new AppleGiven(appleToken), HttpAccountJson.Default.AppleGiven);
        using var answer = await ServerAsync(HttpMethod.Delete, "account", pass, body, ct);
        if (IsUnproven(answer)) return AccountDeletion.SignInAgain;
        if (!answer.IsSuccessStatusCode) throw await RefusedAsync(answer, ct);
        return (await ReadAsync(answer, HttpAccountJson.Default.AccountDeleted, ct)).AppleLeft ? AccountDeletion.AppleLeft : AccountDeletion.Deleted;
    }

    /// <summary>The pass opens nothing any more, or its person signed in too long ago.</summary>
    private static bool IsUnproven(HttpResponseMessage answer) => answer.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden;

    /// <summary>Asks for what only a person just signed in may do; false when they must sign in again first.</summary>
    private async Task<bool> ProvenAsync(HttpMethod method, string path, string pass, HttpContent? body, CancellationToken ct)
    {
        using var answer = await ServerAsync(method, path, pass, body, ct);
        if (IsUnproven(answer)) return false;
        return answer.IsSuccessStatusCode ? true : throw await RefusedAsync(answer, ct);
    }

    /// <inheritdoc />
    public async Task<AccountRead?> AccountAsync(string key, CancellationToken ct)
    {
        using var answer = await ServerAsync(HttpMethod.Get, "account", key, null, ct);
        if (answer.StatusCode == HttpStatusCode.Unauthorized) return null;
        if (!answer.IsSuccessStatusCode) throw await RefusedAsync(answer, ct);
        var read = await ReadAsync(answer, HttpAccountJson.Default.AccountAnswered, ct);
        return new(read.HasPassword, read.SignIns, read.StoreId, read.Plan is { } plan ? Bought(plan) : null);
    }

    // A plan this version does not know, as a later one may bring, is an answer it cannot read.
    private static BoughtPlan Bought(PlanAnswered plan)
    {
        PlanTier? tier = plan.Tier switch { "trial" => PlanTier.Trial, "pro" => PlanTier.Pro, "family" => PlanTier.Family, _ => null };
        PlanKind? kind = plan.Kind switch { null => PlanKind.None, "yearly" => PlanKind.Yearly, "monthly" => PlanKind.Monthly, "family" => PlanKind.Family, "familyMonthly" => PlanKind.FamilyMonthly, _ => null };
        if (tier is null || kind is null) throw new AccountException(Later);
        var store = plan.Store switch { "apple" => "App Store", "google" => "Google Play", _ => null };
        return new(new Entitlement(tier.Value, kind.Value, plan.Started, plan.Until, Renews: plan.Renews), store);
    }

    /// <inheritdoc />
    public async Task<bool> LinkAsync(string key, PurchaseProof purchase, CancellationToken ct)
    {
        using var answer = await ServerAsync(HttpMethod.Post, "purchases", key, Body(new PurchaseGiven(purchase.Store, purchase.Text, purchase.Renewal), HttpAccountJson.Default.PurchaseGiven), ct);
        if (answer.StatusCode == HttpStatusCode.Conflict) return false;
        return answer.IsSuccessStatusCode ? true : throw await RefusedAsync(answer, ct);
    }

    /// <inheritdoc />
    public async Task<string?> ComputerPassAsync(string key, CancellationToken ct)
    {
        using var answer = await ServerAsync(HttpMethod.Post, "computers/pass", key, null, ct);
        if (answer.StatusCode == HttpStatusCode.Unauthorized) return null;
        if (!answer.IsSuccessStatusCode) throw await RefusedAsync(answer, ct);
        return (await ReadAsync(answer, HttpAccountJson.Default.OtherSignIn, ct)).Pass;
    }

    /// <inheritdoc />
    public async Task<ComputerAdded?> AddComputerAsync(string pass, string id, string name, DateOnly? accepted, CancellationToken ct)
    {
        using var answer = await ServerAsync(HttpMethod.Post, "computers", pass, Body(new NewDevice(id, "computer", name, accepted), HttpAccountJson.Default.NewDevice), ct);
        if (answer.StatusCode == HttpStatusCode.Unauthorized) return null;
        if (!answer.IsSuccessStatusCode) throw await RefusedAsync(answer, ct);
        return await ReadAsync(answer, HttpAccountJson.Default.ComputerAdded, ct);
    }

    /// <inheritdoc />
    public async Task SignOutAsync(string key, CancellationToken ct)
    {
        using var answer = await ServerAsync(HttpMethod.Delete, "device", key, null, ct);
        if (!answer.IsSuccessStatusCode) throw await RefusedAsync(answer, ct);
    }

    private Task<HttpResponseMessage> AuthAsync(HttpMethod method, string path, string? session, HttpContent? body, CancellationToken ct)
    {
        var asked = new HttpRequestMessage(method, $"{options.AuthUrl.TrimEnd('/')}/{path}") { Content = body };
        // Neon answers only an origin among its trusted domains, which our server's own address is.
        asked.Headers.Add("Origin", new Uri(options.ServerUrl).GetLeftPart(UriPartial.Authority));
        if (session is not null) asked.Headers.Add("Cookie", session);
        return SendAsync(asked, ct);
    }

    private Task<HttpResponseMessage> ServerAsync(HttpMethod method, string path, string token, HttpContent? body, CancellationToken ct)
    {
        var asked = new HttpRequestMessage(method, $"{options.ServerUrl.TrimEnd('/')}/{path}") { Content = body };
        asked.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return SendAsync(asked, ct);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage asked, CancellationToken ct)
    {
        using (asked)
        {
            try { return await http.SendAsync(asked, ct); }
            catch (HttpRequestException ex) { throw new AccountException(Unreachable, ex); }
            // The client's own time limit, not the caller giving up, which goes on as it is.
            catch (TaskCanceledException ex) when (!ct.IsCancellationRequested) { throw new AccountException(Unreachable, ex); }
        }
    }

    // Sent whole, with its length, as a server may not take a body sent in pieces.
    private static ByteArrayContent Body<T>(T value, JsonTypeInfo<T> type)
    {
        var body = new ByteArrayContent(JsonSerializer.SerializeToUtf8Bytes(value, type));
        body.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return body;
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage answer, JsonTypeInfo<T> type, CancellationToken ct) where T : class
    {
        try { return JsonSerializer.Deserialize(await answer.Content.ReadAsStringAsync(ct), type) ?? throw new JsonException("Nothing was answered."); }
        catch (JsonException ex) { throw new AccountException(Later, ex); }
    }

    /// <summary>Why a server refused, in words for the person; the status and the server's code go to the log with it.</summary>
    private static async Task<AccountException> RefusedAsync(HttpResponseMessage answer, CancellationToken ct)
    {
        var said = await answer.Content.ReadAsStringAsync(ct);
        var code = Code(said);
        var words = (code, answer.StatusCode) switch
        {
            // Neon says the same of a code mistyped, used or replaced by a newer one, and of one too old or locked when tried again.
            ("INVALID_OTP", _) => "That code does not work. Check it against the newest email from Trovolve. A code works once, for 5 minutes: if this one is older or used, ask for another.",
            ("OTP_EXPIRED", _) => "That code is too old: a code works for 5 minutes. Ask for another.",
            ("TOO_MANY_ATTEMPTS", _) => "That code was typed wrong too many times, and no longer works. Ask for another.",
            ("INVALID_EMAIL_OR_PASSWORD", _) => "That password does not go with that email address. Check both. If your account has no password yet, or you forgot it, press Forgot password.",
            ("EMAIL_NOT_VERIFIED", _) => "That email address is not confirmed yet. Press Forgot password, and Trovolve emails you a code.",
            ("INVALID_EMAIL", _) => "Type a whole email address, such as name@example.com.",
            ("has_plan", _) => "That sign-in has a Trovolve account with a plan of its own, so nothing was connected. Connect it once that plan has ended.",
            (_, HttpStatusCode.TooManyRequests) => "Too many tries. Wait a minute, then try again.",
            _ => Later,
        };
        return new AccountException(words, new HttpRequestException($"Answered {(int)answer.StatusCode} {code}", null, answer.StatusCode));
    }

    private static string? Code(string said)
    {
        try { return JsonSerializer.Deserialize(said, HttpAccountJson.Default.Refusal) is { } refusal ? refusal.Code ?? refusal.Error : null; }
        // A refusal that is not JSON, as from a server between: its status is all there is to go by.
        catch (JsonException) { return null; }
    }

    internal sealed record CodeWanted(string Email, string Type);
    internal sealed record CodeTyped(string Email, string Otp);
    internal sealed record PasswordTyped(string Email, string Password);
    internal sealed record PasswordChosen(string Email, string Otp, string Password);
    internal sealed record NewPerson(string Email, string Password, string Name);
    internal sealed record BrowserWanted(string Provider, [property: JsonPropertyName("callbackURL")] string CallbackUrl, bool DisableRedirect);
    internal sealed record BrowserBegun(string Url);
    internal sealed record Person(string Email);
    internal sealed record SignedInPerson(Person User);
    internal sealed record OtherSignIn(string Pass);
    internal sealed record PassGiven(string Token);
    /// <summary>One of the ways in Neon keeps for a person, by its own id for it.</summary>
    internal sealed record WayIn(string Id, string ProviderId);
    internal sealed record TokenWanted(string AccountId);
    internal sealed record TokenGiven(string AccessToken);
    internal sealed record AppleGiven(string Apple);
    internal sealed record AccountDeleted(bool AppleLeft);
    internal sealed record NewDevice(string Id, string Kind, string Name, DateOnly? Accepted);
    internal sealed record KeyGiven(string Key);
    internal sealed record DeviceList(IReadOnlyList<AccountDevice> Devices);
    internal sealed record AccountAnswered(bool HasPassword, IReadOnlyList<AccountWay> SignIns, string StoreId, PlanAnswered? Plan);
    internal sealed record PlanAnswered(string Tier, string? Kind, string? Store, DateTimeOffset? Started, DateTimeOffset Until, bool Renews);
    internal sealed record PurchaseGiven(string Store, string Proof, string? Renewal);
    /// <summary>Neon Auth's word for why it refused, or our server's.</summary>
    internal sealed record Refusal(string? Code = null, string? Error = null);
}

/// <summary>
/// The JSON the account's servers are sent and answer, read and written by code made when Trovolve is built. An answer
/// that lacks a part Trovolve needs is refused, not read as empty.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, RespectRequiredConstructorParameters = true, RespectNullableAnnotations = true)]
[JsonSerializable(typeof(HttpAccountServer.CodeWanted))]
[JsonSerializable(typeof(HttpAccountServer.CodeTyped))]
[JsonSerializable(typeof(HttpAccountServer.PasswordTyped))]
[JsonSerializable(typeof(HttpAccountServer.PasswordChosen))]
[JsonSerializable(typeof(HttpAccountServer.NewPerson))]
[JsonSerializable(typeof(HttpAccountServer.BrowserWanted))]
[JsonSerializable(typeof(HttpAccountServer.BrowserBegun))]
[JsonSerializable(typeof(HttpAccountServer.AccountAnswered))]
[JsonSerializable(typeof(HttpAccountServer.PurchaseGiven))]
[JsonSerializable(typeof(HttpAccountServer.SignedInPerson))]
[JsonSerializable(typeof(HttpAccountServer.OtherSignIn))]
[JsonSerializable(typeof(HttpAccountServer.PassGiven))]
[JsonSerializable(typeof(IReadOnlyList<HttpAccountServer.WayIn>))]
[JsonSerializable(typeof(HttpAccountServer.TokenWanted))]
[JsonSerializable(typeof(HttpAccountServer.TokenGiven))]
[JsonSerializable(typeof(HttpAccountServer.AppleGiven))]
[JsonSerializable(typeof(HttpAccountServer.AccountDeleted))]
[JsonSerializable(typeof(HttpAccountServer.NewDevice))]
[JsonSerializable(typeof(HttpAccountServer.KeyGiven))]
[JsonSerializable(typeof(ComputerAdded))]
[JsonSerializable(typeof(HttpAccountServer.DeviceList))]
[JsonSerializable(typeof(HttpAccountServer.Refusal))]
internal sealed partial class HttpAccountJson : JsonSerializerContext;
