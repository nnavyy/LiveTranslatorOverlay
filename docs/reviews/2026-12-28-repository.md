# Repository review for v1.1.7 Beta

December 28, 2026 (UTC) · [Source reviewed](https://github.com/nnavyy/LiveTranslatorOverlay/tree/7eba1edfe66573dfff4d82c7258c39697f382ede)

The review covered all 365 tracked paths on public `main`, both public branches, the four checked-in workflows and all 40 release tags. GitHub's file list matched the local checkout. I checked which files the apps, installers, tests, development tools and GitHub use. I kept all files and releases. A search can miss external callers, manually uploaded templates and files loaded by name at runtime.

## What to keep

- **[MIT license](../../LICENSE).** GitHub identifies the project as MIT. The Windows ZIP includes the license, and [contributors](../../CONTRIBUTING.md) rely on it. The [MIT text](https://opensource.org/license/mit) requires retaining the copyright and permission notices in copies or substantial portions. The [app terms](../../APP_LICENSE.md) and [third-party notices](../../THIRD_PARTY_NOTICES.md) serve separate purposes.
- **[Code of Conduct](../../CODE_OF_CONDUCT.md).** GitHub's [community profile](https://api.github.com/repos/nnavyy/LiveTranslatorOverlay/community/profile) recognizes it. It tells contributors how to report abuse. Keep it with the contribution guide, [security policy](../../SECURITY.md), [issue templates](../../.github/ISSUE_TEMPLATE) and [pull request template](../../.github/PULL_REQUEST_TEMPLATE.md). See [GitHub's guidance](https://docs.github.com/en/communities/setting-up-your-project-for-healthy-contributions/adding-a-code-of-conduct-to-your-project).
- **Runtime files.** [Windows](../../LiveTranslatorOverlay.csproj) ships both [Python workers](../../runtime), and [installation checks](../../Core/Update/InstallationIntegrity.cs) expect them. The [feedback client](../../Core/Feedback/FeedbackHistoryManager.cs) reads `reports_status.json` from GitHub. The [shared project](../../Shared/LiveTranslatorOverlay.Shared.csproj) embeds terms, privacy and the revision number. The [stable feed](../../updates/ml-stable.json) supplies Windows updates.
- **Development tools and evidence.** [CI](../../.github/workflows/ci.yml) and the [build workflow](../../.github/workflows/release.yml) reference all 12 .NET projects. The three identical check project files compile different test programs. The 117 [speech research files](../../research/speech) include 52 result files for reproducing and comparing experiments. Keep them out of app downloads and retain the historical evidence.
- **Branches and tags.** Every public tag had a matching release. The `release/ml-1.0` branch had no commits missing from `main`, but both build workflows still listen for pushes there. Confirm its support status before retiring it. The [Windows](../../.github/workflows/windows-beta.yml) and [Mac](../../.github/workflows/mac-beta.yml) publication workflows let maintainers publish tested packages independently.

## Cleanup candidates

| Files | Evidence and next check |
| --- | --- |
| [AppBranding.cs](../../Core/AppBranding.cs) and [WindowHelper.cs](../../Core/WindowHelper.cs) | Both class names occur only in their declarations. Windows views use [UiAssets](../../Core/UiAssets.cs) directly. Check external callers and test the overlay's mouse behavior before removing the public helpers. |
| Seven [avatar PNGs](../../Assets/Avatars) | The two calls to `LoadBuiltInAvatar` use only `avatar-balanced.png`. Keep that fallback and all [classic characters](../../Assets/Characters). Test old saved profiles before dropping the other seven. |
| Eight [badge PNGs](../../Assets/Badges) | [CommunityBadge](../../Shared/Community/CommunityBadge.cs) maps names to images. No caller uses the PNG loader or the `AssetFile` property. [CommunityBadgeVisual](../../Core/CommunityBadgeVisual.cs) draws medals instead. Check each badge in the rankings and profile views. |
| [Old logo](../../Assets/app-logo.png) | Only the Windows project references this image in active source. Views use [Brand](../../Assets/Brand). Keep the separate `Assets/app-icon.ico` used by the [installer](../../scripts/build-setup.ps1). |
| [Plain-text login](../../supabase/email/templates/otp-login.txt) and [receipt](../../supabase/email/templates/receipt-thank-you.html) templates | [Supabase configuration](../../supabase/config.toml) and the [setup script](../../supabase/email/configure-supabase-smtp.ps1) select the HTML login template. Check the hosted email service for manual use before archiving either file. |
| [Social preview](../media/social-preview.png) | The public page served GitHub's generated preview. No tracked page links this image. It remains available for the repository's social preview setting. |

The 16 image candidates total 1,268,577 bytes before compression. Their names appear in the published Windows assembly. Actual download savings would require a comparison build. Run the [Windows verification steps](../beta-verification.md) before and after any cleanup.

## Release and documentation findings

Both [Windows](https://github.com/nnavyy/LiveTranslatorOverlay/releases/tag/v1.1.7-ml-beta) and [Mac](https://github.com/nnavyy/LiveTranslatorOverlay/releases/tag/v1.1.7-ml-beta-mac-preview) betas went live on December 28. All four public downloads returned HTTP 200 and matched GitHub's SHA-256 digests. [GitHub Latest](https://docs.github.com/en/rest/releases/releases#get-the-latest-release) excludes prereleases, so the [November 24 stable release](https://github.com/nnavyy/LiveTranslatorOverlay/releases/tag/v1.1.6-ml) remains visible there.

The [README](../../README.md) links directly to both platforms. The [Community guide](../../supabase/README.md) now distinguishes the private test channel from the free public beta. The [Mac release notes](../../MacApp/RELEASE_NOTES.md) link to the license and notices for the tested commit. Neither Mac ZIP contains standalone copies. Include them in the next Mac package before signing and verify the archived files. The published ZIPs remain unchanged.

Two documents need a separate policy review. [SECURITY.md](../../SECURITY.md) describes support for 1.0.x while current releases are 1.1.x. [PRIVACY.md](../../PRIVACY.md) refers to a 1.4.0 debug logging change from an earlier version sequence. Confirm which builds the statements cover before changing those commitments.

## Repeat the checks

Run from the repository root in PowerShell. The first command counts files at the reviewed commit, before adding this report. The searches use the current checkout.

```powershell
(git ls-tree -r --name-only 7eba1ed | Measure-Object).Count
git rev-list --left-right --count origin/main...origin/release/ml-1.0
git grep -nE 'AppBranding|WindowHelper|SetClickThrough|LoadBuiltInAvatar|LoadBadgeEmblem|AssetFile|app-logo.png|MedalArt.Get' -- '*.cs' '*.xaml' '*.csproj' '*.ps1'
$repo = 'https://api.github.com/repos/nnavyy/LiveTranslatorOverlay'
(Invoke-RestMethod "$repo/community/profile").files
(Invoke-RestMethod "$repo/releases/latest").tag_name
foreach ($tag in 'v1.1.7-ml-beta','v1.1.7-ml-beta-mac-preview') {
    (Invoke-RestMethod "$repo/releases/tags/$tag").assets |
        Select-Object name, size, digest, browser_download_url
}
```

Compare the digest for each downloaded file with `Get-FileHash -Algorithm SHA256 -LiteralPath .\filename.zip`, substituting the downloaded filename. The [beta verification guide](../beta-verification.md) includes Mac checksums and links to the build and publication logs.
