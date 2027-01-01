using System.Globalization;
using System.Net;
using System.Text.Json;
using Trovolve.Api.Http;
using Trovolve.Application.Plans;
using Trovolve.Application.Transfer;
using Trovolve.Contracts.Plans;
using Trovolve.Domain.Configuration;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Services;

namespace Trovolve.Api.Endpoints;

/// <summary>
/// The plan the person has, the removals left today, and buying, restoring and managing a plan through the phone's store;
/// and whether the person has accepted the terms of use.
/// </summary>
internal sealed class PlanEndpoints
{
    private static readonly JsonSerializerOptions Json = ApiJson.Reading;
    private readonly Subscription _subscription;
    private readonly DailyRemovals _removals;
    private readonly DailyBackups _backups;
    private readonly TermsAcceptance _terms;
    private readonly IProductSettingsSource _settings;
    private readonly PhoneBackup? _phone;
    private readonly PhoneNotices? _notices;

    /// <summary>The plan <paramref name="subscription"/> holds, with the removals <paramref name="removals"/> counts.</summary>
    /// <param name="subscription">The plan.</param>
    /// <param name="removals">Today's removals.</param>
    /// <param name="backups">How many the free plan backs up each day.</param>
    /// <param name="terms">Whether the person accepted the note asking for a backup.</param>
    /// <param name="settings">The product's settings, for how many days before a trial ends its reminder comes.</param>
    /// <param name="phone">On a phone, tells the computer it was paired with when the person accepts; null on a computer.</param>
    /// <param name="notices">A phone's notifications, told what the page has said already; null on a computer.</param>
    public PlanEndpoints(Subscription subscription, DailyRemovals removals, DailyBackups backups, TermsAcceptance terms, IProductSettingsSource settings, PhoneBackup? phone, PhoneNotices? notices)
    {
        _backups = backups;
        _subscription = subscription;
        _removals = removals;
        _terms = terms;
        _settings = settings;
        _phone = phone;
        _notices = notices;
    }

    /// <summary>GET /api/terms: the day the person accepted the note asking for a backup, here or on a device paired with this one.</summary>
    public async Task<ApiResponse> TermsAsync(ApiRequest req, CancellationToken ct)
    {
        var resp = req.CreateResponse();
        await resp.WriteAsJsonAsync(new TermsDto { Accepted = TermsAcceptance.Write(await _terms.AcceptedAsync(ct)) }, ct);
        return resp;
    }

    /// <summary>POST /api/terms/accept: the person accepts; a phone tells the computer it was paired with, so that it does not ask there.</summary>
    public async Task<ApiResponse> AcceptAsync(ApiRequest req, CancellationToken ct)
    {
        if (!RequestGuard.Allows(req.Headers)) return req.CreateResponse(HttpStatusCode.Unauthorized);
        var day = await _terms.AcceptAsync(ct);
        _phone?.TellAccepted();
        var resp = req.CreateResponse();
        await resp.WriteAsJsonAsync(new TermsDto { Accepted = TermsAcceptance.Write(day) }, ct);
        return resp;
    }

    /// <summary>GET /api/plan: the plan, today's removals, and the plans for sale.</summary>
    public Task<ApiResponse> GetAsync(ApiRequest req, CancellationToken ct) => PlanAsync(req, ct);

    /// <summary>POST /api/plan/buy: puts the store's sheet for the plan named in front of the person, and answers how it ended.</summary>
    public async Task<ApiResponse> BuyAsync(ApiRequest req, CancellationToken ct)
    {
        // Only the page itself may put the store's sheet in front of someone.
        if (!RequestGuard.Allows(req.Headers)) return req.CreateResponse(HttpStatusCode.Unauthorized);
        var request = await req.ReadJsonAsync<PlanBuyRequest>(Json, ct);
        if (request is null || !Enum.TryParse<PlanKind>(request.Kind, ignoreCase: true, out var kind) || !string.Equals(kind.ToString(), request.Kind, StringComparison.OrdinalIgnoreCase))
            return await RefuseAsync(req, HttpStatusCode.BadRequest, "Choose a plan first.", ct);
        PlanPurchase answer;
        try { answer = await _subscription.BuyAsync(kind, ct); }
        catch (InvalidOperationException ex) { return await RefuseAsync(req, HttpStatusCode.Conflict, ex.Message, ct); }
        catch (AccountException ex) { return await RefuseAsync(req, HttpStatusCode.Conflict, ex.Message, ct); }
        catch (StoreException ex) { return await RefuseAsync(req, HttpStatusCode.Conflict, ex.Message, ct); }
        var resp = req.CreateResponse();
        await resp.WriteAsJsonAsync(new PlanBuyResultDto { Outcome = JsonNamingPolicy.CamelCase.ConvertName(answer.ToString()), Plan = await DtoAsync(ct) }, ct);
        return resp;
    }

    /// <summary>POST /api/plan/restore: asks the store again for what was bought with the same account, and answers with the plan then.</summary>
    public async Task<ApiResponse> RestoreAsync(ApiRequest req, CancellationToken ct)
    {
        if (!RequestGuard.Allows(req.Headers)) return req.CreateResponse(HttpStatusCode.Unauthorized);
        try { await _subscription.RestoreAsync(ct); }
        catch (InvalidOperationException ex) { return await RefuseAsync(req, HttpStatusCode.Conflict, ex.Message, ct); }
        catch (StoreException ex) { return await RefuseAsync(req, HttpStatusCode.Conflict, ex.Message, ct); }
        return await PlanAsync(req, ct);
    }

    /// <summary>
    /// POST /api/plan/test: in a development build, chooses the plan to test as (Jamie, 2026-11-24), and answers with the
    /// plan then; 404 in any other build, which has none.
    /// </summary>
    public async Task<ApiResponse> TestAsync(ApiRequest req, CancellationToken ct)
    {
        if (!RequestGuard.Allows(req.Headers)) return req.CreateResponse(HttpStatusCode.Unauthorized);
        if (await _subscription.TestPlanAsync(ct) is null) return await RefuseAsync(req, HttpStatusCode.NotFound, "Plans for testing are only in a development build.", ct);
        var request = await req.ReadJsonAsync<PlanTestRequest>(Json, ct);
        if (request is null || !Enum.TryParse<TestPlan>(request.Plan, ignoreCase: true, out var plan) || !string.Equals(plan.ToString(), request.Plan, StringComparison.OrdinalIgnoreCase))
            return await RefuseAsync(req, HttpStatusCode.BadRequest, "Choose a plan to test as: asBought, free, trial, monthly, yearly, trialCancelled or monthlyCancelled.", ct);
        await _subscription.ChooseTestPlanAsync(plan, ct);
        return await PlanAsync(req, ct);
    }

    /// <summary>POST /api/plan/manage: opens the store's page for changing or cancelling the subscription.</summary>
    public async Task<ApiResponse> ManageAsync(ApiRequest req, CancellationToken ct)
    {
        if (!RequestGuard.Allows(req.Headers)) return req.CreateResponse(HttpStatusCode.Unauthorized);
        try { await _subscription.ManageAsync(ct); }
        catch (InvalidOperationException ex) { return await RefuseAsync(req, HttpStatusCode.Conflict, ex.Message, ct); }
        catch (StoreException ex) { return await RefuseAsync(req, HttpStatusCode.Conflict, ex.Message, ct); }
        return req.CreateResponse(HttpStatusCode.NoContent);
    }

    /// <summary>POST /api/plan/cancelled/told: the person has been told that the plan was cancelled; answers with the plan then.</summary>
    public async Task<ApiResponse> CancellationToldAsync(ApiRequest req, CancellationToken ct)
    {
        if (!RequestGuard.Allows(req.Headers)) return req.CreateResponse(HttpStatusCode.Unauthorized);
        await _subscription.CancellationToldAsync(ct);
        if (_notices is not null) await _notices.HiddenToldAsync(ct);
        return await PlanAsync(req, ct);
    }

    private async Task<ApiResponse> PlanAsync(ApiRequest req, CancellationToken ct)
    {
        var resp = req.CreateResponse();
        await resp.WriteAsJsonAsync(await DtoAsync(ct), ct);
        return resp;
    }

    private async Task<PlanDto> DtoAsync(CancellationToken ct)
    {
        // Both may wait for the phone's store, and neither needs the other's answer.
        var (standing, offering) = (StandingAsync(ct), _subscription.OffersAsync(ct));
        await Task.WhenAll(standing, offering);
        var (((plan, boughtIn, _), waits), offers) = (await standing, await offering);
        var today = await _removals.TodayAsync(ct);
        var product = await _settings.GetAsync(ct);
        return new PlanDto
        {
            Tier = plan.Tier.ToString().ToLowerInvariant(),
            Kind = plan.Kind == PlanKind.None ? null : Name(plan.Kind),
            Started = plan.Started?.ToString("O", CultureInfo.InvariantCulture),
            Until = plan.Until?.ToString("O", CultureInfo.InvariantCulture),
            Renews = plan.Renews,
            TellCancelled = await _subscription.CancelledAsync(plan, ct),
            SharedBy = plan.SharedBy,
            Store = _subscription.StoreName,
            BoughtIn = boughtIn,
            Waits = waits == PlanWaits.No ? null : JsonNamingPolicy.CamelCase.ConvertName(waits.ToString()),
            RemovalsPerDay = today.PerDay,
            BackupsPerDay = (await _backups.TodayAsync(ct)).PerDay,
            TrialReminderDays = product.TrialReminderDays,
            MonthlyReminderDays = product.MonthlyReminderDays,
            YearlyReminderDays = product.YearlyReminderDays,
            RemovedToday = today.Used,
            LeftToday = today.Left,
            Offers = [.. offers.Select(o => new PlanOfferDto { Kind = Name(o.Kind), Price = o.Product.Price, Amount = o.Product.Amount, Currency = o.Product.Currency })],
            ListPrices = [.. product.Prices.Listed.Select(p => new PlanOfferDto { Kind = Name(p.Kind), Price = p.Price.ToString("$0.00", CultureInfo.InvariantCulture), Amount = p.Price, Currency = "USD" })],
            TestPlan = await _subscription.TestPlanAsync(ct) is { } test ? JsonNamingPolicy.CamelCase.ConvertName(test.ToString()) : null,
        };
    }

    /// <summary>The plan, and why what was bought is not on.</summary>
    private async Task<(PlanNow Now, PlanWaits Waits)> StandingAsync(CancellationToken ct)
    {
        var now = await _subscription.NowAsync(ct);
        return (now, await _subscription.WaitsAsync(now, ct));
    }

    // As the page names it: "yearly", "familyMonthly".
    private static string Name(PlanKind kind) => JsonNamingPolicy.CamelCase.ConvertName(kind.ToString());

    private static async Task<ApiResponse> RefuseAsync(ApiRequest req, HttpStatusCode status, string why, CancellationToken ct)
    {
        var resp = req.CreateResponse();
        await resp.WriteStringAsync(why, ct);
        resp.StatusCode = status;
        return resp;
    }
}
