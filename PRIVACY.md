# Privacy Policy

Live Translator Overlay, revision ml-3. Last updated: November 2026.

This policy explains what the app does with your audio, text, files and network connections. The application source code is open source under the MIT License, so you can check these statements in the code.

## 1. Summary

- The app is local first. Audio capture, screen capture and OCR happen on your device.
- The app has no telemetry, no advertising and no analytics SDK.
- Nothing is sent to the developer unless you choose to send feedback.
- Audio, captions and screenshots are not recorded to disk. They are not uploaded to the developer.
- Audio or text leaves your device only for the speech or translation provider you select. Default text translation sends recognized text to Google.
- Accounts are optional. Normal app usage and voluntary donations work without login. Community Rankings and Supporter or Insider badges require email login.

## 2. Local speech and model downloads

- The default speech engine processes audio on your device, on the CPU.
- Windows setup reuses valid local speech files and can download missing files from Hugging Face over HTTPS.
- If you skip that download, use the portable app, or use macOS, missing files download when you start local speech.
- Hugging Face receives normal connection metadata such as your IP address. The app sends no audio with the download.
- Models are cached in the per-user application data folder.
- On Windows, you can select a separately prepared offline translation model to keep text processing on the device.

## 3. Audio capture

- When Audio Translation is active, the app reads system audio or microphone input into temporary memory buffers.
- Windows uses WASAPI. macOS uses ScreenCaptureKit for system audio and AVAudioEngine for microphone input. The app asks macOS for the permissions the selected source needs and uses only audio samples.
- Audio is never written to your disk.
- Buffers are released after processing. Recent samples may overlap between segments so that words at the boundary are not cut.
- The app stores the total duration of your audio translation on this device so you can see your personal total. The file contains no audio, captions or identity information.

## 4. Screen capture and OCR

- When you start Screen OCR, the app captures only the screen region you select.
- Text recognition runs on your device with the native Windows OCR API (Windows.Media.Ocr).
- The app does not record video and does not watch the full screen. The image is processed in memory and discarded after the text is read.

## 5. Translation and speech providers

The default and optional providers receive data as follows.

- Google Translate (default): recognized text is sent over HTTPS to Google translation endpoints. No audio or images are sent.
- MyMemory (fallback): if the default text translation fails, text may be sent over HTTPS to api.mymemory.translated.net.
- Deepgram (optional): if you add a Deepgram API key, audio is streamed over an encrypted WebSocket to Deepgram. Deepgram privacy policy: https://deepgram.com/privacy
- Groq (optional): if you choose Groq speech, audio chunks are sent to Groq. If you choose Groq translation, recognized text and recent context may be sent to Groq. Summarize in History sends the history text to Groq when Groq translation is selected. Groq privacy policy: https://groq.com/privacy-policy

Each provider handles data under its own terms. If you do not want to send text or audio to a provider, do not select it.

## 6. API keys and local files

- The Windows app masks Groq and Deepgram keys on screen and encrypts saved keys with Windows Data Protection tied to your Windows account.
- The app decrypts keys when it loads settings so it can sign in to the provider over HTTPS or WSS. Keys are never sent to the developer.
- If you move to another Windows account or PC, you may need to enter your keys again.
- The active settings file is %LOCALAPPDATA%\LiveTranslatorOverlay\appsettings.json. The app upgrades older plaintext keys there. Copies from older installations and backups may still contain plaintext.
- The Mac developer preview keeps its Groq key only in memory for the session.
- Session history holds up to 500 entries. It is saved only when you use an explicit export or save action.
- Version 1.4.0 and later do not write raw Deepgram or Groq transcripts to debug files. Older versions may have created deepgram_debug.txt or groq_debug.txt in their working folder. The app does not delete those files automatically.

## 7. Updates

- The Windows app checks a stable update feed on GitHub at start and about every 15 minutes, and downloads updates from GitHub Releases.
- The app can also read a public report status file on GitHub to show the state of feedback you sent.
- GitHub receives normal connection metadata such as your IP address. The app adds no personal information to these requests.

## 8. Feedback and bug reports

The app has an optional feedback dialog for bug reports and suggestions. Nothing is sent until you click Send Report.

If you send a report, it contains:

- The report type, subject and description.
- Your contact email, only if you enter one. If you leave it empty, the report has no contact address.
- A random device ID, your Windows user name and your machine name. They link your reports together and let the app show whether a report is pending, in progress or fixed.
- The app version, Windows build, 32-bit or 64-bit mode, .NET version and time.

Delivery:

- Reports are sent over HTTPS to the developer mailbox through the FormSubmit service, or through your default email program if you choose that route. Production support and receipt mail uses support@livetranslator.app and automated login messages use noreply@livetranslator.app.
- Reports you sent are also kept on your device in %LOCALAPPDATA%\LiveTranslatorOverlay\feedback_history.json.

## 9. Community, accounts, hardware ID hashing and support

- Your personal audio total stays on your device in audio_usage.json and is shown to you privately.
- Normal translation, OCR, and voluntary Donate submissions require no account sign-in. Community Rankings and Supporter or Insider license badges require signing in with an email address.
- To limit abuse and assign anonymous guest donor handles (User#10000 to User#99999), the app derives a one-way salted SHA-256 device hash (prefix livetranslator.app:hwid:v1:) from local OS installation identifiers (Windows MachineGuid and system volume serial, macOS IOPlatformUUID, or a random fallback salt stored locally in device_hwid_salt.txt). Raw serial numbers, MAC addresses, and OS UUIDs are never transmitted or stored remotely.
- When connecting to a configured community server, board queries send the board name, search text, and page position (listing opted-in profiles and verified User#XXXXX guest donations), and the salted device hash is used only for anti-abuse checks: 5-requests-per-24-hours limits per device on guest donations, cross-account overlapping-interval checks against Sybil time farming, and binding signed ECDSA P-256 entitlements to the device.
- Without a community.json configuration file, the app makes no community requests and stores guest donations only locally in guest-donations.dat (protected with Windows DPAPI CurrentUser or POSIX 0600 permissions) alongside account-session.dat. Production email login codes use noreply@livetranslator.app and receipts use support@livetranslator.app.
- Real payments remain disabled in this build while checkout is staged. If payment processing opens in a later version, this policy will update its revision and ask you to accept it again.

## 10. Screen capture exclusion

On Windows, the app can use the Windows display affinity setting WDA_EXCLUDEFROMCAPTURE. When it is on, the overlay and the app windows are hidden from screen recorders and screen sharing such as OBS Studio, Discord, Zoom and screenshot tools. This keeps your translations private during broadcasts and meetings.

### Windows profiles and optional Google sign-in

Windows stores your saved profiles, portraits and banner files in the local application data folder. Profile exports include the avatar settings and the text you entered. Check exported files before sharing them. The Community service does not receive your portrait layers or local banner photos.

If you choose to sign in with Google, the app opens Google's account page and requests your basic profile information. The app can store a local copy of your Google photo and account details. A guest profile works without Google sign-in. When you save a profile with a configured Community account, the app can send your nickname and visibility choices to the Community service.

## 11. Your choices and your data

- You can stop any feature at any time. Stopping Audio Translation or Screen OCR stops capture.
- You can delete local data by removing the application data folder. On Windows it is %LOCALAPPDATA%\LiveTranslatorOverlay. On macOS it is ~/Library/Application Support/LiveTranslatorOverlay.
- You can choose not to use any cloud provider.
- Because the developer does not hold your audio, captions or screenshots, there is nothing to delete on the developer side. For a feedback report you sent, contact the developer through the repository and mention your device ID.

## 12. Changes to this policy

When this policy changes in a way that matters, the revision changes and the app asks you to accept it again.

## 13. Contact

For privacy questions, contact support@livetranslator.app or open an issue on the official GitHub repository: https://github.com/nnavyy/LiveTranslatorOverlay

To report a security problem, email security@livetranslator.app or use private vulnerability reporting in the Security tab of that repository instead of a public issue.
