#!/bin/bash
# Issue #189: whole first scans on a real iPhone by the app of today and the one before the decoders changed (time_scan.py),
# in turns that begin and end with neither favoured. The photos are the apps' own files, so the person's library is not
# touched, and what fetching from Photos adds is not timed.
# Remove both apps after, which the script leaves there.
#   scan_iphone.sh <UDID> <before .app> <today's .app> <folder holding Heic and Jpeg> <results>
set -euo pipefail
device=$1 results=$5; mkdir -p "$results"
before=$(plutil -extract CFBundleIdentifier raw "$2/Info.plist") today=$(plutil -extract CFBundleIdentifier raw "$3/Info.plist")
for pair in "$before|$2" "$today|$3"; do
  id=${pair%%|*}; case "$id" in com.lostcreekforge.trovolve.?*) ;; *) echo "$id is a person's own Trovolve."; exit 1;; esac
  xcrun devicectl --quiet device install app --device "$device" "${pair#*|}"
  for what in Heic Jpeg; do
    xcrun devicectl --quiet device copy to --device "$device" --domain-type appDataContainer --domain-identifier "$id" --source "$4/$what" --destination "Documents/$what"
  done
done
scan() {
  local said="$results/$3-$2-$1.txt"
  xcrun devicectl device process launch --terminate-existing --console --device "$device" --environment-variables "{\"TROVOLVE_TIME_SCAN\":\"$2\"}" "$1" > "$said" 2>&1 & local console=$! began=$SECONDS
  until grep -q 'time-scan:' "$said"; do kill -0 $console 2>/dev/null || { tail -5 "$said"; return 1; }; [ $((SECONDS - began)) -lt 900 ] || { echo "$1 $2: nothing after 15 minutes"; kill $console; return 1; }; sleep 1; done
  echo "$1 $2: $(grep -o 'time-scan:.*' "$said" | cut -c1-400)" | tee -a "$results/scans.txt"
  kill $console 2>/dev/null || true; wait $console 2>/dev/null || true
  sleep 10
}
for what in Heic Jpeg; do scan "$before" $what 1; scan "$today" $what 2; scan "$today" $what 3; scan "$before" $what 4; done
