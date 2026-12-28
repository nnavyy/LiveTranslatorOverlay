# Windows profiles and Google sign-in

For a guest profile, open **Profile → Edit profile**. See the [avatar guide](avatars.md) for the editor and the [privacy notice](../PRIVACY.md) for local storage.

## One-time publisher setup

The optional sign-in flow uses a Google Desktop client. A publisher can supply the public client ID through `LIVE_TRANSLATOR_PUBLISH_GOOGLE_CLIENT_ID` at packaging time. The [packaging script](../scripts/package-google-id.ps1) checks its format and writes only the public ID to the Windows output. Never commit downloaded OAuth credentials or account files.

For local development, set `LIVE_TRANSLATOR_GOOGLE_CLIENT_ID` before starting the Windows app. Google authentication and Community access are separate. See the [Community guide](../supabase/README.md) for the optional backend.
