# Optional Community setup

Local profiles and translation work without a Community server. To enable online Community features, follow the [backend guide](https://github.com/nnavyy/LiveTranslatorOverlay/blob/main/supabase/README.md). Apply the [database migrations](https://github.com/nnavyy/LiveTranslatorOverlay/tree/main/supabase/migrations) in filename order. The donor and veteran badge migration is part of the v1.1.7 beta.

Keep the client configuration in `%LOCALAPPDATA%\LiveTranslatorOverlay\community.json` and use a publishable key. Never include a service role key in a client or installer. See [Google sign-in](https://github.com/nnavyy/LiveTranslatorOverlay/blob/main/docs/UI_PROFILES_AND_GOOGLE_AUTH.md) for optional local profile linking.

For an offline database check, install the test dependency in a temporary folder and run the verification script from the project root.

```powershell
npm.cmd install --prefix "$env:TEMP\lto-beta-db-117" --no-save @electric-sql/pglite
node tests/CommunityDatabase/verify.mjs "$env:TEMP\lto-beta-db-117"
```
