---
name: trovolve-verify
description: Use when checking a Trovolve change end to end the way Jamie runs it, running a scratch copy of the program, reproducing something Jamie reported, or looking at Jamie's data or photos. Also covers the Windows shell traps that break builds and scripts here.
---

# Checking it as Jamie runs it

## Jamie's app

- **Starting it:** Jamie runs `./dev-start.ps1` from the repo root (`pwsh ./dev-start.ps1` on a Mac, or `./run-site-mac.sh` where there is no PowerShell, which also opens the browser). It builds and starts the service from `bin/Debug` on port 7071, and the page with `next dev` on port 3000. `-Stop` stops it.
- **Restarts:** the page reloads changes by itself; the service needs a restart.
- **By a double-click on Windows:** `run-site.bat` in the repo root runs `dev-start.ps1 -Open` through `pwsh`, or Windows PowerShell where there is none, so it is the same app on the same ports, and opens the browser. `--no-build`, `--no-open` and `--stop` match `-NoBuild`, leaving out `-Open`, and `-Stop`. Starting it while Jamie's app runs restarts that app, as `dev-start.ps1` does: check the ports first (below).
- **Data:** `%LOCALAPPDATA%\Trovolve` (`trovolve.db` and thumbnails), never under `bin`.
- **Before building, cleaning or deleting under `bin`, `obj` or `.next`:** run `Get-NetTCPConnection -LocalPort 7071,3000 -State Listen`. While it runs:
  - build in Release;
  - never run `next build` or a second `next dev` in `Trovolve.ReactUI`;
  - never stop Jamie's processes.

## A scratch copy of the program

Use one to try anything that moves or deletes files, or that would disturb Jamie's app.

- **The simplest:** the end-to-end suite's own program. `cd e2e && npm run app`, then:

  ```powershell
  $env:PhotoStorage__DatabasePath = "<scratch>\data\trovolve.db"; $env:PhotoStorage__ThumbnailPath = "<scratch>\data\thumbs"
  dotnet e2e\.cache\server\Trovolve.Server.dll --urls http://localhost:7099
  ```

  It serves the page itself, at http://localhost:7099.
- **A page that reloads as it changes:** robocopy `Trovolve.ReactUI` to the scratchpad, excluding `node_modules`, `.next`, `out` and `.env.local`. Give it its own `npm ci` (never a junction to the repo's `node_modules`), then run `npx next dev -p 3100` with `NEXT_PUBLIC_API_BASE=http://localhost:7099/api`. Start the service with `--Cors:Origins:0=http://localhost:3100`.
- **Driving it:** `playwright-core` with `chromium.launch({ channel: 'chrome' })` from a folder of its own in the scratchpad. Take screenshots in both themes (the class `light` on `html`) and at 390 px wide, and wait for colour transitions to settle before judging one.

## Jamie's photos and data

- **Read-only:** `C:\Users\jsham\Phone Pictures` and `F:\PC_backup` may be scanned and read, never moved, deleted or organized. Copy a few files to a scratch folder and test on the copy.
- **Jamie's database:** copy `trovolve.db` while the service is stopped. Point a scratch service at the copy, and abort every non-GET request in Playwright.
- **A report of odd behaviour:** reproduce it, or read a copy of the database, before changing any code.
- **Size:** try a new feature on the largest, slowest real case: `F:\PC_backup`, about 48,000 files on an external disk.

## Timing a first scan

`node .claude/skills/trovolve-verify/scripts/first_scan.mjs <published program> <folder>` scans the folder once with a program made by `dotnet publish Trovolve.Server -c Release -o <folder>`, on a data folder and a temporary folder of its own that it then takes away, and only reads the photos. It prints the time, the processor time, the groups, and the temporary files left behind, and no names. It fails when the scan did not go through every file, and then says where the program's own log is, which may name photos: never paste that into an issue.

- One at a time, with nothing else heavy running. Compare two versions in turns, more than once where the folder is small: the first run after a build is slower (17.8 s, then 12.7 and 13.0, on 182 files), and the system keeps files just read in memory, which helps whichever comes second. On a library too large to scan twice each, time the new version first, so that it is never the one helped.
- The last `main` with Magick.NET is `c2b2a72`, what a first scan's budget is measured against (issue 62: at most 1.5 times).
- On a Mac, build a scratch copy under `/private/tmp`, not `/tmp`: through that link the program is published without its packages, and with no error.

## Scoring real devices

Before a release, and after each new major macOS, iOS or Android, a real Mac, a real iPhone and three Android phones are scored by hand: `reference/real-devices.md`.

## Saying what was checked

Name what was tried, on what data and how, and what was not tried. Try a command or key press before telling Jamie to use it. An override of the data path once hid a total failure, so check with the same settings and start-up Jamie uses.

Before running a multi-line command, or one with switches, quotes or backslashes, read `reference/windows-traps.md`.
