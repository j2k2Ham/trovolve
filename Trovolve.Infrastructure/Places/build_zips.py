"""Builds zips.tsv.gz from GeoNames' postal codes: every ZIP code of the United States and its territories, with the
town it is in and where it is. See Trovolve.Infrastructure/Places/README.md.

Usage: python build_zips.py allCountries.zip zips.tsv.gz
"""
import gzip, io, re, sys, zipfile

# The territories use the United States' ZIP codes, each under a country code of its own.
UNITED_STATES = {'US', 'PR', 'VI', 'GU', 'AS', 'MP'}

src, out = sys.argv[1], sys.argv[2]
rows = {}
with zipfile.ZipFile(src) as z, z.open('allCountries.txt') as raw:
    for line in io.TextIOWrapper(raw, encoding='utf-8'):
        p = line.rstrip('\n').split('\t')
        country, code, town, region, latitude, longitude = p[0], p[1], p[2].strip(), p[3].strip(), p[9], p[10]
        # The armed forces' post offices abroad (APO, FPO, DPO) are no town to call home.
        if country not in UNITED_STATES or not re.fullmatch(r'\d{5}', code) or re.match(r'(APO|FPO|DPO)\b', town):
            continue
        # A small territory's region is only its own code again ("Vi").
        if region.upper() == country:
            region = ''
        # A code under the United States as well as a territory is the territory's.
        if code not in rows or country != 'US':
            rows[code] = f'{code}\t{town}\t{region}\t{country}\t{float(latitude):.4f}\t{float(longitude):.4f}'

with gzip.GzipFile(out, 'wb', compresslevel=9, mtime=0) as f:
    f.write('\n'.join(rows[c] for c in sorted(rows)).encode('utf-8'))
print(len(rows), 'ZIP codes')
