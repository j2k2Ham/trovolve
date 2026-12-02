# Fetches the stand-in set and its made copies from the pre-release into <folder>, and checks them.
# Usage: research/decoder-stand-in-set/fetch.sh <folder>   (needs gh signed in, or GH_TOKEN)
set -eu
here=$(cd "$(dirname "$0")" && pwd)
mkdir -p "$1"
cd "$1"
gh release download decoder-stand-in-set --repo j2k2Ham/trovolve --pattern '*.zip' --clobber
unzip -q -o decoder-stand-in-set.zip
unzip -q -o made-copies.zip
rm decoder-stand-in-set.zip made-copies.zip
python3 -I "$here/check_set.py" .
if command -v sha256sum >/dev/null; then sha256sum -c --quiet MADE-SHA256SUMS; else shasum -a 256 -c --quiet MADE-SHA256SUMS; fi
echo "$(ls originals iphone-jpeg made | grep -c '\.') files"
