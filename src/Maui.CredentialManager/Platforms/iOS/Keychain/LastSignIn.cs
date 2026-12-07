namespace Maui.CredentialManager.Platforms.iOS.Keychain;

/// <summary>
/// How the user last signed in on this device.
/// </summary>
/// <param name="Method">What they signed in with.</param>
/// <param name="UserId">The account of a password, Apple's identifier of the user, or the email of a Google account.</param>
internal sealed record LastSignIn(LastSignInMethod Method, string UserId);

internal enum LastSignInMethod
{
    Password,
    Apple,
    Google
}
