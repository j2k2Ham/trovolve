#!/bin/bash
# Scores a real iPhone's or iPad's decoder with Trovolve's own app (reference/real-devices.md): an app of its own beside the
# person's Trovolve, which it never touches, is given the stand-in set, reads it as a scan would, and what it read is brought
# back to be held to Magick.NET's readings.
#
#   score_iphone.sh <device's UDID> <the scoring app> <folder of pictures> <folder for the results>
#
# The device has to be unlocked, and stays awake while the app reads.
set -euo pipefail
device=$1 app=$2 pictures=$3 results=$4
id=$(plutil -extract CFBundleIdentifier raw "$app/Info.plist")
# Trovolve itself holds the person's own records: only an app made for scoring is ever installed or written to here.
case "$id" in com.lostcreekforge.trovolve.scoring) ;; *) echo "$id is not an app made for scoring (-p:TrovolveScoring=true)."; exit 1;; esac
mkdir -p "$results"
quiet() { xcrun devicectl --quiet "$@"; }
inside=(--device "$device" --domain-type appDataContainer --domain-identifier "$id")

# Put on afresh each time, so that neither pictures nor readings of an earlier run are taken for this one's.
quiet device uninstall app --device "$device" "$id" > /dev/null 2>&1 || true
quiet device install app --device "$device" "$app"
name=$(basename "$pictures")
quiet device copy to "${inside[@]}" --source "$pictures" --destination "Documents/$name"
# --console shows what the app says, how long it took and the memory left among it, and ends with the app.
said="$results/$name.txt"
xcrun devicectl device process launch --terminate-existing --console --device "$device" \
  --environment-variables "{\"TROVOLVE_STAND_IN_PICTURES\":\"$name\"}" "$id" > "$said" 2>&1 & console=$!
trap 'kill $console 2>/dev/null || true' EXIT
began=$SECONDS
until grep -qE 'stand-in: (.*pictures read|stopped)' "$said"; do
  kill -0 $console 2>/dev/null || { echo "The app ended, or never started:"; tail -5 "$said"; exit 1; }
  [ $((SECONDS - began)) -lt 1800 ] || { echo "Nothing after 30 minutes: was the app left, or the device locked?"; exit 1; }
  sleep 2
done
grep 'stand-in:' "$said"
if grep -q 'stand-in: stopped' "$said"; then exit 1; fi
sleep 2
quiet device copy from "${inside[@]}" --source Documents/stand-in-readings.jsonl --destination "$results/$name.jsonl"
echo "$(wc -l < "$results/$name.jsonl") pictures, in $results/$name.jsonl"
