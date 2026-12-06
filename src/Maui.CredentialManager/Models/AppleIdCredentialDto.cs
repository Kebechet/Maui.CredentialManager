namespace Maui.CredentialManager.Models;

public class AppleIdCredentialDto
{
    public required string UserId { get; set; }
    public required string IdToken { get; set; }

    /// <summary>
    /// Short-lived code the backend exchanges for Apple refresh tokens, which it needs to revoke the user's
    /// authorization when they delete their account.
    /// </summary>
    public string? AuthorizationCode { get; set; }

    /// <summary>
    /// The native sign-in returns it only the first time the user authorizes the app, as both flows do with
    /// <see cref="GivenName"/> and <see cref="FamilyName"/>; the browser sign-in returns it every time.
    /// </summary>
    public string? Email { get; set; }
    public string? GivenName { get; set; }
    public string? FamilyName { get; set; }
    public string? RealUserStatus { get; set; }
}
