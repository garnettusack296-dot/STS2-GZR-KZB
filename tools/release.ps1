# Keep this wrapper ASCII for Windows PowerShell 5.1. All user text is passed as data.
[CmdletBinding()]
param(
    [ValidateSet('Check','Doctor','Publish','RetryWorkshop','Verify','Status','Help')][string]$Action='Check',
    [ValidateSet('Both','GitHub','Workshop')][string]$Target,
    [string]$Title, [string]$Notes, [string]$NotesFile, [string]$Plan, [string]$Version,
    [switch]$Offline, [switch]$ViaApi
)
$ErrorActionPreference = 'Stop'
$argv = @('-X','utf8','-B', (Join-Path $PSScriptRoot 'release.py'), $Action.ToLowerInvariant())
foreach ($key in 'Target','Title','Notes','NotesFile','Plan','Version') {
    if ($PSBoundParameters.ContainsKey($key)) {
        $value = $PSBoundParameters[$key]
        if ($key -eq 'NotesFile') { $value = (Resolve-Path -LiteralPath $value).ProviderPath }
        $argv += ('--' + $key.ToLowerInvariant() + '=' + $value)
    }
}
if ($Offline) { $argv += '--offline' }
if ($ViaApi) { $argv += '--via-api' }
& python @argv
exit $LASTEXITCODE
