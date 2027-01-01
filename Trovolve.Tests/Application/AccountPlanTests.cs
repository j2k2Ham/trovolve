using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Trovolve.Application.Accounts;
using Trovolve.Application.Plans;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Tests.Application;

/// <summary>The plan of a Trovolve account on each of its devices: bought for it, kept while it cannot be asked, and never taken for over when that is not known.</summary>
public class AccountPlanTests
{
    private static readonly DateTimeOffset NextYear = TestClock.Day.AddYears(1);
    private static readonly BoughtPlan Yearly = new(new(PlanTier.Pro, PlanKind.Yearly, TestClock.Day, NextYear), "App Store");

    private readonly FakeAccountServer _server = new();
    private readonly MemoryAccountSecrets _secrets = new();
    private readonly FakeAppStore _app = new() { Proof = new("apple", "signed", "renewal") };
    private readonly TestClock _clock = new();
    private readonly MemoryPlanStore _store = new();
    private readonly ListLogger<AccountPlan> _log = new();
    private readonly AccountSignIn _account;
    private readonly AccountPlan _plan;
    private readonly Subscription _phone;

    public AccountPlanTests()
    {
        _account = new AccountSignIn(_server, _secrets, new MemoryPairs("0123456789abcdef0123456789abcdef"), new AccountDeviceKind("phone", "iPhone"), TestPlans.Terms(), NullLogger<AccountSignIn>.Instance);
        (_plan, _phone) = Started();
    }

    /// <summary>The plan as Trovolve just started has it.</summary>
    private (AccountPlan, Subscription) Started(bool store = true)
    {
        var plan = new AccountPlan(_account, _store, _clock, _log, store ? _app : null);
        return (plan, TestPlans.Subscription(new PlanParts { App = store ? _app : null, Clock = _clock, Store = _store, Account = plan }));
    }

    private Task SignInAsync(CancellationToken ct) => _account.SignInAsync("jo@example.com", "123456", ct);

    private static StorePurchase Standing(string product = PlanProducts.Yearly, bool renews = true, string proof = "signed") => new(product, TestClock.Day, NextYear, Trial: false, renews, new("apple", proof));

    private int Asked(string what) => _server.Asked.Count(a => a == what);

    [Test]
    public async Task Nothing_Is_Sold_To_Somebody_Not_Signed_In(CancellationToken ct)
    {
        await Assert.That(await _phone.BuyAsync(PlanKind.Yearly, ct)).IsEqualTo(PlanPurchase.SignIn);
        await Assert.That((_app.Bought.Count, _server.Asked.Count)).IsEqualTo((0, 0));
    }

    [Test]
    public async Task A_Plan_Is_Bought_For_The_Account_And_On_For_Every_Device_Signed_In(CancellationToken ct)
    {
        await SignInAsync(ct);
        _server.Purchases["signed"] = Yearly;
        await Assert.That(await _phone.BuyAsync(PlanKind.Yearly, ct)).IsEqualTo(PlanPurchase.Bought);
        await Assert.That(_app.BoughtFor).IsEqualTo("store-id");
        await Assert.That(await _phone.NowAsync(ct)).IsEqualTo(new PlanNow(Yearly.Plan, "App Store", Over: false));

        // A computer, with no store, signed in to the same account.
        var (_, computer) = Started(store: false);
        await Assert.That(await computer.CurrentAsync(ct)).IsEqualTo(Yearly.Plan);
        await Assert.That(await computer.WaitsAsync(await computer.NowAsync(ct), ct)).IsEqualTo(PlanWaits.No);
    }

    [Test]
    public async Task Coming_Back_Asks_The_Account_Unless_It_Answered_A_Moment_Ago(CancellationToken ct)
    {
        // Signed in to none, or in a build with no accounts, there is nothing to ask.
        await _phone.CheckAccountAsync(ct);
        await TestPlans.Subscription(new PlanParts()).CheckAccountAsync(ct);
        await Assert.That(_server.Asked.Count).IsEqualTo(0);

        await SignInAsync(ct);
        var before = Asked("opens");
        await _phone.CheckAccountAsync(ct);
        await _phone.CheckAccountAsync(ct);
        await Assert.That(Asked("opens")).IsEqualTo(before + 1);
        _clock.Now += TimeSpan.FromSeconds(10);
        _server.Devices.Clear();
        await _phone.CheckAccountAsync(ct);
        await Assert.That((Asked("opens"), _account.EndedElsewhere, _account.Email)).IsEqualTo((before + 2, true, null));
    }

    [Test]
    [Arguments(StoreAnswer.Cancelled, PlanPurchase.Cancelled)]
    [Arguments(StoreAnswer.Pending, PlanPurchase.Pending)]
    public async Task A_Purchase_Not_Made_Links_Nothing(StoreAnswer answer, PlanPurchase ended, CancellationToken ct)
    {
        await SignInAsync(ct);
        _app.Answer = answer;
        await Assert.That(await _phone.BuyAsync(PlanKind.Yearly, ct)).IsEqualTo(ended);
        await Assert.That(await _phone.WaitsAsync(await _phone.NowAsync(ct), ct)).IsEqualTo(PlanWaits.No);
        await Assert.That(Asked("link signed")).IsEqualTo(0);
    }

    [Test]
    [Arguments("App Store", null)]
    [Arguments("Google Play", "Your account has a Trovolve plan already, bought in Google Play. Change it there.")]
    [Arguments(null, "Your account has Trovolve Pro already.")]
    public async Task Another_Plan_Is_Sold_Only_Where_The_First_Was_Bought(string? boughtIn, string? refusal, CancellationToken ct)
    {
        await SignInAsync(ct);
        _server.Plan = Yearly with { BoughtIn = boughtIn };
        _server.Purchases["signed"] = Yearly;
        if (refusal is null) await Assert.That(await _phone.BuyAsync(PlanKind.Monthly, ct)).IsEqualTo(PlanPurchase.Bought);
        else await Assert.That((await Assert.ThrowsAsync<StoreException>(() => _phone.BuyAsync(PlanKind.Monthly, ct)))!.Message).IsEqualTo(refusal);
        await Assert.That(_app.Bought.Count).IsEqualTo(refusal is null ? 1 : 0);
    }

    [Test]
    public async Task An_Android_Phone_Is_Sent_To_The_App_Store_For_A_Plan_Bought_There(CancellationToken ct)
    {
        await SignInAsync(ct);
        _server.Plan = Yearly;
        var play = new Mock<IAppStore>();
        play.SetupGet(s => s.Name).Returns("Google Play");
        play.Setup(s => s.PurchasesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        var android = new Subscription(_store, _clock, play.Object, NullLogger<Subscription>.Instance, account: new AccountPlan(_account, _store, _clock, _log, play.Object));
        await Assert.That((await Assert.ThrowsAsync<StoreException>(() => android.BuyAsync(PlanKind.Monthly, ct)))!.Message)
            .IsEqualTo("Your account has a Trovolve plan already, bought in the App Store. Change it there.");
    }

    [Test]
    public async Task Nothing_Is_Sold_While_The_Account_Cannot_Be_Reached(CancellationToken ct)
    {
        await SignInAsync(ct);
        _server.Fails = "opens";
        await Assert.That((await Assert.ThrowsAsync<AccountException>(() => _phone.BuyAsync(PlanKind.Yearly, ct)))!.Message).StartsWith("Trovolve could not reach your account.");
        await Assert.That(_app.Bought).IsEmpty();
    }

    [Test]
    public async Task Bought_But_Not_Linked_Yet_Is_Linked_Later_By_Itself(CancellationToken ct)
    {
        await SignInAsync(ct);
        _server.Fails = "link signed";
        await Assert.That(await _phone.BuyAsync(PlanKind.Yearly, ct)).IsEqualTo(PlanPurchase.Waiting);
        await Assert.That(await _phone.WaitsAsync(await _phone.NowAsync(ct), ct)).IsEqualTo(PlanWaits.Account);
        // That Pro is not on is not known for certain: it was paid for.
        await Assert.That(await _phone.EndedAsync(ct)).IsFalse();

        _server.Fails = string.Empty;
        _server.Purchases["signed"] = Yearly;
        await Assert.That((await _phone.CurrentAsync(ct)).Pro).IsFalse().Because("the server is asked at most once a minute");
        _clock.Now = _clock.Now.AddMinutes(1);
        await Assert.That((await _phone.CurrentAsync(ct)).Pro).IsTrue();
    }

    [Test]
    public async Task What_Another_Account_Has_Is_Said_And_Not_Taken(CancellationToken ct)
    {
        await SignInAsync(ct);
        await Assert.That(await _phone.BuyAsync(PlanKind.Yearly, ct)).IsEqualTo(PlanPurchase.OtherAccount);
        await Assert.That((await _phone.WaitsAsync(await _phone.NowAsync(ct), ct), await _phone.EndedAsync(ct))).IsEqualTo((PlanWaits.OtherAccount, true));
    }

    [Test]
    public async Task Bought_Before_Signing_In_It_Waits_And_Is_Linked_At_The_First_Sign_In(CancellationToken ct)
    {
        await Assert.That(await _phone.WaitsAsync(await _phone.NowAsync(ct), ct)).IsEqualTo(PlanWaits.No);
        _app.Purchases.Add(Standing());
        await Assert.That((await _phone.CurrentAsync(ct), await _phone.WaitsAsync(await _phone.NowAsync(ct), ct))).IsEqualTo((Entitlement.Free, PlanWaits.SignIn));

        _server.Purchases["signed"] = Yearly;
        await SignInAsync(ct);
        await Assert.That((await _phone.CurrentAsync(ct), await _phone.WaitsAsync(await _phone.NowAsync(ct), ct))).IsEqualTo((Yearly.Plan, PlanWaits.No));
        await Assert.That(Asked("link signed")).IsEqualTo(1);
    }

    [Test]
    public async Task Only_What_The_Account_Lacks_Is_Linked(CancellationToken ct)
    {
        await SignInAsync(ct);
        _server.Plan = Yearly;
        _app.Purchases.AddRange([Standing(), Standing("other", proof: "not ours"), new StorePurchase(PlanProducts.Yearly, TestClock.Day, NextYear, Trial: false)]);
        await _plan.RefreshAsync(ct);
        await Assert.That(_server.Asked.Where(a => a.StartsWith("link", StringComparison.Ordinal))).IsEmpty();
        await Assert.That(await _phone.WaitsAsync(await _phone.NowAsync(ct), ct)).IsEqualTo(PlanWaits.No);

        // Another plan, one cancelled since, and one renewed since.
        _app.Purchases.Clear();
        _app.Purchases.AddRange([Standing(PlanProducts.Monthly, proof: "monthly"), Standing(renews: false, proof: "cancelled"), Standing(proof: "renewed") with { Expires = NextYear.AddYears(1) }]);
        foreach (var proof in new[] { "monthly", "cancelled", "renewed" }) _server.Purchases[proof] = Yearly;
        await _plan.RefreshAnewAsync(ct);
        await Assert.That(_server.Asked.Where(a => a.StartsWith("link", StringComparison.Ordinal))).IsEquivalentTo(["link monthly", "link cancelled", "link renewed"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_Store_Out_Of_Reach_Takes_Nothing_From_The_Account(CancellationToken ct)
    {
        await SignInAsync(ct);
        _server.Plan = Yearly;
        _app.Unreachable = true;
        await Assert.That(await _phone.CurrentAsync(ct)).IsEqualTo(Yearly.Plan);
        await Assert.That(_log.Lines.Single().Error).IsTypeOf<StoreException>();
    }

    [Test]
    public async Task A_Purchase_That_Cannot_Be_Linked_Takes_No_Plan_Away(CancellationToken ct)
    {
        await SignInAsync(ct);
        _server.Plan = Yearly;
        _app.Purchases.Add(Standing(PlanProducts.Family));
        _server.Fails = "link signed";
        await Assert.That(await _phone.CurrentAsync(ct)).IsEqualTo(Yearly.Plan);
    }

    [Test]
    public async Task The_Plan_Is_Asked_For_Once_An_Hour_Beside_What_Is_Answered(CancellationToken ct)
    {
        await SignInAsync(ct);
        await Assert.That(await _phone.NowAsync(ct)).IsEqualTo(new PlanNow(Entitlement.Free, null, Over: true));
        async Task<int> AskedAfterAsync(TimeSpan passed)
        {
            var before = Asked("opens");
            _clock.Now += passed;
            await _phone.CurrentAsync(ct);
            // Waits for the question just begun, if one was: what it asks itself is counted away.
            await _plan.RefreshAnewAsync(ct);
            return Asked("opens") - before - 1;
        }

        // Bought on another device: with no plan yet, this one learns of it within a minute, then asks once an hour.
        await Assert.That(await AskedAfterAsync(TimeSpan.FromSeconds(59))).IsEqualTo(0);
        _server.Plan = Yearly;
        await Assert.That(await AskedAfterAsync(TimeSpan.FromMinutes(1))).IsEqualTo(1);
        await Assert.That((await _phone.CurrentAsync(ct)).Pro).IsTrue();
        await Assert.That(await AskedAfterAsync(TimeSpan.FromMinutes(59))).IsEqualTo(0);
        await Assert.That(await AskedAfterAsync(TimeSpan.FromHours(1))).IsEqualTo(1);
    }

    [Test]
    public async Task Offline_The_Plan_Stands_Until_Its_End_And_Only_A_Cancelled_One_Is_Then_Over(CancellationToken ct)
    {
        await SignInAsync(ct);
        foreach (var renews in new[] { true, false })
        {
            _server.Fails = string.Empty;
            _server.Plan = Yearly with { Plan = Yearly.Plan with { Renews = renews, Until = _clock.Now.AddDays(30) } };
            await _plan.RefreshAnewAsync(ct);
            _server.Fails = "opens";
            _clock.Now = _clock.Now.AddDays(29);
            // Started again with no connection.
            var (_, offline) = Started();
            await Assert.That(((await offline.CurrentAsync(ct)).Pro, await offline.EndedAsync(ct))).IsEqualTo((true, false));
            _clock.Now = _clock.Now.AddDays(1);
            await Assert.That(((await offline.CurrentAsync(ct)).Pro, await offline.EndedAsync(ct))).IsEqualTo((false, !renews));
        }
    }

    [Test]
    public async Task Signed_Out_The_Plan_Is_Gone_But_Not_Over_And_Another_Account_Does_Not_Have_It(CancellationToken ct)
    {
        await SignInAsync(ct);
        _server.Plan = Yearly;
        await _phone.CurrentAsync(ct);
        await _account.SignOutAsync(ct);
        await Assert.That(await _phone.NowAsync(ct)).IsEqualTo(new PlanNow(Entitlement.Free, null, Over: false));

        _server.Plan = null;
        await _account.SignInAsync("sam@example.com", "123456", ct);
        await Assert.That(await _phone.NowAsync(ct)).IsEqualTo(new PlanNow(Entitlement.Free, null, Over: true));
    }

    [Test]
    public async Task A_Device_Signed_Out_From_Another_Learns_It_And_Is_Asked_To_Sign_In(CancellationToken ct)
    {
        await SignInAsync(ct);
        _server.Devices.Clear();
        await Assert.That(await _phone.BuyAsync(PlanKind.Yearly, ct)).IsEqualTo(PlanPurchase.SignIn);
        await Assert.That((_account.Email, await _phone.EndedAsync(ct))).IsEqualTo((null, false));
    }

    [Test]
    public async Task The_Store_And_The_Account_Are_Asked_At_The_Same_Time(CancellationToken ct)
    {
        await SignInAsync(ct);
        var store = new Mock<IAppStore>();
        store.Setup(s => s.PurchasesAsync(It.IsAny<CancellationToken>())).ReturnsAsync([]);
        _server.Fails = "opens";
        await new AccountPlan(_account, _store, _clock, _log, store.Object).RefreshAsync(ct);
        // One after the other, the store would not have been asked once the account had failed.
        store.Verify(s => s.PurchasesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Test]
    public async Task Signed_Out_While_The_Plan_Is_Asked_For_Nothing_Is_Linked(CancellationToken ct)
    {
        await SignInAsync(ct);
        _app.Purchases.Add(Standing());
        _server.Purchases["signed"] = Yearly;
        // Removed from another device just after the purchase was taken.
        _server.Meanwhile = what => { if (what == "link signed") _server.Devices.Clear(); };
        await _plan.RefreshAsync(ct);
        await Assert.That((_account.Email, (await _phone.CurrentAsync(ct)).Pro)).IsEqualTo((null, false));

        // Signed out here before it was given.
        _server.Plan = null;
        _server.Meanwhile = _ => { };
        await SignInAsync(ct);
        var (asked, gate) = (new TaskCompletionSource(), new TaskCompletionSource());
        var slow = new Mock<IAppStore>();
        slow.Setup(s => s.PurchasesAsync(It.IsAny<CancellationToken>())).Returns(async () => { asked.SetResult(); await gate.Task; return [Standing()]; });
        var plan = new AccountPlan(_account, _store, _clock, _log, slow.Object);
        var asking = plan.RefreshAsync(ct);
        await asked.Task;
        await _account.SignOutAsync(ct);
        gate.SetResult();
        await asking;
        await Assert.That(_log.Lines.Last().Error!.Message).IsEqualTo("Signed out before the purchase was given to the account.");
    }

    [Test]
    public async Task Restoring_Links_What_The_Store_Finds(CancellationToken ct)
    {
        await SignInAsync(ct);
        _app.Restorable.Add(Standing());
        _server.Purchases["signed"] = Yearly;
        await Assert.That(await _phone.RestoreAsync(ct)).IsEqualTo(Yearly.Plan);
    }

    [Test]
    public async Task A_Plan_For_Testing_Or_A_Build_Without_Accounts_Asks_No_Account(CancellationToken ct)
    {
        await SignInAsync(ct);
        var testing = TestPlans.Subscription(new PlanParts { App = _app, Clock = _clock, Store = _store, Account = _plan, Dev = new DevMode(true) });
        await testing.ChooseTestPlanAsync(TestPlan.Yearly, ct);
        await Assert.That(((await testing.NowAsync(ct)).BoughtIn, await testing.EndedAsync(ct))).IsEqualTo(("App Store", false));
        await testing.ChooseTestPlanAsync(TestPlan.Free, ct);
        await Assert.That(((await testing.NowAsync(ct)).BoughtIn, await testing.EndedAsync(ct))).IsEqualTo((null, true));

        _server.Available = false;
        var (_, without) = Started();
        _app.Purchases.Add(Standing());
        await Assert.That((await without.NowAsync(ct)).BoughtIn).IsEqualTo("App Store");
        await Assert.That(await without.WaitsAsync(await without.NowAsync(ct), ct)).IsEqualTo(PlanWaits.No);
        await Assert.That(Asked("opens")).IsEqualTo(0);
    }
}
