# Live Translator Overlay

Read translated captions over a video, game or call while it plays. Live Translator Overlay listens to your computer audio or microphone and shows the original speech alongside the translation. On Windows, you can also select an area of the screen to translate text in place.

## Download v1.1.7 Beta

**This beta is unfinished.** Both platforms are open for testing. For everyday use on Windows, choose the [stable v1.1.6 installer](https://github.com/nnavyy/LiveTranslatorOverlay/releases/download/v1.1.6-ml/LiveTranslatorOverlay-Setup-1.1.6.exe) or [portable ZIP](https://github.com/nnavyy/LiveTranslatorOverlay/releases/download/v1.1.6-ml/LiveTranslatorOverlay-Windows-x64.zip).

| Your computer | Beta download | How to start |
| --- | --- | --- |
| Windows 10 or 11, 64-bit | **[Windows installer](https://github.com/nnavyy/LiveTranslatorOverlay/releases/download/v1.1.7-ml-beta/LiveTranslatorOverlay-Setup-1.1.7.exe)** | Run the installer, then open Live Translator Overlay. |
| Windows 10 or 11, 64-bit | [Windows portable ZIP](https://github.com/nnavyy/LiveTranslatorOverlay/releases/download/v1.1.7-ml-beta/LiveTranslatorOverlay-Windows-x64.zip) | Extract the whole folder and run `LiveTranslatorOverlay.exe`. |
| macOS 14 or later, Apple silicon | **[Mac ZIP for M-series chips](https://github.com/nnavyy/LiveTranslatorOverlay/releases/download/v1.1.7-ml-beta-mac-preview/LiveTranslatorOverlay-Mac-preview-osx-arm64.zip)** | Extract the ZIP and move `LiveTranslator.app` to Applications. |
| macOS 14 or later, Intel | **[Mac ZIP for Intel](https://github.com/nnavyy/LiveTranslatorOverlay/releases/download/v1.1.7-ml-beta-mac-preview/LiveTranslatorOverlay-Mac-preview-osx-x64.zip)** | Extract the ZIP and move `LiveTranslator.app` to Applications. |

On a Mac, open **Apple menu → About This Mac** to check your chip or processor. The Mac beta is ad hoc signed. Apple has not notarized it, so macOS may block the first launch. Read the [Mac installation guide](MacApp/INSTALL.md) before opening the app.

GitHub marks v1.1.6 as **Latest** because v1.1.7 is a prerelease. The Windows updater stays on the stable channel.

[Windows beta notes](https://github.com/nnavyy/LiveTranslatorOverlay/releases/tag/v1.1.7-ml-beta) · [Mac beta notes](https://github.com/nnavyy/LiveTranslatorOverlay/releases/tag/v1.1.7-ml-beta-mac-preview) · [Report a problem](https://github.com/nnavyy/LiveTranslatorOverlay/issues)

![Selecting an area on Windows to translate a Russian sentence into English](docs/media/screen-translation.gif)

## Translate your first clip

1. Play a short video with clear speech. Select its language and the language you want to read.
2. Choose system playback to caption the video. Choose your microphone to caption your own voice.
3. Start audio translation. The first run with local speech recognition downloads a Whisper model. Wait for setup to finish, then check the floating captions.
4. On Windows, use **Select Area** and **Start OCR** to translate text in an image, menu or subtitle. Press **Esc** to stop the screen selection.

Local speech recognition works without an API key. It uses the CPU or a supported GPU. By default, the app sends recognized text to Google for translation. The app can also use other providers. Check [what each provider receives](PRIVACY.md) before translating a private conversation. Background noise, overlapping voices and fast speech can affect the result.

## Try the Windows profile beta

The portable ZIP lets you keep a separate executable. Both Windows downloads share settings with the stable app. Back up `%LOCALAPPDATA%\LiveTranslatorOverlay` before testing.

Open **Profile → Edit profile → Avatar**. Choose a starter, then change the expression, hat, glasses or outfit. Pick separate colors for the fur, headwear and clothes. Select **Save changes** to keep the result.

![Profile editor with eight starter portraits and a live preview](docs/reviews/assets/portrait-studio.png)

[See the avatar controls](docs/avatars.md) · [Read the beta notes](RELEASE_NOTES.md)

Guest profiles work locally. Google sign-in requires a configured desktop client. Online rankings require a configured Community service. The Mac preview supports speech and text translation. The avatar editor, screen OCR and in-app updater are Windows features.

## Build from source

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). From a Windows PowerShell prompt in the repository root, run the following commands.

```powershell
dotnet build LiveTranslatorOverlay.csproj -c Release
dotnet run --project LiveTranslatorOverlay.csproj -c Release --no-build
```

To run the Windows checks, use the commands in the [beta verification guide](docs/beta-verification.md). For macOS, see the [Mac build and installation guide](MacApp/INSTALL.md). The [Community setup guide](supabase/README.md) covers optional backend services.

## Project information

The source is available under the [MIT License](LICENSE). For more detail, see the [speech benchmarks](research/speech/paper/continuous-dual-model-benchmark-v116.json), [app terms](APP_LICENSE.md), [privacy notice](PRIVACY.md) and [third-party notices](THIRD_PARTY_NOTICES.md).

[Contributing](CONTRIBUTING.md) · [Security](SECURITY.md) · [Code of conduct](CODE_OF_CONDUCT.md) · [Repository review](docs/reviews/2026-12-28-repository.md) · [Windows history](docs/release-history.md) · [Mac history](docs/mac-release-history.md)
