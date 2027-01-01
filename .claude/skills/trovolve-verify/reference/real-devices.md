# Scoring real devices by hand

GitHub's machines cannot see how a real Mac or iPhone decodes in hardware, nor a phone maker's ten-bit decoder. So each is scored by hand with Trovolve's own code, against the lasting check's bars (ADR 0003).

**When:** before each release, and after each new major macOS, iOS or Android.

**What passes:** each score says "Breaks no bar". Read "verdicts differ and may" too: a number of them that grows from one score to the next is a decoder moving. A bar broken is not merged or released past: find out why first.

**Where the results go:** a research branch, never `main`: the Mac's and the iPhone's on `research/decoder-stand-in-set` (`scores/`), Android's on `research/android-real-phones`. Each says the device, its system's build, Trovolve's commit, and what was not checked. Then bring ADR 0003's *Not measured* list up to date.

The set is public (2.4 GB as archives, 2.9 GB laid out), so nothing here touches anybody's own photos.

## A Mac with Apple silicon

About 3 minutes, on the commit to be released, with nothing else heavy running:

```sh
export TROVOLVE_STAND_IN=<a folder to keep the set in>
dotnet build Trovolve.Tests -c Release -nodeReuse:false
dotnet Trovolve.Tests/bin/Release/net11.0/Trovolve.Tests.dll --output Detailed \
  --treenode-filter "/*/*/LastingCheckTests/The_Systems_Decoder_Finds_What_Magick_Finds_In_The_Stand_In_Set"
```

The score is `score.md` in that folder. It has to be a real Mac: a virtual one reads HEIC in software.

## An iPhone or iPad

Needs the device beside the Mac, paired, in Developer Mode and **unlocked**. The app made for it has an id of its own (`com.lostcreekforge.trovolve.scoring`), so the person's Trovolve and its records are never touched. It asks for no photos. On the home screen both are named Trovolve. **Nobody touches it while it reads:** it opens on Welcome, and going on from there starts a scan of the person's own library beside the check, and leaving the app stops both (2026-12-31).

1. Lay the set out as files: the test `Lay_The_Set_Out_As_Files_For_A_Phones_App_To_Read`, run as above. They go in `$TROVOLVE_STAND_IN/pictures`.
2. Build the page (`trovolve-phone-apps`), then the app, signed with the team's wildcard profile, which has to list the device. In Release, as phones get it, which takes several minutes:

   ```sh
   dotnet build Trovolve.iOS -c Release -r ios-arm64 -nodeReuse:false -p:TrovolveScoring=true -p:TrovolveSharedTargets=net10.0 \
     -p:TrovolvePage=<its out folder> "-p:CodesignKey=<Apple Development: …>" "-p:CodesignProvision=iOS Team Provisioning Profile: *"
   ```

3. Read the set on the device, and bring back what it read:

   ```sh
   .claude/skills/trovolve-verify/scripts/score_iphone.sh <UDID> <the .app> "$TROVOLVE_STAND_IN/pictures" <results>
   ```

4. Hold it to Magick.NET's, on the Mac: `TROVOLVE_STAND_IN_IPHONE_READINGS=<results>/pictures.jsonl`, and the test `A_Real_IPhone_Finds_What_Magick_Finds_In_The_Stand_In_Set`. The score is `score-real-iphone.md` beside the set.
5. A photo of 48 megapixels has no reading to be held to: put one in a folder of its own and give the script that. `research/android-real-phones/app/large` has one.
6. Where reading a picture changed since the last score, time a whole first scan too, in turns with the app from before the change, by `research/android-real-phones/app` on `research/android-real-phones`:
   - Make two checkouts, of the commit to be released and of the one before the change (`c2b2a72` is the last before the systems' own decoders), and put the timing into each: `python3 -I time_scan.py <checkout> TimeScan.cs`.
   - Build both as in step 2. The older one gets the id `com.lostcreekforge.trovolve.before` by itself.
   - Put the set's HEIC originals in a folder `Heic`, and its JPEGs (`originals`, `iphone-jpeg`, `made`) in one `Jpeg` beside it, then run `scan_iphone.sh <UDID> <before .app> <today's .app> <folder holding both> <results>`.

   The limit is 1.5 times (issue 62); what was measured, and what Jamie accepted past it, is in ADR 0003.
7. Remove the app: `xcrun devicectl device uninstall app --device <UDID> com.lostcreekforge.trovolve.scoring`, and the same with `.before` after step 6.

## Android phones, in Firebase Test Lab

A Qualcomm, an Exynos or Tensor, and a MediaTek phone, as each maker's ten-bit decoder is its own. On `research/android-real-phones`, `research-test-lab-app.yml` runs the app itself on each: its self-check, the stand-in set, ten bits and HDR among it, a 48-megapixel photo, and whole first scans in turns with the app from before the decoders changed.

1. Set `TROVOLVE_CODE` in the workflow to the commit to be released, and push: that runs it on a virtual phone with a few pictures, about 15 minutes, which shows that it still works. A virtual phone counts toward another limit than real ones.
2. Then on the real phones, all in one run:

   ```sh
   gh workflow run research-test-lab-app.yml --ref research/android-real-phones -f pictures=whole \
     -f devices='model=e1q,version=36 model=akita,version=35 model=a16,version=35'
   ```

   They are a Galaxy S24, a Pixel 8a and a Galaxy A16. Take a newer version of Android where the catalogue has it (`gcloud firebase test android models list`).
3. Each phone's score, times and memory are in the run's summary, and in its `scores-app` artifact.

The project has no billing account, so a run past the day's free ones (5 on real phones, each phone counting as one, and 10 on virtual ones) is refused, never billed.

**Test Lab closes on 2027-09-30.** Google replaces it with its [Developer Device Platform](https://firebase.google.com/docs/test-lab/migrate), a part of Google Cloud whose `gcloud` commands differ, and which **needs a billing account**, as Test Lab does not. Whether to pay for it, or to buy or borrow three phones, is Jamie's to decide before then; on a phone in hand, `run-app.sh` runs over `adb shell` as it does there.
