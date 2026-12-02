# SnapShelf Microsoft Store Submission

**Last updated:** 29 November 2026

This file is the operational record for submitting SnapShelf to the Microsoft Store through Partner Center. SnapShelf is a WinUI 3/MSIX Windows app, so the Apple App Store and App Store Connect do not apply.

## Partner Center Product

| Field | Value |
|---|---|
| Reserved product name | `SnapShelf: Action Shelf & File Engine` |
| App Store ID | `9NZLWXRQ8WMB` |
| Partner Center submission ID | `1152921505702537190` |
| Package identity | `PreetamShenoy.SnapShelfActionShelfFileEngine` |
| Publisher | `CN=9EB9AD0D-A7E1-41FE-9350-58CBA5BDD1DC` |
| Publisher display name | `Preetam Shenoy` |
| Package family name | `PreetamShenoy.SnapShelfActionShelfFileEngine_2rp36cd9831vm` |
| Package version | `1.0.0.0` submitted; `1.0.1.0` in source (see Release Blocker) |
| Pro durable add-on | `SnapShelfPro` |
| Pro Store ID | `9MWKBQ8GPK5B` |
| Pro price | USD `$2.99`, one time |
| Support contact | GitHub Issues (see Store URLs below) |

App submission 1 is in certification. Track it on the product overview:

`https://partner.microsoft.com/en-us/dashboard/products/9NZLWXRQ8WMB/overview`

## Package Being Submitted

**Source:** commit `79afa715ecdd23665e0a1b27d9e33648559cef32` plus the pre-upload quality fixes listed below, committed on this branch as "Fix scaled-display shelf layout and record the Store submission".

**Upload only this file:**

`src/SnapShelf.App/AppPackages/Store/x64/SnapShelf.App_1.0.0.0_x64_Test/SnapShelf.App_1.0.0.0_x64.msix`

The `_Test` suffix belongs only to the build output folder. The MSIX itself is the unsigned Store package that Partner Center validates and signs.

| Check | Result |
|---|---|
| Size | 111,088,468 bytes (105.94 MB) |
| SHA-256 | `AD88FE748E9D201D37A2E510CD6E2984B6EF985F1BBB27F7D256D1EBA688ED1B` |
| Architecture | x64 |
| Package identity | Correct |
| Publisher | Correct |
| Version | `1.0.0.0` |
| Display name | Correct |
| Pro Store ID embedded | Yes |
| Build result | Succeeded; the only warning is the expected optional-symbols warning for missing `mspdbcmf.exe` |

Do not upload Microsoft Windows App Runtime packages from a `Dependencies` folder. SnapShelf is self-contained and the Store package above is the intended upload.

## Pre-upload Quality Fixes

Found during the packaged visual walkthrough on a 150% (144 DPI) display and fixed before upload:

1. **Shelf too small on scaled displays.** The 500 x 660 default was applied as physical pixels, so at 150% the shelf opened at 333 x 440 effective pixels and the first-run **Choose files** and **Paste** buttons were clipped out of view. The default is now scaled by the window DPI and capped to the monitor work area (`WindowMessageHooks.ScaleToPhysicalPixels`).
2. **System Close button covered the Hide button.** The custom title bar now collapses the system caption buttons (`TitleBarHeightOption.Collapsed`); the title bar still hit-tests as a drag area and the top edge still resizes.
3. **Unnamed offline-action buttons.** PDF Merge, Compress PDF, Convert images, Phone drop, and Create ZIP had empty accessible names; all 23 buttons now have names.
4. **Auto-catch screenshots was on by default.** `PRIVACY.md` (published at the pinned commit) says screenshots are caught only after the user turns the feature on, so the default is now off. A unit test pins this.
5. **Settings link label.** "Updates & App #2 Waitlist" now reads "updates and support on GitHub", matching where the link goes.

## Verification

- Release tests: **16/16 passed** on 29 November 2026 (15 existing plus the auto-catch default test).
- Release app build: passed with no code warnings or errors.
- Generated package manifest and file list are identical to the earlier WACK-passed build; only code changed. Identity, publisher, version, architecture, display name, desktop device family, and capabilities are correct.
- Packaged `SnapShelf.Core.dll` inspected: Pro add-on Store ID `9MWKBQ8GPK5B` is present.
- Windows App Certification Kit on the previous build (SHA-256 `E5CEACA2…879391`): **overall PASS, `PARTIAL_RUN=FALSE`**, 22 of 24 tests passed. The two failures are optional tests and known false positives for self-contained WinUI 3 desktop apps: *General metadata correctness* (`Microsoft.UI.Xaml.winmd` shares GUIDs with `Windows.UI.Xaml`) and *Blocked executables* (`Process.Start`/`ShellExecute` used to open files and folders). WACK on the final build: **not run**. The elevation (UAC) prompt was cancelled. The manifest and file list are unchanged, and Partner Center runs its own certification checks.
- Packaged-app smoke test (registered in Developer Mode): launches from Start, stays running, and a second launch hands off to the running instance, which restores the shelf even if it was minimized. Shelf data is written to the package's private `LocalCache`, matching `PRIVACY.md`.
- Visual walkthrough of the final build at 150% scaling (UI Automation plus captures of the SnapShelf window only): first-run shelf, **See it work** demo, offline actions panel, Pro dialog (Buy / Restore / Not now), and Settings (no Developer Pro Preview toggle in Release; auto-catch off on a clean install). Tray menu and the physical shake gesture were not exercised.

## Store URLs and Listing Inputs

Until a dedicated GitHub Pages site is published, use the permanent public policy page tied to the packaged commit:

- Privacy policy: `https://github.com/preethamshenoy-ai/SnapShell/blob/79afa715ecdd23665e0a1b27d9e33648559cef32/PRIVACY.md`
- Support contact entered in Partner Center: `https://github.com/preethamshenoy-ai/SnapShell/issues` (a personal email is deliberately kept out of Partner Center and this public repo)
- Website: `https://github.com/preethamshenoy-ai/SnapShell`

### en-US listing to enter (after the package upload adds English)

- **Short description:** Park files while you switch windows. Merge, compress, convert, ZIP, or send files over Wi-Fi without cloud uploads.
- **Search terms (6 in use; 7 max):** `file shelf`, `drag and drop`, `pdf merge offline`, `exif remover`, `wifi file transfer`, `encrypted zip`. Store policy 10.1.3 forbids other products' titles as keywords, so `windows 11 utility` was removed after certification flagged it. Never use "Windows", "Windows 11" or any other product name in a keyword.
- **Screenshots (1920 x 1080 PNG, in this order):** `StoreAssets/Screenshots/01-shelf-with-actions.png`, `02-summon-anywhere.png`, `03-pro-offline-toolkit.png`, `04-private-by-design.png`. Each is a capture of the SnapShelf window only, on a plain background.
- **Description:** the playbook text, with "($2.99 once)" replaced by "(one-time purchase)" so the copy is accurate in every market's currency.

The English description, feature positioning, search keywords, privacy declaration, restricted-capability rationale, and launch checklist are in `StoreAssets/microsoft_store_listing_and_launch.md`.

Use these core Partner Center choices unless the publisher decides otherwise:

- Category: **Productivity**.
- Price: **Free** app with a durable `$2.99` Pro add-on.
- Device family: **Windows 10/11 Desktop only**; do not opt into future device families automatically.
- Markets: all available markets.
- Visibility: public and discoverable.
- Screenshots: at least one real PNG, 1366 x 768 or larger; four are recommended.
- Age rating: utility/productivity app, no user-to-user communication; disclose the in-app purchase.

### Restricted-capability justification

Partner Center limits this field to 500 characters. Submitted text (459 characters):

> SnapShelf is a WinUI 3 desktop app packaged with MSIX; runFullTrust is the standard capability for packaged desktop execution. It provides the global Alt+Shift+D hotkey, drag-shake mouse gesture, system tray icon, clipboard screenshot listener, and user-initiated local file operations. Network access is used only when the user starts a temporary phone-drop server on the local Wi-Fi. No account is required and file contents are never sent to the developer.

### Certification notes

> No account is required. Press Alt+Shift+D or use the tray icon to show the shelf. Choose files, paste an item, or drag files onto the shelf, then drag one item or everything into another desktop app. The shelf itself is free. The Pro dialog describes the durable SnapShelf Pro add-on, which unlocks offline PDF merge/compression, image conversion and metadata removal, a user-started local Wi-Fi phone drop, automatic screenshot capture, encrypted ZIP creation, and persistent project shelves. Local Wi-Fi transfer is started explicitly by the user and stops with the app. All file processing is local.

## Current Status

**The app is in certification with `1.0.1.0`** (resubmitted 3 December 2026). The 30 November submission failed certification on one listing issue: Store policy 10.1.3 flagged the search term `windows 11 utility` as another product's title. That keyword was removed, leaving six, and nothing else changed. Earlier, the original `1.0.0.0` certification was cancelled at Pre-processing so the `1.0.1.0` package, which has the Pro license fix, could replace it. Microsoft says certification usually takes a few hours and can take up to 3 business days. The app publishes automatically as soon as it passes.

## Release Blocker for Selling Pro: Ship 1.0.1.0 First

Package `1.0.0.0` (in certification) cannot recognize a Pro purchase after a restart. `ProLicenseService.RefreshAsync` looked up `StoreAppLicense.AddOnLicenses` by the add-on's product Store ID (`9MWKBQ8GPK5B`), but Microsoft keys that dictionary by **SKU** Store ID (`9MWKBQ8GPK5B/000N`). The exact lookup never matches, so a buyer gets Pro until they close SnapShelf, then loses it, and **Restore** reports "No active SnapShelf Pro license found". That means refunds and one-star reviews.

The fix matches the product prefix (`ProLicenseService.IsProAddOnSku`, with unit tests), and the package version is now `1.0.1.0`. Nobody can buy Pro yet, because the add-on can only be submitted once the app is published. Keep it that way until `1.0.1.0` is live.

### 1.0.1.0 package (next upload)

Built on 30 November 2026 from commit `82a9340` with:

```powershell
dotnet publish src/SnapShelf.App/SnapShelf.App.csproj -c Release -p:Platform=x64 -p:GenerateAppxPackageOnBuild=true '-p:AppxPackageDir=AppPackages\Store\x64\'
```

**Upload only this file:**

`src/SnapShelf.App/AppPackages/Store/x64/SnapShelf.App_1.0.1.0_x64_Test/SnapShelf.App_1.0.1.0_x64.msix`

| Check | Result |
|---|---|
| Size | 111,089,070 bytes (105.94 MB) |
| SHA-256 | `954C83D20EB6CC4E1953C37248DD5FE6687F279DC5C84E620189C2D2CC790D85` |
| Identity | `PreetamShenoy.SnapShelfActionShelfFileEngine`, `CN=9EB9AD0D-A7E1-41FE-9350-58CBA5BDD1DC`, version `1.0.1.0`, x64 |
| Display name | `SnapShelf: Action Shelf & File Engine` |
| Device family | `Windows.Desktop`, min `10.0.19041.0` |
| Capabilities | `internetClient`, `privateNetworkClientServer`, `runFullTrust` (unchanged) |
| File list | Identical to the `1.0.0.0` package |
| Pro fix embedded | `SnapShelf.Core.dll` contains `IsProAddOnSku`, the add-on ID `9MWKBQ8GPK5B`, and the SKU prefix `9MWKBQ8GPK5B/` |
| Release gating | `SnapShelf.App.dll` has no Developer Pro Preview toggle |
| Build result | Succeeded; the only warning is the expected optional-symbols warning for missing `mspdbcmf.exe` |
| WACK | Not run on this build (it needs an elevated prompt). The manifest and file list match the WACK-passed `1.0.0.0` build. |

## Remaining Submission Steps

1. Watch the app's certification result in Partner Center (or the notification email). If it fails, fix what the report names and resubmit.
2. ~~Build the `1.0.1.0` Store MSIX and swap it in for `1.0.0.0`.~~ Done 30 November 2026; `1.0.1.0` is in certification.
3. After `1.0.1.0` is **published**, open the `SnapShelfPro` add-on submission (`9MWKBQ8GPK5B`, submission `1152921505702536348`) and click **Submit to the Store**. All of its sections are already Complete; Partner Center blocks add-on submission until the parent app is published.
4. Once both are live, install SnapShelf from the Store on a clean account, buy Pro, **close SnapShelf from the tray and relaunch it**, and confirm Pro is still unlocked. Then confirm **Restore** on a second PC or account.

## Submission Log

| Date | Who | Step | Result |
|---|---|---|---|
| 2026-11-29 | Codex | Read sibling ScreenCue, NeuroOrbit, PeteAstro, and SpyLog submission records | Confirmed the proven process is Microsoft Partner Center/MSIX, not Apple App Store Connect. |
| 2026-11-29 | Codex | Verified Partner Center state | Existing SnapShelf submission `1152921505702537190` found on the Properties page. |
| 2026-11-29 | Codex | Verified source and Store identity | Clean commit `79afa71`; reserved identity and app/Pro Store IDs match source and tests. |
| 2026-11-29 | Codex | Ran Release tests | 15 passed, 0 failed, 0 skipped. |
| 2026-11-29 | Codex | Built Store MSIX | x64 `1.0.0.0` package built successfully; expected optional-symbols warning only. |
| 2026-11-29 | Codex | Inspected Store MSIX | Identity, publisher, architecture, version, capabilities, size, hash, and embedded Pro Store ID verified. |
| 2026-11-29 | Codex | Connected to the signed-in Partner Center session | The product page exists, but this Codex desktop version cannot attach browser control because it lacks the required network-policy interface. Portal edits and upload remain pending until Codex is updated or the publisher completes them manually. |
| 2026-11-29 | Claude | Ran WACK on the upload MSIX | Overall PASS, full run; only the two optional known false positives failed. |
| 2026-11-29 | Claude | Smoke-tested the upload MSIX | Launch, stability, and single-instance relaunch verified. Visual walkthrough pending access. |
| 2026-11-29 | Claude | App: Pricing and availability | Complete. Free base price (USD 0), all 240 markets, public and discoverable, release as soon as possible. |
| 2026-11-29 | Claude | App: Properties | Complete. Productivity, secondary Utilities + tools; personal information declared with the commit-pinned privacy URL; website and support contact set to the GitHub repo and its Issues page (no personal email entered). |
| 2026-11-29 | Claude | App: Age ratings | Questionnaire answered (All Other App Types; no user-to-user sharing; digital purchases yes, no loot boxes; all else no). Preview: Everyone / PEGI 3 / IARC 3+ (Brazil 14 for in-app purchases). **Publisher must tick the IARC Terms and age-of-majority box and Save.** |
| 2026-11-29 | Claude | App: Certification notes | Saved on the Additional Testing Information page. |
| 2026-11-29 | Claude | Add-on SnapShelfPro | Properties (Forever, electronic software download, privacy URL) and Age ratings (inherits app) completed. All five add-on sections now Complete; not yet submitted. |
| 2026-11-29 | Claude | Re-checked Partner Center | IARC box still unticked and unsaved; Packages page has no upload. Both still need the publisher. |
| 2026-11-29 | Claude | Visual walkthrough at 150% scaling | Found and fixed the five pre-upload issues above; rebuilt the MSIX (SHA-256 `AD88FE74…88ED1B`) and replaced the file at the upload path. Previous build kept outside the repo as a backup. |
| 2026-11-29 | Claude | Store screenshots | Four 1920 x 1080 PNGs saved in `StoreAssets/Screenshots/`. |
| 2026-11-29 | Publisher | App: Age ratings | IARC Terms box ticked and saved; section shows Complete. |
| 2026-11-29 | Claude | App: Store listing (en-US) | English (United States) added as a listing language before upload. Description, short description, 7 keywords, 4 Desktop screenshots, copyright `© 2026 Preetam Shenoy`, and Developed by `Preetam Shenoy` saved; section shows Complete. |
| 2026-11-29 | Claude | App: Packages device family | Windows 10/11 Desktop only; "Let Microsoft decide" for future device families unticked. Saved. Packages still needs the MSIX upload. |
| 2026-11-29 | Publisher | App: Package upload | `SnapShelf.App_1.0.0.0_x64.msix` (105.9 MB, v1.0.0.0, X64, Windows.Desktop min 10.0.19041.0) uploaded and saved; **Validated**. Device family settings kept. |
| 2026-11-29 | Claude | App: Submission options | runFullTrust justification entered (459 characters, under the 500 limit) and saved. Publishing left at "as soon as it passes certification". |
| 2026-11-29 | Claude | App: Submitted for certification | All sections Complete; status now **In certification**. |
| 2026-11-29 | Claude | Add-on SnapShelfPro | All sections Complete, but Partner Center blocks submission until the parent app is published. Not submitted. |
| 2026-11-30 | Claude | PR #2 review | Found that `1.0.0.0` loses a paid Pro unlock on restart (`AddOnLicenses` is keyed by SKU Store ID). Fixed in `82a9340`, package bumped to `1.0.1.0`; 25/25 tests pass. |
| 2026-11-30 | Claude | Built `1.0.1.0` Store MSIX | Built and inspected (SHA-256 `954C83D2…790D85`); identity, version, capabilities and file list correct, and the fix is embedded. Not uploaded. |
| 2026-11-30 | Claude | App: Cancelled certification | At the publisher's request, cancelled Submission 1 (`1.0.0.0`) while it was still at Pre-processing. Status is now **In draft**, and all other sections are kept. |
| 2026-11-30 | Publisher | App: Package upload | `SnapShelf.App_1.0.1.0_x64.msix` (105.9 MB, v1.0.1.0, X64) uploaded in place of `1.0.0.0`; **Validated**. |
| 2026-11-30 | Claude | App: Packages device family | The upload had re-ticked "Let Microsoft decide" for future device families. Unticked it again (Windows 10/11 Desktop only) and saved; confirmed after a reload. All sections Complete. |
| 2026-11-30 | Claude | App: Submitted for certification | At the publisher's request, resubmitted Submission 1 with `1.0.1.0`. Status is now **In certification**. |
| 2026-12-03 | Claude | App: Certification result | **Failed** (report a1a708db). Only finding: policy 10.1.3 Search Terms, because `windows 11 utility` is another product's title. Package, capabilities, privacy and age rating raised no issues. |
| 2026-12-03 | Claude | App: Store listing (en-US) | At the publisher's request, removed the `windows 11 utility` keyword, leaving six, and saved; confirmed after a reload. Clicking the chip's x only hides it, so it had to be deleted with Backspace in the Keywords box. |
| 2026-12-03 | Claude | App: Resubmitted for certification | At the publisher's request. Status is **In certification**. |
