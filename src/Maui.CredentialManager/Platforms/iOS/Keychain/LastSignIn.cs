namespace Maui.CredentialManager.Platforms.iOS.Keychain;

/// <summary>
/// How the user last signed in on this device.
/// </summary>
/// <param name="Method">What they signed in with.</param>
/// <param name="UserId">The account of a password, or Apple's identifier of the user.</param>
internal sealed record LastSignIn(LastSignInMethod Method, string UserId);

internal enum LastSignInMethod
{
    Password,
    Apple
}
