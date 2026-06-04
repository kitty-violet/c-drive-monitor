# Cleanup Policy

C Drive Monitor is intentionally conservative. It is a visibility tool first and a cleanup tool second.

## Always Manual

Cleanup never runs automatically.

The user must:

1. Open the `Cleanup` page.
2. Click `Estimate`.
3. Select one or more checkbox items.
4. Confirm the warning dialog.

## Current Cleanup Allowlist

Only exact paths returned by the app's cleanup allowlist are eligible for deletion:

- `%USERPROFILE%\AppData\Local\Temp`
- `%USERPROFILE%\AppData\Local\Google\Chrome\User Data\Default\Cache`
- `%USERPROFILE%\AppData\Local\Google\Chrome\User Data\Default\Code Cache`
- `%USERPROFILE%\AppData\Local\Google\Chrome\User Data\Default\GPUCache`
- `%USERPROFILE%\AppData\Local\Microsoft\Edge\User Data\Default\Cache`
- `%USERPROFILE%\AppData\Local\Microsoft\Edge\User Data\Default\Code Cache`
- `%USERPROFILE%\AppData\Local\Microsoft\Edge\User Data\Default\GPUCache`
- `%USERPROFILE%\AppData\Local\pip\Cache`
- `%USERPROFILE%\AppData\Local\npm-cache`
- `%USERPROFILE%\AppData\Roaming\Code\CachedExtensionVSIXs`

## Explicitly Not Cleaned

The app does not clean:

- Windows system folders.
- Program Files.
- Package installer caches outside the allowlist.
- WPSDrive or Kingsoft/WPS application data.
- QQ or Tencent application data.
- Autodesk folders.
- JetBrains folders.
- MathWorks folders.
- Arbitrary user documents, downloads, pictures, videos, or desktop files.

## Deletion Behavior

- Files are deleted best-effort.
- Locked files are skipped and logged.
- Reparse points are not followed.
- Empty directories under an allowed cleanup target may be removed.
- The allowed cleanup target root itself is preserved.

## Adding a New Cleanup Target

A new cleanup target must be:

- Cache-like and reproducible by the owning app.
- Limited to a precise path.
- Documented here.
- Exposed in the UI as an opt-in checkbox.
- Covered by the personal-info check if it risks local path leaks.
