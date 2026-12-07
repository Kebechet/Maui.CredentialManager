# DemoApp — Maui.CredentialManager

A .NET MAUI Blazor app demonstrating the [`Maui.CredentialManager`](../../src/Maui.CredentialManager) library.
Targets `net10.0-android` and `net10.0-ios`.

## Features demonstrated

- Save password credentials (Credential Manager on Android, Keychain on iOS)
- Retrieve password credentials
- SSO with Google, Apple or PlatformDefault (Google on Android, Apple on iOS), with a Native / Browser switch
  for the provider that has both (Google on Android, Apple on iOS)
- Clear credential state
- Revoke Google access

The result panel shows the returned claims and the ID token's `aud`, so you can see which client a token was
issued for.

## Prerequisites

- .NET 10 SDK
- MAUI workload (`dotnet workload install maui`)
- **Android**: Android SDK with API 24+
- **iOS**: Xcode with the iOS 16+ SDK

## Password credentials: no setup needed

Saving and retrieving passwords and clearing the credential state work without any configuration.

## SSO configuration

[`DemoConfig.cs`](DemoConfig.cs) sets `BrowserCallbackUri` (`com.kebechet.credentialmanager.demo://auth`) and
calls `ApplyLocal`. Your own sign-in IDs go into `DemoConfig.Local.cs` next to it, which is gitignored:

```csharp
using Maui.CredentialManager.Models.Options;

namespace DemoApp;

public static partial class DemoConfig
{
    static partial void ApplyLocal(CredentialManagerOptions options)
    {
        const string relayUri = "https://<your-tunnel-host>/signin-relay";

        options.GoogleServerClientId = "<web client>.apps.googleusercontent.com";
        options.Android.GoogleRedirectUri = relayUri;
        options.Ios.GoogleClientId = "<iOS client>.apps.googleusercontent.com";

        options.AppleServiceId = "<Services ID>";
        options.AppleRedirectUri = relayUri;
    }
}
```

Without the file the app builds and runs; only the SSO flows that need IDs report what is missing.

### Google Cloud

In a Google Cloud project (Google Auth Platform):
- **Web** client: `GoogleServerClientId`. Add the relay URL as an **Authorized redirect URI**.
- **Android** client: package `com.kebechet.credentialmanager.demo` and the SHA-1 of your debug keystore. It has
  no ID in the code; Google matches the app by package and signature.
- **iOS** client: bundle ID `com.kebechet.credentialmanager.demo`: `Ios.GoogleClientId`.
- While the consent screen is in testing, add every Google account you sign in with as a **test user**.

### Apple Developer

- An App ID `com.kebechet.credentialmanager.demo` with **Sign In with Apple** (the demo's
  [`Entitlements.plist`](Platforms/iOS/Entitlements.plist) requests it) and a development profile for it.
- A **Services ID** (`AppleServiceId`) with Sign In with Apple, primary App ID = the demo's App ID, domain = the
  relay host and the relay URL as a **Return URL**.

### The relay

Apple, and Google on Android, POST the browser result to an https endpoint.
[`demo/SignInRelay`](../SignInRelay/SignInRelay.cs) is a one-file ASP.NET app that redirects that POST back to
the app. Run it and expose it over https, for example with a Dev Tunnel:

```bash
cd demo/SignInRelay
dotnet run SignInRelay.cs -- --urls http://localhost:5400 --CallbackUri com.kebechet.credentialmanager.demo://auth
devtunnel host <tunnel> # with port 5400 added to the tunnel
```

⚠️ The relay URL registered at Apple and Google must match `relayUri` exactly, path included.

## Running

```bash
# Android
dotnet build -f net10.0-android

# iOS
dotnet build -f net10.0-ios
```

## Android notes

- ⚠️ **The `<ApplicationId>` in the `.csproj` must exactly match the package of the Android OAuth client in
  Google Cloud**, and the APK must be signed with the key whose SHA-1 is registered there. Otherwise native
  Google sign-in fails with a generic error.
- [`WebAuthenticationCallbackActivity`](Platforms/Android/WebAuthenticationCallbackActivity.cs) catches the
  `BrowserCallbackUri` scheme, and the manifest's `<queries>` entry lets `WebAuthenticator` find a Custom Tabs browser.
- For passkeys: set up an `assetlinks.json` on your domain and configure Digital Asset Links.

## iOS notes

- Minimum deployment target: iOS 16 (required by the library's passkey APIs).
- The app adopts the scene lifecycle ([`SceneDelegate`](Platforms/iOS/SceneDelegate.cs) and the scene manifest in
  `Info.plist`): apps built with the iOS 27 SDK crash at launch without it.
- No URL scheme registration is needed: the authentication session catches its own callback.
- For passkeys: configure **Associated Domains** in your entitlements.
