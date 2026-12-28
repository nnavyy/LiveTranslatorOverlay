# Exercise the publisher script with an isolated, fake profile and no network.
$ErrorActionPreference = 'Stop'
$script = Join-Path $PSScriptRoot '../scripts/package-google-id.ps1'
$originalProfile = $env:LOCALAPPDATA
$originalId = $env:LIVE_TRANSLATOR_PUBLISH_GOOGLE_CLIENT_ID
$fixture = [IO.Directory]::CreateTempSubdirectory('lt-google-package-').FullName
$publicId = '123456-fixture.apps.googleusercontent.com'
$output = Join-Path $fixture 'google-client-id.txt'
function Confirm-PackageRejection([string]$Expected) {
    try { & $script -Directory $fixture }
    catch {
        if ($_.Exception.Message -like "$Expected*") { return }
        throw
    }
    throw "Missing rejection for $Expected"
}
try {
    $env:LOCALAPPDATA = $fixture
    $env:LIVE_TRANSLATOR_PUBLISH_GOOGLE_CLIENT_ID = $null
    & $script -Directory $fixture -WarningAction SilentlyContinue
    if (Test-Path -LiteralPath $output) { throw 'Unexpected fallback ID' }
    $env:LIVE_TRANSLATOR_PUBLISH_GOOGLE_CLIENT_ID = '{"client_secret":"fixture"}'
    Confirm-PackageRejection 'Expected only the public'
    $env:LIVE_TRANSLATOR_PUBLISH_GOOGLE_CLIENT_ID = $publicId
    & $script -Directory $fixture
    if ([IO.File]::ReadAllText($output) -cne $publicId) { throw 'Wrong public ID' }
    foreach ($name in 'google-account.json','google-oauth.json','client_secret_123.json') {
        $private = Join-Path $fixture $name
        [IO.File]::WriteAllText($private, '{}')
        Confirm-PackageRejection 'Private OAuth'
        Remove-Item -LiteralPath $private
    }
    $env:LIVE_TRANSLATOR_PUBLISH_GOOGLE_CLIENT_ID = $null
    Confirm-PackageRejection 'Unexpected previous'
    $owner = [IO.Directory]::CreateDirectory((Join-Path $fixture 'LiveTranslatorOverlay/publisher'))
    [IO.File]::WriteAllText((Join-Path $owner.FullName 'google-client-id.txt'), "  $publicId  ")
    Remove-Item -LiteralPath $output
    & $script -Directory $fixture
    if ([IO.File]::ReadAllText($output) -cne $publicId) { throw 'Owner configuration was not packaged' }
    'PASS: Publisher ID, guest build, and private file checks'
    if ([Environment]::OSVersion.Platform -eq [PlatformID]::Win32NT) {
        $import = Join-Path $PSScriptRoot '../scripts/configure-dev-google.ps1'
        $source = Join-Path $fixture 'client_secret_fixture.json'
        $saved = Join-Path $fixture 'LiveTranslatorOverlay/google-oauth.json'
        $fake = @{ installed = @{ client_id = '456-wrong.apps.googleusercontent.com'; client_secret = 'fake-desktop-secret' } }
        $fake | ConvertTo-Json | Set-Content -LiteralPath $source
        try { & $import -CredentialFile $source; throw 'Accepted mismatched ID' }
        catch { if ($_.Exception.Message -notlike 'Choose the downloaded Desktop*') { throw } }
        $fake.installed.client_id = $publicId
        $fake | ConvertTo-Json | Set-Content -LiteralPath $source
        & $import -CredentialFile $source | Out-Null
        $raw = Get-Content -LiteralPath $saved -Raw
        $config = $raw | ConvertFrom-Json
        $opened = [Security.Cryptography.ProtectedData]::Unprotect(
            [Convert]::FromBase64String($config.ClientSecretProtected), $null, [Security.Cryptography.DataProtectionScope]::CurrentUser)
        if ($config.ClientId -cne $publicId -or $raw.Contains('fake-desktop-secret') -or
            [Text.Encoding]::UTF8.GetString($opened) -cne 'fake-desktop-secret') { throw 'Invalid protected configuration' }
        try { & $import -CredentialFile $source; throw 'Overwrote existing credential' }
        catch { if ($_.Exception.Message -notlike 'A user configuration already exists*') { throw } }
        'PASS: Matching Desktop JSON, Windows protection and overwrite guard'
    }
} finally {
    $env:LOCALAPPDATA = $originalProfile
    $env:LIVE_TRANSLATOR_PUBLISH_GOOGLE_CLIENT_ID = $originalId
    if ([IO.Path]::GetDirectoryName($fixture) -eq [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath()) -and
        [IO.Path]::GetFileName($fixture) -like 'lt-google-package-*') {
        Remove-Item -LiteralPath $fixture -Recurse -Force
    }
}
