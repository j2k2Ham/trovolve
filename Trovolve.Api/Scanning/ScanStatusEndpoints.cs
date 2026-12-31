using Trovolve.Domain.Repositories;
using Trovolve.Application.Scanning.Interfaces;
using System.Net;
using Trovolve.Application.Scanning.Services;
using Trovolve.Domain.Services;
using Trovolve.Api.Http;

namespace Trovolve.Api.Scanning;

/// <summary>The scan running now, or the latest, and how many photos scans have recorded.</summary>
internal sealed class ScanStatusEndpoints
{
    private readonly IPhotoRepository _repo;
    private readonly IScanProgressStore _progress;
    private readonly IImageAnalyzer _analyzer;

    /// <summary>Status from <paramref name="progress"/>, with the records in <paramref name="repo"/> counted, those <paramref name="analyzer"/> would read again, and those it cannot read yet.</summary>
    public ScanStatusEndpoints(IPhotoRepository repo, IScanProgressStore progress, IImageAnalyzer analyzer) { _repo = repo; _progress = progress; _analyzer = analyzer; }

    /// <summary>GET /api/scan/status: how far the latest scan has got, so the page can follow one still running after a reload.</summary>
    public async Task<ApiResponse> GetStatusAsync(ApiRequest req, CancellationToken ct)
    {
        // How the decoder reads as far as is known: asked for every few seconds, this never waits for it to decode anything.
        await _analyzer.NamesKnownAsync(ct);
        var photos = await _repo.GetAllAsync(ct);
        // Those that wait are said on their own, a kind at a time and in the kinds' own order, whether or not they can be read by now.
        var waiting = photos.Where(p => p.Waiting is not null).GroupBy(p => p.Waiting!.Value).OrderBy(g => g.Key)
            .Select(g => new WaitingPictures(WaitingNames.Of(g.Key), g.Count(), g.Key == WaitingReason.Hevc ? WaitingNames.Of(_analyzer.Missing) : null)).ToList();
        var outOfDate = photos.Where(p => p.Waiting is null && ScanExecutionService.IsOutOfDate(p, _analyzer)).ToList();
        var videos = outOfDate.Count(p => p.IsVideo);
        var snap = _progress.GetLatest();
        var resp = req.CreateResponse(HttpStatusCode.OK);
        var payload = new ScanStatusAnswer(snap.InstanceId, snap.StartedUtc, snap.CompletedUtc, snap.PrimaryTotal, snap.PrimaryProcessed, snap.PrimaryPercent,
            snap.SecondaryTotal, snap.SecondaryProcessed, snap.SecondaryPercent, snap.OverallPercent, photos.Count, outOfDate.Count - videos, videos, ScanExecutionService.ReadsAs(_analyzer), waiting, snap.OnlyWaiting);
        await resp.WriteAsJsonAsync(payload, ct);
        return resp;
    }
}
