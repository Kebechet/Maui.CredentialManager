namespace Maui.CredentialManager.Models.Options;

/// <summary>
/// What the Android Credential Manager offers the user to sign in with.
/// </summary>
public class GetCredentialOptionsDto
{
    /// <summary>
    /// Offers saved passwords.
    /// </summary>
    public bool ArePasswordsIncluded { get; set; } = true;

    /// <summary>
    /// Offers Google accounts. Needs <see cref="CredentialManagerOptions.GoogleServerClientId"/>; without it there are none.
    /// </summary>
    public bool AreGoogleAccountsIncluded { get; set; } = true;

    /// <summary>
    /// Offers only the Google accounts that signed in to this app before.
    /// </summary>
    public bool OnlyAuthorizedAccounts { get; set; } = false;

    /// <summary>
    /// Signs in without a tap when the only credential is one authorized Google account and the user has not signed out.
    /// </summary>
    public bool IsCredentialAutoSelectEnabled { get; set; } = false;

    /// <summary>
    /// Asks Google for the account's verified phone number.
    /// </summary>
    public bool RequestVerifiedPhoneNumber { get; set; } = false;

    /// <summary>
    /// Put into the Google ID token so the backend can reject a replayed token; a random one when null.
    /// </summary>
    public string? GoogleNonce { get; set; }

    /// <summary>
    /// Prefers the UI for identity documents.
    /// </summary>
    public bool PreferIdentityDocUi { get; set; } = false;

    /// <summary>
    /// Offers only what is on this device, and shows no UI when there is nothing.
    /// </summary>
    public bool PreferImmediatelyAvailableCredentials { get; set; } = false;
}
