[!["Buy Me A Coffee"](https://www.buymeacoffee.com/assets/img/custom_images/orange_img.png)](https://www.buymeacoffee.com/kebechet)

# Maui.CredentialManager
[![NuGet Version](https://img.shields.io/nuget/v/Kebechet.Maui.CredentialManager)](https://www.nuget.org/packages/Kebechet.Maui.CredentialManager/)
[![NuGet Downloads](https://img.shields.io/nuget/dt/Kebechet.Maui.CredentialManager)](https://www.nuget.org/packages/Kebechet.Maui.CredentialManager/)
[![Build](https://github.com/Kebechet/Maui.CredentialManager/actions/workflows/build.yml/badge.svg)](https://github.com/Kebechet/Maui.CredentialManager/actions/workflows/build.yml)
[![codecov](https://codecov.io/gh/Kebechet/Maui.CredentialManager/graph/badge.svg)](https://codecov.io/gh/Kebechet/Maui.CredentialManager)
![Last updated](https://img.shields.io/github/last-commit/Kebechet/Maui.CredentialManager/main?label=last%20updated)
[![Twitter](https://img.shields.io/twitter/url/https/twitter.com/samuel_sidor.svg?style=social&label=Follow%20samuel_sidor)](https://x.com/samuel_sidor)

> 💼 **Need a developer for a Blazor or .NET MAUI Blazor Hybrid app?** I wrote this package and contribute to .NET MAUI. [Contact me →](https://www.linkedin.com/in/samuel-sidor/)

Cross-platform .NET MAUI library for unified credential management on Android and iOS.

## Installation

```bash
dotnet add package Kebechet.Maui.CredentialManager
```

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
(save/get password, SSO, clear state) and returns DTOs. For the full native surface — Android
account filtering, prepare/settings intent, passkeys; iOS Apple-ID credential state, system
password picker, Keychain access, passkeys — inject the fully platform-dependent service inside a
platform guard. These return native iOS/Android types:

```csharp
#if ANDROID
@inject CredentialManagerAndroidService CredentialManager
// CreatePasskeyAsync(requestJson, ct), GetPasskeyAsync(...), SignInWithGoogleAsync(ct),
// GetCredentialAsync(options, ct), PrepareGetCredentialAsync(...), CreateSettingsPendingIntent(), ...
#elif IOS
@inject CredentialManagerIosService CredentialManager
// GetAppleIdCredentialStateAsync(userId), PerformPasswordRequestAsync(ct) (system picker),
// CreatePasskeyAsync(rpId, challenge, userId, name, ct), GetPasskeyAsync(...), StorePassword(...), ...
#endif
```

The wrapper (`ICredentialManagerService`) resolves and delegates to the same scoped concrete-service instance, so injecting either gives you one shared instance per scope.

## Supported Platforms

| Feature | Android | iOS |
|---------|---------|-----|
| Password credentials | Credential Manager API | Keychain Services |
| Google Sign-In | Native (Credential Manager) | WebAuthenticator |
| Apple Sign-In | WebAuthenticator | Native (ASAuthorization) |
| Clear credential state | ClearCredentialState API | Keychain removal |

## License

[MIT](LICENSE)
