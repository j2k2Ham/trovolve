using Trovolve.Domain.Repositories;
using Trovolve.Application.Scanning.Interfaces;
using System.Net;
using Trovolve.Api.Http;

namespace Trovolve.Api.Scanning;

/// <summary>The scan running now, or the latest, and how many photos scans have recorded.</summary>
internal sealed class ScanStatusEndpoints
{
    private readonly IPhotoRepository _repo;
    private readonly IScanProgressStore _progress;

    /// <summary>Status from <paramref name="progress"/>, with the records in <paramref name="repo"/> counted.</summary>
    public ScanStatusEndpoints(IPhotoRepository repo, IScanProgressStore progress) { _repo = repo; _progress = progress; }

    /// <summary>GET /api/scan/status: how far the latest scan has got, so the page can follow one still running after a reload.</summary>
    public async Task<ApiResponse> GetStatusAsync(ApiRequest req, CancellationToken ct)
    {
        var photos = await _repo.GetAllAsync(ct);
        var snap = _progress.GetLatest();
        var resp = req.CreateResponse(HttpStatusCode.OK);
        var payload = new ScanStatusAnswer(snap.InstanceId, snap.StartedUtc, snap.CompletedUtc, snap.PrimaryTotal, snap.PrimaryProcessed, snap.PrimaryPercent,
            snap.SecondaryTotal, snap.SecondaryProcessed, snap.SecondaryPercent, snap.OverallPercent, photos.Count);
        await resp.WriteAsJsonAsync(payload, ct);
        return resp;
    }
}
