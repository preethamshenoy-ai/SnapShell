# SnapShelf Product and Release Status

**Status:** Ready for review and merge

**Last updated:** 29 November 2026

**Branch:** `feat/intuitive-ux-store-readiness`

**Pull request:** [#2 - Intuitive Shelf UX, EXIF orientation fix, and Microsoft Store readiness](https://github.com/preethamshenoy-ai/SnapShell/pull/2)

## Product Position

SnapShelf remains relevant as a private, native Windows action shelf: it solves the awkward gap between collecting files across windows and acting on them without uploading them to a cloud service. The sellable model is intentionally simple:

- The temporary drag-and-drop shelf is free.
- SnapShelf Pro is a one-time `$2.99` offline-toolkit unlock.
- No account, ads, analytics, recurring subscription, or developer cloud storage is required.

## Completed in This Release

### UI and UX

- Reworked the shelf into a calmer, clearer Windows 11 layout with stronger hierarchy, project tabs, readable status, and a more useful first-run state.
- Added visible drag feedback, thumbnail previews, accessible control names, clearer action results, and a compact QR phone-drop card.
- Kept `+ Files` and `Paste` available after the first item is added instead of hiding those paths with the empty state.
- Made destructive item removal and shelf clearing require confirmation.
- Simplified the Pro offer around lifetime pricing, privacy, core benefits, purchase recovery, and an easy dismissal path.
- Made new shelves stay on top by default so Explorer cannot bury the drop target during the primary workflow; users can still unpin it.
- Corrected near-cursor fallback sizing to use the actual shelf dimensions.

### Stability and Safety

- Added a single-instance entry point so duplicate processes cannot compete for the global mouse hook, hotkey, tray icon, or persisted state.
- Marshalled background download-count updates to the UI thread to prevent cross-thread WinUI failures.
- Added guarded file picker, paste, drop, and demo flows with user-visible failure messages.
- Ensured the screenshot folder watcher stops when the feature is disabled.
- Hardened persistence and window relaunch behavior.

### Store Readiness

- Added a public privacy policy and aligned Store disclosure language with local processing and user-initiated LAN sharing.
- Configured the reserved app identity and durable Pro add-on Store IDs.
- Removed Developer Preview language from Release checkout guidance.
- Updated Store listing and launch material with a clearer free-versus-Pro proposition.

## Feedback Triage

The Antigravity review was relevant and its actionable findings were applied:

- Default the shelf to always-on-top for a reliable Explorer drag workflow.
- Preserve file-picker and clipboard entry points when the shelf is populated.
- Replace stale hard-coded fallback dimensions with the current window constants.

The review also confirmed the single-instance lifecycle, UI-thread dispatch, error handling, accessibility improvements, privacy policy, and Store copy as meaningful improvements.

## Verification

- `SnapShelf.Core.Tests`: **25/25 passed** in Release and Debug (30 November 2026, after the Pro license fix).
- Debug app build: **0 warnings, 0 errors**.
- Release app build: **0 warnings, 0 errors**.
- Manual DPI and visual checks completed for the empty shelf, populated shelf, action layout, thumbnails, drag state, and Pro dialog.
- Git whitespace validation completed successfully.

## Remaining Launch Work

**Before Pro goes on sale:** publish package `1.0.1.0`. Package `1.0.0.0` loses a paid Pro unlock on restart; see the Release Blocker in `STORE-SUBMISSION.md`.

These are publishing tasks rather than code blockers:

- Upload the generated Store package in Partner Center and complete certification fields.
- Add the Pro add-on description, 300x300 icon, properties, and age rating.
- Publish the parent app before submitting the durable Pro add-on.
- Provide final Store screenshots and the public URL for `PRIVACY.md`.
