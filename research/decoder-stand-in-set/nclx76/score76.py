"""Issue #76: the nclx twins through the converting way on Android 15, 16 and 17, scored. Pure Python.

    python -I score76.py <measures folder>

The folder holds magick.jsonl (Magick.NET's measures of issue #70) and, for each system image, <name>/ with conv.jsonl,
guard.jsonl, perhaps id.jsonl, and try-*.txt (nclx76/measure76.sh), anywhere below.

The yardstick is ADR 0003's rendering of each file, read by Magick.NET (issue #71):
- an original (ICC Display P3) and a twin naming P3 (12/x/6): Magick.NET's reading of the original. libheif decodes
  every twin to the original's very samples (issue #65), so this is Magick.NET given the Display P3 profile before its
  transform, as ADR 0003 has the tests do;
- a 1/13/6 twin: its values as they are, which is Magick.NET's own reading of the twin (it ignores an nclx box).
For each image, way and kind: how many decoded; A, against the original through the same way; B, against the yardstick
(affLuma median / max, the mean level of the three channels); C, against the capture's iPhone JPEG through the same way,
the yardstick's verdict on the pair (Magick.NET on the yardstick file and the JPEG) and how many are over 0.40; and
sharpness against the yardstick. The verdict is PhotoMatcher's as score16.py has it.
"""
import collections, glob, json, math, os, sys

EDGE = 32
KINDS = ['originals', 'nclx/12-1-6', 'nclx/12-13-6', 'nclx/1-13-6']


def load(path):
    out = {}
    if not os.path.exists(path): return out
    for line in open(path, encoding='utf-8'):
        if not line.strip(): continue
        e = json.loads(line)
        if 'error' in e: out[e['file']] = None; continue
        sig = bytes.fromhex(e['sig']); px = len(sig) // 3
        luma = [0.299 * sig[i * 3] + 0.587 * sig[i * 3 + 1] + 0.114 * sig[i * 3 + 2] for i in range(px)]
        mean = [sum(sig[i * 3 + k] for i in range(px)) / px for k in range(3)]
        g = [luma[y * EDGE + x + 1] - luma[y * EDGE + x] for y in range(EDGE) for x in range(EDGE - 1)]
        g += [luma[(y + 1) * EDGE + x] - luma[y * EDGE + x] for y in range(EDGE - 1) for x in range(EDGE)]
        out[e['file']] = dict(w=e['w'], h=e['h'], hash=int(e['hash'], 16), luma=luma, grad=g, mean=mean, lap=e['lap'], ms=e.get('ms'))
    return out


def stats(v):
    m = sum(v) / len(v)
    return m, math.sqrt(sum((t - m) ** 2 for t in v) / len(v))


def norm(x, y):
    mx, sx = stats(x); my, sy = stats(y)
    if sx < 1e-6 or sy < 1e-6: return abs(mx - my)
    return sum(abs((a - mx) / sx - (b - my) / sy) for a, b in zip(x, y)) / len(x) * (sx + sy) / 2


def edited(name): return os.path.basename(name).startswith('IMG_E')


def judge(a, b, na, nb):
    aff = norm(a['luma'], b['luma'])
    if bin(a['hash'] ^ b['hash']).count('1') > 8: return None, aff
    ra, rb = a['w'] / a['h'], b['w'] / b['h']
    if abs(ra - rb) / max(ra, rb) > 0.02: return None, aff
    if norm(a['grad'], b['grad']) > 2.0: return None, aff
    return ('duplicate' if edited(na) == edited(nb) and aff <= 0.5 else 'similar'), aff


def med(v):
    v = sorted(v)
    return v[len(v) // 2] if v else float('nan')


def jpeg_of(name, names):
    n = os.path.basename(name).replace('IMG_E', 'IMG_').rsplit('.', 1)[0]
    if not edited(name) and f'IMG_E{n[4:]}.HEIC' in names: return None
    return f'iphone-jpeg/{n}.JPEG'


def same(a, b): return max(abs(x - y) for x, y in zip(a['mean'], b['mean'])) < 0.05 and norm(a['luma'], b['luma']) < 0.005


def colours(path):
    """kind -> Counter of (header, box, bitmap, guard) from a try file; and how many lines and ok."""
    table = collections.defaultdict(collections.Counter); errors = collections.Counter(); lines = 0
    for line in open(path, encoding='utf-8'):
        parts = [p.strip() for p in line.rstrip('\n').split(' | ')]
        if len(parts) < 5: continue
        lines += 1
        rel = parts[1].replace('/data/local/tmp/set/', '')
        kind = os.path.dirname(rel)
        if not parts[4].startswith('ok '):
            errors[kind] += 1; continue
        header = parts[2][len('header '):]; box = parts[3][len('box '):]
        bitmap = ' '.join(parts[4].split()[3:-2]); guard = parts[5][len('guard '):] if len(parts) > 5 else '?'
        table[kind][(header, box, bitmap, guard)] += 1
    return table, errors, lines


def main(root):
    yard = load(os.path.join(root, 'magick.jsonl'))
    names = sorted(os.path.basename(f) for f in yard if f.startswith('originals/') and f.endswith('.HEIC'))
    print(f'# Issue #76: the nclx twins through the converting way, scored\n\n{len(names)} HEIC, {3 * len(names)} twins. '
          'The yardstick is ADR 0003\'s rendering read by Magick.NET: the original for originals and P3 twins, the twin '
          'as its values for 1/13/6 (measures-70\'s magick.jsonl).\n')
    images = sorted({os.path.basename(os.path.dirname(p)) for p in glob.glob(os.path.join(root, '**', 'conv.jsonl'), recursive=True)})
    for image in images:
        folder = os.path.dirname(next(p for p in glob.glob(os.path.join(root, '**', image, 'conv.jsonl'), recursive=True)))
        about = open(os.path.join(folder, 'about.txt'), encoding='utf-8').read().splitlines()
        print(f'## {image}\n\n- {about[0]}; {about[1].split()[-1]}')
        for t in sorted(glob.glob(os.path.join(folder, 'try-*.txt'))):
            if t.endswith('try-summary.txt'): continue
            table, errors, lines = colours(t)
            ok = sum(sum(c.values()) for c in table.values())
            print(f'\n### {os.path.basename(t)[:-4]}: {ok} of {lines} decoded\n')
            print('| kind | header | colour box | bitmap (config, space, gain map) | guard converts | files |\n|---|---|---|---|---|---|')
            for kind in KINDS:
                for (h, b, bm, g), n in sorted(table[kind].items()):
                    print(f'| {kind} | {h} | {b} | {bm} | {g} | {n} |')
                if errors[kind]: print(f'| {kind} | | | failed | | {errors[kind]} |')
        ways = {w: load(os.path.join(folder, f'{w}.jsonl')) for w in ('conv', 'guard', 'id')}
        print('\n| way | kind | decoded | A: twin vs original, same way (as the original / aff med / max) | B: vs yardstick aff med / max | B: mean level vs yardstick (min to max) | C: vs iPhone JPEG, yardstick\'s verdict / over 0.40 / aff med / max | sharpness vs yardstick |\n|---|---|---|---|---|---|---|---|')
        for way in ('conv', 'guard', 'id'):
            d = ways[way]
            if not d: continue
            base = ways['id'] if way == 'id' else ways['conv']  # originals and JPEGs: guard leaves them as conv has them
            for kind in KINDS:
                files = [f'{kind}/{n}' for n in names]
                got = [f for f in files if d.get(f)]
                if not any(f in d for f in files): continue
                if not got:
                    print(f'| {way} | {kind} | 0 of {len(files)} | | | | | |'); continue
                ref = {f: (yard.get(f) if kind == 'nclx/1-13-6' else yard.get('originals/' + os.path.basename(f))) for f in got}
                if kind == 'originals':
                    a = '—'
                else:
                    pairs = [(d[f], base.get('originals/' + os.path.basename(f))) for f in got]
                    pairs = [(x, y) for x, y in pairs if y]
                    affs = [norm(x['luma'], y['luma']) for x, y in pairs]
                    a = f"{sum(same(x, y) for x, y in pairs)} of {len(pairs)} / {med(affs):.3f} / {max(affs):.3f}" if pairs else 'no originals'
                bs = [norm(d[f]['luma'], ref[f]['luma']) for f in got]
                lv = sorted(sum(d[f]['mean'][k] - ref[f]['mean'][k] for k in range(3)) / 3 for f in got)
                agree = over = 0; affj = []
                for f in got:
                    n = os.path.basename(f); j = jpeg_of(n, set(names))
                    if not j or not base.get(j) or not yard.get(j): continue
                    want, _ = judge(ref[f], yard[j], n, j)
                    kind_, aff = judge(d[f], base[j], n, j)
                    agree += kind_ == want; over += aff > 0.40; affj.append(aff)
                lap = sorted(d[f]['lap'] / ref[f]['lap'] for f in got)
                c = f'{agree} of {len(affj)} / {over} / {med(affj):.3f} / {max(affj):.3f}' if affj else '—'
                print(f'| {way} | {kind} | {len(got)} of {len(files)} | {a} | {med(bs):.3f} / {max(bs):.3f} | {lv[0]:+.2f} to {lv[-1]:+.2f} | {c} | {lap[0]:.3f}–{lap[-1]:.3f} |')
        print()


if __name__ == '__main__':
    main(sys.argv[1])
