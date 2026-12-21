# Issue #84, on the emulator's host once it has booted (decoder-stand-in-set's android16/emulator.sh). Expects the set in
# $RUNNER_TEMP/set (originals/, iphone-jpeg/, other/cameras/, other/samples/) and the dex of #73's Probe.java, #76's
# Probe76.java and Probe84.java in $RUNNER_TEMP/classes.dex. NAME names the system image. Writes measures/<NAME>/:
#   about.txt    the build
#   codecs.txt   every HEVC decoder, its profiles, colour formats and sizes (Probe84 codecs)
#   tiles.txt    each file's first tile through every HEVC decoder (Probe84 tiles)
#   try-conv.txt each HEIF through ImageDecoder the converting way: the colour space it reports, or why it fails
#   mc.jsonl     every picture through Trovolve's own reader around MediaCodec (#73's Probe mc, its decoder the software one,
#                as ADR 0003 has it: Probe84.softwareHevc; other formats as Decode)
#   conv.jsonl   every picture through ImageDecoder the converting way (#76's Probe76 conv: ADR 0003's fallback)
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
$adb shell mkdir -p /data/local/tmp/set/other
for folder in originals iphone-jpeg; do $adb push "$RUNNER_TEMP/set/$folder" /data/local/tmp/set/ >/dev/null; done
for folder in cameras samples; do $adb push "$RUNNER_TEMP/set/other/$folder" /data/local/tmp/set/other/ >/dev/null; done
run() { $adb shell "CLASSPATH=/data/local/tmp/p.dex app_process /system/bin $*" < /dev/null | tr -d '\r'; }
run Probe84 codecs > "$out/codecs.txt" || true
cat "$out/codecs.txt"
# A warm-up, as ADR 0003's check does: Android 17 failed HEIC on a first pass straight after boot (#74).
originals=$(cd "$RUNNER_TEMP/set" && ls originals/*.HEIC | sed 's|^|/data/local/tmp/set/|')
for pass in 1 2; do run Probe76 try conv $originals >> "$out/warm-up.txt" || true; done
heif=$(cd "$RUNNER_TEMP/set" && ls other/cameras/* other/samples/* originals/* | sed 's|^|/data/local/tmp/set/|')
: > "$out/tiles.txt"
echo "$heif" | xargs -n 10 | while read -r batch; do run Probe84 tiles $batch >> "$out/tiles.txt" || true; done
# ImageDecoder's own words for each file, the converting way (#76's Probe76 try).
: > "$out/try-conv.txt"
echo "$heif" | xargs -n 10 | while read -r batch; do run Probe76 try conv $batch >> "$out/try-conv.txt" || true; done
tool=standin/research/decoder-stand-in-set/score/bin/Release/net11.0/StandIn
$tool measure "$NAME-mc" "$RUNNER_TEMP/set" "$out/mc.jsonl" \
  "adb exec-out \"CLASSPATH=/data/local/tmp/p.dex app_process /system/bin Probe mc /data/local/tmp/set/{rel} 2>/dev/null\" > \"{out}\"" | tail -1
$tool measure "$NAME-conv" "$RUNNER_TEMP/set" "$out/conv.jsonl" \
  "adb exec-out \"CLASSPATH=/data/local/tmp/p.dex app_process /system/bin Probe76 rgb conv /data/local/tmp/set/{rel} 2>/dev/null\" > \"{out}\"" | tail -1
grep -c '"error"' "$out"/*.jsonl || true
