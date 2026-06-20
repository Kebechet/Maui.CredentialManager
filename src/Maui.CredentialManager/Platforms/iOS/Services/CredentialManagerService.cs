using AuthenticationServices;
using Foundation;
using Maui.CredentialManager.Models;
using Maui.CredentialManager.Models.Options;
using Maui.CredentialManager.Platforms.iOS.Services;
using Security;

namespace Maui.CredentialManager.Services;

public partial class CredentialManagerService
{
    private readonly CredentialManagerIosService _iosService;

    public CredentialManagerService(CredentialManagerIosService iosService, CredentialManagerOptions options)
    {
        _iosService = iosService;
        _options = options;
    }

    private string KeychainServer =>
        _options.Ios.KeychainServer ?? NSBundle.MainBundle.BundleIdentifier ?? "default";

    public async partial Task<CredentialManagerResultDto<bool>> CreatePasswordCredential(
        PasswordCredentialDto passwordCredential, CancellationToken cancellationToken)
    {
        try
        {
            var status = _iosService.StorePassword(KeychainServer, passwordCredential.Id, passwordCredential.Password);
            if (status != SecStatusCode.Success)
            {
                return new CredentialManagerResultDto<bool> { ErrorMessage = $"Failed to store password in Keychain: {status}" };
            }

            return new CredentialManagerResultDto<bool> { Data = true };
        }
        catch (Exception e)
        {
            return new CredentialManagerResultDto<bool> { ErrorMessage = e.Message };
        }
    }

    // Semantic fix: portable getter reads the app's own Keychain entry (no Associated Domains
    // entitlement). The system saved-password picker is on CredentialManagerIosService.
    public async partial Task<CredentialManagerResultDto<CredentialDto>> GetPasswordCredential(CancellationToken cancellationToken)
    {
        try
        {
            var credential = _iosService.RetrievePassword(KeychainServer);
            if (credential is null)
            {
                return new CredentialManagerResultDto<CredentialDto> { ErrorMessage = "No password credential found" };
            }

            return new CredentialManagerResultDto<CredentialDto>
            {
                Data = new CredentialDto
                {
                    PasswordCredential = new PasswordCredentialDto
                    {
                        Id = credential.Value.Account,
                        Password = credential.Value.Password
                    }
                }
            };
        }
        catch (Exception e)
        {
            return new CredentialManagerResultDto<CredentialDto> { ErrorMessage = e.Message };
        }
    }

    public async partial Task<CredentialManagerResultDto<CredentialDto>> ContinueWithSso(SsoProvider provider, CancellationToken cancellationToken)
    {
        var resolvedProvider = provider == SsoProvider.PlatformDefault ? SsoProvider.Apple : provider;

        return resolvedProvider switch
        {
            SsoProvider.Apple => _options.Ios.AppleAuthMethod switch
            {
                SsoAuthMethod.Browser => await HandleAppleSignInBrowser(cancellationToken),
                _ => await HandleAppleSignInNative(cancellationToken)
            },
            SsoProvider.Google => await HandleGoogleSignInBrowser(cancellationToken),
            _ => new CredentialManagerResultDto<CredentialDto>
            {
                ErrorMessage = $"Unsupported SSO provider: {resolvedProvider}"
            }
        };
    }

    // Semantic note: iOS has no provider-state reset equivalent to Android's clearCredentialState,
    // so this deletes the app's stored Keychain passwords.
    public async partial Task<CredentialManagerResultDto<bool>> ClearCredentialState(CancellationToken cancellationToken)
    {
        try
        {
            _iosService.RemovePasswords();
            return new CredentialManagerResultDto<bool> { Data = true };
        }
        catch (Exception e)
        {
            return new CredentialManagerResultDto<bool> { ErrorMessage = e.Message };
        }
    }

    private async Task<CredentialManagerResultDto<CredentialDto>> HandleAppleSignInNative(CancellationToken cancellationToken)
    {
        try
        {
            var appleCredential = await _iosService.PerformAppleSignInAsync(cancellationToken);
            if (appleCredential is null)
            {
                return new CredentialManagerResultDto<CredentialDto> { ErrorMessage = "Apple Sign-In did not return a valid credential" };
            }

            var idToken = appleCredential.IdentityToken is not null
                ? NSString.FromData(appleCredential.IdentityToken, NSStringEncoding.UTF8)?.ToString()
                : null;

            return new CredentialManagerResultDto<CredentialDto>
            {
                Data = new CredentialDto
                {
                    AppleIdCredential = new AppleIdCredentialDto
                    {
                        UserId = appleCredential.User,
                        IdToken = idToken ?? "",
                        Email = appleCredential.Email,
                        GivenName = appleCredential.FullName?.GivenName,
                        FamilyName = appleCredential.FullName?.FamilyName,
                        RealUserStatus = appleCredential.RealUserStatus.ToString()
                    }
                }
            };
        }
        catch (Exception e)
        {
            return new CredentialManagerResultDto<CredentialDto> { ErrorMessage = e.Message };
        }
    }

    private async Task<CredentialManagerResultDto<CredentialDto>> HandleAppleSignInBrowser(CancellationToken cancellationToken)
    {
        try
        {
            if (string.IsNullOrEmpty(_options.AppleServiceId) ||
                string.IsNullOrEmpty(_options.AppleRedirectUri) ||
                string.IsNullOrEmpty(_options.Ios.AppleCallbackScheme))
            {
                return new CredentialManagerResultDto<CredentialDto>
                {
                    ErrorMessage = "Apple Sign-In via browser on iOS requires AppleServiceId, AppleRedirectUri, and Ios.AppleCallbackScheme to be configured"
                };
            }

            var state = Guid.NewGuid().ToString();
            var nonce = Guid.NewGuid().ToString();
            var authUrl = $"https://appleid.apple.com/auth/authorize" +
                          $"?client_id={Uri.EscapeDataString(_options.AppleServiceId)}" +
                          $"&redirect_uri={Uri.EscapeDataString(_options.AppleRedirectUri)}" +
                          $"&response_type=code%20id_token&scope=name%20email" +
                          $"&response_mode=fragment&state={state}&nonce={nonce}";

            var result = await WebAuthenticator.Default.AuthenticateAsync(
                new Uri(authUrl), new Uri(_options.Ios.AppleCallbackScheme));

            var returnedState = result.Properties.GetValueOrDefault("state");
            if (returnedState != state)
            {
                return new CredentialManagerResultDto<CredentialDto>
                {
                    ErrorMessage = "Apple Sign-In state mismatch — possible CSRF attack"
                };
            }

            var idToken = result.IdToken ?? result.Properties.GetValueOrDefault("id_token");
            if (string.IsNullOrEmpty(idToken))
            {
                return new CredentialManagerResultDto<CredentialDto> { ErrorMessage = "Apple Sign-In did not return a valid token" };
            }

            return new CredentialManagerResultDto<CredentialDto>
            {
                Data = new CredentialDto
                {
                    AppleIdCredential = new AppleIdCredentialDto
                    {
                        UserId = result.Properties.GetValueOrDefault("user") ?? "",
                        IdToken = idToken,
                        Email = result.Properties.GetValueOrDefault("email")
                    }
                }
            };
        }
        catch (Exception e)
        {
            return new CredentialManagerResultDto<CredentialDto> { ErrorMessage = e.Message };
        }
    }

    private async Task<CredentialManagerResultDto<CredentialDto>> HandleGoogleSignInBrowser(CancellationToken cancellationToken)
    {
        try
        {
            if (string.IsNullOrEmpty(_options.Ios.GoogleClientId) || string.IsNullOrEmpty(_options.Ios.GoogleRedirectUri))
            {
                return new CredentialManagerResultDto<CredentialDto>
                {
                    ErrorMessage = "Google Sign-In on iOS requires Ios.GoogleClientId and Ios.GoogleRedirectUri to be configured"
                };
            }

            var nonce = Guid.NewGuid().ToString();
            var authUrl = $"https://accounts.google.com/o/oauth2/v2/auth" +
                          $"?client_id={Uri.EscapeDataString(_options.Ios.GoogleClientId)}" +
                          $"&redirect_uri={Uri.EscapeDataString(_options.Ios.GoogleRedirectUri)}" +
                          $"&response_type=id_token&scope=openid%20email%20profile&nonce={nonce}";

            var result = await WebAuthenticator.Default.AuthenticateAsync(
                new Uri(authUrl), new Uri(_options.Ios.GoogleRedirectUri));

            var idToken = result.IdToken ?? result.AccessToken;
            if (string.IsNullOrEmpty(idToken))
            {
                return new CredentialManagerResultDto<CredentialDto> { ErrorMessage = "Google Sign-In did not return a valid token" };
            }

            return new CredentialManagerResultDto<CredentialDto>
            {
                Data = new CredentialDto
                {
                    GoogleIdTokenCredential = new GoogleIdTokenCredentialDto
                    {
                        Id = result.Properties.GetValueOrDefault("email") ?? "",
                        IdToken = idToken
                    }
                }
            };
        }
        catch (Exception e)
        {
            return new CredentialManagerResultDto<CredentialDto> { ErrorMessage = e.Message };
        }
    }
}
