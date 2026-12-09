namespace Maui.CredentialManager.Models;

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
    /// The accounts of <see cref="UsedInApp"/>, and when there are none, every account on the device, so that a new
    /// user signs up with one tap. For a sign-up page. Only Android has such a list, of its Google accounts; iOS offers
    /// the same as <see cref="UsedInApp"/>.
    /// </summary>
    AllOnDevice
}
