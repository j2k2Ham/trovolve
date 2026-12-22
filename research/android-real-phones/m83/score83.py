"""Issue #83: what real phones in Test Lab did with the stand-in set (Measure83), measured with Trovolve's own code and
scored as the emulator's runs were.

    python3 -I score83.py <StandIn> <set> <yardstick folder> <emulator folder> <results> <score76.py> <unwork.py> <out>

<set> is the pack (pack.sh) with nclx/ made by make_nclx.py; <yardstick folder> holds magick.jsonl (StandIn's Magick.NET
over originals, iphone-jpeg, made and nclx) and magick-big.jsonl (the 48-megapixel HEIC, as made/IMG_3043.48mp.heic);
<emulator folder> holds measures-73/ and measures-76/ from the pre-release; <results> is what Test Lab brought back.

For each phone (every m83/ found under <results>):
  - each picture the phone reduced is measured by StandIn (Trovolve's signature, perceptual hash and sharpness), its
    whole size and time put back from the phone's records: route (ADR 0003's route over the 179 pictures), reader
    (route with the twins), fallback conv and guard, big;
  - the 179 through ADR 0003's route against Magick.NET: StandIn score, STANDIN_REF=magick, STANDIN_SAME=0.40;
  - the twins through the reader and through the fallback: score76.py;
  - each picture against the emulator's measures of the same file the same way, byte for byte;
  - times, memory, the decoders, the tiles and the colour spaces the maker's ImageDecoder reports.
Writes <out>/report.md with all of it, and the measures beside it.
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

tool, setdir, yard, emu, results, score76, unwork, out = sys.argv[1:9]
setdir, out = os.path.abspath(setdir), os.path.abspath(out)
os.makedirs(out, exist_ok=True)
links = os.path.join(out, 'links')
report = []


def say(s=''):
    report.append(s)


def records(path):
    if not os.path.exists(path):
        return []
    with open(path, encoding='utf-8') as f:
        head = f.readline().rstrip('\n').split('\t')
        return [dict(zip(head, line.rstrip('\n').split('\t'))) for line in f if line.strip()]


def load(path):
    if not os.path.exists(path):
        return {}
    return {r['file']: r for r in (json.loads(l) for l in open(path, encoding='utf-8') if l.strip())}


def measure(name, pairs, jsonl, recs):
    """pairs: (rel in StandIn's folders, the set file, the phone's .work.gz); recs: rel -> the phone's record."""
    # Only what the phone reached: a picture it never started (out of time) is not measured, nor counted.
    pairs = [x for x in pairs if x[0] in recs or os.path.exists(x[2])]
    root = os.path.join(links, name)
    shutil.rmtree(root, ignore_errors=True)
    s, w = os.path.join(root, 'set'), os.path.join(root, 'work')
    for rel, file, work in pairs:
        for base, target, suffix in ((s, file, ''), (w, work, '.work.gz')):
            p = os.path.join(base, rel + suffix)
            os.makedirs(os.path.dirname(p), exist_ok=True)
            if os.path.exists(target):
                os.symlink(os.path.abspath(target), p)
    command = f'python3 -I {unwork} "{w}/{{rel}}.work.gz" "{{out}}"'
    subprocess.run([tool, 'measure', name, s, jsonl, command], check=True, stdout=subprocess.DEVNULL)
    lines = []
    for line in open(jsonl, encoding='utf-8'):
        r = json.loads(line)
        rec = recs.get(r['file'])
        if rec:
            if rec['status'] == 'ok' and 'error' not in r:
                r['w'], r['h'] = int(rec['w']), int(rec['h'])
            elif rec['status'] != 'ok':
                r = {k: r[k] for k in ('file', 'sha256', 'fmt') if k in r} | {'error': rec['status']}
            r['ms'] = int(rec['ms'])
            r['phone'] = {k: rec[k] for k in ('codec', 'codec ms', 'reduce ms', 'header', 'bitmap', 'guard', 'peak MB', 'base MB')}
        lines.append(json.dumps(r))
    open(jsonl, 'w', encoding='utf-8').write('\n'.join(lines) + '\n')
    return load(jsonl)


def same(a, b):
    return a and b and 'error' not in a and 'error' not in b and a['sig'] == b['sig'] and a['hash'] == b['hash'] and a['lap'] == b['lap']


def identical(name, phone, emulator, files):
    reached = [f for f in files if f in phone]
    got = [f for f in reached if f in emulator]
    n = sum(1 for f in got if same(phone[f], emulator[f]))
    differ = [f for f in got if not same(phone[f], emulator[f])]
    say(f'- {name}: {n} of {len(got)} the same signature, hash and sharpness' + (f' ({len(files) - len(reached)} not reached)' if len(reached) < len(files) else '') + (f'; differ: {", ".join(differ[:8])}{" …" if len(differ) > 8 else ""}' if differ else ''))


def med(v):
    v = sorted(v)
    return v[len(v) // 2] if v else None


def table_times(recs, label):
    groups = collections.defaultdict(list)
    for r in recs:
        if r['status'] != 'ok':
            continue
        kind = 'HEIC' if r['file'].upper().endswith('.HEIC') else os.path.splitext(r['file'])[1].upper().lstrip('.')
        groups[kind].append(r)
    for kind, rs in sorted(groups.items()):
        ms = [int(r['ms']) for r in rs]
        codec = [int(r['codec ms']) for r in rs if int(r['codec ms']) >= 0]
        red = [int(r['reduce ms']) for r in rs if int(r['reduce ms']) >= 0]
        peak = [int(r['peak MB']) for r in rs if int(r['peak MB']) >= 0]
        grow = [int(r['peak MB']) - int(r['base MB']) for r in rs if int(r['peak MB']) >= 0]
        say(f'| {label} | {kind} | {len(rs)} | {med(ms)} / {max(ms)} | {(str(med(codec)) + " / " + str(max(codec))) if codec else "—"} | '
            f'{(str(med(red)) + " / " + str(max(red))) if red else "—"} | {(str(max(peak)) + " / +" + str(max(grow))) if peak else "—"} |')


phones = sorted(glob.glob(os.path.join(results, '**', 'm83', 'about.txt'), recursive=True))
magick = load(os.path.join(yard, 'magick.jsonl'))
emu73 = load(os.path.join(emu, 'measures-73', 'api30-34', 'android-api34-mc.jsonl'))
emu76 = {w: load(next(iter(glob.glob(os.path.join(emu, 'measures-76', '**', 'api35-google_apis-x86_64', f'{w}.jsonl'), recursive=True)), ''))
         for w in ('conv', 'guard')}
route_files = [l.strip() for l in open(os.path.join(setdir, 'route.txt'), encoding='utf-8') if l.strip()]
twins = sorted(os.path.relpath(p, setdir).replace(os.sep, '/') for p in glob.glob(os.path.join(setdir, 'nclx', '*', '*.HEIC')))
heic_originals = [f for f in route_files if f.startswith('originals/') and f.upper().endswith('.HEIC')]

s179 = os.path.join(out, 's179'); os.makedirs(s179, exist_ok=True)
shutil.copy(os.path.join(yard, 'magick.jsonl'), os.path.join(s179, 'magick.jsonl'))
n76 = os.path.join(out, 'n76'); os.makedirs(n76, exist_ok=True)
shutil.copy(os.path.join(yard, 'magick.jsonl'), os.path.join(n76, 'magick.jsonl'))

say('# Issue #83: the stand-in set on real phones in Firebase Test Lab\n')
say(f'{len(phones)} phones. Each phone decoded the pictures with the emulator\'s own probes and reduced them to 512 as Trovolve '
    'does (Measure83); Trovolve\'s measures were taken from that here with Trovolve\'s code at the commit the emulator\'s runs used.\n')
names = []
for about_path in phones:
    m83 = os.path.dirname(about_path)
    device = next((p for p in about_path.split(os.sep) if re.search(r'-\d+(\.\d+)?-[a-z]{2}.*-(portrait|landscape)$', p)), os.path.basename(os.path.dirname(m83)))
    name = re.sub(r'-[a-z]{2}(_[A-Za-z]+)?-(portrait|landscape)    names.append(name)
    about = dict(l.split(' ', 1) if ' ' in l else (l, '') for l in open(about_path, encoding='utf-8').read().splitlines())
    say(f'## {name}: {about.get("manufacturer", "")} {about.get("model", "")}, Android {about.get("release", "")}\n')
    say('```')
    say(open(about_path, encoding='utf-8').read().strip())
    say('```\n')
    log = os.path.join(m83, 'log.txt')
    if os.path.exists(log):
        say('What the phone said as it went:\n\n```')
        say(open(log, encoding='utf-8').read().strip())
        say('```\n')
    for f in ('codecs.txt', 'tiles.txt'):
        p = os.path.join(m83, f)
        if os.path.exists(p):
            say(f'`{f}`:\n\n```')
            say(open(p, encoding='utf-8').read().strip())
            say('```\n')

    route = {r['file']: r for r in records(os.path.join(m83, 'route', 'records.tsv'))}
    twin_recs = {r['file']: r for r in records(os.path.join(m83, 'twins', 'records.tsv'))}
    fb = records(os.path.join(m83, 'fallback', 'records.tsv'))
    conv = {r['file'][len('conv:'):]: r for r in fb if r['file'].startswith('conv:')}
    guard = {r['file'][len('guard:'):]: r for r in fb if r['file'].startswith('guard:')}
    big = records(os.path.join(m83, 'big', 'records.tsv'))
    hardware = records(os.path.join(m83, 'hardware', 'records.tsv'))

    def work(part, rel):
        return os.path.join(m83, part, rel + '.work.gz')

    pr = measure(f'{name}-route', [(f, os.path.join(setdir, f), work('route', f)) for f in route_files], os.path.join(s179, f'{name}.jsonl'), route)
    reader_dir = os.path.join(n76, f'{name}-reader'); os.makedirs(reader_dir, exist_ok=True)
    pn = measure(f'{name}-reader', [(f, os.path.join(setdir, f), work('route', f)) for f in route_files if not f.startswith('made/')]
                 + [(f, os.path.join(setdir, f), work('twins', f)) for f in twins], os.path.join(reader_dir, 'conv.jsonl'), route | twin_recs)
    fb_dir = os.path.join(n76, f'{name}-fallback'); os.makedirs(fb_dir, exist_ok=True)
    pc = measure(f'{name}-conv', [(f, os.path.join(setdir, f), work('fallback/conv', f)) for f in heic_originals + twins], os.path.join(fb_dir, 'conv.jsonl'), conv)
    # The iPhone JPEGs through the converting way are the route's (score76's C pairs each HEIC with its JPEG the same way).
    with open(os.path.join(fb_dir, 'conv.jsonl'), 'a', encoding='utf-8') as f:
        for rel, r in pr.items():
            if rel.startswith('iphone-jpeg/'):
                f.write(json.dumps(r) + '\n')
    pg = measure(f'{name}-guard', [(f, os.path.join(setdir, f), work('fallback/guard', f)) for f in twins if f.startswith('nclx/12-')], os.path.join(fb_dir, 'guard.jsonl'), guard)
    for d in (reader_dir, fb_dir):
        open(os.path.join(d, 'about.txt'), 'w', encoding='utf-8').write(f'release {about.get("release", "")}\nfingerprint {about.get("fingerprint", "")}\n')
    pb = {}
    if big:
        rel = big[0]['file']
        pb = measure(f'{name}-big', [('made/IMG_3043.48mp.heic', os.path.join(setdir, rel), work('big', rel))], os.path.join(out, f'{name}-big.jsonl'),
                     {'made/IMG_3043.48mp.heic': big[0]})

    say('### The same file the same way as on GitHub\'s emulator\n')
    identical('reader, HEIC originals, against the emulator\'s reader (API 34, issue #73)', pr, emu73, heic_originals)
    identical('converting way, the other pictures in originals/ and iphone-jpeg/, against the emulator\'s (API 35, issue #76)', pr, emu76['conv'],
              [f for f in route_files if f not in heic_originals and not f.startswith('made/')])
    identical('fallback, HEIC originals and twins, against the emulator\'s converting way (API 35, issue #76)', pc, emu76['conv'], heic_originals + twins)
    identical('fallback with the guard, P3 twins, against the emulator\'s (API 35, issue #76)', pg, emu76['guard'], [t for t in twins if t.startswith('nclx/12-')])
    say()

    say('### Time and memory, one picture at a time\n')
    say('Decoded whole (ms, median / max), of which the HEVC decoder (ms), then reduced to 512 (ms); the process\'s resident '
        'memory at its peak while the picture was decoded and reduced (MB), and the most it grew over what it was before.\n')
    say('| part | kind | pictures | decoded ms | HEVC decoder ms | reduced ms | peak MB / growth |\n|---|---|---|---|---|---|---|')
    table_times(list(route.values()), 'route')
    table_times(list(twin_recs.values()), 'twins (colour only)')
    table_times(list(conv.values()), 'fallback')
    table_times(hardware, 'hardware decoder')
    say()
    for r in big:
        say(f'- {r["file"]}: {r["status"]}, {r["w"]} x {r["h"]}, {r["ms"]} ms decoded ({r["codec ms"]} ms in {r["codec"]}), '
            f'peak {r["peak MB"]} MB (from {r["base MB"]} MB)')
    if pb:
        b = pb.get('made/IMG_3043.48mp.heic')
        y = load(os.path.join(yard, 'magick-big.jsonl')).get('made/IMG_3043.48mp.heic')
        if b and y and 'error' not in b and 'error' not in y:
            say(f'- the 48-megapixel HEIC through the reader against Magick.NET: the same signature {b["sig"] == y["sig"]}, '
                f'perceptual hash {bin(int(b["hash"], 16) ^ int(y["hash"], 16)).count("1")} bits apart, sharpness ratio {b["lap"] / y["lap"]:.3f}')
    errors = [r for part in (route.values(), twin_recs.values(), fb, big, hardware) for r in part if r['status'] != 'ok']
    say(f'\n{len(errors)} records with an error' + (':' if errors else '.'))
    for r in errors[:30]:
        say(f'- {r["file"]}: {r["status"]}')
    say('\n### The maker\'s hardware HEVC decoder against the software one, on the HEIC originals\n')
    notes = collections.Counter(r['note'] if r['status'] == 'ok' else r['status'] for r in hardware)
    for note, n in notes.most_common():
        say(f'- {n}: {note}')
    say('\n### The colour space the maker\'s ImageDecoder reports (the fallback, issue #76\'s converting way)\n')
    say('| kind | header | bitmap | colour box | the guard converts | files |\n|---|---|---|---|---|---|')
    cs = collections.Counter()
    for rel, r in conv.items():
        kind = os.path.dirname(rel)
        cs[(kind, r['header'], r['bitmap'], r['colour'], r['guard']) if r['status'] == 'ok' else (kind, 'failed', r['status'][:60], '', '')] += 1
    for (kind, h, b, c, g), n in sorted(cs.items()):
        say(f'| {kind} | {h} | {b} | {c} | {g} | {n} |')
    jp = collections.Counter((r['header'], r['bitmap']) for rel, r in route.items() if rel.startswith('iphone-jpeg/') and r['status'] == 'ok')
    say('\niPhone JPEGs (Display P3) through the converting way: ' + '; '.join(f'header {h}, bitmap {b}: {n}' for (h, b), n in jp.items()))
    say()

say('## The 179 pictures through ADR 0003\'s route, against Magick.NET (StandIn score)\n')
env = dict(os.environ, STANDIN_REF='magick', STANDIN_SAME='0.40')
s179set = os.path.join(links, 'set179')
for f in route_files:
    p = os.path.join(s179set, f); os.makedirs(os.path.dirname(p), exist_ok=True)
    if not os.path.exists(p):
        os.symlink(os.path.join(setdir, f), p)
say('```')
say(subprocess.run([tool, 'score', s179set, s179], env=env, check=True, capture_output=True, text=True).stdout.strip())
say('```\n')
say('## The nclx twins, through the reader and through the fallback (score76.py)\n')
say(subprocess.run([sys.executable, '-I', score76, n76], check=True, capture_output=True, text=True).stdout.strip())
open(os.path.join(out, 'report.md'), 'w', encoding='utf-8').write('\n'.join(report) + '\n')
shutil.rmtree(links, ignore_errors=True)
print('\n'.join(report))
, '', device)
    # One phone in two runs (a slow phone run again with fewer parts): each run its own name.
    if sum(1 for p in phones if f'{os.sep}{device}{os.sep}' in p) > 1:
        name += '-run' + next((x.split('-')[0] for x in about_path.split(os.sep) if re.fullmatch(r'\d+-\d+', x)), str(len(names)))
    names.append(name)
    about = dict(l.split(' ', 1) if ' ' in l else (l, '') for l in open(about_path, encoding='utf-8').read().splitlines())
    say(f'## {name}: {about.get("manufacturer", "")} {about.get("model", "")}, Android {about.get("release", "")}\n')
    say('```')
    say(open(about_path, encoding='utf-8').read().strip())
    say('```\n')
    log = os.path.join(m83, 'log.txt')
    if os.path.exists(log):
        say('What the phone said as it went:\n\n```')
        say(open(log, encoding='utf-8').read().strip())
        say('```\n')
    for f in ('codecs.txt', 'tiles.txt'):
        p = os.path.join(m83, f)
        if os.path.exists(p):
            say(f'`{f}`:\n\n```')
            say(open(p, encoding='utf-8').read().strip())
            say('```\n')

    route = {r['file']: r for r in records(os.path.join(m83, 'route', 'records.tsv'))}
    twin_recs = {r['file']: r for r in records(os.path.join(m83, 'twins', 'records.tsv'))}
    fb = records(os.path.join(m83, 'fallback', 'records.tsv'))
    conv = {r['file'][len('conv:'):]: r for r in fb if r['file'].startswith('conv:')}
    guard = {r['file'][len('guard:'):]: r for r in fb if r['file'].startswith('guard:')}
    big = records(os.path.join(m83, 'big', 'records.tsv'))
    hardware = records(os.path.join(m83, 'hardware', 'records.tsv'))

    def work(part, rel):
        return os.path.join(m83, part, rel + '.work.gz')

    pr = measure(f'{name}-route', [(f, os.path.join(setdir, f), work('route', f)) for f in route_files], os.path.join(s179, f'{name}.jsonl'), route)
    reader_dir = os.path.join(n76, f'{name}-reader'); os.makedirs(reader_dir, exist_ok=True)
    pn = measure(f'{name}-reader', [(f, os.path.join(setdir, f), work('route', f)) for f in route_files if not f.startswith('made/')]
                 + [(f, os.path.join(setdir, f), work('twins', f)) for f in twins], os.path.join(reader_dir, 'conv.jsonl'), route | twin_recs)
    fb_dir = os.path.join(n76, f'{name}-fallback'); os.makedirs(fb_dir, exist_ok=True)
    pc = measure(f'{name}-conv', [(f, os.path.join(setdir, f), work('fallback/conv', f)) for f in heic_originals + twins], os.path.join(fb_dir, 'conv.jsonl'), conv)
    # The iPhone JPEGs through the converting way are the route's (score76's C pairs each HEIC with its JPEG the same way).
    with open(os.path.join(fb_dir, 'conv.jsonl'), 'a', encoding='utf-8') as f:
        for rel, r in pr.items():
            if rel.startswith('iphone-jpeg/'):
                f.write(json.dumps(r) + '\n')
    pg = measure(f'{name}-guard', [(f, os.path.join(setdir, f), work('fallback/guard', f)) for f in twins if f.startswith('nclx/12-')], os.path.join(fb_dir, 'guard.jsonl'), guard)
    for d in (reader_dir, fb_dir):
        open(os.path.join(d, 'about.txt'), 'w', encoding='utf-8').write(f'release {about.get("release", "")}\nfingerprint {about.get("fingerprint", "")}\n')
    pb = {}
    if big:
        rel = big[0]['file']
        pb = measure(f'{name}-big', [('made/IMG_3043.48mp.heic', os.path.join(setdir, rel), work('big', rel))], os.path.join(out, f'{name}-big.jsonl'),
                     {'made/IMG_3043.48mp.heic': big[0]})

    say('### The same file the same way as on GitHub\'s emulator\n')
    identical('reader, HEIC originals, against the emulator\'s reader (API 34, issue #73)', pr, emu73, heic_originals)
    identical('converting way, the other pictures in originals/ and iphone-jpeg/, against the emulator\'s (API 35, issue #76)', pr, emu76['conv'],
              [f for f in route_files if f not in heic_originals and not f.startswith('made/')])
    identical('fallback, HEIC originals and twins, against the emulator\'s converting way (API 35, issue #76)', pc, emu76['conv'], heic_originals + twins)
    identical('fallback with the guard, P3 twins, against the emulator\'s (API 35, issue #76)', pg, emu76['guard'], [t for t in twins if t.startswith('nclx/12-')])
    say()

    say('### Time and memory, one picture at a time\n')
    say('Decoded whole (ms, median / max), of which the HEVC decoder (ms), then reduced to 512 (ms); the process\'s resident '
        'memory at its peak while the picture was decoded and reduced (MB), and the most it grew over what it was before.\n')
    say('| part | kind | pictures | decoded ms | HEVC decoder ms | reduced ms | peak MB / growth |\n|---|---|---|---|---|---|---|')
    table_times(list(route.values()), 'route')
    table_times(list(twin_recs.values()), 'twins (colour only)')
    table_times(list(conv.values()), 'fallback')
    table_times(hardware, 'hardware decoder')
    say()
    for r in big:
        say(f'- {r["file"]}: {r["status"]}, {r["w"]} x {r["h"]}, {r["ms"]} ms decoded ({r["codec ms"]} ms in {r["codec"]}), '
            f'peak {r["peak MB"]} MB (from {r["base MB"]} MB)')
    if pb:
        b = pb.get('made/IMG_3043.48mp.heic')
        y = load(os.path.join(yard, 'magick-big.jsonl')).get('made/IMG_3043.48mp.heic')
        if b and y and 'error' not in b and 'error' not in y:
            say(f'- the 48-megapixel HEIC through the reader against Magick.NET: the same signature {b["sig"] == y["sig"]}, '
                f'perceptual hash {bin(int(b["hash"], 16) ^ int(y["hash"], 16)).count("1")} bits apart, sharpness ratio {b["lap"] / y["lap"]:.3f}')
    errors = [r for part in (route.values(), twin_recs.values(), fb, big, hardware) for r in part if r['status'] != 'ok']
    say(f'\n{len(errors)} records with an error' + (':' if errors else '.'))
    for r in errors[:30]:
        say(f'- {r["file"]}: {r["status"]}')
    say('\n### The maker\'s hardware HEVC decoder against the software one, on the HEIC originals\n')
    notes = collections.Counter(r['note'] if r['status'] == 'ok' else r['status'] for r in hardware)
    for note, n in notes.most_common():
        say(f'- {n}: {note}')
    say('\n### The colour space the maker\'s ImageDecoder reports (the fallback, issue #76\'s converting way)\n')
    say('| kind | header | bitmap | colour box | the guard converts | files |\n|---|---|---|---|---|---|')
    cs = collections.Counter()
    for rel, r in conv.items():
        kind = os.path.dirname(rel)
        cs[(kind, r['header'], r['bitmap'], r['colour'], r['guard']) if r['status'] == 'ok' else (kind, 'failed', r['status'][:60], '', '')] += 1
    for (kind, h, b, c, g), n in sorted(cs.items()):
        say(f'| {kind} | {h} | {b} | {c} | {g} | {n} |')
    jp = collections.Counter((r['header'], r['bitmap']) for rel, r in route.items() if rel.startswith('iphone-jpeg/') and r['status'] == 'ok')
    say('\niPhone JPEGs (Display P3) through the converting way: ' + '; '.join(f'header {h}, bitmap {b}: {n}' for (h, b), n in jp.items()))
    say()

say('## The 179 pictures through ADR 0003\'s route, against Magick.NET (StandIn score)\n')
env = dict(os.environ, STANDIN_REF='magick', STANDIN_SAME='0.40')
s179set = os.path.join(links, 'set179')
for f in route_files:
    p = os.path.join(s179set, f); os.makedirs(os.path.dirname(p), exist_ok=True)
    if not os.path.exists(p):
        os.symlink(os.path.join(setdir, f), p)
say('```')
say(subprocess.run([tool, 'score', s179set, s179], env=env, check=True, capture_output=True, text=True).stdout.strip())
say('```\n')
say('## The nclx twins, through the reader and through the fallback (score76.py)\n')
say(subprocess.run([sys.executable, '-I', score76, n76], check=True, capture_output=True, text=True).stdout.strip())
open(os.path.join(out, 'report.md'), 'w', encoding='utf-8').write('\n'.join(report) + '\n')
shutil.rmtree(links, ignore_errors=True)
print('\n'.join(report))
