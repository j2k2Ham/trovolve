using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Trovolve.Domain.Repositories;
using Trovolve.Domain.Services;

namespace Trovolve.Tests.Endpoints;

/// <summary>Videos shown by a still from them, in Clean up's addresses and Organize's, the small ones made once and kept.</summary>
public sealed class VideoEndpointsTests : IDisposable
{
    private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("trovolve-videos-");
    private readonly InMemoryPhotoRepository _repo = new();
    private readonly FakeVideoFrames _frames = new();
    private readonly TestApi _api;

    public VideoEndpointsTests()
        => _api = new TestApi(s => s.AddSingleton<IPhotoRepository>(_repo).AddSingleton<IVideoFrames>(_frames));

    public void Dispose() => TestFiles.Remove(_folder);

    private async Task<(HttpStatusCode Status, byte[] Bytes)> GetAsync(string path, CancellationToken ct)
    {
        var answer = await _api.SendAsync(Http.Get(path).FromClient(), ct);
        return (answer.StatusCode, answer.Bytes());
    }

    [Test]
    public async Task A_Scanned_Video_Shows_A_Still_Made_Once_And_A_Large_One_For_The_Viewer(CancellationToken ct)
    {
        var file = Path.Combine(_folder.FullName, "CLIP.MOV");
        await File.WriteAllBytesAsync(file, [1, 2, 3], ct);
        // No other shares its size, so it was never hashed.
        var video = TestPhotos.Make(file);
        video.ContentHash = null;
        await _repo.AddOrUpdateAsync(video, ct);
        // The device can make none yet: there is nothing to show, and it is asked again the next time.
        await Assert.That((await GetAsync($"photos/{video.Id.Value}/thumbnail", ct)).Status).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That((await GetAsync($"photos/{video.Id.Value}/image", ct)).Status).IsEqualTo(HttpStatusCode.NotFound);

        _frames.Still = (_, edge) => [(byte)(edge / 100)];
        for (var times = 0; times < 2; times++)
        {
            var (status, bytes) = await GetAsync($"photos/{video.Id.Value}/thumbnail", ct);
            await Assert.That((status, bytes.Single())).IsEqualTo((HttpStatusCode.OK, (byte)3));
        }
        await Assert.That((await GetAsync($"photos/{video.Id.Value}/image", ct)).Bytes.Single()).IsEqualTo((byte)16);
        await Assert.That(_frames.Asked.Select(a => a.Edge)).IsEquivalentTo([320, 1600, 320, 1600], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Organize_Shows_A_Videos_Still_And_One_That_Cannot_Be_Read_Has_None(CancellationToken ct)
    {
        await File.WriteAllBytesAsync(Path.Combine(_folder.FullName, "CLIP.MOV"), [1, 2, 3], ct);
        var listed = await _api.SendAsync(Http.Get($"organize/files?root={Uri.EscapeDataString(_folder.FullName)}").FromClient(), ct);
        var id = listed.Json().GetProperty("files")[0].GetProperty("id").GetString();
        _frames.Still = (_, _) => throw new IOException("It is being written.");
        await Assert.That((await GetAsync($"organize/files/{id}/thumbnail", ct)).Status).IsEqualTo(HttpStatusCode.NotFound);
        _frames.Still = (_, _) => throw new UnauthorizedAccessException("Not yours.");
        await Assert.That((await GetAsync($"organize/files/{id}/image", ct)).Status).IsEqualTo(HttpStatusCode.NotFound);
        _frames.Still = (_, edge) => [(byte)(edge / 100)];
        await Assert.That((await GetAsync($"organize/files/{id}/thumbnail", ct)).Bytes.Single()).IsEqualTo((byte)3);
        await Assert.That((await GetAsync($"organize/files/{id}/image", ct)).Bytes.Single()).IsEqualTo((byte)16);
    }

    [Test]
    public async Task Only_A_Phone_Plays_A_Video_In_Its_Own_Player(CancellationToken ct)
    {
        var answer = await _api.SendAsync(Http.Post("viewer/play", """{ "path": "/a.mov" }""").FromClient(), ct);
        await Assert.That((answer.StatusCode, answer.Text())).IsEqualTo((HttpStatusCode.NotFound, "Only a phone has this."));
    }
}
