# Release Checklist

Before publishing a release:

1. Run the build script.
2. Run the personal-info check script.
3. Run the package script.
4. Open the packaged app on a test machine or throwaway Windows profile if possible.
5. Confirm the cleanup page opens first.
6. Confirm cleanup targets are only the documented allowlist.
7. Confirm no local scan files, logs, screenshots, backup files, or API keys are in the repository.
8. Upload only `artifacts/dist/CDriveMonitor.zip` or the GitHub Actions artifact.
