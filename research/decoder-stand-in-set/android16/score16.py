"""Issue #74: the measures of research-android16-gainmap.yml scored against Magick.NET's (issue #70).

    python -I score16.py <measures folder>

The folder holds magick.jsonl (Magick.NET's originals, issue #70), magick/<variant>.jsonl (Magick.NET's stripped copies)
and, for each system image, <name>/<set>__<way>.jsonl with its try-*.txt, methods.txt and about.txt, anywhere below.
For each image and way: how many HEIC decoded; affLuma against Magick.NET's original (median, max); the mean level
against it (R, G, B, medians); sharpness against it; and against the capture's iPhone JPEG through the same image,
whether Magick.NET's verdict holds and how many pairs are over 0.40 (ADR 0003's bar). The verdict is PhotoMatcher's as
the stand-in tool has it: pHash within 8 bits, aspect within 2%, gradNorm within 2.0, then the same picture when affLuma
is within 0.5 and neither or both are edited renders (both files carry the capture time to the millisecond).
"""
import glob, json, math, os, re, statistics, sys

EDGE = 32


def load(path):
    out = {}
    for line in open(path, encoding='utf-8'):
        if not line.strip(): continue
        e = json.loads(line)
        if 'error' in e: out[e['file']] = None; continue
        sig = bytes.fromhex(e['sig']); px = len(sig) // 3
        luma = [0.299 * sig[i * 3] + 0.587 * sig[i * 3 + 1] + 0.114 * sig[i * 3 + 2] for i in range(px)]
        mean = [sum(sig[i * 3 + k] for i in range(px)) / px for k in range(3)]
        g = [luma[y * EDGE + x + 1] - luma[y * EDGE + x] for y in range(EDGE) for x in range(EDGE - 1)]
        g += [luma[(y + 1) * EDGE + x] - luma[y * EDGE + x] for y in range(EDGE - 1) for x in range(EDGE)]
        out[e['file']] = dict(w=e['w'], h=e['h'], hash=int(e['hash'], 16), luma=luma, grad=g, mean=mean, lap=e['lap'])
    return out


def stats(v):
    m = sum(v) / len(v)
    return m, math.sqrt(sum((t - m) ** 2 for t in v) / len(v))


def norm(x, y):
    mx, sx = stats(x); my, sy = stats(y)
    if sx < 1e-6 or sy < 1e-6: return abs(mx - my)
    return sum(abs((a - mx) / sx - (b - my) / sy) for a, b in zip(x, y)) / len(x) * (sx + sy) / 2


def edited(name):
    return os.path.basename(name).startswith('IMG_E')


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


def jpeg_of(name, heic):
    n = os.path.basename(name).replace('IMG_E', 'IMG_').rsplit('.', 1)[0]
    if not edited(name) and f'originals/IMG_E{n[4:]}.HEIC' in heic: return None
    return f'iphone-jpeg/{n}.JPEG'


def main(root):
    yard = load(os.path.join(root, 'magick.jsonl'))
    heic = sorted(f for f in yard if f.startswith('originals/') and f.endswith('.HEIC'))
    print(f'# Issue #74: Android 16 and gain maps, scored\n\n{len(heic)} HEIC originals; the yardstick is Magick.NET\'s reading of each original (issue #70).\n')

    print('## Magick.NET on the stripped copies\n')
    for path in sorted(glob.glob(os.path.join(root, '**', 'magick', '*.jsonl'), recursive=True)):
        d = load(path)
        same = sum(1 for f in heic if d.get(f) and yard[f] and norm(d[f]['luma'], yard[f]['luma']) < 1e-9 and d[f]['mean'] == yard[f]['mean'])
        print(f'- {os.path.basename(path)[:-6]}: {sum(1 for f in heic if d.get(f))} of {len(heic)} decoded, {same} read exactly as the original.')
    print()

    images = sorted({os.path.basename(os.path.dirname(p)) for p in glob.glob(os.path.join(root, '**', 'try-summary.txt'), recursive=True)})
    for image in images:
        folder = next(os.path.dirname(p) for p in glob.glob(os.path.join(root, '**', image, 'try-summary.txt'), recursive=True))
        print(f'## {image}\n')
        about = open(os.path.join(folder, 'about.txt'), encoding='utf-8').read().splitlines()
        print('- ' + about[0] + '; ' + about[1].split()[-1])
        meth = open(os.path.join(folder, 'methods.txt'), encoding='utf-8').read().strip().splitlines() if os.path.exists(os.path.join(folder, 'methods.txt')) else []
        print(f'- Gain-map members: {len(meth)}' + (' (' + '; '.join(re.sub(r'\s+', ' ', m) for m in meth) + ')' if meth else ''))
        print('\n| decoded | of | first error |\n|---|---|---|')
        for t in sorted(glob.glob(os.path.join(folder, 'try-*.txt'))):
            if t.endswith('try-summary.txt'): continue
            lines = [l for l in open(t, encoding='utf-8').read().splitlines() if ' | ' in l]
            ok = [l for l in lines if '| ok ' in l]
            errs = sorted({l.split(' | ', 2)[2] for l in lines if '| ok ' not in l})
            gm = sum(1 for l in ok if 'gainmap true' in l)
            spaces = sorted({l.split('| ok ', 1)[1].split()[2] for l in ok})
            label = os.path.basename(t)[4:-4]
            print(f'| {label}: {len(ok)}{f", {gm} with a gain map" if gm else ""}{", " + "/".join(spaces) if spaces else ""} | {len(lines)} | {errs[0][:90] + (f" (+{len(errs) - 1} other)" if len(errs) > 1 else "") if errs else ""} |')
        print()
        jpegs = load(os.path.join(folder, 'orig__id.jsonl')) if os.path.exists(os.path.join(folder, 'orig__id.jsonl')) else {}
        print('| set, way | HEIC decoded | affLuma vs Magick.NET med / max | mean R, G, B vs Magick.NET | sharpness ratio | vs iPhone JPEG: verdict / over 0.40 / aff med |\n|---|---|---|---|---|---|')
        for path in sorted(glob.glob(os.path.join(folder, '*__*.jsonl'))):
            d = load(path)
            got = [f for f in heic if d.get(f) and yard.get(f)]
            if not got:
                print(f'| {os.path.basename(path)[:-6]} | 0 | | | | |'); continue
            aff = [norm(d[f]['luma'], yard[f]['luma']) for f in got]
            shift = [[d[f]['mean'][k] - yard[f]['mean'][k] for f in got] for k in range(3)]
            lap = sorted(d[f]['lap'] / yard[f]['lap'] for f in got)
            agree = over = n = 0; affj = []
            for f in got:
                j = jpeg_of(f, heic)
                if not j or not jpegs.get(j) or not yard.get(j): continue
                n += 1
                want, _ = judge(yard[f], yard[j], f, j)
                kind, a = judge(d[f], jpegs[j], f, j)
                agree += kind == want; over += a > 0.40; affj.append(a)
            print(f'| {os.path.basename(path)[:-6]} | {len(got)} | {med(aff):.3f} / {max(aff):.3f} | {med(shift[0]):+.2f}, {med(shift[1]):+.2f}, {med(shift[2]):+.2f} | {lap[0]:.3f}–{lap[-1]:.3f} | {agree} of {n} / {over} / {med(affj):.3f} |')
        print()


if __name__ == '__main__':
    main(sys.argv[1])
