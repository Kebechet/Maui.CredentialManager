[!["Buy Me A Coffee"](https://www.buymeacoffee.com/assets/img/custom_images/orange_img.png)](https://www.buymeacoffee.com/kebechet)

# Maui.CredentialManager
[![NuGet Version](https://img.shields.io/nuget/v/Kebechet.Maui.CredentialManager)](https://www.nuget.org/packages/Kebechet.Maui.CredentialManager/)
[![NuGet Downloads](https://img.shields.io/nuget/dt/Kebechet.Maui.CredentialManager)](https://www.nuget.org/packages/Kebechet.Maui.CredentialManager/)
[![PR Build](https://github.com/Kebechet/Maui.CredentialManager/actions/workflows/pr-build.yml/badge.svg)](https://github.com/Kebechet/Maui.CredentialManager/actions/workflows/pr-build.yml)
![Last updated](https://img.shields.io/github/last-commit/Kebechet/Maui.CredentialManager/main?label=last%20updated)
[![Twitter](https://img.shields.io/twitter/url/https/twitter.com/samuel_sidor.svg?style=social&label=Follow%20samuel_sidor)](https://x.com/samuel_sidor)

> 💼 **Need a developer for a Blazor or .NET MAUI Blazor Hybrid app?** I wrote this package and contribute to .NET MAUI. [Contact me →](https://www.linkedin.com/in/samuel-sidor/)

Cross-platform .NET MAUI library for unified credential management on Android and iOS.

## Installation

```bash
dotnet add package Kebechet.Maui.CredentialManager
```

Requires Android 6.0 (API 23) or later, a requirement of `androidx.credentials` 1.6, and iOS 16 or later.

## Usage

### Registration

```csharp
builder.Services.AddCredentialManagerService(options =>
{
    options.GoogleServerClientId = "xxx.apps.googleusercontent.com";
    options.AppleServiceId = "com.myapp.auth";
    options.AppleRedirectUri = "https://myserver.com/auth/apple/callback";

    options.Ios.GoogleClientId = "yyy.apps.googleusercontent.com";
    options.Ios.GoogleRedirectUri = "com.myapp:/oauth2redirect";

    options.Android.AppleCallbackScheme = "com.myapp:/applecallback";
});
```

### Inject and use

```csharp
@inject ICredentialManagerService CredentialManagerService

// Save password
await CredentialManagerService.CreatePasswordCredential(
    new PasswordCredentialDto { Id = "user@example.com", Password = "secret" },
    cancellationToken);

// Retrieve password
var result = await CredentialManagerService.GetPasswordCredential(cancellationToken);

// SSO (Google on Android, Apple on iOS by default)
var ssoResult = await CredentialManagerService.ContinueWithSso(
    SsoProvider.PlatformDefault, cancellationToken);

// Clear credential state
await CredentialManagerService.ClearCredentialState(cancellationToken);
```

### Accessing platform-specific features

`ICredentialManagerService` is the portable wrapper — it exposes only the cross-platform subset
(save/get password, SSO, clear state) and returns DTOs. For the full native surface, inject the
fully platform-dependent service inside a platform guard. These return native iOS/Android types:

```csharp
#if ANDROID
@inject CredentialManagerAndroidService CredentialManager
#elif IOS
@inject CredentialManagerIosService CredentialManager
#endif
```

**Android** (`CredentialManagerAndroidService`, `androidx.credentials` 1.6):

| Area | Methods |
|------|---------|
| Passwords | `SavePasswordAsync`, `GetCredentialAsync(options)` (passwords + Google accounts, account filtering) |
| Sign in with Google | `SignInWithGoogleAsync` (optional nonce and Workspace domain filter) |
| Passkeys | `CreatePasskeyAsync` (optionally conditional, right after a password sign-in), `GetPasskeyAsync` |
| [Restore Credentials](https://developer.android.com/identity/sign-in/restore-credentials) | `CreateRestoreCredentialAsync`, `GetRestoreCredentialAsync`, `ClearRestoreCredentialAsync` |
| [Signal API](https://developer.android.com/identity/sign-in/credential-manager-signal-api) | `SignalUnknownCredentialAsync`, `SignalAllAcceptedCredentialIdsAsync`, `SignalCurrentUserDetailsAsync` |
| Digital credentials (experimental upstream) | `GetDigitalCredentialAsync`, `CreateDigitalCredentialAsync` |
| Android 14+ | `PrepareGetCredentialAsync` + `GetCredentialAsync(pendingHandle)`, `CreateSettingsPendingIntent` |
| Sign-out | `ClearCredentialStateAsync` |
| Raw | `GetCredentialAsync(GetCredentialRequest)`, `CreateCredentialAsync(CreateCredentialRequest)`, `SignalCredentialStateAsync(SignalCredentialStateRequest)`, `ClearCredentialStateAsync(ClearCredentialStateRequest)` |

Cancelling the `CancellationToken` closes the Credential Manager UI.

**iOS** (`CredentialManagerIosService`): `GetAppleIdCredentialStateAsync`, `PerformPasswordRequestAsync`
(system picker), `PerformAppleSignInAsync`, `CreatePasskeyAsync`, `GetPasskeyAsync`, and Keychain access
(`StorePassword`, `RetrievePassword`, `RemovePasswords`).

All services are singletons, and the wrapper delegates to the same platform service instance you inject.

### Browser sign-in on Android

Apple Sign-In, and Google Sign-In with `SsoAuthMethod.Browser`, run through MAUI's `WebAuthenticator`.
⚠️ Without an activity that catches the callback scheme, the browser never returns to the app. Add one
to the app's `Platforms/Android` with the scheme of `options.Android.AppleCallbackScheme` /
`GoogleCallbackScheme`:

```csharp
[Activity(NoHistory = true, LaunchMode = LaunchMode.SingleTop, Exported = true)]
[IntentFilter([Intent.ActionView],
    Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable],
    DataScheme = "com.myapp")]
public class WebAuthenticationCallbackActivity : WebAuthenticatorCallbackActivity
{
}
```

## Supported Platforms

| Feature | Android | iOS |
|---------|---------|-----|
| Password credentials | Credential Manager API | Keychain Services |
| Google Sign-In | Native (Credential Manager) | WebAuthenticator |
| Apple Sign-In | WebAuthenticator | Native (ASAuthorization) |
| Clear credential state | ClearCredentialState API | Keychain removal |

## License

[MIT](LICENSE)
