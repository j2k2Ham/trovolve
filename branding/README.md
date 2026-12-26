# trovolve brand export

Mark: direction 2a (strata gem). Wordmark: lowercase Sora 600, outlined (no font needed). Colors: the PhotoSense tokens in `PhotoSense.ReactUI/app/globals.css`.

## codebase/ — drop-in files at their repo paths

- `branding/app-icon.png`: replaces the current icon. It is 1024 × 1024 and opaque, with no alpha channel. iOS, Android, the desktop app and `/api/about/icon` all read this one file, so replacing it updates every app.
- `branding/app-icon.svg`: the vector source of the icon.
- `branding/trovolve.ico`: Windows exe icon (16–256). To use it, add `<ApplicationIcon>..\branding\trovolve.ico</ApplicationIcon>` to the csproj that builds the .exe.
- `PhotoSense.Android/Resources/drawable/shortcut_search.xml`, `shortcut_swipe.xml`, `shortcut_backup.xml`: replace the long-press shortcut icons. The color is unchanged (#006874).
- Optional Android 8+ adaptive icon: `mipmap-anydpi-v26/appicon.xml`, `drawable/appicon_foreground.xml`, `drawable/appicon_monochrome.xml`, `values/appicon_colors.xml`. Launchers then apply their own shape, and Android 13+ themed icons use the monochrome layer. Older phones still use `mipmap/appicon.png`.
- `PhotoSense.ReactUI/components/FeatureIcons.tsx`: `<FeatureIcon name="duplicates" size={24} className="text-brand" />`. It draws in the current text color, so it follows light and dark themes.
- `PhotoSense.ReactUI/components/TrovolveBrand.tsx`: `<TrovolveMark size tone="color|deep|mono" />` (switches to the 3-layer drawing below 32px), `<TrovolveWordmark height />` and `<TrovolveSplash size onDone />` (plays once, and stays still when reduced motion is on).

## svg/

The masters for the mark, app icons, lockups, feature icons (24 grid, `currentColor`) and marketing graphics.

## png/app-icons/

- iOS: all sizes, plus a dark-mode 1024 on a transparent background.
- Android: legacy mipmaps (square and round), Play Store 512, and the adaptive-icon layers.
- macOS: `AppIcon.iconset`. Rename `-2x` to `@2x`, then run `iconutil -c icns AppIcon.iconset`. Menu-bar template icon included.
- Windows: tiles, unplated versions and the .ico.
- Web: favicons, favicon.ico, apple-touch-icon, PWA 192 and 512, and maskable.

## png/

- `mark/`: the mark on a transparent background (color, deep, white, teal black) at 1024 and 256, plus the small-size version.
- `lockups/`: horizontal, stacked and wordmark-only, each for dark or light backgrounds, at 1x and 3x on transparent.
- `marketing/`: the website hero (1280 and 2560 wide), Google Play feature graphic, Open Graph image, square social post, phone launch screen and Android 12 splash icon.
- `feature-icons/dark` (#3ebfc6) and `feature-icons/light` (#007283): every feature icon at 24, 48 and 72px.

The set covers Duplicates, Similar shots, Organize, Places, Timeline, Backup, Hidden vault, Compress, Swipe to clean, Search, Removed, Best copy, Library, Needs fixing, Screenshots, Blurry, Bursts, Large videos, Lock (the sign-in and encryption-key screens), Undo, and the Clean-up categories Closed eyes, Memes, Receipts and documents and Messaging apps.

`svg/controls/`, `png/controls/` and `android/controls/` hold the standard controls: settings, share, delete, close, chevron left, right, up and down, and check. `FeatureIcon` draws them too, as `settings`, `share`, `delete`, `close`, `chevronLeft`, `chevronRight`, `chevronUp`, `chevronDown` and `check`.

The same folders also hold the navigation, status, media and security icons: back, add, more (vertical and horizontal), arrow right, sort, dropdown caret, filter, sidebar, map, list, info, warning, shield, Wi-Fi, recent (clock), play, photo, server, home, phone, tablet, Face ID and fingerprint. In `FeatureIcon` they are `arrowLeft`, `add`, `moreVertical`, `moreHorizontal`, `arrowRight`, `sort`, `caret`, `filter`, `sidebar`, `map`, `list`, `info`, `warning`, `shield`, `wifi`, `clock`, `play`, `photo`, `server`, `home`, `phone`, `tablet`, `faceId`, `fingerprint`.

## brand-kit.html

The full brand kit page as one offline file. Open it in any browser.

## android/feature-icons/

Vector drawables for all 24 feature icons. `android/controls/` has the 33 control and system icons the same way. Android vectors can't draw dashed lines, so Compress shows a solid outline.

## Not changed

App name strings ("PhotoSense" in the manifest, Info.plist, layout.tsx and so on) and package IDs.
