"""Checks copies for a location, an owner or a serial number: check_set.py's markers, EXIF's GPS pointer, and the
EXIF tags for the camera's owner and serial numbers (0xA430, 0xA431, 0xA435), in either byte order."""
import os, re, sys
markers = [b'GPSLatitude', b'GPSLongitude', b'exif:GPS', b'photoshop:City', b'Iptc4xmpCore:Location', b'Latitude', b'Longitude', b'SerialNumber', b'OwnerName', b'dc:creator', b'Artist']
iso6709 = re.compile(rb'[+-]\d{2}\.\d{3,}[+-]\d{3}\.\d{3,}')
tags = {0x8825: 'GPS pointer', 0x013B: 'Artist', 0xA430: 'owner', 0xA431: 'body serial', 0xA435: 'lens serial'}
bad = 0
for root in sys.argv[1:]:
    for name in sorted(os.listdir(root)):
        b = open(os.path.join(root, name), 'rb').read()
        found = [m.decode() for m in markers if m in b]
        if iso6709.search(b): found.append('ISO 6709')
        for t, what in tags.items():
            be, le = t.to_bytes(2, 'big'), t.to_bytes(2, 'little')
            # an IFD entry: the tag, then a type from 1 to 12
            if re.search(re.escape(be) + rb'\x00[\x01-\x0c]', b) or re.search(re.escape(le) + rb'[\x01-\x0c]\x00', b):
                found.append(f'{what}?')
        print(name, 'clean' if not found else found); bad += bool(found)
sys.exit(1 if bad else 0)
