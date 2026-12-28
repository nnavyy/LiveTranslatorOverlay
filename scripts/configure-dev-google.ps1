# Install the matching Google Desktop credential for the current Windows user.
# No JSON from Downloads goes into the repository, the app directory or the ZIP.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$CredentialFile)

$ErrorActionPreference = 'Stop'
if ([Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) { throw 'Windows DPAPI is required.' }
$root = Join-Path $env:LOCALAPPDATA LiveTranslatorOverlay
$target = Join-Path $root google-oauth.json
$id = [IO.File]::ReadAllText((Join-Path $root 'publisher/google-client-id.txt')).Trim()
if ($id -cnotmatch '^[0-9]+-[A-Za-z0-9_-]+\.apps\.googleusercontent\.com$') {
    throw 'Set the public publisher Desktop ID first.'
}
if (Test-Path -LiteralPath $target) { throw 'A user configuration already exists. Nothing was replaced.' }
try {
    $client = (Get-Content -LiteralPath $CredentialFile -Raw | ConvertFrom-Json -ErrorAction Stop).installed
} catch {
    throw 'Cannot read Google Desktop JSON.'
}
if ($client.client_id -cne $id -or $client.client_secret -isnot [string] -or
    [string]::IsNullOrWhiteSpace($client.client_secret)) {
    throw 'Choose the downloaded Desktop credential matching the publisher ID.'
}
$scope = [Security.Cryptography.DataProtectionScope]::CurrentUser
$bytes = [Text.Encoding]::UTF8.GetBytes($client.client_secret)
$temp = Join-Path $root ("google-" + [guid]::NewGuid() + ".tmp")
try {
    $cipher = [Security.Cryptography.ProtectedData]::Protect($bytes, $null, $scope)
    $config = @{ ClientId = $id; ClientSecretProtected = [Convert]::ToBase64String($cipher) }
    [IO.File]::WriteAllText($temp, ($config | ConvertTo-Json))
    [IO.File]::Move($temp, $target)
} finally {
    [Array]::Clear($bytes, 0, $bytes.Length)
    if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp }
}
Write-Output 'Installed the Google Desktop credential for the current Windows user.'
