"""Issue #161: what real phones in Test Lab made of the camera-shaped files, the CTS 10-bit HEIC and the HDR copies
(Measure161), measured with Trovolve's own code and scored against Magick.NET as ADR 0003's yardstick.

    python3 -I score161.py <StandIn> <set> <magick84.jsonl> <magick92.jsonl> <results> <unwork.py> <out>

<set> holds originals/ and iphone-jpeg/ (the stand-in set), other/cameras/ and other/samples/ (issue #84's files),
other/hdr/ (issue #92's) and other/tm-bt2446a/ (empty files named as #92's renderings, so that StandIn lists them; their
measures are #92's); <magick84.jsonl> is issue #84's Magick.NET measures (measures-84.zip), <magick92.jsonl> issue #92's
(measures-92.zip's set/magick.jsonl: the HDR copies as decoded and through BT.2446 A, the originals and iPhone JPEGs).

For each phone (every m161/ under <results>) and route (hw, hw10, sw, conv):
  - each picture the phone reduced is measured by StandIn through unwork.py, its whole size and time put back;
  - against Magick.NET: the same file (for an HDR copy, Magick.NET's reading through the same BT.2446 A), and, by StandIn's
    own reports, each camera file against Magick.NET's reading of its original and iPhone JPEG (`cameras`), and each HDR
    copy against its original, its JPEG and every other picture of the set (`hdr`).
Writes <out>/report.md, with the two StandIn reports and the measures beside it.
"""
import collections
import glob
import json
import os
import re
import shutil
import statistics
import subprocess
import sys

tool, setdir, m84, m92, results, unwork, out = sys.argv[1:8]
setdir, out = os.path.abspath(setdir), os.path.abspath(out)
os.makedirs(out, exist_ok=True)
links = os.path.join(out, 'links')
ROUTES = ('hw', 'hw10', 'sw', 'conv')
report = []


def say(s=''):
    report.append(s)


def load(path):
    return {r['file']: r for r in (json.loads(l) for l in open(path, encoding='utf-8') if l.strip())}


def records(path):
    if not os.path.exists(path):
        return {}
    with open(path, encoding='utf-8') as f:
        head = f.readline().rstrip('\n').split('\t')
        return {r['file']: r for r in (dict(zip(head, line.rstrip('\n').split('\t'))) for line in f if line.strip())}


def measure(name, recs, folder):
    """The phone's reductions measured by StandIn; a file that failed on the phone kept with its error."""
    root = os.path.join(links, name)
    shutil.rmtree(root, ignore_errors=True)
    s, w = os.path.join(root, 'set'), os.path.join(root, 'work')
    for rel, rec in recs.items():
        work = os.path.join(folder, rel + '.work.gz')
        if rec['status'] != 'ok' or not os.path.exists(work):
            continue
        for base, target, suffix in ((s, os.path.join(setdir, rel), ''), (w, work, '.work.gz')):
            p = os.path.join(base, rel + suffix)
            os.makedirs(os.path.dirname(p), exist_ok=True)
            os.symlink(os.path.abspath(target), p)
    jsonl = os.path.join(out, 'measures', name + '.jsonl')
    os.makedirs(os.path.dirname(jsonl), exist_ok=True)
    measured = {}
    if os.path.isdir(s):
        subprocess.run([tool, 'measure', name, s, jsonl, f'python3 -I {unwork} "{w}/{{rel}}.work.gz" "{{out}}"'], check=True, stdout=subprocess.DEVNULL)
        measured = load(jsonl)
    lines = []
    for rel, rec in recs.items():
        r = measured.get(rel)
        if rec['status'] != 'ok' or r is None:
            r = {'file': rel, 'sha256': rec.get('sha256', ''), 'fmt': 'Heic', 'error': rec['status'] if rec['status'] != 'ok' else 'not measured'}
        elif 'error' not in r:
            r['w'], r['h'] = int(rec['w']), int(rec['h'])
        r['ms'] = int(rec['ms'])
        r['phone'] = {k: rec.get(k, '') for k in ('codec', 'codec ms', 'coding', 'colour', 'note')}
        lines.append(r)
    with open(jsonl, 'w', encoding='utf-8') as f:
        f.write(''.join(json.dumps(r) + '\n' for r in lines))
    return {r['file']: r for r in lines}


def luma(r):
    sig = bytes.fromhex(r['sig'])
    return [0.299 * sig[i] + 0.587 * sig[i + 1] + 0.114 * sig[i + 2] for i in range(0, len(sig), 3)]


def aff(a, b):
    """StandIn's Normalised over luma: affLuma, the duplicate measure."""
    x, y = luma(a), luma(b)
    mx, my = statistics.fmean(x), statistics.fmean(y)
    sx, sy = statistics.pstdev(x, mx), statistics.pstdev(y, my)
    if sx < 1e-6 or sy < 1e-6:
        return abs(mx - my)
    return sum(abs((p - mx) / sx - (q - my) / sy) for p, q in zip(x, y)) / len(x) * (sx + sy) / 2


def kind(rel):
    name = os.path.basename(rel)
    if rel.startswith('other/samples/'):
        return 'CTS 10-bit (OPPO)'
    if rel.startswith('other/hdr/'):
        return 'HDR copy, ' + name.split('.')[1].upper()
    return name.split('.', 1)[1].removesuffix('.heic')


def yardstick(rel):
    """Magick.NET's reading to hold a phone's reading of the same file to: an HDR copy through #92's BT.2446 A."""
    if rel.startswith('other/hdr/'):
        return magick.get('other/tm-bt2446a/' + os.path.basename(rel).removesuffix('.heic') + '.png')
    return magick.get(rel)


def comparable(k):
    """A camera-shaped PQ or HLG file has no Magick.NET reading to hold a tone-mapped one to: Magick.NET gives code values."""
    return k.startswith('HDR') or not ('pq' in k or 'hlg' in k)


def depth(note):
    m = re.search(r'(\d+)-bit samples back', note)
    return m.group(1) if m else ''


magick = load(m84) | load(m92)
phones = sorted(glob.glob(os.path.join(results, '**', 'm161', 'about.txt'), recursive=True))
bases84 = [r for r in load(m84).values() if r['file'].startswith(('originals/', 'iphone-jpeg/'))]
bases92 = [r for r in load(m92).values() if r['file'].startswith(('originals/', 'iphone-jpeg/'))]
for d in ('cameras', 'hdr'):
    os.makedirs(os.path.join(out, d), exist_ok=True)
shutil.copy(m84, os.path.join(out, 'cameras', 'magick.jsonl'))
shutil.copy(m92, os.path.join(out, 'hdr', 'magick.jsonl'))

say('# Issue #161: 10-bit and wide HEIF on real phones in Firebase Test Lab\n')
say(f'{len(phones)} phones. Routes: **hw** Trovolve\'s reader around the maker\'s hardware HEVC decoder, asked for flexible '
    'YUV; **hw10** the same asked for P010 (10-bit files, where the decoder lists it); **sw** the same around Android\'s '
    'software decoder (ADR 0003\'s); **conv** ImageDecoder the converting way (ADR 0003\'s fallback). PQ and HLG through the '
    'reader routes are tone-mapped on the phone by issue #92\'s BT.2446 A; through conv as Android draws them into sRGB.\n')
say('In each cell: decoded of tried; the median affLuma against Magick.NET\'s reading of the same file (for an HDR copy, '
    'Magick.NET\'s through BT.2446 A; for a camera-shaped PQ or HLG file there is no such reading, Magick.NET taking its '
    'code values, so none is given); the bits a sample the decoder handed back.\n')
for about_path in phones:
    m161 = os.path.dirname(about_path)
    device = next((p for p in about_path.split(os.sep) if re.search(r'-\d+(\.\d+)?-[a-z]{2}.*-(portrait|landscape)$', p)), os.path.basename(os.path.dirname(m161)))
    name = re.sub(r'-[a-z]{2}(_[A-Za-z]+)?-(portrait|landscape)$', '', device)
    about = dict(l.split(' ', 1) if ' ' in l else (l, '') for l in open(about_path, encoding='utf-8').read().splitlines())
    say(f'## {name}: {about.get("manufacturer", "")} {about.get("model", "")}, Android {about.get("release", "")}, {about.get("soc", "")}\n')
    for extra in ('codecs.txt', 'done.txt'):
        p = os.path.join(m161, extra)
        if os.path.exists(p):
            say('```'); say(open(p, encoding='utf-8').read().strip()); say('```\n')
    got = {}
    for route in ROUTES:
        recs = records(os.path.join(m161, route, 'records.tsv'))
        if not recs:
            continue
        got[route] = measure(f'{name}-{route}', recs, os.path.join(m161, route))
        cams = [r for r in got[route].values() if not r['file'].startswith('other/hdr/')]
        hdrs = [r for r in got[route].values() if r['file'].startswith('other/hdr/')]
        with open(os.path.join(out, 'cameras', f'{name}-{route}.jsonl'), 'w', encoding='utf-8') as f:
            f.write(''.join(json.dumps(r) + '\n' for r in cams + bases84))
        with open(os.path.join(out, 'hdr', f'{name}-{route}.jsonl'), 'w', encoding='utf-8') as f:
            f.write(''.join(json.dumps(r) + '\n' for r in hdrs + bases92))
    kinds = list(dict.fromkeys(kind(f) for d in got.values() for f in d))
    say('| Kind | ' + ' | '.join(got) + ' |')
    say('|---|' + '---|' * len(got))
    for k in kinds:
        cells = []
        for route, d in got.items():
            rs = [r for r in d.values() if kind(r['file']) == k]
            ok = [r for r in rs if 'error' not in r]
            affs = [aff(r, y) for r in ok if comparable(k) and (y := yardstick(r['file'])) and 'error' not in y]
            bits = sorted({depth(r['phone']['note']) for r in ok} - {''})
            cells.append(f'{len(ok)}/{len(rs)}' + (f' ({statistics.median(affs):.3f})' if affs else '') + (f' {"/".join(bits)}-bit' if bits else ''))
        say(f'| {k} | ' + ' | '.join(cells) + ' |')
    say('\nWhy files were not decoded, the first of each reason:\n')
    for route, d in got.items():
        seen = collections.OrderedDict()
        for r in d.values():
            if 'error' in r:
                seen.setdefault(re.sub(r'\d+ of \d+', 'N of M', r['error'])[:160], r['file'])
        for why, f in seen.items():
            say(f'- {route}: {why} (first: {f[6:]})')
    say('\nTimes, whole picture decoded and made into sRGB (median / largest ms):\n')
    say('| Route | Kind | n | ms | decoder ms |')
    say('|---|---|---|---|---|')
    for route, d in got.items():
        for k in kinds:
            rs = [r for r in d.values() if kind(r['file']) == k and 'error' not in r]
            if not rs:
                continue
            ms = [r['ms'] for r in rs]
            dm = [int(r['phone']['codec ms']) for r in rs if r['phone']['codec ms'] not in ('', '-1')]
            say(f'| {route} | {k} | {len(rs)} | {statistics.median(ms):.0f} / {max(ms)} | ' + (f'{statistics.median(dm):.0f} / {max(dm)}' if dm else '—') + ' |')
    say('\nWhat each route reported, one line per kind (the first file of the kind):\n')
    for route, d in got.items():
        shown = set()
        for r in d.values():
            k = kind(r['file'])
            if k in shown or 'error' in r:
                continue
            shown.add(k)
            say(f'- {route} {k}: {r["phone"]["coding"]} | {r["phone"]["colour"]} | {r["phone"]["note"]}')
    say()

for name, label in (('cameras', 'Camera-shaped files (StandIn cameras)'), ('hdr', 'HDR copies (StandIn hdr)')):
    text = subprocess.run([tool, name, setdir, os.path.join(out, name)], check=True, capture_output=True, text=True).stdout
    open(os.path.join(out, f'{name}-report.md'), 'w', encoding='utf-8').write(text)
    say(f'# {label}\n')
    say(text)
open(os.path.join(out, 'report.md'), 'w', encoding='utf-8').write('\n'.join(report) + '\n')
print('\n'.join(report))
