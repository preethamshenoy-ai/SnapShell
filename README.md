# SnapShelf

**A private drag shelf with useful offline file actions for Windows 11.**

Park files while you switch windows, then drag them out—or merge, compress, convert, ZIP, and send them without a cloud upload.

## Features Built

### Free Core
- **Shake-to-Pop Floating Shelf (`WH_MOUSE_LL`):** Shake the cursor while dragging any file, folder, URL, or text to summon a native WinUI 3 shelf beside the pointer.
- **Global Hotkey & System Tray:** Press `Alt+Shift+D` anytime (ideal for trackpad users) or click the system tray icon to toggle/hide SnapShelf.
- **Drag-In & Drag-Out Staging:** Collect items from different places and drag one—or the entire shelf—into Explorer, a browser, chat, or email.

### Pro Features ($2.99 Lifetime Unlock via `Windows.Services.Store.StoreContext`)
1. **Offline PDF Merge & Compress:** Merge PDFs and images (PNG/JPG/WebP/BMP/HEIC) locally into one PDF, or reduce image-heavy PDFs without cloud uploads.
2. **Batch Image Convert & EXIF Strip:** Convert HEIC, PNG, BMP, or WebP files to compressed JPG, PNG, or WebP while honoring EXIF orientation and stripping GPS, camera, and XMP/IPTC metadata.
3. **Local Wi-Fi Phone Drop:** Open a private, temporary download page that a nearby iPhone or Android phone can reach by scanning a QR code.
4. **Auto-Catch Windows Screenshots:** Listens for `WM_CLIPBOARDUPDATE` (`Win+Shift+S`) and `Pictures\Screenshots` captures to automatically stage screenshots onto the shelf.
5. **Smart ZIP & Persistent Project Shelves:** Bundle scattered files and folders into clean or AES-256 password-protected `.zip` archives, and organize color-coded persistent shelves saved in `%LOCALAPPDATA%\SnapShelf\state.json`.

## Project Structure
- [SnapShelf.sln](SnapShelf.sln)
- [src/SnapShelf.Core](src/SnapShelf.Core/SnapShelf.Core.csproj) — Offline PDF, Image/EXIF, Smart ZIP, LAN HTTP/QR, Shake Detector, Persistence, and Store License services.
- [src/SnapShelf.App](src/SnapShelf.App/SnapShelf.App.csproj) — WinUI 3 (Windows App SDK 1.8) Mica floating shelf, Win32 hooks, system tray, and MSIX manifest.
- [tests/SnapShelf.Core.Tests](tests/SnapShelf.Core.Tests/SnapShelf.Core.Tests.csproj) — xUnit verification suite covering all engines.

## Build & Test
```powershell
dotnet restore SnapShelf.sln -p:Platform=x64
dotnet test tests/SnapShelf.Core.Tests/SnapShelf.Core.Tests.csproj -p:Platform=x64 --no-restore
dotnet build src/SnapShelf.App/SnapShelf.App.csproj -p:Platform=x64 --no-restore
```

## MSIX Packaging & Store Setup
1. Partner Center IDs are already configured, so there are no placeholders to replace:
   - App Store ID `9NZLWXRQ8WMB` (`AppStoreId`) and Pro add-on Store ID `9MWKBQ8GPK5B` (`ProAddOnStoreId`) in `src/SnapShelf.Core/Services/ProLicenseService.cs`.
   - Package identity `PreetamShenoy.SnapShelfActionShelfFileEngine` with publisher `CN=9EB9AD0D-A7E1-41FE-9350-58CBA5BDD1DC` in `src/SnapShelf.App/Package.appxmanifest`.
   - `tests/SnapShelf.Core.Tests/ProLicenseServiceTests.cs` pins both Store IDs so a placeholder cannot slip back in.
2. To test Pro features without Microsoft Store association, run a **Debug** build, open **Settings** in SnapShelf, and turn on **Developer Pro Preview**. The toggle is compiled out of Release builds, where Pro unlocks only through a Store purchase or **Restore Purchase**.
3. Publish MSIX for Store certification:
```powershell
dotnet publish src/SnapShelf.App/SnapShelf.App.csproj -c Release -p:Platform=x64 -p:GenerateAppxPackageOnBuild=true
```
