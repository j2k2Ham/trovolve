using Microsoft.Extensions.Logging.Abstractions;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Trovolve.Application.Organizing;
using Trovolve.Application.Transfer;
using Trovolve.Domain.Entities;
using Trovolve.Domain.Repositories;
using Trovolve.Domain.Services;
using Trovolve.Domain.ValueObjects;

namespace Trovolve.Tests.Endpoints;

/// <summary>The plan, the removals left today, and buying, restoring and managing a plan through the phone's store.</summary>
public class PlanEndpointsTests
{
    private readonly FakeAppStore _app = new();
    private readonly PlanApi _phone;
    private readonly PlanApi _computer;
    private readonly TestApi _computerApi;

    public PlanEndpointsTests()
    {
        _phone = new PlanApi(new TestApi(s => s.AddSingleton<IAppStore>(_app)));
        _computerApi = new TestApi();
        _computer = new PlanApi(_computerApi);
    }

    [Test]
    public async Task A_Phone_On_The_Free_Plan_Says_So_With_Todays_Removals_And_The_Stores_Plans_And_Prices(CancellationToken ct)
    {
        var plan = (await _phone.GetAsync(Http.Get("plan"), ct)).Json();

        await Assert.That(plan.GetProperty("tier").GetString()).IsEqualTo("free");
        await Assert.That(plan.GetProperty("kind").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(plan.GetProperty("store").GetString()).IsEqualTo("App Store");
        await Assert.That((plan.GetProperty("removalsPerDay").GetInt32(), plan.GetProperty("removedToday").GetInt32(), plan.GetProperty("leftToday").GetInt32())).IsEqualTo((10, 0, 10));
        await Assert.That(plan.GetProperty("backupsPerDay").GetInt32()).IsEqualTo(10);
        await Assert.That(plan.GetProperty("trialReminderDays").GetInt32()).IsEqualTo(2);
        await Assert.That(plan.GetProperty("monthlyReminderDays").GetInt32()).IsEqualTo(5);
        await Assert.That(plan.GetProperty("yearlyReminderDays").GetInt32()).IsEqualTo(10);
        var offers = Priced(plan.GetProperty("offers"));
        await Assert.That(offers).IsEquivalentTo(Prices, CollectionOrdering.Matching);
    }

    // What the store asks here, and what product.json lists.
    private static readonly string[] Prices = ["yearly $29.99 29.99 USD", "monthly $2.99 2.99 USD", "family $39.99 39.99 USD", "familyMonthly $3.99 3.99 USD"];

    private static IEnumerable<string> Priced(JsonElement offers) => offers.EnumerateArray()
        .Select(o => $"{o.GetProperty("kind").GetString()} {o.GetProperty("price").GetString()} {o.GetProperty("amount").GetDecimal()} {o.GetProperty("currency").GetString()}");

    [Test]
    public async Task What_Product_Json_Lists_Each_Plan_At_Is_Said_While_The_Store_Has_None_For_Sale(CancellationToken ct)
    {
        _app.Products.Clear();
        var plan = (await _phone.GetAsync(Http.Get("plan"), ct)).Json();

        await Assert.That(plan.GetProperty("offers").GetArrayLength()).IsEqualTo(0);
        await Assert.That(Priced(plan.GetProperty("listPrices"))).IsEquivalentTo(Prices, CollectionOrdering.Matching);
    }

    [Test]
    public async Task Family_Paid_Every_Month_Is_Bought_By_Its_Own_Name(CancellationToken ct)
    {
        var plan = (await _phone.BuyAsync(Http.Post("plan/buy", "{\"kind\":\"familyMonthly\"}").FromClient(), ct)).Json().GetProperty("plan");

        await Assert.That(_app.Bought).IsEquivalentTo([PlanProducts.FamilyMonthly]);
        await Assert.That((plan.GetProperty("tier").GetString(), plan.GetProperty("kind").GetString())).IsEqualTo(("family", "familyMonthly"));
    }

    [Test]
    public async Task A_Computer_Has_No_Store_Nor_Offers_And_Has_The_Plan_Of_The_Account_With_No_Limit(CancellationToken ct)
    {
        var server = new FakeAccountServer { Plan = new(new(PlanTier.Trial, PlanKind.Yearly, TestClock.Day, TestClock.Day.AddDays(7)), "App Store") };
        var computer = new TestApi(s => s.AddSingleton<IAccountServer>(server).AddSingleton<IAccountSecrets>(new MemoryAccountSecrets()).AddSingleton<IPairingStore>(new MemoryPairs("0123456789abcdef0123456789abcdef"))
            .AddSingleton(new Trovolve.Application.Accounts.AccountDeviceKind("computer", "DESKTOP-1")).AddSingleton<Trovolve.Application.Accounts.AccountSignIn>());
        await computer.SendAsync(Http.Post("account/sign-in", "{\"email\":\"jo@example.com\",\"code\":\"123456\"}").FromClient(), ct);

        var plan = (await new PlanApi(computer).GetAsync(Http.Get("plan"), ct)).Json();

        await Assert.That((plan.GetProperty("tier").GetString(), plan.GetProperty("kind").GetString())).IsEqualTo(("trial", "yearly"));
        await Assert.That(DateTimeOffset.Parse(plan.GetProperty("started").GetString()!, System.Globalization.CultureInfo.InvariantCulture)).IsEqualTo(TestClock.Day);
        await Assert.That(DateTimeOffset.Parse(plan.GetProperty("until").GetString()!, System.Globalization.CultureInfo.InvariantCulture)).IsEqualTo(TestClock.Day.AddDays(7));
        await Assert.That(plan.GetProperty("boughtIn").GetString()).IsEqualTo("App Store");
        await Assert.That(plan.GetProperty("store").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(plan.GetProperty("leftToday").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(plan.GetProperty("offers").GetArrayLength()).IsEqualTo(0);
    }

    [Test]
    [Arguments(StoreAnswer.Bought, "bought", "pro")]
    [Arguments(StoreAnswer.Cancelled, "cancelled", "free")]
    [Arguments(StoreAnswer.Pending, "pending", "free")]
    public async Task Buying_Puts_The_Stores_Sheet_Up_And_Says_How_It_Ended_With_The_Plan_Then(StoreAnswer answer, string outcome, string tier, CancellationToken ct)
    {
        _app.Answer = answer;
        var response = await _phone.BuyAsync(Http.Post("plan/buy", "{\"kind\":\"monthly\"}").FromClient(), ct);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(_app.Bought).IsEquivalentTo([PlanProducts.Monthly]);
        await Assert.That(response.Json().GetProperty("outcome").GetString()).IsEqualTo(outcome);
        await Assert.That(response.Json().GetProperty("plan").GetProperty("tier").GetString()).IsEqualTo(tier);
    }

    [Test]
    public async Task With_Accounts_A_Plan_Is_Bought_Signed_In_And_The_Page_Is_Told_What_Waits(CancellationToken ct)
    {
        var server = new FakeAccountServer();
        var api = new TestApi(s => s.AddSingleton<IAppStore>(_app).AddSingleton<IAccountServer>(server).AddSingleton<IAccountSecrets>(new MemoryAccountSecrets())
            .AddSingleton<IPairingStore>(new MemoryPairs("0123456789abcdef0123456789abcdef")).AddSingleton(new Trovolve.Application.Accounts.AccountDeviceKind("phone", "iPhone")).AddSingleton<Trovolve.Application.Accounts.AccountSignIn>());
        async Task<JsonElement> AskedAsync(string path, string? body = null) => (await api.SendAsync(Http.Post(path, body).FromClient(), ct)).Json();
        const string yearly = "{\"kind\":\"yearly\"}";
        _app.Purchases.Add(new StorePurchase(PlanProducts.Yearly, TestClock.Day, TestClock.Day.AddYears(1), Trial: false, Proof: new("apple", "signed")));

        var first = await AskedAsync("plan/buy", yearly);
        await Assert.That((first.GetProperty("outcome").GetString(), first.GetProperty("plan").GetProperty("waits").GetString())).IsEqualTo(("signIn", "signIn"));
        await AskedAsync("account/sign-in", "{\"email\":\"jo@example.com\",\"code\":\"123456\"}");
        var other = await AskedAsync("plan/buy", yearly);
        await Assert.That((other.GetProperty("outcome").GetString(), other.GetProperty("plan").GetProperty("waits").GetString())).IsEqualTo(("otherAccount", "otherAccount"));

        server.Purchases["signed"] = new(new(PlanTier.Pro, PlanKind.Yearly, TestClock.Day, TestClock.Day.AddYears(1)), "App Store");
        var plan = await AskedAsync("plan/restore");
        await Assert.That((plan.GetProperty("tier").GetString(), plan.GetProperty("boughtIn").GetString(), plan.GetProperty("waits").ValueKind)).IsEqualTo(("pro", "App Store", JsonValueKind.Null));

        server.Fails = "opens";
        var unreachable = await api.SendAsync(Http.Post("plan/buy", yearly).FromClient(), ct);
        await Assert.That((unreachable.StatusCode, unreachable.Text())).IsEqualTo((HttpStatusCode.Conflict, "Trovolve could not reach your account. Check the internet connection, then try again."));
    }

    [Test]
    [Arguments("not json")]
    [Arguments("{\"kind\":\"weekly\"}")]
    [Arguments("{\"kind\":\"1\"}")]
    public async Task Buying_Needs_A_Plan_Named(string body, CancellationToken ct)
    {
        var response = await _phone.BuyAsync(Http.Post("plan/buy", body).FromClient(), ct);

        await Assert.That((response.StatusCode, response.Text())).IsEqualTo((HttpStatusCode.BadRequest, "Choose a plan first."));
        await Assert.That(_app.Bought).IsEmpty();
    }

    [Test]
    public async Task Nothing_Is_Bought_For_Nothing_Nor_On_A_Computer_Nor_While_The_Store_Cannot_Be_Reached(CancellationToken ct)
    {
        var none = await _phone.BuyAsync(Http.Post("plan/buy", "{\"kind\":\"none\"}").FromClient(), ct);
        var computer = await _computer.BuyAsync(Http.Post("plan/buy", "{\"kind\":\"yearly\"}").FromClient(), ct);
        _app.Unreachable = true;
        var unreachable = await _phone.BuyAsync(Http.Post("plan/buy", "{\"kind\":\"yearly\"}").FromClient(), ct);

        await Assert.That((none.StatusCode, none.Text())).IsEqualTo((HttpStatusCode.Conflict, "That plan is not for sale."));
        await Assert.That((computer.StatusCode, computer.Text())).IsEqualTo((HttpStatusCode.Conflict, "Plans are bought in Trovolve on a phone or tablet."));
        await Assert.That((unreachable.StatusCode, unreachable.Text())).IsEqualTo((HttpStatusCode.Conflict, "The App Store could not be reached. Try again."));
    }

    [Test]
    public async Task Restoring_Asks_The_Store_Again_And_Answers_With_The_Plan(CancellationToken ct)
    {
        _app.Restorable.Add(new StorePurchase(PlanProducts.Yearly, TestClock.Day, TestClock.Day.AddYears(1), Trial: false));
        var plan = (await _phone.RestoreAsync(Http.Post("plan/restore").FromClient(), ct)).Json();

        await Assert.That((plan.GetProperty("tier").GetString(), plan.GetProperty("kind").GetString())).IsEqualTo(("pro", "yearly"));
        await Assert.That(plan.GetProperty("until").GetString()).IsNotNull();
    }

    [Test]
    public async Task Managing_Opens_The_Stores_Page(CancellationToken ct)
    {
        var response = await _phone.ManageAsync(Http.Post("plan/manage").FromClient(), ct);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(_app.Managed).IsEqualTo(1);
    }

    [Test]
    public async Task A_Computer_Neither_Restores_Nor_Manages_And_Nor_Does_A_Phone_Whose_Store_Cannot_Be_Reached(CancellationToken ct)
    {
        var restore = await _computer.RestoreAsync(Http.Post("plan/restore").FromClient(), ct);
        var manage = await _computer.ManageAsync(Http.Post("plan/manage").FromClient(), ct);
        _app.Unreachable = true;
        var restoreOffline = await _phone.RestoreAsync(Http.Post("plan/restore").FromClient(), ct);
        var manageOffline = await _phone.ManageAsync(Http.Post("plan/manage").FromClient(), ct);

        await Assert.That((restore.StatusCode, restore.Text())).IsEqualTo((HttpStatusCode.Conflict, "Purchases are restored in Trovolve on a phone or tablet."));
        await Assert.That((manage.StatusCode, manage.Text())).IsEqualTo((HttpStatusCode.Conflict, "Subscriptions are managed in Trovolve on a phone or tablet."));
        await Assert.That((restoreOffline.StatusCode, restoreOffline.Text())).IsEqualTo((HttpStatusCode.Conflict, "The App Store could not be reached. Try again."));
        await Assert.That((manageOffline.StatusCode, manageOffline.Text())).IsEqualTo((HttpStatusCode.Conflict, "The App Store could not be reached. Try again."));
    }

    [Test]
    public async Task Only_The_Page_Itself_Buys_Restores_Or_Manages(CancellationToken ct)
    {
        await Assert.That((await _phone.BuyAsync(Http.Post("plan/buy", "{\"kind\":\"yearly\"}"), ct)).StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That((await _phone.RestoreAsync(Http.Post("plan/restore"), ct)).StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That((await _phone.ManageAsync(Http.Post("plan/manage"), ct)).StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(_app.Bought).IsEmpty();
        await Assert.That(_app.Managed).IsEqualTo(0);
    }

    [Test]
    public async Task The_Terms_Are_Accepted_Only_From_The_Page_And_Then_Stay_Accepted(CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(new TestClock().GetLocalNow().DateTime).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        await Assert.That((await _computer.TermsAsync(Http.Get("terms"), ct)).Json().GetProperty("accepted").ValueKind).IsEqualTo(JsonValueKind.Null);

        await Assert.That((await _computer.AcceptAsync(Http.Post("terms/accept"), ct)).StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That((await _computer.TermsAsync(Http.Get("terms"), ct)).Json().GetProperty("accepted").ValueKind).IsEqualTo(JsonValueKind.Null);

        var accepted = await _computer.AcceptAsync(Http.Post("terms/accept").FromClient(), ct);
        await Assert.That(accepted.Json().GetProperty("accepted").GetString()).IsEqualTo(today);
        await Assert.That((await _computer.TermsAsync(Http.Get("terms"), ct)).Json().GetProperty("accepted").GetString()).IsEqualTo(today);
    }

    [Test]
    public async Task A_Phone_Accepting_The_Terms_Tells_The_Computer_It_Was_Paired_With(CancellationToken ct)
    {
        var services = new TestApi().Services;
        var backup = new PhoneBackup(new MemoryBackupLedger(), new FakeComputerFinder(), new MemoryPairs("phone"), services.GetRequiredService<OrganizeLibrary>(), TestFiles.Disk,
            TestPlans.Subscription(), TestPlans.Removals(), TestPlans.Backups(), new FakeDevice(), new FakeFavorites(), "Jamie's iPhone", Path.GetTempPath(), new TestClock(), new MemoryVaultFiles(), new MemoryLocationStore(),
            TestPlans.Terms(), NullLogger<PhoneBackup>.Instance, TestBackups.Accounts());
        var before = backup.Telling;

        var accepted = await new PlanApi(new TestApi(s => s.AddSingleton(backup))).AcceptAsync(Http.Post("terms/accept").FromClient(), ct);

        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(ReferenceEquals(backup.Telling, before)).IsFalse();
        // Paired with no computer yet, there is none to tell: pairing tells it.
        await Assert.That(await backup.Telling).IsFalse();
    }

    // ---- cancelled

    [Test]
    public async Task A_Cancelled_Plan_Is_To_Be_Told_Until_The_Page_Says_It_Was(CancellationToken ct)
    {
        // A computer, which has no notifications, in a development build, where a plan can be cancelled.
        var api = new PlanApi(new TestApi(s => s.AddSingleton(new DevMode(true))));
        async Task<bool> TellAsync() => (await api.GetAsync(Http.Get("plan"), ct)).Json().GetProperty("tellCancelled").GetBoolean();
        await api.TestAsync(Http.Post("plan/test", "{\"plan\":\"monthly\"}").FromClient(), ct);
        await Assert.That(await TellAsync()).IsFalse();
        await api.TestAsync(Http.Post("plan/test", "{\"plan\":\"monthlyCancelled\"}").FromClient(), ct);
        await Assert.That(await TellAsync()).IsTrue();

        await Assert.That((await api.CancellationToldAsync(Http.Post("plan/cancelled/told"), ct)).StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(await TellAsync()).IsTrue();
        var told = (await api.CancellationToldAsync(Http.Post("plan/cancelled/told").FromClient(), ct)).Json();
        await Assert.That((told.GetProperty("tellCancelled").GetBoolean(), told.GetProperty("tier").GetString(), told.GetProperty("renews").GetBoolean())).IsEqualTo((false, "pro", false));
        await Assert.That(await TellAsync()).IsFalse();
    }

    // ---- plans for testing, in a development build

    [Test]
    public async Task A_Build_For_Others_Says_No_Plan_For_Testing_And_Refuses_To_Choose_One(CancellationToken ct)
    {
        var plan = (await _phone.GetAsync(Http.Get("plan"), ct)).Json();
        await Assert.That(plan.GetProperty("testPlan").ValueKind).IsEqualTo(JsonValueKind.Null);

        var refused = await _phone.TestAsync(Http.Post("plan/test", "{\"plan\":\"yearly\"}").FromClient(), ct);
        await Assert.That(refused.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(refused.Text()).IsEqualTo("Plans for testing are only in a development build.");
        await Assert.That((await _phone.TestAsync(Http.Post("plan/test", "{\"plan\":\"yearly\"}"), ct)).StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_Development_Build_Chooses_A_Plan_To_Test_As_And_Answers_With_The_Plan_Then(CancellationToken ct)
    {
        var dev = new PlanApi(new TestApi(s => s.AddSingleton<IAppStore>(_app).AddSingleton(new DevMode(true))));
        await Assert.That((await dev.GetAsync(Http.Get("plan"), ct)).Json().GetProperty("testPlan").GetString()).IsEqualTo("asBought");

        var trial = (await dev.TestAsync(Http.Post("plan/test", "{\"plan\":\"trial\"}").FromClient(), ct)).Json();
        await Assert.That((trial.GetProperty("tier").GetString(), trial.GetProperty("kind").GetString(), trial.GetProperty("testPlan").GetString())).IsEqualTo(("trial", "yearly", "trial"));
        await Assert.That(trial.GetProperty("leftToday").ValueKind).IsEqualTo(JsonValueKind.Null);

        var back = (await dev.TestAsync(Http.Post("plan/test", "{\"plan\":\"AsBought\"}").FromClient(), ct)).Json();
        await Assert.That((back.GetProperty("tier").GetString(), back.GetProperty("testPlan").GetString())).IsEqualTo(("free", "asBought"));

        foreach (var body in new[] { "{\"plan\":\"gold\"}", "{\"plan\":\"lifetime\"}", "{\"plan\":\"3\"}", "null" })
        {
            var bad = await dev.TestAsync(Http.Post("plan/test", body).FromClient(), ct);
            await Assert.That(bad.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
            await Assert.That(bad.Text()).IsEqualTo("Choose a plan to test as: asBought, free, trial, monthly, yearly, trialCancelled or monthlyCancelled.");
        }
    }
}
