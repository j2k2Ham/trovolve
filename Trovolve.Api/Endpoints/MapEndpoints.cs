using System.Net;
using System.Web;
using Trovolve.Api.Http;
using Trovolve.Domain.Services;

namespace Trovolve.Api.Endpoints;

/// <summary>The map of the world built into the program, handed out a part at a time. It is the same for everyone and names nobody's files, so it needs no client header.</summary>
internal sealed class MapEndpoints(IWorldMap map)
{
    /// <summary>The most handed out at once: far more than any one tile or list of tiles takes.</summary>
    private const int MostAtOnce = 4 * 1024 * 1024;

    /// <summary>
    /// GET /api/map?from=0&amp;length=16384: that part of the map's file, or what there is of it at its end. Asked for in
    /// the address rather than with a Range header, which Android's web view answers in a way of its own.
    /// </summary>
    public async Task<ApiResponse> PartAsync(ApiRequest req, CancellationToken ct)
    {
        await using var file = map.Open();
        var query = HttpUtility.ParseQueryString(req.Url.Query);
        if (!long.TryParse(query.Get("from"), out var from) || !int.TryParse(query.Get("length"), out var length)
            || from < 0 || from >= file.Length || length < 1 || length > MostAtOnce)
            return await Answers.RefuseAsync(req, HttpStatusCode.BadRequest, "Say which part of the map: from, within it, and length.", ct);

        var part = new byte[Math.Min(length, file.Length - from)];
        file.Position = from;
        await file.ReadExactlyAsync(part, ct);
        var resp = req.CreateResponse();
        resp.Headers.Add("Content-Type", "application/octet-stream");
        await resp.Body.WriteAsync(part, ct);
        return resp;
    }
}
