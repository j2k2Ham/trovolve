using WebKit;

namespace Trovolve.iOS;

/// <summary>
/// A check the app makes of itself when started with TROVOLVE_SELF_CHECK=1, as GitHub's Mac starts it in the
/// simulator: the requests the page makes, made from inside the web view, from the library offered to the groups
/// found and the previews made, written down in self-check.json among the app's own files.
/// </summary>
public static class SelfCheck
{
    /// <summary>The app was started to check itself.</summary>
    public static bool Running { get; } = Environment.GetEnvironmentVariable("TROVOLVE_SELF_CHECK") == "1";

    /// <summary>Puts the check into the web view, when the app was started to check itself.</summary>
    public static void AddTo(WKWebViewConfiguration config)
    {
        if (!Running) return;
        config.UserContentController.AddScriptMessageHandler(new Report(), "selfCheck");
        // Past its first launch, which the page reads once as it starts, so that the check can open its screens.
        config.UserContentController.AddUserScript(new WKUserScript(new NSString("localStorage.setItem('trovolve-first-run', 'done')"), WKUserScriptInjectionTime.AtDocumentStart, true));
        config.UserContentController.AddUserScript(new WKUserScript(new NSString(Script), WKUserScriptInjectionTime.AtDocumentEnd, true));
    }

    private sealed class Report : NSObject, IWKScriptMessageHandler
    {
        // Written after every step, so that a check cut short still says how far it got.
        /// <summary>Takes the check's report from the page, after every step.</summary>
        [Export("userContentController:didReceiveScriptMessage:")]
        public void DidReceiveScriptMessage(WKUserContentController userContentController, WKScriptMessage message)
        {
            var report = $"{message.Body}";
            // The player or the share sheet a step opened, put away as the person would before the next one opens.
            if (report == "close")
            {
                PageViewController.Shown?.DismissViewController(false, null);
                return;
            }
            File.WriteAllText(Path.Combine(PhoneApp.DataFolder, "self-check.json"), report);
            Say.Line($"self-check: {report[^Math.Min(300, report.Length)..]}");
            // Measuring what the check covers: the counts are written as the app ends of itself (trovolve-phone-apps' ios_coverage.sh).
            if (Environment.GetEnvironmentVariable("TROVOLVE_SELF_CHECK_ENDS") == "1" && report.Contains("\"finished\":true")) Environment.Exit(0);
        }
    }

    private const string Script = """
        (async () => {
          const headers = { 'x-trovolve-client': 'self-check', 'Content-Type': 'application/json' };
          const report = { steps: [], passed: false, finished: false };
          const send = () => window.webkit.messageHandlers.selfCheck.postMessage(JSON.stringify(report));
          const step = async (name, run) => {
            const started = Date.now();
            try {
              const value = await run();
              report.steps.push({ name, ok: true, ms: Date.now() - started, value });
              return value;
            } catch (e) {
              report.steps.push({ name, ok: false, ms: Date.now() - started, error: String(e) });
              throw e;
            } finally {
              send();
            }
          };
          const ask = async (path, init) => {
            const answer = await fetch('/api/' + path, { headers, ...init });
            if (!answer.ok) throw new Error(answer.status + ' ' + await answer.text());
            return answer;
          };
          try {
            await step('the page loaded', async () => document.querySelectorAll('script').length);
            await step('health', async () => (await ask('health')).json());
            const root = await step('the library is offered', async () => (await (await ask('folders')).json()).folders[0].path);
            await step('a scan starts (a request with a body)', async () =>
              (await ask('scan/start', { method: 'POST', body: JSON.stringify({ primaryLocation: root, recursive: true }) })).json());
            const status = await step('the scan finishes', async () => {
              for (let i = 0; i < 600; i++) {
                const now = await (await ask('scan/status')).json();
                if (now.completed) return now;
                await new Promise(r => setTimeout(r, 500));
              }
              throw new Error('not within five minutes');
            });
            // The check pictures were read as the app started, for the first time here, which is no change.
            await step('a decoder met for the first time is not taken for a changed one', async () => {
              if (/, change|, without/.test(status.readsAs)) throw new Error(status.readsAs);
              return status.readsAs;
            });
            const groups = await step('copies are found', async () => {
              const page = await (await ask('scan/groups?mode=duplicates&page=1&pageSize=50')).json();
              if (page.total < 1) throw new Error('no group of copies');
              return { groups: page.total, keeper: page.items[0].keeper.id, files: page.items[0].members.length + 1 };
            });
            await step('a preview is made', async () => {
              const answer = await ask('photos/' + groups.keeper + '/thumbnail');
              return { type: answer.headers.get('Content-Type'), bytes: (await answer.arrayBuffer()).byteLength };
            });
            await step('a picture is shown whole', async () => {
              const answer = await ask('photos/' + groups.keeper + '/image');
              return { type: answer.headers.get('Content-Type'), bytes: (await answer.arrayBuffer()).byteLength };
            });
            const files = await step('Organize lists the library', async () =>
              (await (await ask('organize/files?root=' + encodeURIComponent(root))).json()).files);
            // Decoded whole as every picture is, the two take more memory than any other the check has.
            await step('very large pictures are read', async () => {
              const large = files.filter(f => f.width * f.height > 40000000);
              if (large.length < 2) throw new Error(large.length + ' of ' + files.length + ' files are so large, and two were made');
              for (const f of large) {
                const answer = await ask('organize/files/' + f.id + '/thumbnail');
                if (answer.headers.get('Content-Type') !== 'image/jpeg') throw new Error(f.name + ' has no preview');
              }
              return large.map(f => f.name + ' ' + f.width + ' x ' + f.height);
            });
            const moved = await step('Organize puts a picture in an album in a folder', async () => {
              const picture = files.find(f => !f.isVideo);
              const done = await (await ask('organize/apply', { method: 'POST', body: JSON.stringify({
                basePath: root, folderName: 'Trovolve Check\\Album', direct: false, mode: 'move', companions: true, label: 'Album',
                files: [{ id: picture.id, name: picture.name }] }) })).json();
              if (done.done !== 1) throw new Error(JSON.stringify(done));
              return { batchId: done.batchId, now: done.items[0].path };
            });
            // Deleting goes to Recently Deleted after iOS's own question, which no one answers on the simulator: the copies
            // are only found here, and nothing waits in the album of removed pictures.
            await step('copies are there to delete, and nothing waits in the album of removed pictures', async () => {
              const page = await (await ask('scan/groups?mode=duplicates&page=1&pageSize=50')).json();
              const waiting = await (await ask('removed?root=' + encodeURIComponent(root))).json();
              if (page.removableCount < 1 || waiting.files !== 0) throw new Error(JSON.stringify({ removable: page.removableCount, waiting }));
              return { removable: page.removableCount, waiting: waiting.files };
            });
            await step('the move is undone', async () => {
              const undone = await (await ask('organize/undo/' + moved.batchId, { method: 'POST' })).json();
              if (undone.restored < 1) throw new Error(JSON.stringify(undone));
              return undone.restored;
            });
            await step('a photo is offered to a computer, and no longer once stopped', async () => {
              const picture = files.find(f => !f.isVideo);
              const offering = await (await ask('send/start', { method: 'POST', body: JSON.stringify({ files: [picture.id] }) })).json();
              const stopped = await (await ask('send/stop', { method: 'POST' })).json();
              if (offering.stage !== 'waiting' || stopped.stage !== 'idle') throw new Error(JSON.stringify({ offering, stopped }));
              return { offering: offering.stage, total: offering.total, phone: offering.phone, stopped: stopped.stage };
            });
            const post = (path, body) => ask(path, { method: 'POST', body: body && JSON.stringify(body) });
            const refused = async (path, body) => {
              const answer = await fetch('/api/' + path, { headers, method: 'POST', body: body && JSON.stringify(body) });
              if (answer.ok) throw new Error('not refused');
              return answer.status + ' ' + await answer.text();
            };
            const close = async () => {
              window.webkit.messageHandlers.selfCheck.postMessage('close');
              await new Promise(r => setTimeout(r, 500));
            };
            const at = f => f.folder + '/' + f.name;
            const picture = files.find(f => !f.isVideo), video = files.find(f => f.isVideo);
            await step('a photo is marked a favorite, and no longer', async () => {
              for (const favorite of [true, false]) {
                await post('viewer/favorite', { path: at(picture), favorite });
                const now = await (await ask('viewer/details?path=' + encodeURIComponent(at(picture)))).json();
                if (now.favorite !== favorite) throw new Error(JSON.stringify(now));
              }
              return at(picture);
            });
            await step('photos are shared, with and without their details', async () => {
              const formats = [...new Set(files.filter(f => !f.isVideo).map(f => f.name.split('.').pop()))];
              for (const format of formats)
                for (const less of [true, false]) {
                  await post('share/photo', { path: at(files.find(f => f.name.endsWith(format))), removeLocation: less, removeCamera: less });
                  await close();
                }
              return formats;
            });
            await step('a photo that is gone is refused', async () => [
              await refused('viewer/play', { path: root + '/gone.mov' }), await refused('viewer/favorite', { path: root + '/gone.jpg', favorite: true }),
            ]);
            if (video) {
              await step('a video has a still', async () => {
                const answer = await ask('organize/files/' + video.id + '/thumbnail');
                const still = { type: answer.headers.get('Content-Type'), bytes: (await answer.arrayBuffer()).byteLength };
                if (still.type !== 'image/jpeg' || still.bytes < 100) throw new Error(JSON.stringify(still));
                return still;
              });
              await step('a video plays in the phone player', async () => {
                await post('viewer/play', { path: at(video) });
                await close();
                return at(video);
              });
              await step('a video is shared, with and without its details', async () => {
                for (const less of [true, false]) {
                  await post('share/photo', { path: at(video), removeLocation: less, removeCamera: less });
                  await close();
                }
              });
            }
            await step('a card is shared', async () => {
              const canvas = document.createElement('canvas');
              canvas.width = canvas.height = 1080;
              canvas.getContext('2d').fillRect(0, 0, 500, 500);
              await post('share', { image: canvas.toDataURL('image/png').split(',').pop(), name: 'card.png' });
              await close();
            });
            // Opened in the page itself: the web view must take MapLibre's worker, a file of
            // the app's own address, and the worker must ask for the map, for it to be drawn.
            await step('the map in Organize is drawn from the map in the app', async () => {
              const asked = [], real = window.fetch;
              window.fetch = (address, init) => { if (String(address).includes('/api/map')) asked.push(String(address)); return real(address, init); };
              const until = async (what, find) => {
                for (let i = 0; i < 150; i++) { const found = find(); if (found) return found; await new Promise(r => setTimeout(r, 200)); }
                throw new Error('waited for ' + what);
              };
              const button = name => [...document.querySelectorAll('button')].find(b => (b.getAttribute('aria-label') || b.textContent).trim().startsWith(name));
              try {
                await post('terms/accept');
                (await until('the Organize tab', () => document.querySelector('nav[aria-label="Tabs"]') && button('Organize'))).click();
                (await until('the map button', () => button('Show the map'))).click();
                const map = await until('the map', () => document.querySelector('[data-map="drawn"]'));
                // The file's own list of tiles is read first, so a second part is a tile, which only the worker asks for.
                await until('its tiles', () => asked.length > 1);
                return { parts: asked.length, pins: map.querySelectorAll('button[aria-pressed]').length };
              } finally { window.fetch = real; }
            });
            await step('a page of the app that is not there is refused, and a wrong address of the service', async () => {
              const page = await fetch('/not-here.txt'), service = await fetch('/api/not-here', { headers });
              if (page.status !== 404 || service.status !== 404) throw new Error(page.status + ' ' + service.status);
            });
            // Plans for testing are only in a development build, and what is Pro is checked only there.
            if ((await (await ask('plan')).json()).testPlan) {
              await post('plan/test', { plan: 'monthly' });
              await step('dates and places are fixed in Photos, and put back', async () => {
                const before = await (await ask('fixes')).json();
                if (!before.dates.count || !before.places.count) return { dates: before.dates.count, places: before.places.count };
                await post('fixes/places');
                await post('fixes/dates', { date: '2026-05-03' });
                const fixed = await (await ask('fixes')).json();
                await post('fixes/undo', { kind: 'dates' });
                await post('fixes/undo', { kind: 'places' });
                const after = await (await ask('fixes')).json();
                if (fixed.dates.count || fixed.places.count || after.dates.count !== before.dates.count || after.places.count !== before.places.count)
                  throw new Error(JSON.stringify({ before, fixed, after }));
                return { dates: before.dates.count, places: before.places.count };
              });
              await step('the hidden vault keeps its key in the Keychain, and forgets it', async () => {
                await post('vault/on');
                const key = await (await ask('vault/key')).json();
                // Never locked here: opening it again asks for the phone's passcode, which no one gives on the simulator.
                await post('vault/off');
                const now = await (await ask('vault')).json();
                if (!JSON.stringify(key).includes('-') || now.stage !== 'off') throw new Error(JSON.stringify(now));
                return now.stage;
              });
              await post('plan/test', { plan: 'asBought' });
            }
            await step('the account is signed in to with a code, its sign-in kept by the phone, and signed out of', async () => {
              // Only a build that names the account's servers has any: on GitHub the end-to-end tests' stand-ins.
              if (!(await (await ask('account')).json()).available) return 'no accounts in this build';
              await post('account/code', { email: 'jo@example.com' });
              const signedIn = await (await post('account/sign-in', { email: 'jo@example.com', code: '246810' })).json();
              const listed = await (await ask('account/devices')).json();
              const out = await (await post('account/sign-out')).json();
              const after = await (await ask('account')).json();
              if (signedIn.email !== 'jo@example.com' || listed.state !== 'done' || !listed.devices.some(d => d.thisOne && d.kind === 'phone') || !out.told || after.email)
                throw new Error(JSON.stringify({ signedIn, listed, out, after }));
              return listed.devices.length;
            });
            report.photos = status.totalPhotos;
            report.passed = true;
          } catch { }
          report.finished = true;
          send();
        })();
        """;
}
