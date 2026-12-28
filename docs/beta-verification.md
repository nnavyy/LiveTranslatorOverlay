# Verify the v1.1.7 public beta

The first Windows beta with the profile editor uses the release tag `v1.1.7-ml-beta`. Its numeric version is `1.1.7` in the [Windows](../LiveTranslatorOverlay.csproj), [shared](../Shared/LiveTranslatorOverlay.Shared.csproj) and [Mac](../MacApp/LiveTranslatorMac.csproj) projects. The user-facing label is `v1.1.7-beta`.

The [release workflow](../.github/workflows/release.yml) publishes beta tags as GitHub prereleases. The [stable feed](../updates/ml-stable.json) stays on v1.1.6. Users can download the beta directly from GitHub. The separate authenticated beta channel still requires access to the Community service.

## Local checks

From a Windows PowerShell prompt in the repository root, run the following commands with the .NET 10 SDK. The profile checks create temporary user data. The Community checks need a fresh folder for each run.

```powershell
dotnet build LiveTranslatorOverlay.csproj -c Release
dotnet build tests/LocalCpuChecks -c Release
$test = 'tests/LocalCpuChecks/bin/Release/net10.0-windows10.0.19041.0/LocalCpuChecks.dll'
dotnet $test
dotnet $test --ui
dotnet $test --ui --studio "$PWD/bin/portrait-preview"
dotnet $test --community-ui "$PWD/bin/community-$([guid]::NewGuid().ToString('N'))"
foreach ($name in 'RegressionChecks','AuditChecks','SpeakerChecks') {
    dotnet run --project "tests/$name" -c Release --nologo
}
./tests/check-google-package.ps1
dotnet build MacApp/LiveTranslatorMac.csproj -c Release
npm.cmd install --prefix "$env:TEMP\lto-beta-db-117" --no-save @electric-sql/pglite
node tests/CommunityDatabase/verify.mjs "$env:TEMP\lto-beta-db-117"
```

The [regression checks](../tests/RegressionChecks/Program.cs) compare the assembly version, release notice and update metadata. They use a simulated v1.1.8 package to test the next update, reject a changed archive and preserve local settings. The update comparison uses three numeric components, so the next automatic stable update for a v1.1.7 beta installation must have a higher number.

The [editor checks](../tests/LocalCpuChecks/DevProfileChecks.cs) cover mixing layers, changing colors, undo, photo switching, saving and reopening, and a JSON round trip. [Screenshots](avatars.md) show the editor with a sample profile. Account tests use fixtures. They do not perform live Google sign-in or update public rankings.

## Published beta packages

The [Windows release](https://github.com/nnavyy/LiveTranslatorOverlay/releases/tag/v1.1.7-ml-beta) and [Mac release](https://github.com/nnavyy/LiveTranslatorOverlay/releases/tag/v1.1.7-ml-beta-mac-preview) went public on December 28, 2026 (UTC). Both are prereleases. GitHub's [Latest endpoint](https://docs.github.com/en/rest/releases/releases#get-the-latest-release) excludes prereleases, so it still points to the November 24 stable release.

The [Mac build](https://github.com/nnavyy/LiveTranslatorOverlay/actions/runs/52311319903) ran `bash MacApp/package-macos.sh` on each processor. The script checked the bundle signature and ran startup and interface smoke tests. The [publication run](https://github.com/nnavyy/LiveTranslatorOverlay/actions/runs/52410135562) validated the artifacts and published the original ZIPs from commit [659e60c](https://github.com/nnavyy/LiveTranslatorOverlay/commit/659e60cad2e62d544786f8d80f9c82f9b1785a03). Both public ZIPs matched the SHA-256 values below. These tests do not cover live conversations, permissions on a new Mac or Apple notarization.

| Archive | SHA-256 |
| --- | --- |
| `LiveTranslatorOverlay-Mac-preview-osx-arm64.zip` | `9934ca8333344bc765340748e7a19533599e775bdf0e38a49d082ff25ef8934c` |
| `LiveTranslatorOverlay-Mac-preview-osx-x64.zip` | `4dc6126edce0ac76599ec5df71bf1e6676b6c24cb8214fa46cbbfae423b51e64` |

On a Mac, run `shasum -a 256 ~/Downloads/LiveTranslatorOverlay-Mac-preview-osx-*.zip` and compare the result for your processor with the table.

The [repository review](reviews/2026-12-28-repository.md) covers archive contents, license notices and cleanup candidates.

## Stable download verification

The existing v1.1.6 feed listed 123,268,587 bytes. GitHub's [published ZIP](https://github.com/nnavyy/LiveTranslatorOverlay/releases/download/v1.1.6-ml/LiveTranslatorOverlay-Windows-x64.zip) contains 126,375,953 bytes. The corrected feed uses the downloaded file's size and SHA-256 hash. Both match GitHub's asset metadata. Reading the Windows and shared assembly metadata from the archive confirmed v1.1.6 for both. The stable URL and version are unchanged.

To repeat the download check in PowerShell, run the following commands from the repository root.

```powershell
$feed = Get-Content updates/ml-stable.json -Raw | ConvertFrom-Json
$package = $feed.packages.'win-x64'
$file = Join-Path $env:TEMP 'LiveTranslatorOverlay-v1.1.6-verify.zip'
Invoke-WebRequest $package.url -OutFile $file
if ((Get-Item $file).Length -ne $package.size) { throw 'Unexpected size' }
if ((Get-FileHash $file -Algorithm SHA256).Hash -ne $package.sha256) { throw 'Unexpected SHA-256' }
```

## Retry a beta package

The [first tagged build](https://github.com/nnavyy/LiveTranslatorOverlay/actions/runs/52298040400) passed on Windows and Intel Mac. Signing the staged .NET runtime on Apple silicon failed with a timestamp mismatch in `libclrgc.dylib`. The [packaging script](../MacApp/package-macos.sh) retries that specific error on the staged copy and checks the replacement signature. Signing the bundle, strict verification and both native smoke tests remain mandatory.

After a packaging repair, open **Actions → Build & Release → Run workflow** on `main` and enter the approved existing beta tag in `retry_beta_tag`. The workflow checks out that tag, takes the Mac packaging script from the selected workflow revision and checks the version against the tag. It publishes prereleases only after Windows and both Mac builds pass. Leave the field empty for a build without publication.

## Publish Windows separately

If the Mac runners are unavailable, a maintainer can publish a verified Windows beta independently. In **Actions → Publish a verified Windows beta → Run workflow**, select `main` and enter the run ID from the original beta tag push. For v1.1.7 the [tagged build](https://github.com/nnavyy/LiveTranslatorOverlay/actions/runs/52298040400) has run ID `52298040400`.

The [workflow](../.github/workflows/windows-beta.yml) checks the tag, commit, Windows job, version check and artifact digest. It uses only the setup executable and portable archive from the tagged Windows job and publishes a prerelease. It leaves the stable feed unchanged. Mac packaging and launch tests continue separately.

## Publish the Mac beta independently

Use **Actions → Publish a verified Mac beta → Run workflow** on `main`. Enter a successful push run ID from **Build & Release**. For v1.1.7 use [52311319903](https://github.com/nnavyy/LiveTranslatorOverlay/actions/runs/52311319903). Both native jobs must pass packaging and launch tests in that run.

The [Mac publication workflow](../.github/workflows/mac-beta.yml) checks each artifact digest, tests the ZIP, and verifies the app version and processor architecture. It publishes the original two archives under a Mac prerelease tag at the tested commit. The Windows assets and stable updater stay unchanged.
