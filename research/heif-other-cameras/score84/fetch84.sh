#!/usr/bin/env bash
# Issue #84: the public HEIF samples, fetched from where #81 found them and checked by SHA-256, into <set>/other/samples.
# Not republished: each is fetched from its source. Licences: Android's CTS files Apache-2.0; MPEG's conformance files
# BSD-3-Clause-Clear; the Samsung S25 Ultra file given away by its owner in libvips #5132 ("open domain", informal).
set -eu
sums="$(cd "$(dirname "$0")" && pwd)/SAMPLES-SHA256SUMS"
out="$1/other/samples"
mkdir -p "$out"
cd "$out"
cts=https://android.googlesource.com/platform/cts/+/refs/heads/main/tests/tests/graphics/res/raw
for f in heifimage_10bit heifwriter_input; do curl -sSf "$cts/$f.heic?format=TEXT" | base64 -d > "cts-$f.heic"; done
mpeg=https://media.githubusercontent.com/media/MPEGGroup/FileFormatConformance/main/data/file_features/published/heif
for c in C002 C005 C006 C007 C008 C013 C014 C016 C022 C023 C024; do curl -sSfL "$mpeg/$c.heic" -o "mpeg-$c.heic"; done
curl -sSfL https://github.com/user-attachments/files/30158446/samsung_hdr.zip -o samsung.zip
unzip -q -o samsung.zip samsung_hdr.heic && rm samsung.zip
shasum -a 256 -c "$sums"
