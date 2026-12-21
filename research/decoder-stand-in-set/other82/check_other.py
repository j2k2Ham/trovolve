# Checks an unpacked copy of issue #82's copies (other/profiles, other/formats): every file is the one OTHER-SHA256SUMS
# names, nothing extra, and no file carries a location, by check_set.py's markers.
# Usage: python -I check_other.py <folder holding other/>
import hashlib
import os
import re
import sys

root = sys.argv[1]
expected = dict(reversed(l.rstrip('\r\n').split('  ', 1)) for l in open(os.path.join(root, 'other', 'OTHER-SHA256SUMS'), encoding='ascii'))
found = {}
for folder in ('other/profiles', 'other/formats'):
    for name in sorted(os.listdir(os.path.join(root, folder))):
        found[f'{folder}/{name}'] = open(os.path.join(root, folder, name), 'rb').read()
problems = [f'missing {n}' for n in expected if n not in found]
problems += [f'not in OTHER-SHA256SUMS {n}' for n in found if n not in expected]
problems += [f'changed {n}' for n, b in found.items() if n in expected and hashlib.sha256(b).hexdigest() != expected[n]]
markers = [b'GPSLatitude', b'GPSLongitude', b'exif:GPS', b'photoshop:City', b'Iptc4xmpCore:Location', b'Latitude', b'Longitude']
iso6709 = re.compile(rb'[+-]\d{2}\.\d{3,}[+-]\d{3}\.\d{3,}')
for name, data in found.items():
    problems += [f'location marker {m!r} in {name}' for m in markers if m in data]
    if iso6709.search(data):
        problems.append(f'ISO 6709 position in {name}')
    # EXIF's GPS directory pointer, tag 0x8825, in either byte order, in the files that hold EXIF.
    if name.endswith(('.jpg', '.tif', '.webp')) and (b'\x88\x25\x00\x04' in data or b'\x25\x88\x04\x00' in data):
        problems.append(f'EXIF GPS directory in {name}')
print(f'{len(found)} files checked, {len(problems)} problems')
for p in problems:
    print(' ', p)
sys.exit(1 if problems else 0)
