// Times a first scan of a folder by a published program, alone, on a data folder and a temporary folder of its own, both
// taken away afterwards. The photos are only read. It prints counts and times, and no photo's name or place: when something
// goes wrong it says where the program's own words are, which may hold them. A scan that did not go through every file fails.
//
//   node first_scan.mjs <folder with Trovolve.Server.dll> <folder to scan>
//
// The temporary folder is the program's alone, so whatever is left in it is what the program left behind.
import { spawn } from 'node:child_process';
import { existsSync, lstatSync, mkdirSync, mkdtempSync, readdirSync, realpathSync, rmSync, writeFileSync } from 'node:fs';
import { createServer } from 'node:net';
import { cpus, tmpdir } from 'node:os';
import { join, resolve } from 'node:path';

const [program, photos] = process.argv.slice(2);
if (!program || !photos) {
  console.error('Usage: node first_scan.mjs <folder with Trovolve.Server.dll> <folder to scan>');
  process.exit(2);
}
if (!existsSync(photos)) {
  console.error('There is no such folder to scan.');
  process.exit(2);
}

const SCAN_LIMIT = 4 * 60 * 60 * 1000;
// Looking into the temporary folder takes time of its own once thousands of files are in it.
const LOOK_EVERY = 10;
const pause = (ms) => new Promise((done) => setTimeout(done, ms));

const freePort = () => new Promise((done, fail) => {
  const probe = createServer().once('error', fail).listen(0, '127.0.0.1', () => {
    const { port } = probe.address();
    probe.close(() => done(port));
  });
});

/** The size of every file under a folder. One that goes while they are gone through, as temporary files do, is left out. */
function filesIn(folder) {
  return readdirSync(folder, { withFileTypes: true, recursive: true }).filter((e) => e.isFile())
    .map((e) => lstatSync(join(e.parentPath, e.name), { throwIfNoEntry: false })?.size).filter((size) => size !== undefined);
}

const scratch = mkdtempSync(join(realpathSync.native(tmpdir()), 'trovolve-first-scan-'));
const data = join(scratch, 'data');
const temporary = join(scratch, 'temporary');
mkdirSync(data);
mkdirSync(temporary);

const url = `http://127.0.0.1:${await freePort()}`;
const said = [];
const child = spawn('dotnet', [join(resolve(program), 'Trovolve.Server.dll'), '--urls', url], {
  cwd: scratch,
  env: {
    ...process.env,
    PhotoStorage__DatabasePath: join(data, 'trovolve.db'),
    PhotoStorage__ThumbnailPath: join(data, 'thumbs'),
    TMP: temporary, TEMP: temporary, TMPDIR: temporary, MAGICK_TEMPORARY_PATH: temporary,
  },
});
child.stdout.on('data', (d) => said.push(d));
child.stderr.on('data', (d) => said.push(d));

async function ask(path, body) {
  const answer = await fetch(`${url}/api/${path}`, {
    method: body ? 'POST' : 'GET',
    headers: { 'x-trovolve-client': 'first-scan', 'content-type': 'application/json' },
    body: body && JSON.stringify(body),
    // Long, as the first answer about a large library is worked out from every record.
    signal: AbortSignal.timeout(10 * 60_000),
  });
  if (!answer.ok) throw new Error(`${path} answered ${answer.status}: ${await answer.text()}`);
  return answer.json();
}

/** The program's processor time so far, in seconds, as its system says it. */
function processorSeconds() {
  const [command, args] = process.platform === 'win32'
    ? ['powershell', ['-NoProfile', '-Command', `(Get-Process -Id ${child.pid}).TotalProcessorTime.TotalSeconds.ToString([cultureinfo]::InvariantCulture)`]]
    : ['ps', ['-o', 'time=', '-p', String(child.pid)]];
  return new Promise((done) => {
    let out = '';
    const asked = spawn(command, args);
    asked.stdout.on('data', (d) => { out += d; });
    // Minutes and seconds, with hours and days before them for a long run ("1-02:03:04", "136:36.10").
    asked.on('close', () => done(out.trim().split(/[-:]/).reverse().reduce((sum, part, i) => sum + Number(part) * [1, 60, 3600, 86400][i], 0)));
    asked.on('error', () => done(NaN));
  });
}

const minutes = (seconds) => (seconds < 120 ? `${seconds.toFixed(1)} s` : `${(seconds / 60).toFixed(1)} min`);

try {
  for (let waited = 0; ; waited++) {
    if (child.exitCode !== null || waited > 600) throw new Error('The program did not start.');
    if (await fetch(`${url}/api/health`, { signal: AbortSignal.timeout(1000) }).then((a) => a.ok, () => false)) break;
    await pause(100);
  }

  const before = await processorSeconds();
  const began = performance.now();
  const { instanceId } = await ask('scan/start', { primaryLocation: resolve(photos), recursive: true });
  let progress;
  let most = 0;
  for (let asked = 0; !progress?.completedUtc; asked++) {
    // The progress and not the status, which goes through every record each time and would slow the scan being timed.
    await pause(1000);
    if (child.exitCode !== null) throw new Error('The program ended during the scan.');
    if (performance.now() - began > SCAN_LIMIT) throw new Error('The scan was given up after 4 hours.');
    progress = await ask(`scan/progress/${instanceId}`);
    if (asked % LOOK_EVERY === 0) {
      // A folder can go as it is looked into, which only means that this look counts for nothing.
      try { most = Math.max(most, filesIn(temporary).length); } catch { /* looked at again in a while */ }
    }
  }
  // It says it is complete however it ended.
  if (!progress.primaryTotal || progress.primaryProcessed < progress.primaryTotal)
    throw new Error(`The scan went through ${progress.primaryProcessed} of ${progress.primaryTotal} files, so its time says nothing.`);
  // By the program's own clock, as it is asked only once a second.
  const took = (Date.parse(progress.completedUtc) - Date.parse(progress.startedUtc)) / 1000;
  const processor = (await processorSeconds()) - before;

  const status = await ask('scan/status');
  const [duplicates, similar] = [await ask('scan/groups?mode=duplicates&page=1&pageSize=1'), await ask('scan/groups?mode=similar&page=1&pageSize=1')];
  const words = said.join('');
  const times = (what) => words.split(what).length - 1;
  const lines = [
    `Files on record: ${status.totalPhotos}`,
    `Scan: ${minutes(took)}; processor time ${minutes(processor)}, ${(processor / took).toFixed(1)} of ${cpus().length} cores busy`,
    `Groups: ${duplicates.total} of duplicates, ${similar.total} of similar shots`,
    `Waiting: ${JSON.stringify(status.waiting ?? [])}`,
    `Files gone through: ${progress.primaryTotal}, of which could not be opened: ${times('Could not read')}, or decoded: ${times('Could not decode')}`,
  ];

  // Before it is closed, as Windows ends it at once and it could then take nothing away.
  await pause(2000);
  const open = filesIn(temporary).length;
  child.kill();
  await new Promise((done) => (child.exitCode !== null || child.signalCode !== null ? done() : child.once('exit', done)));
  const left = filesIn(temporary);
  lines.push(`Temporary files: ${most} at most seen while it ran, ${open} left when the scan had ended, ${left.length} once it was closed (${(left.reduce((a, b) => a + b, 0) / 2 ** 20).toFixed(1)} MB)`);
  console.log(lines.join('\n'));
  await takeAway();
} catch (error) {
  child.kill();
  const log = join(scratch, 'said.txt');
  writeFileSync(log, said.join(''));
  console.error(`${error.message}\nWhat the program said, which may name photos, is in ${log}. Delete that folder once it has been read.`);
  process.exitCode = 1;
}

/** Takes the data and the temporary folder away; Windows may hold a file of them for a moment after the program has ended. */
async function takeAway() {
  for (let tries = 0; tries < 20; tries++) {
    try { return rmSync(scratch, { recursive: true, force: true }); } catch { await pause(250); }
  }
  console.error(`The scan's own data could not be taken away: delete ${scratch}.`);
}
