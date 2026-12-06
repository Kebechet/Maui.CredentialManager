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
    // Google web client: the audience of every Google ID token on Android
    options.GoogleServerClientId = "xxx.apps.googleusercontent.com";

    // Browser sign-ins, see "Browser sign-in" below
    options.BrowserCallbackUri = "com.myapp://auth";
    options.AppleServiceId = "com.myapp.signin";
    options.AppleRedirectUri = "https://myserver.com/signin-relay";
    options.Android.GoogleRedirectUri = "https://myserver.com/signin-relay";
    options.Ios.GoogleClientId = "yyy.apps.googleusercontent.com";
});
```

Only the options of the flows you use are needed: passwords need none, native Google on Android needs only
`GoogleServerClientId`, native Apple on iOS needs nothing.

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

### Sign-in methods

`ContinueWithSso` picks the method per provider and platform:

| Provider | Android | iOS |
|----------|---------|-----|
| Google | `Native` (Credential Manager, default) or `Browser` | `Browser` only, code + PKCE |
| Apple | `Browser` only, through the relay | `Native` (ASAuthorization, default) or `Browser` through the relay |

Switch with `options.Android.GoogleAuthMethod` and `options.Ios.AppleAuthMethod`. `SsoProvider.PlatformDefault`
is Google on Android and Apple on iOS.

### Browser sign-in

Browser sign-ins run through MAUI's `WebAuthenticator` (Custom Tabs on Android, `ASWebAuthenticationSession` on
iOS) and check `state` and `nonce` on the way back. Cancelling the `CancellationToken` ends the call, but the
browser stays open until the user closes it. So does the native Sign in with Apple sheet on iOS.

⚠️ **Apple (everywhere) and Google on Android need a relay endpoint on your server.** Both providers redirect only
to https: Apple always, and Google no longer accepts custom-scheme redirects from Android apps. The provider POSTs
the result to the relay (`response_mode=form_post`), and the relay answers with a redirect to
`BrowserCallbackUri`, carrying every posted field as a query parameter. Apple sends the user's name only
in that POST, and only on the first authorization; the email is also in every ID token.

```csharp
app.MapPost("/signin-relay", async (HttpRequest request) =>
{
    var form = await request.ReadFormAsync();
    var fields = form.Select(x => KeyValuePair.Create(x.Key, (string?)x.Value.ToString()));
    return Results.Redirect($"com.myapp://auth{QueryString.Create(fields)}");
});
```

A runnable copy is in [`demo/SignInRelay`](demo/SignInRelay/SignInRelay.cs).

Register the relay URL as:
- a **Return URL** of the Apple Services ID (`AppleServiceId`), whose primary App ID is your app's App ID, so
  the native and the browser sign-in give the same user identifier
- an **Authorized redirect URI** of the Google web client (`GoogleServerClientId`), for Android `Browser`

iOS Google needs no relay: it uses the iOS client (`Ios.GoogleClientId`) with its reversed-client-ID redirect
(`com.googleusercontent.apps.yyy:/oauth2redirect`) and PKCE, so no secret ships in the app.

⚠️ **On Android, without an activity that catches the `BrowserCallbackUri` scheme the browser never returns to the
app.** Add one to the app's `Platforms/Android`:

```csharp
[Activity(NoHistory = true, LaunchMode = LaunchMode.SingleTop, Exported = true)]
[IntentFilter([Intent.ActionView],
    Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable],
    DataScheme = "com.myapp")]
public class WebAuthenticationCallbackActivity : WebAuthenticatorCallbackActivity
{
}
```

On Android 11+ the manifest also needs the Custom Tabs `<queries>` entry, or `WebAuthenticator` cannot find a browser:

```xml
<queries>
    <intent>
        <action android:name="android.support.customtabs.action.CustomTabsService" />
    </intent>
</queries>
```

iOS needs no URL scheme registration: the authentication session catches its own callback.

⚠️ **A backend that verifies Google ID tokens must accept two audiences**: the web client
(`GoogleServerClientId`) for every Android sign-in, and the iOS client (`Ios.GoogleClientId`) for iOS. Apple
ID tokens carry the App ID's bundle ID from the native sign-in and the Services ID from the browser.

## Supported Platforms

| Feature | Android | iOS |
|---------|---------|-----|
| Password credentials | Credential Manager API | Keychain Services |
| Google Sign-In | Native (Credential Manager) or browser | Browser (code + PKCE) |
| Apple Sign-In | Browser | Native (ASAuthorization) or browser |
| Clear credential state | ClearCredentialState API | Keychain removal |

## License

[MIT](LICENSE)
