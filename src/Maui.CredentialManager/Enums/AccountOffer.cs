namespace Maui.CredentialManager.Enums;

/// <summary>
/// Which accounts <see cref="Services.ICredentialManagerService.GetSavedCredential(AccountOffer, string?, CancellationToken)"/>
/// offers.
/// </summary>
public enum AccountOffer
{
    /// <summary>
    /// The accounts the user signed in to this app with before. For a sign-in page.
    /// </summary>
    UsedInApp,

    /// <summary>
    /// The accounts of <see cref="UsedInApp"/>, and when there are none, every Google account on an Android device, so
    /// that a new user signs up without typing anything. For a sign-up page. A saved password counts as an account of
    /// <see cref="UsedInApp"/>, and a Google account new to the app also confirms Google's consent screen. iOS has no
    /// list of the device's accounts and offers the same as <see cref="UsedInApp"/>.
    /// </summary>
    AllOnDevice
}
