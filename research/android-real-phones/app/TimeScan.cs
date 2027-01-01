using System.Diagnostics;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Trovolve.Application;
using Trovolve.Application.Scanning;
using Trovolve.Application.Scanning.Interfaces;
using Trovolve.Domain.Configuration;
using Trovolve.Domain.Repositories;
using Trovolve.Domain.Services;
using Trovolve.Infrastructure;
using Trovolve.Infrastructure.Files;

namespace NAMESPACE;

/// <summary>Issue #189, research only: one whole first scan of a folder timed, and what it found counted. The same file is built into the app of today and the one before the decoders changed.</summary>
public static class TimeScan
{
    /// <summary>Scans with the app's own services, or, given a data folder, with its analyzer over the disk and a database of its own there.</summary>
    public static async Task<string> RunAsync(string folder, IServiceProvider app, string? data)
    {
        var services = app;
        if (data is not null)
        {
            if (Directory.Exists(data)) Directory.Delete(data, true);
            Directory.CreateDirectory(data);
            services = new ServiceCollection().AddTrovolveApplication().AddTrovolveCore()
                .AddSingleton(Options.Create(new PhotoStorageOptions { DatabasePath = Path.Combine(data, "trovolve.db"), ThumbnailPath = Path.Combine(data, "thumbnails") }))
                .AddSingleton<IPhotoFileSystem>(_ => new DiskFileSystem())
                .AddSingleton(app.GetRequiredService<IImageAnalyzer>())
                .BuildServiceProvider();
        }
        var scans = services.GetRequiredService<ScanRunner>();
        var clock = Stopwatch.StartNew();
        if (scans.Start(new ScanRequest(folder, null, true)) is null) throw new InvalidOperationException("A scan was running already.");
        await scans.Running;
        var seconds = clock.Elapsed.TotalSeconds;
        var photos = (await services.GetRequiredService<IPhotoRepository>().GetAllAsync(CancellationToken.None)).ToList();
        var whole = services.GetRequiredService<IScanProgressStore>().GetLatest();
        return new JsonObject
        {
            ["folder"] = Path.GetFileName(folder), ["seconds"] = Math.Round(seconds, 1),
            ["files"] = whole.PrimaryTotal, ["gone through"] = whole.PrimaryProcessed, ["records"] = photos.Count,
            ["steps"] = Type.GetType("Trovolve.Infrastructure.Imaging.Trial, Trovolve.Infrastructure")?.GetProperty("Said")?.GetValue(null) as string,
            ["matched by pixels"] = photos.Count(p => p.Signature is { Length: > 0 }), ["labelled"] = photos.Count(p => p.Labels is not null),
        }.ToJsonString();
    }
}
