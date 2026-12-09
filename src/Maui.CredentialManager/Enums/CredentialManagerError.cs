namespace Maui.CredentialManager.Enums;

/// <summary>
/// Why an operation gave no result, so an app can stay silent, offer another way to sign in or report a failure.
/// </summary>
public enum CredentialManagerError
{
    /// <summary>
    /// The user closed the UI, or the app cancelled the token.
    /// </summary>
    Cancelled = 1,

    /// <summary>
    /// There is no saved credential to offer, or no access that this device can revoke.
    /// </summary>
    NoCredential,

    /// <summary>
    /// The app did not set the options this operation needs.
    /// </summary>
    NotConfigured,

    /// <summary>
    /// The platform or the device cannot do this, for example no credential provider is set up on it.
    /// </summary>
    NotSupported,

    /// <summary>
    /// Anything else; <see cref="Models.CredentialManagerResultDto{TData}.ErrorMessage"/> says what.
    /// </summary>
    Failed
}
