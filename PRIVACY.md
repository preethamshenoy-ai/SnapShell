# SnapShelf Privacy Policy

_Last updated: 29 November 2026_

SnapShelf ("the app") is a Windows utility published by Preetam Shenoy. This policy explains what the app does with your information.

## Summary

SnapShelf has no app accounts, advertising, analytics, or telemetry. The files, clipboard content, and screenshots you choose to work with can contain personal information. SnapShelf processes them on your PC and sends shared files to another device only when you start a Wi-Fi QR Phone Drop. The developer does not receive that content.

## Files you work with

- Files, folders, links, and text you place on the shelf stay on your PC. PDF merging and compression, image conversion, metadata (EXIF/GPS) removal, and ZIP creation run entirely on your device, and files are never uploaded to the internet.
- The app saves shelf contents and settings in its local Windows app data so they are available after a restart. Use **Clear shelf** to remove staged entries. Output files and saved screenshots can be viewed and deleted in File Explorer. Settings and clipboard captures are stored under `%LOCALAPPDATA%\SnapShelf` for an unpackaged build or under the package's local cache for a Store installation.

## Local Wi-Fi QR Phone Drop (optional)

When you start a Wi-Fi QR Phone Drop, SnapShelf runs a temporary web server on your PC so that a phone on the same local network can download the files you chose to share. Files travel directly from your PC to the device that opens the link. They do not pass through the internet or any server operated by the developer.

- Each drop link contains a random access code. Only the files on your shelf when you started the drop can be downloaded through it.
- The transfer uses plain HTTP on your local network. Anyone on the same network who has the link can download the shared files while the drop is running. Only use this feature on networks you trust.
- Select **Stop** in the phone-drop panel or exit SnapShelf from the tray to stop the server. Hiding the shelf leaves SnapShelf running in the tray.

## Screenshots and clipboard (optional, Pro)

If you turn on Auto-Catch Windows Screenshots, SnapShelf watches your clipboard and your `Pictures\Screenshots` folder for new screenshots and adds them to the shelf. The screenshots stay on your PC.

## Purchases

The optional SnapShelf Pro upgrade is sold through the Microsoft Store. Microsoft processes the payment and tells the app whether you own Pro. The developer does not receive your payment details. [Microsoft's Privacy Statement](https://privacy.microsoft.com/privacystatement) covers Microsoft Store purchases.

## Children

SnapShelf does not knowingly collect information from anyone, including children.

## Changes to this policy

If the app's handling of information changes, this policy will be updated and the date above revised.

## Contact

For privacy questions, open an issue at <https://github.com/preethamshenoy-ai/SnapShell/issues>.
