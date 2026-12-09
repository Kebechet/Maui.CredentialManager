# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

`Kebechet.Maui.CredentialManager` — a cross-platform .NET MAUI library that exposes a single unified API (`ICredentialManagerService`) for password credentials, passkeys, and SSO (Google/Apple), backed by each platform's native credential APIs. Published to NuGet and GitHub Packages.

- Android → `androidx.credentials` Credential Manager + Google Identity
- iOS → Keychain Services + `AuthenticationServices` (ASAuthorization)
- macOS / Windows → stub implementations that always return `NotSupported`

Target frameworks: `net10.0-android`, `net10.0-ios`, `net10.0-maccatalyst`, plus `net10.0-windows10.0.19041.0` (Windows TFM only added when building on Windows).

## Commands

The library solution is `src/Maui.CredentialManager.slnx`. The demo app is a separate solution `demo/DemoApp.slnx`.

```bash
# Restore + build the library (Release as CI does)
dotnet restore src/Maui.CredentialManager.slnx
dotnet build src/Maui.CredentialManager.slnx --configuration Release

# Build a single TFM (faster than building all targets)
dotnet build src/Maui.CredentialManager/Maui.CredentialManager.csproj -f net10.0-android

# Pack the NuGet package (also happens on build via GeneratePackageOnBuild)
dotnet pack src/Maui.CredentialManager/Maui.CredentialManager.csproj --configuration Release --output ./nupkg

# Prerequisite for any build: the MAUI workload
dotnet workload install maui
```

### CI/CD (`.github/workflows/`)

Three workflows, modelled on the other Kebechet NuGet libraries (`Maui.Health`, `Maui.MicrosoftClarity`):

- **`pr-build.yml`** — on every PR to `main` (and `workflow_dispatch`): a `test` job (ubuntu) and a `build` job (`windows-latest`, installs `maui-android/-ios/-maccatalyst/-windows`, builds the csproj across all TFMs). The library compiles all TFMs — including `net10.0-ios`/`-maccatalyst` — on Windows because a library build doesn't need the native link step, so the windows build job is the iOS/MacCatalyst verification gate.
- **`release-please.yml`** — on push to `main`: [release-please](https://github.com/googleapis/release-please) reads Conventional Commits and maintains a release PR. Merging it bumps `<Version>` in `Maui.CredentialManager.csproj` (via the `<!-- x-release-please-version -->` marker), updates `CHANGELOG.md`, tags `v<version>`, and creates the GitHub release. Config: `release-please-config.json` + `.release-please-manifest.json`.
- **`publish.yml`** — manual (`workflow_dispatch`) only: builds, packs, and pushes to NuGet + GitHub Packages. It does **not** create a GitHub release (release-please owns that). Run it after the release PR merges. NuGet authenticates through trusted publishing (`NuGet/login`, no API key secret); the nuget.org policy is bound to the file name `publish.yml`, so renaming the file stops publishing until the policy is updated.

**Commit messages must follow Conventional Commits** (`feat:`, `fix:`, `chore:`, `docs:`, `ci:`, `build:`, `perf:`, `deps:`) — release-please derives the version bump and changelog from them.

### Tests

`tests/Maui.CredentialManagers.Tests` has no source files yet and isn't in `src/Maui.CredentialManager.slnx`. The `pr-build.yml` `test` job skips gracefully until a project exists at `tests/Maui.CredentialManagers.Tests/Maui.CredentialManagers.Tests.csproj`; create it there to auto-enable the job.

## Architecture

### Partial-class-per-platform pattern: wrapper vs. platform services

The library uses two distinct layers:

**Wrapper layer (platform-independent):**
- `CredentialManagerService` — `partial class : ICredentialManagerService`. The platform-independent wrapper exposing only the cross-platform subset. Each platform partial (`Platforms/{Android,iOS,MacCatalyst,Windows}/Services/CredentialManagerService.cs`) maps native results → DTOs. Constructor signature: `(CredentialManager{Android,Ios}Service platformService, CredentialManagerOptions options)` on iOS/Android; options-only on unsupported platforms.
- `ICredentialManagerService` — the intersection contract. Declares save/get password, SSO, returning and new users (`GetSavedCredential` with an `AccountOffer`), clear state, revoking Google access. XML docs here document per-platform behavior and semantic divergences (iOS `GetPasswordCredential` = Keychain-direct access, not password manager picker; `ClearCredentialState` on iOS only deletes the Google refresh tokens; `DeleteSavedCredential` is iOS only, `ReportOtherSignIn` does something only on iOS).

**Platform service layer (fully platform-dependent, native returns):**
- `CredentialManagerAndroidService` (`Platforms/Android/Services/CredentialManagerAndroidService.cs`) — wraps `AndroidX.Credentials.CredentialManager` (1.6). Exposes the full native surface: passwords, Sign in with Google, passkeys (incl. conditional create), Restore Credentials, the Signal API, digital credentials, prepare + pending-handle get (API 34), settings intent, revoking Google access (through Play services, not `androidx.credentials`), plus raw `GetCredentialAsync`/`CreateCredentialAsync`/`SignalCredentialStateAsync`/`ClearCredentialStateAsync` overloads taking the native request. Returns native types (`GetCredentialResponse`, etc.). `CredentialManager` is created over the **application context**; the current Activity is read from `Platform.CurrentActivity` on every UI call and never stored, because the Activity is recreated under the service. API-34-only members carry `[SupportedOSPlatform("android34.0")]`, so callers get CA1416 instead of a runtime crash.
- `CredentialManagerIosService` (`Platforms/iOS/Services/CredentialManagerIosService.cs`) — wraps Keychain + ASAuthorization. Exposes the full native surface: `CreatePasskeyAsync`, `GetPasskeyAsync`, `GetAppleIdCredentialStateAsync`, `PerformPasswordRequestAsync` (system picker), `StorePassword`, etc. Returns native types.

Injected directly inside `#if ANDROID / #elif IOS` guards as the escape hatch for full native feature access.

**DTO mapping:**
The wrapper consumes the platform services and maps their native results to DTOs (e.g., `CredentialManagerAndroidService.GetCredentialAsync` → wrapper's `GetPasswordCredential`).

### Result pattern — methods don't throw

Every public method returns `CredentialManagerResultDto<T>` with `Data`, `Error` (`CredentialManagerError`), `ErrorMessage` for logs, and `IsSuccess` (true when `Error` is null). Implementations run through `ReturnErrorsAsResult`, which turns exceptions into an `Error` by each platform's `ClassifyError`. Preserve this — callers branch on `Error`, not on exceptions or message texts.

### Android callback → Task bridge

`androidx.credentials` uses Java-style async callbacks. These are adapted to `Task` via `CallbackBase<TResult,TException>` / `VoidCallbackBase<TException>` (wrap a `TaskCompletionSource`, register cancellation and dispose the registration once the call completes) and their concrete subclasses `CredentialManagerCallback` / `CredentialManagerVoidCallback`. Every call goes through `RunAsync` / `RunWithoutResultAsync` in the Android service, which also hands the native call a `CancellationSignal` tied to the token: that signal is what closes the Credential Manager UI on cancel, the `TaskCompletionSource` alone only abandons the await. Signal API calls take no `CancellationSignal` upstream, so cancelling them only stops waiting.

### iOS delegate → Task bridge

ASAuthorization is delegate-based; `Platforms/iOS/Delegates/AuthorizationDelegate.cs` bridges the controller delegate callbacks into an awaitable `Task<ASAuthorization>`. Controllers are created and started on the main thread.

### iOS Keychain

The wrapper keeps one password per app (`SecKind.InternetPassword`, `KeychainServer`) behind `UserPresence`, so reading it blocks its thread on the Face ID / Touch ID / passcode prompt and runs off the main thread. Saving deletes and adds, because updating such an entry would prompt. `LastSignInStore` keeps an unprotected entry saying whether the last sign-in was the password, the native Apple one or Google, and for which account: iOS has no API that offers only existing accounts, so `GetSavedCredential` needs it to know what to ask for. Google is offered in the browser with that email as `login_hint`, not with a stored refresh token: Google puts no nonce into a refreshed ID token (measured 2026-12-07, even with a `nonce` in the refresh request). Apple in the browser or `ReportOtherSignIn` removes the entry, because such a sign-in cannot be offered and the account from before must not be. `ASAuthorizationPasswordProvider` (the system picker) is a separate store and only on `CredentialManagerIosService`. `GoogleRefreshTokenStore` keeps a refresh token per Google account, only for `RevokeGoogleAccess`. `ClearCredentialState` deletes them all, so no token outlives the sign-out; `DeleteSavedCredential` leaves them, because an app also calls it while the user stays signed in.

### SSO model

`ContinueWithSso(SsoProvider, ...)` resolves `SsoProvider.PlatformDefault` to Google on Android and Apple on iOS. Each provider has a configurable `SsoAuthMethod` (`Native` or `Browser`):
- Android: Google is `Native` by default (Credential Manager) and continues in the browser when native sign-in is `NotSupported` and the browser is configured. Android 14+ reports missing Play services as `NoCredentialException`, the same as a missing Google account, so `GoogleApiAvailability` tells the two apart; Apple is always `Browser` (no native Apple SDK on Android) — `AppleAuthMethod` has no setter.
- iOS: Apple is `Native` by default (ASAuthorization); Google is always `Browser` (no native Google SDK here) — `GoogleAuthMethod` has no setter.

Browser flows live in `Services/Browser/BrowserSignIn.cs`, shared by both platforms, and go through MAUI `WebAuthenticator`. They check `state` (CSRF) and the ID token's `nonce`, which is the caller's or a random one. The wrapper calls them through `ReturnErrorsAsResult`, which turns any exception into an `Error` (the user closing the browser is `Cancelled`).
- **Apple (both platforms) and Google on Android** redirect only to https, so they use `response_mode=form_post` to a relay endpoint on the app's server (`AppleRedirectUri` / `Android.GoogleRedirectUri`), which 302-redirects to `BrowserCallbackUri` with the posted fields as query parameters. `demo/SignInRelay/SignInRelay.cs` is the reference relay. Android needs a `WebAuthenticatorCallbackActivity` subclass for the callback scheme in the app; iOS needs nothing (`ASWebAuthenticationSession` catches its own scheme, no `CFBundleURLTypes`).
- **Google on iOS** uses the iOS client (`Ios.GoogleClientId`) with its reversed-client-ID redirect, authorization code + PKCE and a token exchange without a secret. Its ID tokens have the iOS client as `aud`; every Android Google token has the web client (`GoogleServerClientId`).
- **Native Apple on iOS** (`CredentialManagerIosService.PerformAppleSignInAsync`) takes an optional nonce. Cancelling the token ends the call, but iOS ignores `ASAuthorizationController.Cancel` for Sign in with Apple, so the sheet stays until the user closes it.

`RevokeGoogleAccess` works differently per platform:
- **Android** asks Play services (`AuthorizationClient.revokeAccess`), which makes Credential Manager stop offering the account as an authorized one at once (measured 2026-12-07 on Android 16). It does so with an access token that Play services cache, and fails with `[28404]` when Google has cancelled that token, such as after a revocation on another device. So the library clears the token first; when there is no new one, there is no access left (`NoCredential`). Without Play services the calls never end, so the library checks for them first. `AccountOffer.AllOnDevice` still lists a revoked account with the device's other accounts, behind Google's consent screen.
- **iOS** posts the stored refresh token to Google's revocation endpoint. Google drops a refresh token unused for six months, and this one is never used, so after that there is nothing left to revoke with.

On Android 13 and older `androidx.credentials` reaches Google through Play services' One Tap (`BeginSignIn`), which blocks an app after a few dismissed sheets with `16: Caller has been temporarily blocked due to too many canceled sign-in prompts`. androidx reports it as `NoCredentialException`, so `GetSavedCredential` returns `NoCredential` for both `AccountOffer` values. Measured 2026-12-09 on an Android 13 emulator: blocked after four dismissals, still blocked after a sign-in through `ContinueWithSso`, which itself kept working. Google documents no duration. Android 14 and later use the system's credential selector instead, which does not block: ten dismissals in a row on the A53 (Android 16) each returned `Cancelled`.

Config lives in `Models/Options/CredentialManagerOptions.cs`. Every sign-in flow was verified on devices (Pixel 6 / Samsung A53, iPhone SE on iOS 27) against the demo, whose sign-in IDs live in the gitignored `demo/DemoApp/DemoConfig.Local.cs` (see `demo/DemoApp/README.md`).

### DI lifetime

Everything is registered `AddSingleton`: the options, the platform service and `ICredentialManagerService`. Both platform services hold nothing but the options (no Activity, no view controller), so one instance serves the app. Each TFM's `CredentialManagerService` partial has exactly one constructor, which is what lets DI build it without a factory; don't add a second public one.

### Android dependencies

`androidx.credentials` 1.6 needs `minSdk` 23, hence `SupportedOSPlatformVersion` 23 for Android. The GoogleId binding (`Xamarin.Google.Android.Libraries.Identity.GoogleId`, namespace `Google.Android.Libraries.Identity.GoogleId`) is referenced directly because the code uses its types. When bumping the credentials bindings, rebuild and check for `NU1608`: MAUI pins older `-Ktx` packages than the AndroidX packages credentials pulls in, and the csproj aligns them explicitly. Build the demo app for Android too, since a `-Ktx` older than its core package only fails at dexing in an app (`... is defined multiple times`), never in the library build.

### Global usings

`Usings.cs` defines Android-only global aliases (`CredentialManager`, `CreateCredentialResponse` → the `AndroidX.Credentials.*` types) to disambiguate from the library's own `CredentialManager` namespace. `ImplicitUsings` and `Nullable` are both enabled.

## Conventions

- Code style is enforced via `.editorconfig`. The codebase uses file-scoped namespaces, nullable reference types, and `string.IsNullOrEmpty` for guards.
- Enums live in `Enums/` (namespace `Maui.CredentialManager.Enums`), DTOs and options classes in `Models/`. An enum is not a model, even when a DTO or an options class is its only user.
- Per-method/per-type XML docs are required (`GenerateDocumentationFile` is on) — keep the interface docs accurate since they document platform divergence.
