# Run on a phone in Test Lab by RunTheApp, with a shell's rights: the Trovolve app started twice as android.yml starts it
# on an emulator, once to check itself and once to read the stand-in pictures. What it wrote is kept in Download, which
# Test Lab brings back. Test Lab stops a real phone at 45 minutes, so the reading is given up at 40 and what there is kept.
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
chmod -R a+rX /data/local/tmp/stand-in
say "pictures: $(find /data/local/tmp/stand-in -type f | wc -l), $(du -sh /data/local/tmp/stand-in | cut -f1)"
rm -f $own/stand-in-readings.jsonl*
logcat -c
say "reading: $(am start -W -n $package/$package.MainActivity --es standin /data/local/tmp/stand-in | tr '\n' ' ')"
i=0
while [ "$(since)" -lt 2400 ]; do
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
rm -rf /data/local/tmp/stand-in
echo done
