# Real Android phones through Firebase Test Lab (issue #83)

Research for the decoder map, never merged. Issue #83 asks for Trovolve's Android HEIC route measured on a real phone.
Jamie has none (2026-12-22), so the probes run on phones Google lends in Firebase Test Lab instead: real Pixels and
Samsungs, among others, reset after every run.

So far this branch only sets up the way there and back. Nothing in it measures yet.

## What is here

- `setup-test-lab.ps1`, run once from Jamie's PC: Test Lab's APIs, a service account that may run tests, and Workload
  Identity Federation, so that GitHub can act as that account from this repository's `research/` branches only, with no
  key made or stored; then the repository variables `TEST_LAB_PROJECT`, `TEST_LAB_PROVIDER` and
  `TEST_LAB_SERVICE_ACCOUNT`.
- `probe/`, the app Test Lab installs: empty, with an instrumentation test running in its process, as Test Lab runs
  only instrumentation tests. `SmokeTest` says which phone ran it, whether the app can read the files Test Lab pushes
  for it, and writes its report into each folder Test Lab may pull back.
- `.github/workflows/research-test-lab.yml`: builds the probe, runs it on Test Lab, brings back what the phones wrote
  and their logs (the artifact `test-lab-results`, and the run's summary).

## Running it

A push that touches the probe or the workflow runs on a virtual phone. Real phones are started by hand, each `--device`
value separated by a space (`gcloud firebase test android models list` names them):

```sh
gh workflow run research-test-lab.yml --ref research/android-real-phones -f devices='model=MODEL,version=API model=MODEL,version=API'
```

## What the check found (2026-12-22)

Passed on a virtual phone (Android 14, run 51124166583), and on a real Pixel 5 (Android 11) and a real Galaxy S24
(Android 16, Samsung's release build) in one run (51125003108):

- A file Test Lab pushes to `/data/local/tmp` can be read by the app; one pushed to `/sdcard` cannot
  (`AccessDeniedException`, scoped storage). A probe's pictures go to `/data/local/tmp`.
- The app can write into its own folder on shared storage (`/sdcard/Android/data/<package>/files`) and into
  `Download`, and Test Lab brings both back. Its log and a video of the screen come back too.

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
