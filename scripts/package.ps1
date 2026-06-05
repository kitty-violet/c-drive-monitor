$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
$artifacts = Join-Path $repoRoot "artifacts"
$bin = Join-Path $artifacts "bin"
$dist = Join-Path $artifacts "dist"
$packageRoot = Join-Path $dist "CDriveMonitor"
$zipPath = Join-Path $dist "CDriveMonitor.zip"
$shaPath = "$zipPath.sha256"

function Assert-UnderRepo {
  param([string]$Path)

  $fullPath = [System.IO.Path]::GetFullPath($Path)
  $fullRoot = [System.IO.Path]::GetFullPath($repoRoot).TrimEnd("\") + "\"
  if (-not $fullPath.StartsWith($fullRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "Refusing to modify path outside repository: $fullPath"
  }
}

& (Join-Path $repoRoot "scripts\build.ps1") -OutputDir $bin

Assert-UnderRepo $packageRoot
Assert-UnderRepo $zipPath
Assert-UnderRepo $shaPath

if (Test-Path $packageRoot) {
  Remove-Item -LiteralPath $packageRoot -Recurse -Force
}

New-Item -ItemType Directory -Force -Path $packageRoot | Out-Null
Copy-Item -LiteralPath (Join-Path $bin "CDriveMonitor.exe") -Destination $packageRoot -Force

foreach ($file in @("README.md", "LICENSE", "CHANGELOG.md", "SECURITY.md")) {
  Copy-Item -LiteralPath (Join-Path $repoRoot $file) -Destination $packageRoot -Force
}

Copy-Item -LiteralPath (Join-Path $repoRoot "docs") -Destination (Join-Path $packageRoot "docs") -Recurse -Force

if (Test-Path $zipPath) {
  Remove-Item -LiteralPath $zipPath -Force
}
if (Test-Path $shaPath) {
  Remove-Item -LiteralPath $shaPath -Force
}

Compress-Archive -Path (Join-Path $packageRoot "*") -DestinationPath $zipPath
$hash = Get-FileHash -LiteralPath $zipPath -Algorithm SHA256
Set-Content -LiteralPath $shaPath -Value ($hash.Hash + "  " + (Split-Path -Leaf $zipPath)) -Encoding ASCII
Write-Host "Packaged: $zipPath"
Write-Host "SHA256: $shaPath"
