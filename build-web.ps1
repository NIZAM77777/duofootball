# Builds the CrazyGames web version (Builds/WebGL + Builds/GoalRushArena-CrazyGames.zip).
#
# The browser version plays friends matches peer to peer and never uses Unity's online packages (Netcode,
# Transport, Sessions, Cloud Save, Leaderboards), so they are left out of this build: that removes several
# megabytes of code from the download. The project's package list is put back afterwards, whatever happens.
#
# Usage: .\build-web.ps1
$ErrorActionPreference = "Stop"
$env:UNITY_NO_AGENT_HINTS = 1
$root = $PSScriptRoot
$manifest = Join-Path $root "Packages\manifest.json"
$lock = Join-Path $root "Packages\packages-lock.json"
$keep = Join-Path $root "Library\mfr-web-build"
New-Item -ItemType Directory -Force $keep | Out-Null
Copy-Item $manifest (Join-Path $keep "manifest.json") -Force
if (Test-Path $lock) { Copy-Item $lock (Join-Path $keep "packages-lock.json") -Force }

$appOnly = @(
  "com.unity.netcode.gameobjects", "com.unity.transport", "com.unity.services.multiplayer",
  "com.unity.services.cloudsave", "com.unity.services.leaderboards", "com.unity.pipeline"
)
$code = 1
try {
  $json = Get-Content $manifest -Raw -Encoding UTF8 | ConvertFrom-Json
  foreach ($name in $appOnly) { $json.dependencies.PSObject.Properties.Remove($name) }
  $text = $json | ConvertTo-Json -Depth 10
  [System.IO.File]::WriteAllText($manifest, $text, (New-Object System.Text.UTF8Encoding($false)))

  $log = Join-Path $root "Logs\webgl-build.log"
  unity run $root --editor-version 6000.3.11f1 -- -buildTarget WebGL -executeMethod MFR.Editor.BuildScript.BuildWebGL -logFile $log
  $code = $LASTEXITCODE
  Select-String -Path $log -Pattern "\[MFR\]" | Select-Object -Last 8 | ForEach-Object { $_.Line }
}
finally {
  Copy-Item (Join-Path $keep "manifest.json") $manifest -Force
  if (Test-Path (Join-Path $keep "packages-lock.json")) { Copy-Item (Join-Path $keep "packages-lock.json") $lock -Force }
  "Package list restored."
}
exit $code
