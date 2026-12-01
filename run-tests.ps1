# Runs Unity tests in batch mode. Usage: .\run-tests.ps1 [EditMode|PlayMode] [filter]
param([string]$Mode = "EditMode", [string]$Filter = "")
$ErrorActionPreference = "Continue"
$env:UNITY_NO_AGENT_HINTS = 1
$out = Join-Path $PSScriptRoot "TestResults\$Mode.xml"
New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null
Remove-Item $out -ErrorAction SilentlyContinue
$args2 = @($PSScriptRoot, "--editor-version", "6000.3.11f1", "--mode", $Mode, "--output", $out, "--timeout", "1800", "--no-banner")
if ($Filter) { $args2 += @("--filter", $Filter) }
unity test @args2 2>$null | Select-Object -Last 30
$code = $LASTEXITCODE
if (Test-Path $out) {
  [xml]$x = Get-Content $out
  $r = $x.'test-run'
  "RESULT: total=$($r.total) passed=$($r.passed) failed=$($r.failed) skipped=$($r.skipped)"
  $x.SelectNodes("//test-case[@result='Failed']") | ForEach-Object { "FAILED: $($_.fullname)`n  $($_.failure.message.'#cdata-section')" }
}
exit $code
