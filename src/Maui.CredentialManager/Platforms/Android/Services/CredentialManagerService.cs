using AndroidX.Credentials;
using AndroidX.Credentials.Exceptions;
using Maui.CredentialManager.Models;
using Maui.CredentialManager.Models.Options;
using Maui.CredentialManager.Platforms.Android.Services;
using Maui.CredentialManager.Services.Browser;
using Google.Android.Libraries.Identity.GoogleId;

namespace Maui.CredentialManager.Services;

public partial class CredentialManagerService
{
    private readonly CredentialManagerAndroidService _androidService;

    public CredentialManagerService(CredentialManagerAndroidService androidService, CredentialManagerOptions options)
    {
        _androidService = androidService;
        _options = options;
    }

    public async partial Task<CredentialManagerResultDto<bool>> CreatePasswordCredential(
        PasswordCredentialDto passwordCredential, CancellationToken cancellationToken)
    {
        try
        {
            var res = await _androidService.SavePasswordAsync(passwordCredential.Id, passwordCredential.Password, cancellationToken);
            if (res is null)
            {
                return new CredentialManagerResultDto<bool> { ErrorMessage = "No password credential found" };
            }

            return new CredentialManagerResultDto<bool> { Data = true };
        }
        catch (Exception e)
        {
            return new CredentialManagerResultDto<bool> { ErrorMessage = DescribeError(e) };
        }
    }

    public async partial Task<CredentialManagerResultDto<CredentialDto>> GetPasswordCredential(CancellationToken cancellationToken)
    {
        try
        {
            var res = await _androidService.GetCredentialAsync(new GetPasswordCredentialOptionsDto(), cancellationToken);
            return MapGetCredentialResponse(res);
        }
        catch (Exception e)
        {
            return new CredentialManagerResultDto<CredentialDto> { ErrorMessage = DescribeError(e) };
        }
    }

    public async partial Task<CredentialManagerResultDto<CredentialDto>> ContinueWithSso(SsoProvider provider, CancellationToken cancellationToken)
    {
        var resolvedProvider = provider == SsoProvider.PlatformDefault ? SsoProvider.Google : provider;

        return resolvedProvider switch
        {
            SsoProvider.Google => _options.Android.GoogleAuthMethod switch
            {
                SsoAuthMethod.Browser => await ReturnErrorsAsResult(() => BrowserSignIn.SignInWithGoogleThroughRelayAsync(_options, cancellationToken)),
                _ => await HandleGoogleSignInNative(cancellationToken)
            },
            SsoProvider.Apple => await ReturnErrorsAsResult(() => BrowserSignIn.SignInWithAppleAsync(_options, cancellationToken)),
            _ => new CredentialManagerResultDto<CredentialDto>
            {
                ErrorMessage = $"Unsupported SSO provider: {resolvedProvider}"
            }
        };
    }

    public async partial Task<CredentialManagerResultDto<bool>> ClearCredentialState(CancellationToken cancellationToken)
    {
        try
        {
            await _androidService.ClearCredentialStateAsync(cancellationToken);
            return new CredentialManagerResultDto<bool> { Data = true };
        }
        catch (Exception e)
        {
            return new CredentialManagerResultDto<bool> { ErrorMessage = DescribeError(e) };
        }
    }

    private async Task<CredentialManagerResultDto<CredentialDto>> HandleGoogleSignInNative(CancellationToken cancellationToken)
    {
        try
        {
            if (string.IsNullOrEmpty(_options.GoogleServerClientId))
            {
                return new CredentialManagerResultDto<CredentialDto>
                {
                    ErrorMessage = "Google Sign-In requires GoogleServerClientId to be configured"
                };
            }

            var res = await _androidService.SignInWithGoogleAsync(cancellationToken);
            return MapGetCredentialResponse(res);
        }
        catch (Exception e)
        {
            return new CredentialManagerResultDto<CredentialDto> { ErrorMessage = DescribeError(e) };
        }
    }

    private CredentialManagerResultDto<CredentialDto> MapGetCredentialResponse(GetCredentialResponse? res)
    {
        if (res is null || res.Credential is null)
        {
            return new CredentialManagerResultDto<CredentialDto> { ErrorMessage = "No password credential found" };
        }

        if (res.Credential.GetType() == typeof(PublicKeyCredential))
        {
            return new CredentialManagerResultDto<CredentialDto>
            {
                Data = new CredentialDto
                {
                    PublicKeyCredential = new PublicKeyCredentialDto
                    {
                        AuthenticationResponseJson = ((PublicKeyCredential)res.Credential).AuthenticationResponseJson
                    }
                }
            };
        }

        if (res.Credential.GetType() == typeof(PasswordCredential))
        {
            return new CredentialManagerResultDto<CredentialDto>
            {
                Data = new CredentialDto
                {
                    PasswordCredential = new PasswordCredentialDto
                    {
                        Id = ((PasswordCredential)res.Credential).Id,
                        Password = ((PasswordCredential)res.Credential).Password
                    }
                }
            };
        }

        if (res.Credential.GetType() == typeof(CustomCredential))
        {
            try
            {
                var googleIdTokenCredential = GoogleIdTokenCredential.CreateFrom(((CustomCredential)res.Credential).Data);
                return new CredentialManagerResultDto<CredentialDto>
                {
                    Data = new CredentialDto
                    {
                        GoogleIdTokenCredential = new GoogleIdTokenCredentialDto
                        {
                            Id = googleIdTokenCredential.Id,
                            IdToken = googleIdTokenCredential.IdToken,
                            DisplayName = googleIdTokenCredential.DisplayName,
                            FamilyName = googleIdTokenCredential.FamilyName,
                            GivenName = googleIdTokenCredential.GivenName,
                            ProfilePictureUri = googleIdTokenCredential.ProfilePictureUri?.ToString(),
                            PhoneNumber = googleIdTokenCredential.PhoneNumber
                        }
                    }
                };
            }
            catch (GoogleIdTokenParsingException)
            {
                return new CredentialManagerResultDto<CredentialDto> { ErrorMessage = "Received an invalid Google ID token response" };
            }
        }

        return new CredentialManagerResultDto<CredentialDto> { ErrorMessage = "Unexpected type of credential" };
    }

    /// <summary>
    /// androidx credential exceptions often carry no message, which .NET renders as "Exception of type '...' was
    /// thrown"; their type (for example <c>TYPE_NO_CREDENTIAL</c> or <c>TYPE_USER_CANCELED</c>) says what happened.
    /// </summary>
    private static string DescribeError(Exception exception)
    {
        return exception switch
        {
            GetCredentialException getCredentialException => DescribeCredentialError(getCredentialException.Type, getCredentialException.ErrorMessage),
            CreateCredentialException createCredentialException => DescribeCredentialError(createCredentialException.Type, createCredentialException.ErrorMessage),
            ClearCredentialException clearCredentialException => DescribeCredentialError(clearCredentialException.Type, clearCredentialException.ErrorMessage),
            _ => exception.Message
        };
    }

    private static string DescribeCredentialError(string type, string? errorMessage)
    {
        return string.IsNullOrEmpty(errorMessage)
            ? type
            : $"{type}: {errorMessage}";
    }
}
