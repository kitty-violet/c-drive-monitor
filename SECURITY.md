# Security Policy

## Supported Versions

The `main` branch is the supported development line.

## Reporting a Vulnerability

Please open a GitHub issue with:

- What happened.
- What version or commit you used.
- Steps to reproduce.
- Whether data deletion, path traversal, or unexpected cleanup behavior was involved.

Do not include personal scan logs or private paths in public issues. Redact usernames, account names, and file paths when possible.

## Security Principles

- No telemetry or network calls.
- No automatic cleanup.
- No cleanup outside the documented allowlist.
- No following reparse points while measuring or deleting.
- Cleanup failures are logged locally and do not stop the whole operation.
