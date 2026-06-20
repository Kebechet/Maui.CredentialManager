# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

`Kebechet.Maui.CredentialManager` — a cross-platform .NET MAUI library that exposes a single unified API (`ICredentialManagerService`) for password credentials, passkeys, and SSO (Google/Apple), backed by each platform's native credential APIs. Published to NuGet and GitHub Packages.

- Android → `androidx.credentials` Credential Manager + Google Identity
- iOS → Keychain Services + `AuthenticationServices` (ASAuthorization)
- macOS / Windows → stub implementations that always return an `ErrorMessage` ("not supported")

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
- `ICredentialManagerService` — the intersection contract. Declares save/get password, SSO, clear state. XML docs here document per-platform behavior and semantic divergences (iOS `GetPasswordCredential` = Keychain-direct access, not password manager picker; `ClearCredentialState` differs semantically between platforms).

**Platform service layer (fully platform-dependent, native returns):**
- `CredentialManagerAndroidService` (`Platforms/Android/Services/CredentialManagerAndroidService.cs`) — wraps `AndroidX.Credentials.CredentialManager`. Exposes the full native surface: `CreatePasskeyAsync`, `GetPasskeyAsync`, `SignInWithGoogleAsync`, `GetCredentialAsync` (with account filtering), `PrepareGetCredentialAsync`, `CreateSettingsPendingIntent`, etc. Returns native types (`GetCredentialResponse`, etc.).
- `CredentialManagerIosService` (`Platforms/iOS/Services/CredentialManagerIosService.cs`) — wraps Keychain + ASAuthorization. Exposes the full native surface: `CreatePasskeyAsync`, `GetPasskeyAsync`, `GetAppleIdCredentialStateAsync`, `PerformPasswordRequestAsync` (system picker), `StorePassword`, etc. Returns native types.

Injected directly inside `#if ANDROID / #elif IOS` guards as the escape hatch for full native feature access.

**DTO mapping:**
The wrapper consumes the platform services and maps their native results to DTOs (e.g., `CredentialManagerAndroidService.GetCredentialAsync` → wrapper's `GetPasswordCredential`).

### Result pattern — methods don't throw

Every public method returns `CredentialManagerResultDto<T>` with `Data`, `ErrorMessage`, and `IsSuccess` (true when `ErrorMessage` is empty). Implementations wrap their bodies in try/catch and convert exceptions/missing-config into `ErrorMessage` rather than throwing. Preserve this — callers branch on `IsSuccess`, not exceptions.

### Android callback → Task bridge

`androidx.credentials` uses Java-style async callbacks. These are adapted to `Task` via `CallbackBase<TResult,TException>` (wraps a `TaskCompletionSource`, registers cancellation) and its concrete subclasses `CredentialManagerCallback` / `CredentialManagerVoidCallback`. **Note:** these concrete callbacks live in the legacy namespace `SatisFIT.Client.App.Platforms.Android.Services.Test` (carried over from the original project) — keep that in mind when searching; don't "fix" it casually.

### iOS delegate → Task bridge

ASAuthorization is delegate-based; `Platforms/iOS/Delegates/AuthorizationDelegate.cs` bridges the controller delegate callbacks into an awaitable `Task<ASAuthorization>`. Note that on iOS, saving a password uses Keychain `SecKeyChain.Add` while reading uses `ASAuthorizationPasswordProvider` — different APIs over the same Keychain store; this is the standard iOS pattern, not a bug.

### SSO model

`ContinueWithSso(SsoProvider, ...)` resolves `SsoProvider.PlatformDefault` to Google on Android and Apple on iOS. Each provider has a configurable `SsoAuthMethod` (`Native` or `Browser`):
- Android: Google is `Native` by default (Credential Manager); Apple is always `Browser` (no native Apple SDK on Android) — `AppleAuthMethod` has no setter.
- iOS: Apple is `Native` by default (ASAuthorization); Google is always `Browser` (no native Google SDK here) — `GoogleAuthMethod` has no setter.

Browser flows go through MAUI `WebAuthenticator` against Google/Apple OAuth endpoints and validate the `state` parameter to guard against CSRF. Config lives in `Models/Options/CredentialManagerOptions.cs` (shared `GoogleServerClientId`/`AppleServiceId`/`AppleRedirectUri` plus nested `Android` / `Ios` option objects for redirect URIs, callback schemes, and per-platform auth methods).

### DI lifetime

Services are registered `AddScoped` (not singleton). The interface `ICredentialManagerService` resolves to a `CredentialManagerService` built with the platform's low-level service + the configured `CredentialManagerOptions` singleton.

### Global usings

`Usings.cs` defines Android-only global aliases (`CredentialManager`, `CreateCredentialResponse` → the `AndroidX.Credentials.*` types) to disambiguate from the library's own `CredentialManager` namespace. `ImplicitUsings` and `Nullable` are both enabled.

## Conventions

- Code style is enforced via `.editorconfig`. The codebase uses file-scoped namespaces, nullable reference types, and `string.IsNullOrEmpty` for guards.
- Per-method/per-type XML docs are required (`GenerateDocumentationFile` is on) — keep the interface docs accurate since they document platform divergence.
