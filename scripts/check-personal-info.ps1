$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$blockedFileNames = @(
  "latest.tsv",
  "daily-snapshots.tsv",
  "snapshots.csv",
  "cleanup-log.txt",
  "startup-log.txt"
)

$blockedPatterns = @(
  "C:\\Users\\[A-Za-z0-9._-]+",
  "AIza[0-9A-Za-z_-]{20,}",
  "AQ\.[A-Za-z0-9_-]{20,}",
  "sk-[A-Za-z0-9_-]{20,}",
  "api[_-]?key\s*[:=]",
  "secret\s*[:=]",
  "token\s*[:=]"
)

$ignoredDirs = @(".git", "artifacts", "bin", "obj", ".vs")
$failures = New-Object System.Collections.Generic.List[string]

Get-ChildItem -LiteralPath $repoRoot -Recurse -Force -File | ForEach-Object {
  $file = $_
  $relative = $file.FullName.Substring($repoRoot.Length).TrimStart("\")
  $parts = $relative -split "[\\/]"
  if ($parts | Where-Object { $ignoredDirs -contains $_ }) {
    return
  }

  if ($blockedFileNames -contains $file.Name) {
    $failures.Add("Blocked local data file: $relative")
    return
  }

  $extension = $file.Extension.ToLowerInvariant()
  if (@(".exe", ".dll", ".png", ".jpg", ".jpeg", ".gif", ".ico", ".zip") -contains $extension) {
    return
  }

  $text = Get-Content -LiteralPath $file.FullName -Raw -ErrorAction SilentlyContinue
  foreach ($pattern in $blockedPatterns) {
    if ($text -match $pattern) {
      $failures.Add("Pattern '$pattern' matched in $relative")
    }
  }
}

if ($failures.Count -gt 0) {
  $failures | ForEach-Object { Write-Host $_ }
  throw "Personal-info check failed."
}

Write-Host "Personal-info check passed."
