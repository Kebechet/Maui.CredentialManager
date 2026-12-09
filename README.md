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
@using Maui.CredentialManager.Enums
@using Maui.CredentialManager.Models
@using Maui.CredentialManager.Services
@inject ICredentialManagerService CredentialManagerService

// Save password
await CredentialManagerService.CreatePasswordCredential(
    new PasswordCredentialDto { Id = "user@example.com", Password = "secret" },
    cancellationToken);

// Retrieve password
var result = await CredentialManagerService.GetPasswordCredential(cancellationToken);

// SSO (Google on Android, Apple on iOS by default)
var ssoResult = await CredentialManagerService.ContinueWithSso(
    SsoProvider.PlatformDefault, nonce, cancellationToken);

// Offer a returning user the account they used before
var savedResult = await CredentialManagerService.GetSavedCredential(
    AccountOffer.UsedInApp, nonce, cancellationToken);

// The user signed in some other way
await CredentialManagerService.ReportOtherSignIn(cancellationToken);

// The user signed out
await CredentialManagerService.ClearCredentialState(cancellationToken);

// The user deleted their account, see "Account deletion" below
await CredentialManagerService.RevokeGoogleAccess(googleAccountId, cancellationToken);
```

Nothing throws. A result without `IsSuccess` says why in `Error`, so an app can tell a user who changed their mind from
a failure; `ErrorMessage` is for logs.

| `Error` | Meaning |
|---------|---------|
| `Cancelled` | the user closed the UI, or the app cancelled the token |
| `NoCredential` | there is nothing saved to offer, or no access that this device can revoke |
| `NotConfigured` | an option this call needs is not set |
| `NotSupported` | the platform or the device cannot do it |
| `Failed` | anything else |

### Nonce

An ID token alone proves who the user is, so whoever gets hold of one can sign in with it. Pass a nonce to prevent that:

1. The app makes a random value and passes its SHA-256 hash as `nonce`. It comes back in the ID token's `nonce` claim.
2. The app sends the ID token **and the random value** to the backend.
3. The backend verifies the token and compares the claim with the hash of the value it got. A stolen token does not say
   what that value was.

### Returning and new users

`GetSavedCredential` offers the user an account and shows nothing when there is none, so it can run as soon as a sign-in
or sign-up page opens. `AccountOffer` says which accounts:

| `AccountOffer` | For | Offers |
|----------------|-----|--------|
| `UsedInApp` | a sign-in page | the account the user had in this app |
| `AllOnDevice` | a sign-up page | the same, and when there is none, every Google account on an Android device, so a new user signs up without typing anything. iOS has no such list and offers the same as `UsedInApp` |

The account the user had in this app:

- **Android** offers the saved passwords and the Google accounts that signed in to this app before. A single Google
  account signs in without a tap. Call `ClearCredentialState` when the user signs out, or it signs them straight back in.
- **iOS** offers the last of these three. They survive reinstalling the app. Call `DeleteSavedCredential` when the server
  no longer accepts the password.

  | Last sign-in | What the user sees |
  |--------------|--------------------|
  | The password saved by `CreatePasswordCredential` | Face ID, Touch ID or the passcode. Add `NSFaceIDUsageDescription` to `Info.plist` and set `options.Ios.PasswordAccessReason` |
  | Native Sign in with Apple | Apple's sheet |
  | Google through `ContinueWithSso` | iOS asks whether the app may use accounts.google.com to sign in, then the browser opens on that account, where Google may ask to confirm it |

  After Sign in with Apple in the browser it offers nothing until one of the three is used again.

`AllOnDevice` follows [Google's order](https://developer.android.com/identity/sign-in/credential-manager-siwg-implementation#use-other):
the device's other Google accounts come only when no Google account has signed in to the app. A saved password stops
them too, because the library offers it in the same first request. Google's bottom sheet never signs in without a tap, and
a Google account new to the app also confirms Google's consent screen. It needs `GoogleServerClientId`, or the result is
`NotConfigured`. Unlike the button flow of `ContinueWithSso`, it shows nothing when the device has no Google account.

⚠️ On Android 13 and older, Google stops showing its sheet to the app for a while after the user has dismissed it a few
times in a row (four times on Android 13). `GetSavedCredential` then returns `NoCredential` with nothing on screen, with
either `AccountOffer`, and a sign-in in between does not end it. `ContinueWithSso` keeps working, so keep a sign-in
button on the page.

Call `ReportOtherSignIn` after a sign-in that did not go through `ICredentialManagerService`, such as your own Google
sign-in, a passkey or a typed password. Otherwise iOS offers the account the user had before it.

### Account deletion

After a user deletes their account, `GetSavedCredential` can still offer it, and signing in could create it again. To
prevent that, do this in this order:

1. If they signed in with Google, call `RevokeGoogleAccess` with the `GoogleIdTokenCredential.Id` of that sign-in.
2. If they signed in with Apple, [revoke their tokens](https://developer.apple.com/documentation/signinwithapplerestapi/revoke-tokens)
   on your backend, which gets them for the `AppleIdCredential.AuthorizationCode` of that sign-in.
3. On iOS, call `DeleteSavedCredential`.
4. Call `ClearCredentialState`, as at every sign-out. On Android it keeps `GetSavedCredential` from signing the user
   straight back in if step 1 failed. ⚠️ On iOS, step 1 does nothing after it.

`RevokeGoogleAccess` shows nothing to the user, and Google asks for their consent again at the next sign-in. The user's
other Android devices can offer the account for a while longer. `AllOnDevice` still lists it among the device's accounts,
as it lists any account that never signed in, so picking it there signs up anew after Google's consent screen.

- ⚠️ Google revokes the access of your whole Google Cloud project, so the project's other apps and websites lose it too.
- On iOS it needs the refresh token of the Google sign-in. The library keeps that in the Keychain, on this device only,
  until `RevokeGoogleAccess` or `ClearCredentialState` deletes it. Google stops accepting it after six months.
- It returns `NoCredential` when this device cannot revoke the access: on iOS without that token, on Android when the
  Google account is not on the phone. Without Google Play services, Android returns `NotSupported`. The user can always
  remove the access [in their Google account](https://myaccount.google.com/connections).

### Accessing platform-specific features

`ICredentialManagerService` is the portable wrapper — it exposes only the cross-platform subset
(save/get password, SSO, returning and new users, clear state) and returns DTOs. For the full native surface, inject the
fully platform-dependent service inside a platform guard, in C# code (Razor does not support `#if` around `@inject`).
These return native iOS/Android types:

```csharp
#if ANDROID
var credentialManager = serviceProvider.GetRequiredService<CredentialManagerAndroidService>();
#elif IOS
var credentialManager = serviceProvider.GetRequiredService<CredentialManagerIosService>();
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
| Account deletion | `RevokeGoogleAccessAsync` |
| Raw | `GetCredentialAsync(GetCredentialRequest)`, `CreateCredentialAsync(CreateCredentialRequest)`, `SignalCredentialStateAsync(SignalCredentialStateRequest)`, `ClearCredentialStateAsync(ClearCredentialStateRequest)` |

Cancelling the `CancellationToken` ends the call. On Android 14+ it also closes the Credential Manager UI; on older
versions the UI stays until the user closes it.

**iOS** (`CredentialManagerIosService`): `GetAppleIdCredentialStateAsync`, `PerformPasswordRequestAsync`
(system picker), `PerformAppleSignInAsync`, `CreatePasskeyAsync`, `GetPasskeyAsync`, and Keychain access
(`StorePassword`, `RetrievePasswordAsync`, `RemovePasswords`).

All services are singletons, and the wrapper delegates to the same platform service instance you inject.

### Sign-in methods

`ContinueWithSso` picks the method per provider and platform:

| Provider | Android | iOS |
|----------|---------|-----|
| Google | `Native` (Credential Manager, default) or `Browser` | `Browser` only, code + PKCE |
| Apple | `Browser` only, through the relay | `Native` (ASAuthorization, default) or `Browser` through the relay |

Switch with `options.Android.GoogleAuthMethod` and `options.Ios.AppleAuthMethod`. `SsoProvider.PlatformDefault`
is Google on Android and Apple on iOS.

An Android phone that cannot sign in to Google natively, such as one without Google Play services, opens Google in the
browser instead, if `Android.GoogleRedirectUri` and `BrowserCallbackUri` are set (see [Browser sign-in](#browser-sign-in)).
If they are not, the result is `NotSupported`. A user who closes the native sheet or has no Google account on the phone
is not sent to the browser.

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
app.MapPost("/signin-relay", async (HttpRequest request, HttpResponse response) =>
{
    var form = await request.ReadFormAsync();
    var fields = form.Select(x => KeyValuePair.Create(x.Key, (string?)x.Value.ToString()));

    // Not Results.Redirect: it logs the URL, and this one holds the ID token
    response.Headers.CacheControl = "no-store";
    response.Redirect($"com.myapp://auth{QueryString.Create(fields)}");
});
```

A runnable copy is in [`demo/SignInRelay`](demo/SignInRelay/SignInRelay.cs).

Register the relay URL as:
- a **Return URL** of the Apple Services ID (`AppleServiceId`), whose primary App ID is your app's App ID, so
  the native and the browser sign-in give the same user identifier
- an **Authorized redirect URI** of the Google web client (`GoogleServerClientId`), for Google in the browser on Android

iOS Google needs no relay: it uses the iOS client (`Ios.GoogleClientId`) with its reversed-client-ID redirect
(`com.googleusercontent.apps.yyy:/oauth2redirect`) and PKCE, so no secret ships in the app.

⚠️ **On Android, browser sign-ins fail at once without an activity that catches the `BrowserCallbackUri` scheme.**
Add one to the app's `Platforms/Android`:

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
| Returning users | Credential Manager API | Keychain, native Apple or Google in the browser |
| New users (`AllOnDevice`) | Google's bottom sheet with every Google account on the device | not available |
| Clear credential state | ClearCredentialState API | deletes the Google refresh tokens |
| Revoke Google access | Google Play services | Google's revocation endpoint |

## License

[MIT](LICENSE)
