using Trovolve.Domain.Configuration;
using System.Net;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Trovolve.Api.About;
using Trovolve.Server;

namespace Trovolve.Tests.Endpoints;

/// <summary>What the About window shows, and the documents it opens.</summary>
public class AboutEndpointsTests
{
    private static readonly ProductInfo Product = new("Trovolve", "Lost Creek Forge, LLC", "© 2026 Lost Creek Forge, LLC", "help@trovolve.example", "https://trovolve.example",
        "https://trovolve.example/privacy", "https://trovolve.example/terms", "https://trovolve.example/support", "the State of Example",
        "https://trovolve.example/download") { DevicesPerAccount = 5 };
    private static readonly ProductInfo NothingSetYet = Product with { SupportEmail = null, Website = null, PrivacyPolicyUrl = null, TermsUrl = null, SupportUrl = null, GoverningLaw = null, DownloadUrl = null };
    private static readonly ProgramInfo Program = new("iphone", "1.2.0.57", () => "LiteDB 5.0.21 (MIT)");

    // The About addresses of a program that is the iPhone app, made by the product given.
    private static AboutApi About(ProductInfo product) => new(new TestApi(s => s.AddSingleton(product).AddSingleton(Program)));

    private static ProductInfo Read(string json) => ProductInfo.Read(new MemoryStream(Encoding.UTF8.GetBytes(json)));

    [Test]
    public async Task Says_Who_Makes_Trovolve_How_To_Reach_Them_And_Which_Program_And_Version_Is_Answering(CancellationToken ct)
    {
        var json = (await About(Product).GetAsync(Http.Get("about"), ct)).Json();

        await Assert.That(json.GetProperty("name").GetString()).IsEqualTo("Trovolve");
        await Assert.That(json.GetProperty("version").GetString()).IsEqualTo("1.2.0.57");
        await Assert.That(json.GetProperty("program").GetString()).IsEqualTo("iphone");
        await Assert.That(json.GetProperty("publisher").GetString()).IsEqualTo("Lost Creek Forge, LLC");
        await Assert.That(json.GetProperty("copyright").GetString()).IsEqualTo("© 2026 Lost Creek Forge, LLC");
        await Assert.That(json.GetProperty("supportEmail").GetString()).IsEqualTo("help@trovolve.example");
        await Assert.That(json.GetProperty("website").GetString()).IsEqualTo("https://trovolve.example");
        await Assert.That(json.GetProperty("privacyPolicyUrl").GetString()).IsEqualTo("https://trovolve.example/privacy");
        await Assert.That(json.GetProperty("termsUrl").GetString()).IsEqualTo("https://trovolve.example/terms");
        await Assert.That(json.GetProperty("supportUrl").GetString()).IsEqualTo("https://trovolve.example/support");
        await Assert.That(json.GetProperty("downloadUrl").GetString()).IsEqualTo("https://trovolve.example/download");
    }

    [Test]
    [Arguments("privacy", "# Privacy Policy")]
    [Arguments("terms", "# Terms of Use")]
    [Arguments("support", "# Support")]
    public async Task Gives_Each_Document_As_The_Web_Site_Has_It_With_The_Products_Details_Filled_In(string document, string title, CancellationToken ct)
    {
        var response = await About(Product).TextAsync(Http.Get($"about/{document}"), document, ct);
        var text = response.Text();

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(response.Header("Content-Type")).IsEqualTo("text/markdown; charset=utf-8");
        await Assert.That(text).StartsWith(title);
        await Assert.That(text).Contains("help@trovolve.example");
        await Assert.That(text).DoesNotContain("{{");
    }

    [Test]
    public async Task Names_The_Maker_And_The_Law_That_Applies_In_The_Terms_And_Says_So_Where_Something_Is_Not_Set_Yet(CancellationToken ct)
    {
        var terms = (await About(Product).TextAsync(Http.Get("about/terms"), "terms", ct)).Text();
        await Assert.That(terms).Contains("between you and Lost Creek Forge, LLC");
        await Assert.That(terms).Contains("governed by the laws of the State of Example");
        await Assert.That(terms).Contains("Trovolve is made by Lost Creek Forge, LLC. If you have a question about these terms or about Trovolve, please reach us at help@trovolve.example.");

        var unset = (await About(NothingSetYet).TextAsync(Http.Get("about/terms"), "terms", ct)).Text();
        await Assert.That(unset).Contains("(the support address is not set yet)");
        await Assert.That(unset).Contains("(the place whose law applies is not set yet)");
    }

    [Test]
    [Arguments("server", "for Windows and Mac")]
    [Arguments("iphone", "for iPhone and iPad")]
    [Arguments("android", "for Android")]
    public async Task Gives_The_Release_Notes_Of_The_Program_Asking(string program, string title, CancellationToken ct)
    {
        var about = new AboutApi(new TestApi(s => s.AddSingleton(Product).AddSingleton(Program with { Program = program })));
        var response = await about.TextAsync(Http.Get("about/releases"), "releases", ct);
        var text = response.Text();

        await Assert.That(response.Header("Content-Type")).IsEqualTo("text/markdown; charset=utf-8");
        await Assert.That(text).StartsWith($"# Release notes {title}");
        await Assert.That(text).Contains("### What's changed");
        await Assert.That(text).Contains("### Known issues");
        await Assert.That(text).DoesNotContain("{{");
    }

    [Test]
    public async Task Gives_The_Programs_Own_Third_Party_Notices_As_Plain_Text(CancellationToken ct)
    {
        var response = await About(Product).TextAsync(Http.Get("about/notices"), "notices", ct);

        await Assert.That(response.Header("Content-Type")).IsEqualTo("text/plain; charset=utf-8");
        await Assert.That(response.Text()).IsEqualTo("LiteDB 5.0.21 (MIT)");
    }

    [Test]
    public async Task Gives_Trovolves_Icon_As_It_Is_Kept_In_Branding(CancellationToken ct)
    {
        var response = await About(Product).IconAsync(Http.Get("about/icon"), ct);

        await Assert.That(response.Header("Content-Type")).IsEqualTo("image/png");
        await Assert.That(response.Bytes()).IsEquivalentTo(await File.ReadAllBytesAsync(Path.Combine(Repository.Root, "branding", "app-icon.png"), ct), CollectionOrdering.Matching);
    }

    [Test]
    public async Task Says_Which_Documents_There_Are_When_Asked_For_One_That_Is_Not(CancellationToken ct)
    {
        var response = await About(Product).TextAsync(Http.Get("about/cookies"), "cookies", ct);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(response.Text()).IsEqualTo("There is no document called cookies. There are privacy, terms, support, releases and notices.");
    }

    [Test]
    public async Task Reads_Product_Json_Taking_A_Blank_Or_Missing_Value_As_Not_Set_Yet(CancellationToken ct)
    {
        var product = Read("""{ "name": "Trovolve", "publisher": " Lost Creek Forge, LLC ", "copyright": "© 2026 Lost Creek Forge, LLC", "supportEmail": "  ", "website": "https://trovolve.example", "downloadUrl": "https://trovolve.example/download", "devicesPerAccount": 3 }""");

        await Assert.That(product).IsEqualTo(new ProductInfo("Trovolve", "Lost Creek Forge, LLC", "© 2026 Lost Creek Forge, LLC", null, "https://trovolve.example", null, null, null, null, "https://trovolve.example/download") { DevicesPerAccount = 3 });
        var error = Assert.Throws<InvalidDataException>(() => Read("""{ "name": "Trovolve", "publisher": "", "copyright": "©" }"""));
        await Assert.That(error!.Message).IsEqualTo("product.json has no publisher.");
    }

    [Test]
    public async Task Says_In_The_Terms_And_The_Support_Page_How_Many_Phones_And_Tablets_An_Account_May_Be_Signed_In_On(CancellationToken ct)
    {
        await Assert.That((await About(Product).TextAsync(Http.Get("about/terms"), "terms", ct)).Text()).Contains("up to 5 phones and tablets");
        await Assert.That((await About(Product).TextAsync(Http.Get("about/support"), "support", ct)).Text()).Contains("signed in on 5 phones and tablets");
    }

    [Test]
    [Arguments("")]
    [Arguments(""", "devicesPerAccount": "3" """)]
    [Arguments(""", "devicesPerAccount": 2.5 """)]
    [Arguments(""", "devicesPerAccount": 0 """)]
    public async Task Refuses_A_Product_Json_Without_A_Whole_Number_Of_Devices_For_An_Account(string devices, CancellationToken ct)
    {
        var error = Assert.Throws<InvalidDataException>(() => Read($$"""{ "name": "Trovolve", "publisher": "Lost Creek Forge, LLC", "copyright": "©"{{devices}} }"""));
        await Assert.That(error!.Message).IsEqualTo("product.json has no devicesPerAccount: a whole number of phones and tablets, one or more.");
    }

    [Test]
    public async Task Reads_The_Free_Plans_Limits_And_The_Reminders_From_Product_Json_And_Refuses_One_Missing_Or_Below_One(CancellationToken ct)
    {
        static ProductSettings Limits(string json) => ProductLimits.Read(new MemoryStream(Encoding.UTF8.GetBytes(json)));

        await Assert.That(Limits("""{ "freeRemovalsPerDay": 10, "freeBackupsPerDay": 12, "trialReminderDays": 3, "monthlyReminderDays": 4, "yearlyReminderDays": 9, "freeSwipeSetSize": 7, "proSwipeSetSize": 30, "swipeNextSeconds": 1.5, "yearCardSeconds": 6, "holdSeconds": 0.5, "proMonthlyPrice": 2.5, "proYearlyPrice": 25, "familyMonthlyPrice": 3.25, "familyYearlyPrice": 35 }""")).IsEqualTo(new ProductSettings(10, 12, 3, 4, 9, 7, 30) { SwipeNextSeconds = 1.5, YearCardSeconds = 6, HoldSeconds = 0.5, Prices = new PlanPrices(2.5m, 25m, 3.25m, 35m) });
        await Assert.That(ProductLimits.Bundled).IsEqualTo(new ProductSettings(10, 10, 2, 5, 10, 10, 50));
        foreach (var wrong in new[] { """{ "freeBackupsPerDay": 10, "trialReminderDays": 3, "monthlyReminderDays": 4, "yearlyReminderDays": 9, "freeSwipeSetSize": 7, "proSwipeSetSize": 30, "swipeNextSeconds": 1.5, "yearCardSeconds": 6, "holdSeconds": 0.5, "proMonthlyPrice": 2.5, "proYearlyPrice": 25, "familyMonthlyPrice": 3.25, "familyYearlyPrice": 35 }""", """{ "freeRemovalsPerDay": "10", "freeBackupsPerDay": 10, "trialReminderDays": 3, "monthlyReminderDays": 4, "yearlyReminderDays": 9, "freeSwipeSetSize": 7, "proSwipeSetSize": 30, "swipeNextSeconds": 1.5, "yearCardSeconds": 6, "holdSeconds": 0.5, "proMonthlyPrice": 2.5, "proYearlyPrice": 25, "familyMonthlyPrice": 3.25, "familyYearlyPrice": 35 }""", """{ "freeRemovalsPerDay": 1.5, "freeBackupsPerDay": 10, "trialReminderDays": 3, "monthlyReminderDays": 4, "yearlyReminderDays": 9, "freeSwipeSetSize": 7, "proSwipeSetSize": 30, "swipeNextSeconds": 1.5, "yearCardSeconds": 6, "holdSeconds": 0.5, "proMonthlyPrice": 2.5, "proYearlyPrice": 25, "familyMonthlyPrice": 3.25, "familyYearlyPrice": 35 }""", """{ "freeRemovalsPerDay": 0, "freeBackupsPerDay": 10, "trialReminderDays": 3, "monthlyReminderDays": 4, "yearlyReminderDays": 9, "freeSwipeSetSize": 7, "proSwipeSetSize": 30, "swipeNextSeconds": 1.5, "yearCardSeconds": 6, "holdSeconds": 0.5, "proMonthlyPrice": 2.5, "proYearlyPrice": 25, "familyMonthlyPrice": 3.25, "familyYearlyPrice": 35 }""" })
        {
            var error = Assert.Throws<InvalidDataException>(() => Limits(wrong));
            await Assert.That(error!.Message).IsEqualTo("product.json has no freeRemovalsPerDay: a whole number of photos and videos a day, one or more.");
        }
        var days = Assert.Throws<InvalidDataException>(() => Limits("""{ "freeRemovalsPerDay": 10, "freeBackupsPerDay": 10, "trialReminderDays": 0, "monthlyReminderDays": 4, "yearlyReminderDays": 9, "freeSwipeSetSize": 7, "proSwipeSetSize": 30, "swipeNextSeconds": 1.5, "yearCardSeconds": 6, "holdSeconds": 0.5, "proMonthlyPrice": 2.5, "proYearlyPrice": 25, "familyMonthlyPrice": 3.25, "familyYearlyPrice": 35 }"""));
        await Assert.That(days!.Message).IsEqualTo("product.json has no trialReminderDays: a whole number of days before a trial ends, one or more.");
        var monthly = Assert.Throws<InvalidDataException>(() => Limits("""{ "freeRemovalsPerDay": 10, "freeBackupsPerDay": 10, "trialReminderDays": 2, "yearlyReminderDays": 9, "freeSwipeSetSize": 7, "proSwipeSetSize": 30, "swipeNextSeconds": 1.5, "yearCardSeconds": 6, "holdSeconds": 0.5, "proMonthlyPrice": 2.5, "proYearlyPrice": 25, "familyMonthlyPrice": 3.25, "familyYearlyPrice": 35 }"""));
        await Assert.That(monthly!.Message).IsEqualTo("product.json has no monthlyReminderDays: a whole number of days before the monthly plan renews, one or more.");
        var yearly = Assert.Throws<InvalidDataException>(() => Limits("""{ "freeRemovalsPerDay": 10, "freeBackupsPerDay": 10, "trialReminderDays": 2, "monthlyReminderDays": 4, "freeSwipeSetSize": 7, "proSwipeSetSize": 30, "swipeNextSeconds": 1.5, "yearCardSeconds": 6, "holdSeconds": 0.5, "proMonthlyPrice": 2.5, "proYearlyPrice": 25, "familyMonthlyPrice": 3.25, "familyYearlyPrice": 35 }"""));
        await Assert.That(yearly!.Message).IsEqualTo("product.json has no yearlyReminderDays: a whole number of days before a yearly plan renews, one or more.");
        var free = Assert.Throws<InvalidDataException>(() => Limits("""{ "freeRemovalsPerDay": 10, "freeBackupsPerDay": 10, "trialReminderDays": 2, "monthlyReminderDays": 4, "yearlyReminderDays": 9, "proSwipeSetSize": 30, "swipeNextSeconds": 1.5, "yearCardSeconds": 6, "holdSeconds": 0.5, "proMonthlyPrice": 2.5, "proYearlyPrice": 25, "familyMonthlyPrice": 3.25, "familyYearlyPrice": 35 }"""));
        await Assert.That(free!.Message).IsEqualTo("product.json has no freeSwipeSetSize: a whole number of photos and videos in a day's set to swipe on the free plan, one or more.");
        var pro = Assert.Throws<InvalidDataException>(() => Limits("""{ "freeRemovalsPerDay": 10, "freeBackupsPerDay": 10, "trialReminderDays": 2, "monthlyReminderDays": 4, "yearlyReminderDays": 9, "freeSwipeSetSize": 7, "swipeNextSeconds": 1.5, "yearCardSeconds": 6, "holdSeconds": 0.5, "proMonthlyPrice": 2.5, "proYearlyPrice": 25, "familyMonthlyPrice": 3.25, "familyYearlyPrice": 35 }"""));
        await Assert.That(pro!.Message).IsEqualTo("product.json has no proSwipeSetSize: a whole number of photos and videos in a day's set to swipe on Pro, one or more.");
        // How long the page keeps to things: a number of seconds each, the next photo after a swipe at once if wished.
        static string Timed(string timings) => $$"""{ "freeRemovalsPerDay": 10, "freeBackupsPerDay": 10, "trialReminderDays": 2, "monthlyReminderDays": 4, "yearlyReminderDays": 9, "freeSwipeSetSize": 7, "proSwipeSetSize": 30, {{timings}}, "proMonthlyPrice": 2.5, "proYearlyPrice": 25, "familyMonthlyPrice": 3.25, "familyYearlyPrice": 35 }""";
        await Assert.That(Limits(Timed(""" "swipeNextSeconds": 0, "yearCardSeconds": 1, "holdSeconds": 0.1 """)).SwipeNextSeconds).IsEqualTo(0);
        foreach (var (timings, says) in new[]
        {
            (""" "yearCardSeconds": 7, "holdSeconds": 2 """, "product.json has no swipeNextSeconds: a number of seconds, 0 or more."),
            (""" "swipeNextSeconds": 2, "yearCardSeconds": "7", "holdSeconds": 2 """, "product.json has no yearCardSeconds: a number of seconds, 1 or more."),
            (""" "swipeNextSeconds": 2, "yearCardSeconds": 7, "holdSeconds": 0 """, "product.json has no holdSeconds: a number of seconds, 0.1 or more."),
        })
            await Assert.That(Assert.Throws<InvalidDataException>(() => Limits(Timed(timings)))!.Message).IsEqualTo(says);
        // A price is a number of dollars and cents above nothing.
        foreach (var price in new[] { "", "\"familyYearlyPrice\": \"35\"", "\"familyYearlyPrice\": 0", "\"familyYearlyPrice\": 35.999", "\"familyYearlyPrice\": 1e99" })
            await Assert.That(Assert.Throws<InvalidDataException>(() => Limits(Timed(""" "swipeNextSeconds": 2, "yearCardSeconds": 7, "holdSeconds": 2 """).Replace(", \"familyYearlyPrice\": 35", price.Length == 0 ? "" : ", " + price)))!.Message)
                .IsEqualTo("product.json has no familyYearlyPrice: a price in US dollars and cents, above nothing.");
    }

    [Test]
    public async Task Reads_Where_The_Closer_Map_Is_Hosted_And_Refuses_One_That_Cannot_Be_Used(CancellationToken ct)
    {
        static ProductSettings Limits(string map) => ProductLimits.Read(new MemoryStream(Encoding.UTF8.GetBytes($$"""{ "freeRemovalsPerDay": 10, "freeBackupsPerDay": 10, "trialReminderDays": 2, "monthlyReminderDays": 4, "yearlyReminderDays": 9, "freeSwipeSetSize": 7, "proSwipeSetSize": 30, "swipeNextSeconds": 2, "yearCardSeconds": 7, "holdSeconds": 2, "proMonthlyPrice": 2.5, "proYearlyPrice": 25, "familyMonthlyPrice": 3.25, "familyYearlyPrice": 35{{map}} }""")));

        // Blank or missing, the built-in map is all there is, whatever zoom waits beside it.
        foreach (var none in new[] { "", """, "mapDetailUrl": "" """, """, "mapDetailUrl": " ", "mapDetailZoom": 11 """ })
            await Assert.That(Limits(none).MapDetail).IsNull();
        await Assert.That(Limits(""", "mapDetailUrl": " https://maps.trovolve.example/world.pmtiles ", "mapDetailZoom": 11 """).MapDetail).IsEqualTo(new MapDetail("https://maps.trovolve.example/world.pmtiles", 11));
        await Assert.That(Limits(""", "mapDetailUrl": "https://maps.trovolve.example/world.pmtiles", "mapDetailZoom": 15 """).MapDetail!.Zoom).IsEqualTo(15);
        foreach (var wrong in new[]
        {
            "\"mapDetailUrl\": \"world.pmtiles\", \"mapDetailZoom\": 11", "\"mapDetailUrl\": \"http://maps.trovolve.example/w\", \"mapDetailZoom\": 11", "\"mapDetailUrl\": \"https://maps.trovolve.example/w\"",
            "\"mapDetailUrl\": \"https://maps.trovolve.example/w\", \"mapDetailZoom\": \"11\"", "\"mapDetailUrl\": \"https://maps.trovolve.example/w\", \"mapDetailZoom\": 11.5",
            "\"mapDetailUrl\": \"https://maps.trovolve.example/w\", \"mapDetailZoom\": 6", "\"mapDetailUrl\": \"https://maps.trovolve.example/w\", \"mapDetailZoom\": 16",
        })
            await Assert.That(Assert.Throws<InvalidDataException>(() => Limits(", " + wrong))!.Message)
                .IsEqualTo("product.json has a mapDetailUrl that cannot be used: it is an https address, with mapDetailZoom a whole number from 7 to 15.");
    }

    [Test]
    public async Task Tells_The_Page_Where_The_Closer_Map_Is_Only_When_There_Is_One(CancellationToken ct)
    {
        async Task<System.Text.Json.JsonElement> SaysAsync(MapDetail? detail)
        {
            var settings = new SettableProductSettings { Settings = ProductLimits.Bundled with { MapDetail = detail } };
            return (await new TestApi(s => s.AddSingleton<IProductSettingsSource>(settings)).SendAsync(Http.Get("about"), ct)).Json().GetProperty("mapDetail");
        }

        await Assert.That((await SaysAsync(null)).ValueKind).IsEqualTo(System.Text.Json.JsonValueKind.Null);
        var hosted = await SaysAsync(new MapDetail("https://maps.trovolve.example/world.pmtiles", 11));
        await Assert.That(hosted.GetProperty("url").GetString()).IsEqualTo("https://maps.trovolve.example/world.pmtiles");
        await Assert.That(hosted.GetProperty("zoom").GetInt32()).IsEqualTo(11);
    }

    [Test]
    public async Task Builds_In_The_Product_Json_At_The_Root_Of_The_Repository(CancellationToken ct)
    {
        await Assert.That(ProductInfo.Bundled.Name).IsEqualTo("Trovolve");
        await Assert.That(ProductInfo.Bundled.Publisher).IsEqualTo("Lost Creek Forge, LLC");
    }

    [Test]
    public async Task On_A_Computer_It_Is_The_Server_With_Its_Version_And_The_Notices_Built_Into_It(CancellationToken ct)
    {
        var program = ProgramInfo.From(typeof(TrovolveServer).Assembly, "server");

        await Assert.That(program.Program).IsEqualTo("server");
        await Assert.That(program.Version).IsEqualTo(typeof(TrovolveServer).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion);
        await Assert.That(program.Version).Matches(@"^\d+\.\d+\.\d+(\.\d+)?$");
        var notices = program.Notices();
        await Assert.That(notices).StartsWith("Third-party notices for Trovolve for Windows and Mac");
        await Assert.That(notices).Contains("LiteDB");
        // Pictures are decoded by the system's own decoder: no decoder of anyone else's ships with the program.
        await Assert.That(notices).DoesNotContain("Magick.NET");
        await Assert.That(notices).Contains("GeoNames");
    }

    [Test]
    public async Task A_Program_Built_Without_A_Version_Or_Notices_Gives_Its_Assembly_Version_And_Says_What_Is_Missing(CancellationToken ct)
    {
        var bare = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Bare") { Version = new Version(3, 4, 5, 6) }, AssemblyBuilderAccess.Run);
        await Assert.That(ProgramInfo.From(bare, "android").Version).IsEqualTo("3.4.5.6");

        var error = Assert.Throws<InvalidOperationException>(() => ProgramInfo.From(typeof(AboutEndpointsTests).Assembly, "android").Notices());
        await Assert.That(error!.Message).IsEqualTo("android was built without its third-party notices.");
    }
}
