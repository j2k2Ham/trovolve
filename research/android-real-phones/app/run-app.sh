# Run on a phone in Test Lab by RunTheApp, with a shell's rights: the Trovolve app started twice as android.yml starts it
# on an emulator, once to check itself and once to read the stand-in pictures. What it wrote is kept in Download, which
# Test Lab brings back. Test Lab stops a real phone at 45 minutes, so the reading is given up at 25, no scan begun after 37, and what there is kept.
exec 2>&1
package=com.lostcreekforge.trovolve
own=/sdcard/Android/data/$package/files
out=/sdcard/Download/trovolve-app
began=$(date +%s)
since() { echo $(($(date +%s) - began)); }
rm -rf $out; mkdir -p $out
say() { echo "$(since)s $*" | tee -a $out/run.txt; }

say "phone: $(getprop ro.product.manufacturer) $(getprop ro.product.model), Android $(getprop ro.build.version.release) (API $(getprop ro.build.version.sdk)), $(getprop ro.soc.manufacturer) $(getprop ro.soc.model), $(getprop ro.board.platform)"
say "build: $(getprop ro.build.fingerprint)"
say "memory: $(grep MemTotal /proc/meminfo | tr -s ' ')"
say "app: $(pm list packages --show-versioncode $package | grep "^package:$package ")"
# As adb install -g gives them; one this Android does not know is refused.
for permission in READ_MEDIA_IMAGES READ_MEDIA_VIDEO READ_MEDIA_VISUAL_USER_SELECTED READ_EXTERNAL_STORAGE ACCESS_MEDIA_LOCATION POST_NOTIFICATIONS ACCESS_LOCAL_NETWORK; do
  pm grant $package android.permission.$permission > /dev/null 2>&1 || say "not given: $permission"
done
svc power stayon true; input keyevent KEYCODE_WAKEUP; wm dismiss-keyguard

logcat -c
say "self-check: $(am start -W -n $package/$package.MainActivity --ez selfcheck true | tr '\n' ' ')"
i=0
while [ $i -lt 420 ]; do
  grep -q '"finished":true' $own/self-check.json 2>/dev/null && break
  [ $i -gt 20 ] && ! pidof $package > /dev/null && { say "the app ended by itself"; break; }
  sleep 1; i=$((i + 1))
done
say "self-check waited for $i s"
cp $own/self-check.json $out/
logcat -d -v threadtime > $out/self-check.log
am force-stop $package

mkdir -p /data/local/tmp/stand-in
unzip -q -o /data/local/tmp/stand-in.zip -d /data/local/tmp/stand-in && rm -f /data/local/tmp/stand-in.zip
# The 48-megapixel photo is no part of the set, and is read apart, later.
mkdir -p /data/local/tmp/large/originals
mv /data/local/tmp/stand-in/large /data/local/tmp/large/large
chmod -R a+rX /data/local/tmp/stand-in
say "pictures: $(find /data/local/tmp/stand-in -type f | wc -l), $(du -sh /data/local/tmp/stand-in | cut -f1)"
rm -f $own/stand-in-readings.jsonl*
logcat -c
# What is tried as the pictures are read, if anything (the workflow's "reading").
setprop debug.trovolve.try "$(cat /data/local/tmp/reading.txt 2>/dev/null)"
say "reading: $(am start -W -n $package/$package.MainActivity --es standin /data/local/tmp/stand-in | tr '\n' ' ')"
i=0
while [ "$(since)" -lt 1500 ]; do
  [ -f $own/stand-in-readings.jsonl ] && break
  [ $i -gt 10 ] && ! pidof $package > /dev/null && { say "the app ended by itself"; break; }
  sleep 2; i=$((i + 1))
done
say "most memory held: $(grep VmHWM /proc/$(pidof $package)/status | tr -s '\t ' ' ')"
cp $own/stand-in-readings.jsonl* $own/*.log $out/
logcat -d -v threadtime > $out/stand-in.log
grep -oE 'stand-in: .*' $out/stand-in.log | while read -r line; do say "$line"; done
say "$(ls -l $out | tr '\n' ';')"
am force-stop $package

# A 48-megapixel HEIC, as an iPhone saves one, by itself; beside the one the app waits for before it reads any.
cp /data/local/tmp/stand-in/originals/IMG_3043.HEIC /data/local/tmp/large/originals/
chmod -R a+rX /data/local/tmp/large
rm -f $own/stand-in-readings.jsonl*
logcat -c
am start -W -n $package/$package.MainActivity --es standin /data/local/tmp/large > /dev/null
i=0; while [ $i -lt 120 ]; do [ -f $own/stand-in-readings.jsonl ] && break; [ $i -gt 10 ] && ! pidof $package > /dev/null && { say "the app ended by itself on 48 megapixels"; break; }; sleep 1; i=$((i + 1)); done
say "48 megapixels: $(grep 48mp $own/stand-in-readings.jsonl | sed 's/"Signature":"[^"]*",//'), most memory held: $(grep VmHWM /proc/$(pidof $package)/status | tr -s '\t ' ' ')"
cp $own/stand-in-readings.jsonl $out/large-readings.jsonl
logcat -d -v threadtime > $out/large.log
am force-stop $package

setprop debug.trovolve.try ""
# Whole first scans of photos in the camera's folder, by the app of today and the one before the decoders changed (issue
# #189): each time a fresh install, in turns that begin and end with neither favoured, the same photos already there.
mkdir -p /sdcard/DCIM/Heic /sdcard/DCIM/Jpeg
cd /data/local/tmp/stand-in
n=0; for f in originals/*.HEIC; do cp $f /sdcard/DCIM/Heic/; done
for f in originals/*.JPG iphone-jpeg/*.JPEG made/*.jpg; do [ -f "$f" ] && cp "$f" /sdcard/DCIM/Jpeg/; done
cd /
rm -rf /data/local/tmp/stand-in /data/local/tmp/large
content call --uri content://media --method scan_volume --arg external_primary > /dev/null 2>&1
sleep 5
say "to scan: $(ls /sdcard/DCIM/Heic | wc -l) HEIC, $(ls /sdcard/DCIM/Jpeg | wc -l) JPEG"
scan() {
  # Room for one scan as slow as any, or none: Test Lab stops a phone at 45 minutes.
  [ "$(since)" -gt 2250 ] && { say "scan $1 $2: no time left"; return; }
  pm uninstall $package > /dev/null 2>&1
  installed=$(pm install -g /data/local/tmp/$1.apk 2>&1 | tr '\n' ' ')
  case "$installed" in *Success*) ;; *) say "scan $1 $2: not installed: $installed"; return;; esac
  for permission in READ_MEDIA_IMAGES READ_MEDIA_VIDEO READ_MEDIA_VISUAL_USER_SELECTED READ_EXTERNAL_STORAGE ACCESS_MEDIA_LOCATION; do pm grant $package android.permission.$permission > /dev/null 2>&1; done
  sleep 3
  logcat -c
  am start -W -n $package/$package.MainActivity --es timescan "/Phone/DCIM/$2" > /dev/null
  j=0; while [ $j -lt 400 ]; do [ -f $own/time-scan.json ] && break; [ $j -gt 10 ] && ! pidof $package > /dev/null && break; sleep 1; j=$((j + 1)); done
  say "scan $1 $2: $(cat $own/time-scan.json 2>/dev/null || echo 'no answer: the app ended or took too long') memory:$(grep VmHWM /proc/$(pidof $package)/status | tr -s '\t ' ' ' | cut -d: -f2) heat:$(dumpsys thermalservice 2>/dev/null | grep -m1 -i 'Thermal Status' | tr -dc 0-9)"
  logcat -d -v threadtime > "$out/scan-$1-$2-$(since).log"
  am force-stop $package
}
if [ -s /data/local/tmp/trials.txt ]; then
  # Ways tried against each other (trials.txt): app, kind, and what the app is told to try, one scan a line.
  while read -r app kind try <&3; do
    setprop debug.trovolve.try "$try"
    say "trying: ${try:-as it is}"
    scan $app $kind
  done 3< /data/local/tmp/trials.txt
  setprop debug.trovolve.try ""
else
for turn in 1 2; do
  for what in Heic Jpeg; do
    if [ $turn = 1 ]; then scan before $what; scan trovolve $what; else scan trovolve $what; scan before $what; fi
  done
done
fi
rm -rf /sdcard/DCIM/Heic /sdcard/DCIM/Jpeg
echo done
