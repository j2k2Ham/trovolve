# Testing the service (TUnit)

## Rules

- Await every assertion (`await Assert.That(x).IsEqualTo(y)`): one that is not awaited is never checked. CS4014 is an error in the test project.
- Compare collections with `IsEquivalentTo(expected, CollectionOrdering.Matching)`, or with `.Any`.
- `Assert.ThrowsAsync<T>` and `Assert.Throws<T>` return `T?`, and accept a derived exception.
- Tests run in parallel, even within one class. Shared static state needs `[NotInParallel("key")]`; there is none in the service now.
- No test touches the database but the LiteDB stores' own, which use `new LiteDatabase(new MemoryStream())` through `Stores`. Everything else registers `AddStandInStores()` (after a phone's setup, or as `TrovolveServer.Build`'s `replace`) or uses a stand-in directly (`MemoryBatchStore`, `MemoryMediaDetailsStore`, `MemoryScanHistory`, `MemoryAudit`, `MemoryPairs`, `InMemoryPhotoRepository`). A stand-in copies what it keeps, as a database would.
- Tests use only what each project makes public. An endpoint is asked through the router (`TestApi` and its address wrappers), a store is made by `AddTrovolveCore` (`Stores`), the server by `TrovolveServer.Build` (`ServerFixture`).
- Test names are sentences of what happens: `A_Copy_Is_Removed_Into_The_Album_Of_Removed_Pictures`. They are the test's documentation; a test class, fixture, fake or helper has a `<summary>` (CLAUDE.md).
- An async test takes `CancellationToken ct` last, which TUnit hands it, and passes it to every call that takes one. A helper that awaits takes one too. A test of what happens when a caller has gone away passes `new CancellationToken(canceled: true)`.
- A test reads no clock: a time to stamp comes from `TestClock` (fixed, or moving on by a step each time it is read), and a file's time is set from its own (`File.GetLastWriteTimeUtc(path).AddMinutes(5)`).
- A synchronous hook that has to wait (a reader held while a test looks) waits with the test's token: `hold.Wait(ct)`. A hook that needs the store mid-move reads it straight from the database (`ChangesFixture.Stored`), never through `.Result`.
- One `HttpClient` serves every test of a class (`TrovolveServerTests.Client`), asking each program by its whole address.
- A fake decoder says a picture cannot be decoded with `UnreadableImageException`, as the real ones do.

## Traps already met

- A new store interface needs a stand-in in `AddStandInStores` the day it is added. Without one, every test built on the stand-ins falls through to the LiteDB store, which opens the real database file under the default settings (`%LOCALAPPDATA%\Trovolve\trovolve.db`): on 2026-11-25 the usage store's missing stand-in did, failing 205 tests with "the file is being used by another process".
- A test of something that logs passes `NullLogger<T>.Instance`, or `ListLogger<T>` (`Tests/ListLogger.cs`) to check a line's level, event id and words. The `[LoggerMessage]` code is generated (`*.g.cs`) and left out of coverage.

- `IsEquivalentTo` compares objects member by member through reflection. Some types throw when read that way (an `IPAddress`'s `ScopeId` does), and one holding a `Func` cannot be compared. Compare their strings or keys instead.
- coverlet counts more branches than the source shows. A `?.` is one, and a list pattern (`parts is [a, b, ..]`) checks for null and for length, so one that can never be null leaves a branch no test can reach. Write `parts.Length >= 2 && …`, or a `!` when the value cannot be null.
- A branch that depends on the OS cannot be covered on one machine. Put the OS's answer behind a seam (see `patterns.md`).
- A test needing a network port listens on port 0, and reads back the port it was given.
- A test that plays one end of a connection keeps that end open until the other side is done (`PairingTests.Holding`). A stream nothing refers to any more is closed by the garbage collector in a full run, and the other side's read fails with "forcibly closed".
- A test that holds a file open to make it fail has only ever run on Windows; prefer `FailingDisk`.

- A `MagickImage`'s `GetPixels()` is disposed like the image. Left to the garbage collector it kept about 70 MB for each picture read, and a run over the stand-in set reached 10 GB (2026-12-24).

## The lasting check of the decoders

`LastingCheckTests` holds the system's decoder to Magick.NET's stored readings of the stand-in set (ADR 0003). That test is skipped unless `TROVOLVE_STAND_IN` names a folder to keep the set in: about 2.4 GB, downloaded once and checked by checksum at every run. It takes about 2.5 minutes and 2 GB of memory on an M2, and writes `score.md` in that folder. `TROVOLVE_STAND_IN_NEEDS_HEIC` makes a Windows without HEVC Video Extensions a failure.

- `Colours_Trovolve_Converts_…` decodes with Magick.NET and converts with `ColourConversion`, but for HEIC: about 20 seconds here, and the nearest a Mac or Linux comes to what Windows does.
- `Heic_Read_By_Trovolve_…` reads the whole set as Windows does, with a Mac's HEVC decoder (`MacHevcDecoder`) in place of Windows': about 30 seconds, on a Mac only. After it, only Media Foundation's own part is left to GitHub's Windows 11.
- `Lay_The_Set_Out_As_Files_For_A_Phones_App_To_Read` (explicit; name it in the filter) writes the set into `pictures` beside its archives, about 2 GB, for the phone apps in a simulator or an emulator. `The_IPhone_App_Finds_…` holds what the app read (`TROVOLVE_STAND_IN_READINGS`, a file) to the yardstick, and writes `score-iphone.md`; `The_Android_App_Finds_…` does the same for the Android app in an emulator, and writes `score-android.md`. Name the one wanted in the filter, as both take that variable.
- `A_Real_IPhone_…` holds what the app read on a real iPhone or iPad (`TROVOLVE_STAND_IN_IPHONE_READINGS`), with what hardware is let differ, and writes `score-real-iphone.md`. How a real device is scored: `trovolve-verify`'s `reference/real-devices.md`.
- `A_Real_Android_Phone_…` holds what the Android app read on a real phone in Firebase Test Lab: `TROVOLVE_STAND_IN_READINGS`, with `TROVOLVE_STAND_IN_GIVEN` (a file naming what the phone was given, one a line) and `TROVOLVE_STAND_IN_TEN_BITS` (`yes` where its maker gives it a decoder for ten bits, else `no`). It needs no download.
- When the measures, the shared reducing (`Pixels`), Magick.NET or the set changes, make the yardstick again and commit `yardstick.jsonl.br`; it comes out the same, byte for byte, when nothing changed: `--treenode-filter "/*/*/LastingCheckTests/Make_The_Yardstick_Again"`.
- On Windows it also says how many HEIC files Windows was asked for a second time, having failed on them (`WindowsPictureDecoder.SecondTryAfter`). One is usual now and then, the first given to an extension; many would be a fault to look into.
- When a verdict differs, `score.md` gives both decoders' measures. Never loosen a bar to pass: the bars are ADR 0003's, and Jamie's to change.
- On a real Apple-silicon Mac one pair of made copies breaks the bar (STEPS.md, question 8); GitHub's Mac did not show it in issue 82.

## The private ground truth

`GroundTruthTests` scores this system's decoder, the reading of details and `PhotoMatcher` on Jamie's own judged photos (issue 46), which stay on Jamie's PC and out of the repository. It runs by hand, where `TROVOLVE_GROUND_TRUTH` names the JSON file the truth is in (`files`, `pairs`, `singles`, each file named within one of its `roots`; on Jamie's PC `truth.json` in `%LOCALAPPDATA%\Trovolve-groundtruth`); everywhere else that one test is skipped:

```sh
dotnet run --project Trovolve.Tests -c Release -- --treenode-filter "/*/*/GroundTruthTests/This_Systems_*" --output Detailed
```

- It only reads the photos, and prints counts and measures alone. Never put a photo's name or place in what is reported of it.
- It fails when a pair could not be compared (a disk not connected, a file changed since, no HEVC extension), an iPhone's HEIC is not drawn as its JPEG is, more than 1 duplicate is missed, more than 2 similar shots are called duplicates, or a HEIC is paired by its details with a JPEG that is not of its capture. A miss is reported and gets a ticket; the limits stay.
- Its first line says how many files are gone or have changed. Its times are the one place a test reads a clock.

## Helpers

| Helper | Where | What it gives |
|---|---|---|
| `OrganizeFixture` | `Tests/Application/OrganizeTesting.cs` | A temporary folder, an in-memory repository, the Organize services, `Mover()` and `Removed()` |
| `Http.Get/Post/Delete(...)` with `.FromClient()` | `Tests/Endpoints/ApiTesting.cs` | Requests for endpoint tests; `.Json()` and `.Text()` read an answer |
| `ServerFixture` | `Tests/Server/ServerTesting.cs` | The program as `TrovolveServer.Build` makes it, with its stores in memory; `StartedAsync` starts it on a port of its own |
| `TestApi` with `AboutApi`, `PhotosApi`, `ScanApi`, `OrganizeApi`, `TransferApi` | `Tests/Endpoints/TestApi.cs` | Every address through the router, on stand-ins (stores and previews in memory, a still clock), with the test's own services registered in their place; the wrappers take the endpoints' method names and build the real address |
| `Stores` | `Tests/Stores.cs` | The LiteDB stores as `AddTrovolveCore` makes them, on a database in memory the test holds (`db.Photos()`, `db.Batches()`, …): for the stores' own tests only |
| `AddStandInStores`, `MemoryBatchStore` and the rest | `Tests/StandInStores.cs` | Every store in memory, for every other test; `MemoryBatchStore.Stored(id)` is what is kept at that moment, for a hook mid-move |
| `InMemoryPhotoRepository`, `InMemoryThumbnailStore` | `Tests/` | Scans' records and previews in memory |
| `FailingDisk` | `Tests/Application/ChangesTesting.cs` | The real `DiskFileSystem`, except that "move", "copy", "make", "remove folder", "delete", "erase", "read" or "create" fail for the paths named, on any OS |
| `InMemoryFileSystem` | `Tests/InMemoryFileSystem.cs` | Photos in memory only; `PhotosNotOnDiskTests` runs Clean up and Organize on it end to end |
| `MagickPictureDecoder` | `Tests/MagickPictureDecoder.cs` | Magick.NET as a picture decoder, in the tests only: `Analyzer` is the program's `PictureAnalyzer` with it, what every test measures pictures with |
| `TestProfiles` | `Tests/TestProfiles.cs` | Colour profiles written part by part: curves, formulas, old and newer tables, grey ones, and damaged ones |
| `TestHeif`, `StandInHevc` | `Tests/TestHeif.cs` | A HEIC written box by box, in tiles or as one picture, and an HEVC decoder that hands back known samples, or fails |
| `StandInCodecs`, `CodecClock` | `Tests/StandInCodecs.cs` | A phone's HEVC decoders, which stall, fail or mix tiles up as a test says, and a clock that moves on only as they are waited for |
| `TestSequence` | `Tests/TestSequence.cs` | What an HEVC picture says of itself (its sequence parameter set), bit by bit, for a HEIC whose colours are named nowhere else |
| `DecoderScore`, `StandInSet`, `Yardstick` | `Tests/LastingCheck/` | The lasting check of the system's decoder against Magick.NET (below) |
| `GroundTruth`, `GroundTruthScore`, `PairingScore` | `Tests/LastingCheck/` | The private ground truth, and what is made of it (above) |
| `FakePhotoLibrary` | `Tests/FakePhotoLibrary.cs` | An iPhone's library in memory, `Fetching` standing in for iCloud; `PhotosOnAPhoneTests` runs the iPhone stack through `InProcessApi`, with Magick.NET standing in for ImageIO |
| `FakeMediaStore` | `Tests/FakeMediaStore.cs` | An Android phone's media store in memory; `PhotosOnAndroidTests` runs the Android stack |
| `MediaSamples` | `Tests/MediaSamples.cs` | A JPEG with an Apple maker note, a capture as iOS 27 saves it (`Capture`), and a QuickTime movie with the phone's metadata |
| `AppleRecord` | `Tests/AppleRecord.cs` | Apple's record `0x0054`, which an edit changes, whole or damaged |
| `ChangingDecoder` | `Tests/Application/NoticingAnalyzerTests.cs` | A decoder that a system update changes, that fails, or whose HEIC waits, as a test says |
| `WaitingAnalyzer` | `Tests/WaitingAnalyzer.cs` | Magick.NET as the analyzer, but the files a test names wait as a HEIC does with no HEVC decoder (`Heic`), or as one a phone never reads (`NeverRead`) |
| `TestFiles` | `Tests/TestFiles.cs` | `Disk`, `LinkFolder`, `DenyAccess`, `Remove` |
| `MemoryPairs`, `Loopback`, `ScriptedStream`, `HurriedClock` | `Tests/TransferTesting.cs` | Pairings in memory; two ends of a connection over this computer's own network; a stream that answers what was written down; a clock whose timers go off sooner (`HurriedClock.Minute`: a minute in two seconds) |
| `FakeAdvertiser` | `Tests/FakeAdvertiser.cs` | What a phone would tell the network |
