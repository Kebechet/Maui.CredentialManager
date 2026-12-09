using Maui.CredentialManager.Enums;

namespace Maui.CredentialManager.Models.Options;

/// <summary>
/// Configuration for the credential manager, including shared SSO settings
/// and platform-specific options for Android and iOS.
/// </summary>
/// <remarks>
/// Browser sign-ins whose provider only redirects to https (Apple everywhere, Google on Android) go through a relay
/// endpoint on your server: the provider POSTs the result to it (<c>response_mode=form_post</c>) and the relay
/// redirects to <see cref="BrowserCallbackUri"/> with every posted field as a query parameter.
/// </remarks>
public class CredentialManagerOptions
{
    /// <summary>
    /// OAuth 2.0 Web client ID from Google Cloud Console. The audience of every Google ID token on Android: the
    /// native sign-in passes it as the server client ID and the browser sign-in signs in with it.
    /// </summary>
    public string? GoogleServerClientId { get; set; }

    /// <summary>
    /// Services ID registered in the Apple Developer portal for Sign in with Apple in the browser.
    /// </summary>
    public string? AppleServiceId { get; set; }

    /// <summary>
    /// The https relay endpoint registered as a Return URL on <see cref="AppleServiceId"/>.
    /// </summary>
    public string? AppleRedirectUri { get; set; }

    /// <summary>
    /// The app URL the relay endpoint redirects to, for example <c>myapp://auth</c>. On Android its scheme needs a
    /// <c>WebAuthenticatorCallbackActivity</c> intent filter; on iOS the authentication session catches it itself.
    /// </summary>
    public string? BrowserCallbackUri { get; set; }

    /// <summary>
    /// Android-specific credential options.
    /// </summary>
    public AndroidCredentialOptions Android { get; set; } = new();

    /// <summary>
    /// iOS-specific credential options.
    /// </summary>
    public IosCredentialOptions Ios { get; set; } = new();
}

/// <summary>
/// Android-specific SSO configuration.
/// </summary>
public class AndroidCredentialOptions
{
    /// <summary>
    /// The https relay endpoint registered as an authorized redirect URI on the <see cref="CredentialManagerOptions.GoogleServerClientId"/>
    /// web client. Only for Google sign-in in the browser, whether <see cref="GoogleAuthMethod"/> chose it or it is the
    /// fallback: Google no longer accepts custom URI scheme redirects from Android apps.
    /// </summary>
    public string? GoogleRedirectUri { get; set; }

    /// <summary>
    /// How Google SSO is handled on Android. Defaults to <see cref="SsoAuthMethod.Native"/>, which falls back to the
    /// browser on a phone that cannot sign in natively, such as one without Google Play services, if
    /// <see cref="GoogleRedirectUri"/> and <see cref="CredentialManagerOptions.BrowserCallbackUri"/> are set.
    /// </summary>
    public SsoAuthMethod GoogleAuthMethod { get; set; } = SsoAuthMethod.Native;

    /// <summary>
    /// How Apple SSO is handled on Android. Always <see cref="SsoAuthMethod.Browser"/>: Apple has no Android SDK.
    /// </summary>
    public SsoAuthMethod AppleAuthMethod { get; } = SsoAuthMethod.Browser;
}

/// <summary>
/// iOS-specific SSO configuration.
/// </summary>
public class IosCredentialOptions
{
    /// <summary>
    /// Server identifier used for Keychain password storage.
    /// Defaults to the app bundle ID if not set.
    /// </summary>
    public string? KeychainServer { get; set; }

    /// <summary>
    /// The sentence iOS shows when it asks for Touch ID or the passcode to read the stored password, read on every
    /// request so it can follow the app's language. Face ID shows the app's <c>NSFaceIDUsageDescription</c> instead,
    /// which the app's <c>Info.plist</c> needs.
    /// </summary>
    public Func<string>? PasswordAccessReason { get; set; }

    /// <summary>
    /// iOS OAuth client ID from Google Cloud Console, for example <c>123-abc.apps.googleusercontent.com</c>. Google
    /// redirects to its reversed form (<c>com.googleusercontent.apps.123-abc:/oauth2redirect</c>), which the
    /// authentication session catches itself. The ID tokens it returns have this client ID as their audience.
    /// </summary>
    public string? GoogleClientId { get; set; }

    /// <summary>
    /// How Google SSO is handled on iOS. Always <see cref="SsoAuthMethod.Browser"/>: this library has no native Google SDK on iOS.
    /// </summary>
    public SsoAuthMethod GoogleAuthMethod { get; } = SsoAuthMethod.Browser;

    /// <summary>
    /// How Apple SSO is handled on iOS. Defaults to <see cref="SsoAuthMethod.Native"/>.
    /// </summary>
    public SsoAuthMethod AppleAuthMethod { get; set; } = SsoAuthMethod.Native;
}
