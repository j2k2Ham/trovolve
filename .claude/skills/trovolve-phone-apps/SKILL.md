---
name: trovolve-phone-apps
description: Use before changing, building or checking Trovolve's phone apps, the iPhone app (Trovolve.iOS) or the Android app (Trovolve.Android), or their GitHub workflows (iphone.yml, android.yml), or when reading the result of one of those runs.
---

# The phone apps

Both apps are the same page in a web view, with its `/api` requests answered inside the app by the same endpoints the computer serves (`InProcessApi`, `PageFiles`).

- **Only the thin layer over Apple's or Google's frameworks lives in an app project:** the photo library, Android's picture decoder, naming what is in a picture, Bonjour, permissions and the web view.
- **Anything that decides goes in shared code, tested to 100%:** `PhotoLibraryFileSystem` for the iPhone, `MediaFileSystem` for Android, `PhoneSending`. How each phone shows photos as folders is in `trovolve-service`'s `reference/patterns.md`.
- **On real devices** both are checked by hand, as Jamie agreed. The Android app's self-check and reading of the stand-in set have run on three in Firebase Test Lab (issues 187 and 189). How each is scored before a release: `trovolve-verify`'s `reference/real-devices.md`.

## Building and checking

| | iPhone (`Trovolve.iOS`) | Android (`Trovolve.Android`) |
|---|---|---|
| In `Trovolve.sln` | No | No |
| Builds on Jamie's PC | No: it needs a Mac | Yes, with the workaround in `reference/android.md` |
| Checked by | `iphone.yml` on GitHub's macOS: the simulator | `android.yml` on GitHub's Ubuntu: emulators of Android 11, 14, 16 and 17 |
| Its self-check | `SelfCheck` (script in `SelfCheck.cs`) | `SelfCheck` (started with the extra `selfcheck`) |

- **Both apps need the page built first:** `NEXT_PUBLIC_API_BASE=/api npm run build` in a copy of `Trovolve.ReactUI` without `.env.local`, then `-p:TrovolvePage=<its out folder>`.
- **Accounts** show only in a build told where their servers are: `-p:TrovolveAccountsAuthUrl=… -p:TrovolveAccountsServerUrl=…` (README, *Accounts*). Development's are in `Trovolve.Accounts/.env.local`, and never go in a tracked file, as the repository is public. The workflows build with a stand-in's (`e2e/accounts-server.mjs`), which the self-check signs in to.
- **The workflows run on a push.** Ask Jamie before pushing unless they have said pushes for checks are fine for the work in hand.
- **Reading a run:** every step of the self-check is an annotation on it:

  ```sh
  gh run list --branch feature/mobile-and-mac --limit 4
  gh run view <id> --log | grep -E "##\[(notice|warning|error)\]" | grep -v "36;1m" | sed 's/^.*Z //'
  gh run download <id> -n iphone-simulator      # or android-emulator-34 (30, 36, 37.0): self-check.json and the app's log
  ```

- **A self-check that stops without finishing** is usually the phone waiting on a question of its own, as when iOS asks before an app deletes an album. Look in the app's log for an alert, and change the code so that nothing waits on the person in the check.

Before working on one platform, read only its reference: `reference/ios.md` or `reference/android.md`.
