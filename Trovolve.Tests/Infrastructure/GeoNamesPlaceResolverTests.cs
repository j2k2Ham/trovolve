using Trovolve.Domain.Services;
using Trovolve.Infrastructure.Places;

namespace Trovolve.Tests.Infrastructure;

/// <summary>Naming the town nearest a position, from the list built in.</summary>
public class GeoNamesPlaceResolverTests
{
    private static readonly GeoNamesPlaceResolver Bundled = new();

    [Test]
    [Arguments(35.2677, -75.5424, "Buxton, North Carolina, US")]          // in the town
    [Arguments(48.8584, 2.2945, "Paris")]                                  // the list names its districts
    [Arguments(-33.8568, 151.2153, "New South Wales, AU")]                 // southern and eastern hemispheres
    public async Task Names_The_Town_A_Picture_Was_Taken_In(double latitude, double longitude, string expected, CancellationToken ct)
        => await Assert.That(Bundled.Describe(latitude, longitude)).Contains(expected);

    [Test]
    public async Task Says_Near_When_The_Town_Is_Some_Way_Off(CancellationToken ct)
    {
        // A trailhead in the hills above Anaconda, Montana.
        var place = Bundled.Describe(46.1994, -112.9836);
        await Assert.That(place).IsEqualTo("Near Anaconda, Montana, US");
    }

    [Test]
    [Arguments(30.0, -40.0)]     // mid-Atlantic
    [Arguments(-75.0, 0.0)]      // Antarctica
    [Arguments(91.0, 0.0)]       // not a position
    [Arguments(0.0, 181.0)]
    [Arguments(double.NaN, 0.0)]
    [Arguments(0.0, double.NaN)]
    public async Task Names_Nothing_Far_From_Anywhere_Or_For_Nonsense(double latitude, double longitude, CancellationToken ct)
        => await Assert.That(Bundled.Describe(latitude, longitude)).IsNull();

    [Test]
    public async Task Finds_Towns_By_How_Their_Names_Begin_Narrowed_By_A_Region_Or_Country(CancellationToken ct)
    {
        var butte = Bundled.Search(" butte , mont", 5);
        await Assert.That((butte[0].Town, butte[0].Region, butte[0].Country)).IsEqualTo(("Butte", "Montana", "US"));
        // Named exactly that first, whatever the capitals and accents; no more than asked.
        var zurich = Bundled.Search("ZURICH", 3);
        await Assert.That((zurich[0].Town, zurich.Count)).IsEqualTo(("Zürich", 3));
        await Assert.That(Bundled.Search("paris, fr", 20).All(p => p.Country == "FR")).IsTrue();
        await Assert.That(Bundled.Search("  ", 5)).IsEmpty();
        await Assert.That(Bundled.Search(", Montana", 5)).IsEmpty();
        await Assert.That(Bundled.Search("Zzyzx of nowhere", 5)).IsEmpty();
    }

    [Test]
    [Arguments("59701", "Butte, Montana, US")]
    [Arguments(" 59701-1234 ", "Butte, Montana, US")]     // the last four digits say the street
    [Arguments("10001, NY", "New York, New York, US")]
    [Arguments("00901", "San Juan, San Juan, PR")]         // the territories have ZIP codes too
    [Arguments("99999", "")]                               // no such code
    [Arguments("5970", "")]                                // not whole yet
    [Arguments("100 mile h", "100 Mile House, British Columbia, CA")]
    public async Task Finds_A_Town_By_Its_Zip_Code(string typed, string expected, CancellationToken ct)
        => await Assert.That(string.Join("; ", Bundled.Search(typed, 5).Select(p => $"{p.Town}, {p.Region}, {p.Country}"))).IsEqualTo(expected);

    [Test]
    public async Task A_Zip_Codes_Town_Is_Where_The_Code_Is_And_A_Row_That_Cannot_Be_Read_Is_Passed_Over(CancellationToken ct)
    {
        const string list = "12345\tHome\tState\tUS\t5.5000\t-6.5000\nnot a row\n54321\tBad\tState\tUS\tnorth\twest";
        var places = new GeoNamesPlaceResolver(() => new StringReader("Home\tState\tUS\t1.0\t1.0"), openZips: () => new StringReader(list));
        await Assert.That(places.Search("12345", 5)).IsEquivalentTo([new PlaceMatch("Home", "State", "US", 5.5, -6.5)]);
        await Assert.That(places.Search("54321", 5)).IsEmpty();
        // With no list of codes, none is known.
        await Assert.That(new GeoNamesPlaceResolver(() => new StringReader("")).Search("12345", 5)).IsEmpty();
    }

    [Test]
    public async Task Picks_The_Nearest_Place_Across_Cell_Edges_And_The_Date_Line(CancellationToken ct)
    {
        var list = string.Join('\n',
            "Westside\tRegion\tAA\t10.9900\t20.9900",
            "Eastside\tRegion\tAA\t11.0100\t21.0300",
            "Dateline East\t\tBB\t-17.0000\t179.9900",
            "not a row",
            "Bad\tRegion\tCC\tnorth\teast");
        var places = new GeoNamesPlaceResolver(() => new StringReader(list));

        // The nearest place lies in the neighbouring one-degree cell.
        await Assert.That(places.Describe(11.005, 21.02)).IsEqualTo("Eastside, Region, AA");
        await Assert.That(places.Describe(10.995, 20.995)).IsEqualTo("Westside, Region, AA");
        // Just across the 180th meridian; a place with no region is named without one.
        await Assert.That(places.Describe(-17.0, -179.995)).IsEqualTo("Dateline East, BB");
        await Assert.That(places.Describe(-17.3, -179.9)).IsEqualTo("Near Dateline East, BB");
        await Assert.That(places.Describe(-17.0, -178.0)).IsNull();
    }

    [Test]
    public async Task Distances_Shrink_Eastward_Towards_The_Poles(CancellationToken ct)
    {
        // One degree of longitude is about 111 km at the equator but about 19 km at 80 degrees north.
        var places = new GeoNamesPlaceResolver(() => new StringReader("Equator Town\t\tAA\t0.0\t10.0\nArctic Town\t\tAA\t80.0\t10.0"));
        await Assert.That(places.Describe(0.0, 11.0)).IsNull();
        await Assert.That(places.Describe(80.0, 11.0)).IsEqualTo("Near Arctic Town, AA");
        await Assert.That(places.Describe(80.0, 13.5)).IsEqualTo("Near Arctic Town, AA");
    }

    [Test]
    public async Task A_Build_That_Left_The_Place_List_Out_Says_So(CancellationToken ct)
    {
        var error = Assert.ThrowsExactly<InvalidOperationException>(() => GeoNamesPlaceResolver.OpenBundledList(typeof(GeoNamesPlaceResolverTests).Assembly));
        await Assert.That(error.Message).Contains("missing from the build");

        using var bundled = GeoNamesPlaceResolver.OpenBundledList(typeof(GeoNamesPlaceResolver).Assembly);
        await Assert.That(bundled.ReadLine()!.Split('\t').Length).IsEqualTo(5);
    }
}
