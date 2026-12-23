using System.Net;
using Trovolve.Api.About;
using Trovolve.Api.Http;
using Trovolve.Contracts.About;
using Trovolve.Domain.Configuration;

namespace Trovolve.Api.Endpoints;

/// <summary>What the About window shows. None of it names anyone's files, so it needs no client header.</summary>
internal sealed class AboutEndpoints
{
    private readonly ProductInfo _product;
    private readonly ProgramInfo _program;
    private readonly IProductSettingsSource _settings;

    /// <summary>About the product and the program answering, with the timings in <paramref name="settings"/> the page keeps to.</summary>
    public AboutEndpoints(ProductInfo product, ProgramInfo program, IProductSettingsSource settings)
    {
        _settings = settings;
        _product = product;
        _program = program;
    }

    /// <summary>GET /api/about: who makes Trovolve, how to reach them, and this program's version.</summary>
    public async Task<ApiResponse> GetAsync(ApiRequest req, CancellationToken ct)
    {
        var settings = await _settings.GetAsync(ct);
        var resp = req.CreateResponse();
        await resp.WriteAsJsonAsync(new AboutDto
        {
            Name = _product.Name, Version = _program.Version, Program = _program.Program, Publisher = _product.Publisher, Copyright = _product.Copyright,
            SupportEmail = _product.SupportEmail, Website = _product.Website, PrivacyPolicyUrl = _product.PrivacyPolicyUrl, TermsUrl = _product.TermsUrl, SupportUrl = _product.SupportUrl,
            DownloadUrl = _product.DownloadUrl,
            Timings = new TimingsDto { SwipeNextSeconds = settings.SwipeNextSeconds, YearCardSeconds = settings.YearCardSeconds, HoldSeconds = settings.HoldSeconds },
            MapDetail = settings.MapDetail is { } detail ? new MapDetailDto { Url = detail.Url, Zoom = detail.Zoom } : null,
        }, ct);
        return resp;
    }

    /// <summary>GET /api/about/icon: Trovolve's icon (branding/app-icon.png), for the page's own tab, header and About window.</summary>
    public async Task<ApiResponse> IconAsync(ApiRequest req, CancellationToken ct)
    {
        var resp = req.CreateResponse();
        resp.Headers.Add("Content-Type", "image/png");
        await using var icon = Bundle.Open("app-icon.png");
        await icon.CopyToAsync(resp.Body, ct);
        return resp;
    }

    /// <summary>
    /// GET /api/about/{document}: privacy, terms, support, or releases (this program's release notes), in Markdown; notices,
    /// the third-party notices, as plain text.
    /// </summary>
    public async Task<ApiResponse> TextAsync(ApiRequest req, string document, CancellationToken ct)
    {
        var notices = document == "notices";
        if ((notices ? _program.Notices() : AboutDocuments.Text(document, _product, _program.Program)) is not { } text)
        {
            var missing = req.CreateResponse(HttpStatusCode.NotFound);
            await missing.WriteStringAsync($"There is no document called {document}. There are privacy, terms, support, releases and notices.", ct);
            return missing;
        }
        var resp = req.CreateResponse();
        resp.Headers.Add("Content-Type", notices ? "text/plain; charset=utf-8" : "text/markdown; charset=utf-8");
        await resp.WriteStringAsync(text, ct);
        return resp;
    }
}
