# ASCII for Windows PowerShell 5.1. Pass user text as arguments, not command text.
[CmdletBinding()]
param(
    [ValidateSet('L1','L2','L3')][string]$Level,
    [string[]]$Feature,
    [switch]$List, [switch]$Plan, [switch]$Last, [switch]$Force, [switch]$Help
)
$ErrorActionPreference = 'Stop'
$argv = @('-X','utf8','-B','-m','tools.test_lib.runner')
if ($Level) { $argv += '--level=' + $Level.ToUpperInvariant() }
if ($PSBoundParameters.ContainsKey('Feature')) { $argv += '--feature=' + ($Feature -join ',') }
foreach ($flag in 'List','Plan','Last','Force','Help') {
    if ($PSBoundParameters[$flag]) { $argv += '--' + $flag.ToLowerInvariant() }
}
Push-Location (Join-Path $PSScriptRoot '..')
try {
    & python @argv
    $code = $LASTEXITCODE
} finally {
    Pop-Location
}
exit $code
