# Real Android phones through Firebase Test Lab (issue #83)

Research for the decoder map, never merged. Issue #83 asks for Trovolve's Android HEIC route measured on a real phone.
Jamie has none (2026-12-22), so the probes run on phones Google lends in Firebase Test Lab instead: real Pixels and
Samsungs, among others, reset after every run.

The way there and back was checked first (below); `Measure83` then measures what issue #83 asks.

## What is here

- `setup-test-lab.ps1`, run once from Jamie's PC: Test Lab's APIs, a service account that may run tests, and Workload
  Identity Federation, so that GitHub can act as that account from this repository's `research/` branches only, with no
  key made or stored; then the repository variables `TEST_LAB_PROJECT`, `TEST_LAB_PROVIDER` and
  `TEST_LAB_SERVICE_ACCOUNT`.
- `probe/`, the app Test Lab installs: empty, with an instrumentation test running in its process, as Test Lab runs
  only instrumentation tests. `SmokeTest` says which phone ran it, whether the app can read the files Test Lab pushes
  for it, and writes its report into each folder Test Lab may pull back.
- `probe/`'s `Measure83`, issue #83 itself: the emulator's own probes (issue #73's HEIF reader, #76's converting way and
  guard, #84's look at the HEVC decoders), copied in unchanged by `m83/copy-probes.sh`, run on the stand-in set's 179
  pictures, its 204 nclx twins (made on the phone by `Nclx83`, `make_nclx.py` in Java, and checked by checksum) and a
  48-megapixel HEIC (`m83/make48.py`). Each picture is reduced to 512 on the phone by `Pixels83`, Trovolve's
  `Pixels.Resize` in Java (byte for byte the C#'s output on eight sizes, checked on Jamie's PC), and only that
  comes back, with times, memory and colour spaces. What it measures and why is at the top of `Measure83.java`.
- `m83/`: the zip each phone gets (`pack.sh`), and the scoring (`score83.py`): Trovolve's measures taken from what
  each phone reduced, with Trovolve's code at the commit the emulator's runs used; the 179 pictures against Magick.NET
  (`StandIn score`, ADR 0003's bar), the twins through the reader and the fallback (`score76.py`), and each picture
  against the emulator's measures of the same file, byte for byte.
- `.github/workflows/research-test-lab.yml`: builds the probe, packs the pictures, measures Magick.NET's yardstick,
  runs on Test Lab, brings back what the phones wrote (the artifact `test-lab-results`) and scores it (`scores83`,
  and the run's summary).

## Running it

A push that touches the probe or the workflow runs on a virtual phone. Real phones are started by hand, each `--device`
value separated by a space (`gcloud firebase test android models list` names them):

```sh
gh workflow run research-test-lab.yml --ref research/android-real-phones -f devices='model=MODEL,version=API model=MODEL,version=API'
```

`-f test=smoke` runs only the check of the way there and back. `-f minutes=N` (36 unless given) is when `Measure83`
starts no new picture, as Test Lab stops a real phone at 45 minutes.

## What the check found (2026-12-22)

Passed on a virtual phone (Android 14, run 51124166583), and on a real Pixel 5 (Android 11) and a real Galaxy S24
(Android 16, Samsung's release build) in one run (51125003108):

- A file Test Lab pushes to `/data/local/tmp` can be read by the app; one pushed to `/sdcard` cannot
  (`AccessDeniedException`, scoped storage). A probe's pictures go to `/data/local/tmp`.
- The app can write into its own folder on shared storage (`/sdcard/Android/data/<package>/files`) and into
  `Download`, and Test Lab brings both back. Its log and a video of the screen come back too.

## What issue #83 found (2026-12-22)

In [scores83.md](scores83.md): on a Pixel 5 (Android 11), a Galaxy S24 (Android 16) and a Galaxy A03s (Android 13, 2.7 GB),
ADR 0003's route meets its bar against Magick.NET, the reader gives the emulator's very measures, and a 48-megapixel
HEIC fits.

## What issue #161 found (2026-12-23)

In [scores161.md](scores161.md), with its own probe (`Measure161`, `Tone161`), pack and scoring (`m161/`) and workflow
(`research-test-lab-161.yml`): on a Galaxy S24 (Qualcomm), a Galaxy A35 (Exynos), a Pixel 8a (Tensor) and a Galaxy A16
(MediaTek Helio G99), the maker's hardware decoder behind Trovolve's reader decodes 10-bit 4:2:0 and 8-bit files wider
than 4096 on all but the MediaTek, and asked for P010 gives the same measures on all three, to ADR 0003's bar; PQ and HLG
through #92's BT.2446 A on the phone keep #92's verdicts. Nothing decodes 4:2:2 or 4:4:4. ImageDecoder decodes a
different set of 10-bit and wide files on each phone.

## What issue #187 found (2026-12-31)

In [scores187.md](scores187.md), with the Trovolve app itself (`app/`, `research-test-lab-app.yml`): `starter/` is the
instrumentation test Test Lab needs, which starts the app through `run-app.sh` as adb does on an emulator. A Galaxy S24, a
Pixel 8a and a Galaxy A16 read the stand-in pictures to ADR 0003's bar, after a crash found on the S24 was fixed.

## What issue #189 found (2027-01-01)

In [scores189.md](scores189.md): the same three models read the stand-in pictures, a 48-megapixel HEIC, and timed a first scan
beside the app from before the decoders changed. It does not pass: Android ended the app on the Galaxy S24 for want of memory,
in a run of large HDR photos, and JPEG scans on the Pixel 8a and the Galaxy A16 took 3.3 and 3.4 times as long as before. Those
two broke no bar, and their HEIC scans were quicker than before.

## What it costs

The project is on Firebase's free plan (Spark) with no billing account: a few runs a day on real phones and more on
virtual ones, each phone a run (Firebase's page on Test Lab's quotas has today's numbers). Past that Test Lab refuses; it cannot bill. A run on more phones than that waits for
the next day, or for a billing account (Blaze: 30 free minutes a day on real phones, then $5 a phone-hour), which is
Jamie's decision.

## Until when

Google shuts Firebase Test Lab down on September 30, 2027 (gcloud's warning, 2026-12-22), for the Developer Device
Platform on Google Cloud. Issue #83's measures come well before; measuring again later, as ADR 0003 has a real iPhone
measured before each release, would need moving there.

## Why the service account is an Editor

Test Lab writes each run's results into a bucket of its own, and only an Editor of the project may start a run that
uses it. A bucket of Trovolve's own would allow narrower roles but needs billing. The project holds nothing but Test
Lab, and only this repository's `research/` branches can act as the account.
