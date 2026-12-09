using Maui.CredentialManager.Enums;
using Maui.CredentialManager.Models;

namespace Maui.CredentialManager.Services;

/// <summary>
/// Platform-independent credential operations supported on every platform. This is the portable
/// intersection and returns only DTOs. For the full native surface (Android account filtering,
/// prepare/settings intent, passkeys; iOS Apple-ID credential state, system password picker,
/// Keychain access, passkeys) inject the concrete <c>CredentialManagerAndroidService</c> or
/// <c>CredentialManagerIosService</c> directly inside a platform guard.
/// </summary>
public interface ICredentialManagerService
{
    /// <summary>
    /// Stores a username/password credential. Android asks the user whether to save it to their password provider.
    /// iOS writes it to the app's Keychain without asking, replacing the one stored before, and gives it back only
    /// after Face ID, Touch ID or the passcode.
    /// </summary>
    Task<CredentialManagerResultDto<bool>> CreatePasswordCredential(
        PasswordCredentialDto passwordCredential, CancellationToken cancellationToken);

    /// <summary>
    /// Retrieves a stored password credential. On Android this opens the Credential Manager selector with the saved
    /// passwords. On iOS this reads the app's own Keychain entry (no Associated Domains entitlement required) after
    /// Face ID, Touch ID or the passcode; for the iOS system saved-password picker, inject
    /// <c>CredentialManagerIosService</c> and call its system-password method.
    /// </summary>
    Task<CredentialManagerResultDto<CredentialDto>> GetPasswordCredential(
        CancellationToken cancellationToken);

    /// <summary>
    /// <see cref="GetSavedCredential(AccountOffer, string?, CancellationToken)"/> with a random nonce.
    /// </summary>
    Task<CredentialManagerResultDto<CredentialDto>> GetSavedCredential(
        AccountOffer accountOffer, CancellationToken cancellationToken);

    /// <summary>
    /// Offers the user an account to sign in with, and shows no UI when there is none
    /// (<see cref="CredentialManagerError.NoCredential"/>), so it can run as soon as a sign-in or sign-up page opens.
    /// <para>Android offers the saved passwords and the Google accounts that signed in to this app; a single Google
    /// account signs in without a tap unless <see cref="ClearCredentialState"/> was called since. With
    /// <see cref="AccountOffer.AllOnDevice"/> and none of those, it then offers every Google account on the device: the
    /// user picks one and, the first time, confirms Google's consent screen. Without
    /// <see cref="Models.Options.CredentialManagerOptions.GoogleServerClientId"/> that step returns
    /// <see cref="CredentialManagerError.NotConfigured"/>. On Android 13 and older, after the user has dismissed Google's
    /// sheet a few times in a row, Google stops showing it to the app for a while and the result is
    /// <see cref="CredentialManagerError.NoCredential"/>; <see cref="ContinueWithSso(SsoProvider, string?, CancellationToken)"/>
    /// keeps working.</para>
    /// <para>iOS offers the last of the password stored by <see cref="CreatePasswordCredential"/>, the native Sign in with
    /// Apple and Google, whatever the <paramref name="accountOffer"/>. They survive reinstalling the app. Google opens in
    /// the browser, so iOS first asks the user whether the app may use accounts.google.com to sign in. After Sign in with
    /// Apple in the browser, or a sign-in reported with <see cref="ReportOtherSignIn(string?, CancellationToken)"/>, it
    /// offers nothing until one of those three is used again.</para>
    /// </summary>
    /// <param name="accountOffer">Whether a user with no account in this app is offered the device's accounts.</param>
    /// <param name="nonce">See <see cref="ContinueWithSso(SsoProvider, string?, CancellationToken)"/>.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<CredentialManagerResultDto<CredentialDto>> GetSavedCredential(
        AccountOffer accountOffer, string? nonce, CancellationToken cancellationToken);

    /// <summary>
    /// <see cref="ContinueWithSso(SsoProvider, string?, CancellationToken)"/> with a random nonce, which the backend cannot check.
    /// </summary>
    Task<CredentialManagerResultDto<CredentialDto>> ContinueWithSso(
        SsoProvider provider, CancellationToken cancellationToken);

    /// <summary>
    /// Initiates a Single Sign-On flow. <see cref="SsoProvider.PlatformDefault"/> resolves to Google
    /// on Android and Apple on iOS. Google is native on Android / browser on iOS; Apple is native on
    /// iOS / browser on Android.
    /// <para>On an Android phone that cannot sign in to Google natively, such as one without Google Play services, Google
    /// opens in the browser if that is configured; if not, the result is <see cref="CredentialManagerError.NotSupported"/>.</para>
    /// </summary>
    /// <param name="provider">Who signs the user in.</param>
    /// <param name="nonce">
    /// Returned unchanged in the ID token's <c>nonce</c> claim; a random one when null. To make a stolen ID token useless,
    /// pass the SHA-256 hash of a random value, send that value to the backend with the token and have the backend
    /// compare its hash with the claim.
    /// </param>
    /// <param name="cancellationToken">Cancels the sign-in.</param>
    Task<CredentialManagerResultDto<CredentialDto>> ContinueWithSso(
        SsoProvider provider, string? nonce, CancellationToken cancellationToken);

    /// <summary>
    /// Call it when the user signs out. Android's credential providers forget the sign-in, so
    /// <see cref="GetSavedCredential(AccountOffer, string?, CancellationToken)"/> does not sign the user straight back
    /// in; stored credentials are kept. iOS never signs a user in without asking; there it deletes the tokens that
    /// <see cref="RevokeGoogleAccess"/> needs, so call that one first.
    /// </summary>
    Task<CredentialManagerResultDto<bool>> ClearCredentialState(
        CancellationToken cancellationToken);

    /// <summary>
    /// Deletes what <see cref="GetSavedCredential(AccountOffer, string?, CancellationToken)"/> offers. Call it when the
    /// server no longer accepts the saved password, and when the user deletes their account. iOS only: on Android the
    /// user's password provider owns the credentials and an app cannot delete them
    /// (<see cref="CredentialManagerError.NotSupported"/>).
    /// </summary>
    Task<CredentialManagerResultDto<bool>> DeleteSavedCredential(
        CancellationToken cancellationToken);

    /// <summary>
    /// Takes back the access the user gave the app with Google sign-in, without showing any UI. Call it when they delete
    /// their account: <see cref="GetSavedCredential(AccountOffer, string?, CancellationToken)"/> with
    /// <see cref="AccountOffer.UsedInApp"/> stops offering that Google account, and Google asks for consent again at the
    /// next sign-in. <see cref="AccountOffer.AllOnDevice"/> still lists it among the device's accounts, behind that
    /// consent.
    /// <para>Google revokes the access of the whole Google Cloud project, so the user's other devices and the project's
    /// other apps and websites lose it too.</para>
    /// <para>The result is <see cref="CredentialManagerError.NoCredential"/> when there is no access, but also when this
    /// device cannot revoke it. On Android that is when the Google account is not on the phone. On iOS it is when the
    /// account has not signed in with Google through this interface since the last <see cref="ClearCredentialState"/>, or
    /// did so over six months ago, after which Google does not accept the sign-in's token.</para>
    /// </summary>
    /// <param name="accountId">The <see cref="GoogleIdTokenCredentialDto.Id"/> of the sign-in, in the same case.</param>
    /// <param name="cancellationToken">Stops waiting; Google may still revoke the access.</param>
    Task<CredentialManagerResultDto<bool>> RevokeGoogleAccess(
        string accountId, CancellationToken cancellationToken);

    /// <summary>
    /// <see cref="ReportOtherSignIn(string?, CancellationToken)"/> for a sign-in without a password.
    /// </summary>
    Task<CredentialManagerResultDto<bool>> ReportOtherSignIn(
        CancellationToken cancellationToken);

    /// <summary>
    /// Call it when the user signs in other than through this interface, for example with the app's own Google sign-in or
    /// a typed password, so that <see cref="GetSavedCredential(AccountOffer, string?, CancellationToken)"/> does not
    /// offer the account they had before. The stored password is kept. Only iOS remembers the last sign-in; on Android
    /// this does nothing.
    /// </summary>
    /// <param name="passwordId">
    /// The <see cref="PasswordCredentialDto.Id"/> the user signed in with, or null for a sign-in without a password. If
    /// that is the account iOS would offer anyway, it still does.
    /// </param>
    /// <param name="cancellationToken">Cancels the request.</param>
    Task<CredentialManagerResultDto<bool>> ReportOtherSignIn(
        string? passwordId, CancellationToken cancellationToken);
}
