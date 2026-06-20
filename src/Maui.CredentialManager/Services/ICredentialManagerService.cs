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
    /// Stores a username/password credential. Android uses the Credential Manager
    /// <c>CreatePasswordRequest</c>; iOS writes directly to the Keychain.
    /// </summary>
    Task<CredentialManagerResultDto<bool>> CreatePasswordCredential(
        PasswordCredentialDto passwordCredential, CancellationToken cancellationToken);

    /// <summary>
    /// Retrieves a stored password credential. On Android this opens the Credential Manager account
    /// selector. On iOS this reads the app's own Keychain entry (no Associated Domains entitlement
    /// required); for the iOS system saved-password picker, inject <c>CredentialManagerIosService</c>
    /// and call its system-password method.
    /// </summary>
    Task<CredentialManagerResultDto<CredentialDto>> GetPasswordCredential(
        CancellationToken cancellationToken);

    /// <summary>
    /// Initiates a Single Sign-On flow. <see cref="SsoProvider.PlatformDefault"/> resolves to Google
    /// on Android and Apple on iOS. Google is native on Android / browser on iOS; Apple is native on
    /// iOS / browser on Android.
    /// </summary>
    Task<CredentialManagerResultDto<CredentialDto>> ContinueWithSso(
        SsoProvider provider, CancellationToken cancellationToken);

    /// <summary>
    /// Best-effort sign-out reset. On Android this calls Credential Manager <c>clearCredentialState</c>
    /// (asks providers to forget cached sign-in state; does not delete stored credentials). On iOS
    /// there is no equivalent provider-state API, so this deletes the app's stored Keychain passwords.
    /// The semantics differ by design.
    /// </summary>
    Task<CredentialManagerResultDto<bool>> ClearCredentialState(
        CancellationToken cancellationToken);
}
