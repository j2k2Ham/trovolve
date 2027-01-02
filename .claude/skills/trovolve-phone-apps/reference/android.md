# The Android app

- **The project:**
  - Android 11 (API 30) or later. Application id `com.lostcreekforge.trovolve`.
  - Namespace `Trovolve.AndroidApp`: a namespace ending in `Android` would capture every `Android.…` name inside it.
  - The activity is named `com.lostcreekforge.trovolve.MainActivity` so that adb can start it.
- **The web view:**
  - It shows the page at `https://appassets.androidplatform.net/`, which no web site can have. `PageClient.ShouldInterceptRequest` answers on a worker thread.
  - Android's web view drops request bodies. The page hands each one to `BodyBridge.keep` (`[JavascriptInterface]`, `[Export]`), and the request carries the number in `x-trovolve-body`.
  - A Java collection (`IDictionary`, `ICollection` or `IList` from a binding) is read with it, and its `Keys`, held by `GC.KeepAlive` until the last is read, never by LINQ over the collection itself: .NET for Android up to 37.2.65 lets go of it during the call, and the app ends (issue 244).
- **`AndroidMediaStore`:**
  - A photo another app made is moved only after `MediaStore.CreateWriteRequest`, and put in the bin only after `CreateTrashRequest`. Both are asked once per batch through `MainActivity.Ask`, which waits for the answer.
  - A photo Trovolve made itself (`OWNER_PACKAGE_NAME`) is changed without asking. The self-check relies on this.
  - A batch of moves that fails partway puts back those already made.
  - Opening uses `MediaStore.SetRequireOriginal`, which needs `ACCESS_MEDIA_LOCATION` to keep the place a photo was taken.
- **The folder rules** live in shared code (`MediaFileSystem`): photos go only inside DCIM, Pictures or Movies, and what is removed from the whole phone goes into `Pictures/Trovolve Removed`. Whether Android also refuses moves into or out of Download or `Android/media` (WhatsApp) has not been tried on a phone.
- **The rest of the thin layer:**
  - `AndroidPictureDecoder` (`ImageDecoder`, software allocator, asked for no colour space, with a post-processor that does nothing; Trovolve then converts a JPEG from its own profile, and Display P3 in anything else, on every core; Android converts the rest, see-through pictures among them, 64 rows at a time) and `MlKitLabeler`, given to the shared `PictureAnalyzer` in `PhoneApp`. A JPEG of 3,000 pixels or more comes at half its size where it is only to be measured (`ForMeasuring`, `AndroidPictures.IsHalved`; its full size in `DecodedPicture.Whole`). Never ask `ImageDecoder` for sRGB: Android 17 then leaves Display P3 unconverted, and without a post-processor Android 16 fails on an iPhone's gain map (ADR 0003).
  - `MediaCodecs`: the phone's HEVC decoders, for Trovolve's own HEIC reader. Only what is asked of Android is there: what each decoder lists, and a run of one, ten bits always asked for as P010. Which decoder, what it is offered, the 10 seconds and the retry are shared code (`CodecHevcDecoder`, `AndroidPictures`), tested with `StandInCodecs` and the lists of real phones. No emulator has a decoder for ten bits, so only a real phone (Firebase Test Lab: `research-test-lab-app.yml` on `research/android-real-phones` runs the app itself) runs that way, the ten-bit check picture among it (`TenBitRoute`, which keeps ten bits from hardware that reads it wrongly). A codec let go of is never touched again, or the app ends; and a picture is copied out of its buffer before that is given back, a row at a time and never a whole plane through `ArrayPool`, which keeps what it lends until Android ends the app (issue 189).
  - `NsdAdvertiser` (`NsdManager`), which keeps the screen on while offering.
  - Compressing: `AndroidMediaStore.CompressAsync`, Media3 Transformer (`Xamarin.AndroidX.Media3.Transformer`), made, started, asked its progress and cancelled on the main looper; the copy is inserted pending into the original's folder and written whole before it shows. `Presentation` is also `Android.App.Presentation`: alias the Media3 one.
  - Notifications: `AndroidNotifier` (a channel; `POST_NOTIFICATIONS` asked through `MainActivity.AskPermission` on Android 13 and later; `NoticeWorker` for one to come later; `NoticeReceiver` for Not now). A tap opens `MainActivity` with `trovolve-opens`; `OnNewIntent` tells the page (`trovolve-notice`).
  - `AndroidAccess`: Android 14's choose-some permission, and the app's settings page. The app does not ask for photos as it starts: the page asks after Welcome (`library/ask`, `MainActivity.AskForPhotosAgain`). Android stops asking once the person has said no twice.
  - Back goes back in the web view's history, which closes what the page opened last (`useBackLayer`); with nothing there it sends Escape to the page, and leaves the app when no window is open.
  - The page draws under the status and gesture bars (`SetDecorFitsSystemWindows(false)`, the bars transparent), and is told their heights as `--app-inset-top` and `--app-inset-bottom` (`UnderBars`, again on every load). The page tells the app its theme through `TrovolveBars.theme`, and the bars' icons follow it (`ShowTheme`).
- **The icon** is the adaptive icon in `Resources/mipmap-anydpi-v26/appicon.xml` (the mark's layers in `drawable/appicon_foreground.xml` and `appicon_monochrome.xml`, its background in `values/appicon_colors.xml`), which every supported version draws. Behind it `mipmap/appicon.png` is linked from `branding/app-icon.png` with `LogicalName="mipmap\appicon.png"`, because Android takes no dash in a resource's name. Notifications use `drawable/notice_icon.xml`, the mark in one colour.

## Building on Jamie's PC

- **On .NET 11 (since 2026-11-25):** the .NET 11 SDK is in `%LOCALAPPDATA%\Microsoft\dotnet`, put first on the path (`DOTNET_ROOT` and `PATH`), with its own `android` workload, installed there without admin. The app targets Android 37, whose platform is fetched into `%LOCALAPPDATA%\Android\sdk` (`-t:InstallAndroidDependencies -f net11.0-android -p:AndroidSdkDirectory=… -p:AcceptAndroidSDKLicenses=True`). It runs on CoreCLR, and Mono's `RunAOTCompilation` is refused (XA1044); `-p:PublishReadyToRun=false` makes the quicker local build:

  ```sh
  dotnet build Trovolve.Android -c Release -nodeReuse:false -p:TrovolvePage=<page out> -p:AndroidSdkDirectory="$LOCALAPPDATA/Android/sdk" \
    "-p:JavaSdkDirectory=C:\Program Files\Android\openjdk\jdk-21.0.8" -p:PublishReadyToRun=false
  ```

  The bundle Google Play takes (`-p:AndroidPackageFormat=aab`, signed) is in `docs/store-products.md`.

  For a check of the build alone, `<page out>` can be a folder holding a stand-in `index.html`. The Mono-pack workaround below was for .NET 10.
- **Its number** comes from `TrovolveVersion` (`Directory.Build.targets`), which has to run before the SDK's own `_GetAndroidPackageName`, or every build is 1. Should an SDK update rename that target, `android.yml` fails at *Check the app has its own number*.
- **What is missing (on .NET 10):** the android workload, a JDK (`C:\Program Files\Android\openjdk\jdk-21.0.8`) and the SDK (`C:\Program Files (x86)\Android\android-sdk`) came with Visual Studio. The Mono pack the build needs did not, and installing it into Program Files needs admin.
- **The workaround:** give it from a folder of its own.
  1. Unzip `Microsoft.NET.Runtime.MonoTargets.Sdk` 10.0.8 from nuget.org into `<scratch>/packs/Microsoft.NET.Runtime.MonoTargets.Sdk/10.0.8`, and `Microsoft.NET.Runtime.MonoAOTCompiler.Task` beside it.
  2. Set `DOTNETSDK_WORKLOAD_PACK_ROOTS=<scratch>`.
  3. Build:

  ```powershell
  dotnet build Trovolve.Android -c Release -nodeReuse:false "-p:TrovolvePage=<page out>" `
    "-p:JavaSdkDirectory=C:\Program Files\Android\openjdk\jdk-21.0.8" "-p:AndroidSdkDirectory=C:\Program Files (x86)\Android\android-sdk" `
    -p:RunAOTCompilation=false -p:AndroidEnableProfiledAot=false
  ```

  Ahead-of-time compilation would also want four large cross-compiler packs, so locally it is turned off. GitHub's build has it.
- **No emulator here:** the PC has no hypervisor, and turning one on needs admin and a restart.

## `android.yml`

- Runs whole at Android 11, 14, 16 and 17 (API 30, 34, 36 and 37.0), one job each.
- Builds for `android-x64` with four PNG samples, one of 48 megapixels, built in (`-p:TrovolveSamples`).
- Installs the app with `adb install -g`, which grants its permissions, and starts it with `--ez selfcheck true`.
- The app adds the samples to `DCIM/Camera` as its own, then runs the check.
- Runs the account's stand-in servers (`node e2e/accounts-server.mjs`) on the machine, reached from the emulator through `adb reverse`.
- Waits for `/sdcard/Android/data/com.lostcreekforge.trovolve/files/self-check.json` to say `"finished":true`.
- `adb install -g` gives the app every permission its manifest names, so the self-check says nothing of whether the app asks for them. Android 17's local network (`ACCESS_LOCAL_NETWORK`) is one it does not ask for yet (issue 209).
- Then the lasting check (`StandInCheck`, started with the extra `standin` naming a folder of the emulator's): the app waits until a known HEIC decodes, reads the stand-in set and writes `stand-in-readings.jsonl` beside its report, and the tests on the machine hold it to Magick.NET (`The_Android_App_Finds_…`, which writes `score-android.md`). TIFF, ten bits, 4:2:2, 4:4:4 and HDR have to stay unread there, as no emulator has a maker's decoder for them; files wider than 4,096 pixels may. Every file left unread has to wait, for the right reason (`waits` in the readings), and all 12 TIFF are among them.
- The emulator step runs one line at a time, so what it does is written out as `self-check.sh` first.
