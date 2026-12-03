# Issue #76, on the emulator's host once it has booted (android16/emulator.sh). Expects the set with its nclx twins in
# $RUNNER_TEMP/set (originals/, iphone-jpeg/, nclx/<p>-<t>-<m>/) and Probe76's dex in $RUNNER_TEMP/classes.dex. NAME names
# the system image in the measures; IDWAY=yes also measures today's way (sRGB asked for). Writes measures/<NAME>/:
#   about.txt            the build
#   try-guard-<n>.txt    every HEIC decoded the converting way with ADR 0003's guard after it, twice (the first pass
#                        straight after boot, as Android 17 failed some HEIC on one in issue #74): the header's and the
#                        bitmap's colour space, the primary picture's colour box, whether the guard converts
#   try-id.txt           every HEIC decoded as Trovolve does today (IDWAY=yes)
#   <way>.jsonl          Trovolve's measures of what decoded each way (StandIn measure)
set -eu
adb=adb
out="measures/$NAME"
mkdir -p "$out"
{
  echo "release $($adb shell getprop ro.build.version.release | tr -d '\r') sdk $($adb shell getprop ro.build.version.sdk | tr -d '\r')"
  echo "fingerprint $($adb shell getprop ro.build.fingerprint | tr -d '\r')"
} > "$out/about.txt"
echo "::notice title=$NAME::$(head -1 "$out/about.txt")"

$adb push "$RUNNER_TEMP/classes.dex" /data/local/tmp/p.dex >/dev/null
$adb shell mkdir -p /data/local/tmp/set
for folder in originals iphone-jpeg nclx; do $adb push "$RUNNER_TEMP/set/$folder" /data/local/tmp/set/ >/dev/null; done

run() { $adb shell "CLASSPATH=/data/local/tmp/p.dex app_process /system/bin Probe76 $*" < /dev/null | tr -d '\r'; }
heic=$(cd "$RUNNER_TEMP/set" && ls originals/IMG_*.HEIC nclx/*/IMG_*.HEIC | sed 's|^|/data/local/tmp/set/|')
# Batches of 34, so that one command line stays short.
tryall() { # <way> <file>
  : > "$2"
  echo "$heic" | xargs -n 34 | while read -r batch; do run try "$1" $batch >> "$2" || true; done
}
tryall guard "$out/try-guard-1.txt"
tryall guard "$out/try-guard-2.txt"
[ "${IDWAY:-no}" = yes ] && tryall id "$out/try-id.txt"
for f in "$out"/try-*.txt; do echo "$(basename "$f"): $(grep -c '| ok ' "$f") of $(wc -l < "$f") decoded"; done | tee "$out/try-summary.txt"

# Sets of links, so that each way measures only what it needs; {rel} is the same path on the device.
mk() { # <name> <folder>...
  local d="$RUNNER_TEMP/s-$1"; shift
  mkdir -p "$d/nclx"
  for f in "$@"; do ln -sfn "$RUNNER_TEMP/set/$f" "$d/$f"; done
  echo "$d"
}
all=$(mk all originals iphone-jpeg nclx/12-1-6 nclx/12-13-6 nclx/1-13-6)
p3=$(mk p3 nclx/12-1-6 nclx/12-13-6)
tool=research/decoder-stand-in-set/score/bin/Release/net11.0/StandIn
measure() { # <set> <way>
  $tool measure "$NAME-$2" "$1" "$out/$2.jsonl" \
    "adb exec-out \"CLASSPATH=/data/local/tmp/p.dex app_process /system/bin Probe76 rgb $2 /data/local/tmp/set/{rel} 2>/dev/null\" > \"{out}\"" | tail -1
  # Once more where anything failed (Android 17 failed some HEIC on a first pass in issue #74); the first kept beside it.
  if grep -q '"error"' "$out/$2.jsonl"; then
    mv "$out/$2.jsonl" "$out/$2.first-pass"
    $tool measure "$NAME-$2" "$1" "$out/$2.jsonl"       "adb exec-out \"CLASSPATH=/data/local/tmp/p.dex app_process /system/bin Probe76 rgb $2 /data/local/tmp/set/{rel} 2>/dev/null\" > \"{out}\"" | tail -1
  fi
}
measure "$all" conv
measure "$p3" guard
[ "${IDWAY:-no}" = yes ] && measure "$all" id
grep -c '"error"' "$out"/*.jsonl || true
