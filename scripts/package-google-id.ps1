[CmdletBinding()]
param([Parameter(Mandatory)][string]$Directory)
$ErrorActionPreference = 'Stop'
$ownerFile = Join-Path $env:LOCALAPPDATA 'LiveTranslatorOverlay\publisher\google-client-id.txt'
$id = $env:LIVE_TRANSLATOR_PUBLISH_GOOGLE_CLIENT_ID
if (!$id -and (Test-Path -LiteralPath $ownerFile -PathType Leaf)) {
    $id = [IO.File]::ReadAllText($ownerFile)
}
$out = Join-Path (Resolve-Path -LiteralPath $Directory).Path 'google-client-id.txt'
if (Get-ChildItem -LiteralPath $Directory -File -Force | Where-Object {
    $_.Name -in 'google-oauth.json', 'google-account.json' -or $_.Name -like 'client_secret_*.json'
}) {
    throw 'Private OAuth configuration in the publish folder. Select a clean output directory.'
}
if (!$id) {
    if (Test-Path -LiteralPath $out) { throw 'Unexpected previous Google ID. Select a clean output directory or set the publisher ID.' }
    Write-Warning 'No publisher Desktop ID. Google sign-in requires a configured build.'
    return
}
$id = $id.Trim()
if ($id -cnotmatch '\A[0-9]+-[A-Za-z0-9_-]+\.apps\.googleusercontent\.com\z') {
    throw 'Expected only the public Google Desktop client ID.'
}
[IO.File]::WriteAllText($out, $id)
