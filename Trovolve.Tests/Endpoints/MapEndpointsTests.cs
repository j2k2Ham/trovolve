using System.Buffers.Binary;
using System.Net;
using System.Text;
using Trovolve.Api.Http;

namespace Trovolve.Tests.Endpoints;

/// <summary>The map of the world built into every program, as the page asks for it: a part at a time.</summary>
public sealed class MapEndpointsTests
{
    private static async Task<(ApiResponse Answer, byte[] Part)> AskAsync(string query, CancellationToken ct)
    {
        var answer = await new TestApi().SendAsync(Http.Get($"map{query}"), ct);
        return (answer, ((MemoryStream)answer.Body).ToArray());
    }

    [Test]
    public async Task Gives_The_Part_Of_The_Built_In_Map_Asked_For_Without_Asking_Who_Asks(CancellationToken ct)
    {
        var (answer, head) = await AskAsync("?from=0&length=127", ct);

        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(answer.Headers.GetValues("Content-Type").Single()).IsEqualTo("application/octet-stream");
        await Assert.That(head.Length).IsEqualTo(127);
        await Assert.That(Encoding.ASCII.GetString(head, 0, 7)).IsEqualTo("PMTiles");
        // The whole world, to the zoom the product's settings take the closer map on from.
        await Assert.That((int)head[100]).IsEqualTo(0);
        await Assert.That((int)head[101]).IsEqualTo(Trovolve.Domain.Configuration.MapDetail.BuiltInZoom);

        // A part from the middle is the same bytes whichever way it is asked for.
        var root = BinaryPrimitives.ReadInt64LittleEndian(head.AsSpan(8));
        var (_, whole) = await AskAsync("?from=0&length=1000", ct);
        var (_, middle) = await AskAsync($"?from={root}&length=100", ct);
        await Assert.That(middle.SequenceEqual(whole[(int)root..((int)root + 100)])).IsTrue();
    }

    [Test]
    public async Task Gives_What_There_Is_At_The_End_Of_The_Map(CancellationToken ct)
    {
        var (_, head) = await AskAsync("?from=0&length=127", ct);
        var end = BinaryPrimitives.ReadInt64LittleEndian(head.AsSpan(56)) + BinaryPrimitives.ReadInt64LittleEndian(head.AsSpan(64));

        var (_, last) = await AskAsync($"?from={end - 10}&length=500", ct);

        await Assert.That(last.Length).IsEqualTo(10);
    }

    [Test]
    [Arguments("")]
    [Arguments("?from=0")]
    [Arguments("?from=here&length=10")]
    [Arguments("?from=-1&length=10")]
    [Arguments("?from=99999999999&length=10")]
    [Arguments("?from=0&length=0")]
    [Arguments("?from=0&length=4194305")]
    public async Task Refuses_A_Part_That_Is_Not_One(string query, CancellationToken ct)
    {
        var (answer, _) = await AskAsync(query, ct);

        await Assert.That(answer.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(answer.Text()).IsEqualTo("Say which part of the map: from, within it, and length.");
    }
}
