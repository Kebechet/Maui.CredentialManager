using Android.Gms.Common;
using Android.Gms.Common.Apis;
using AndroidX.Credentials;
using AndroidX.Credentials.Exceptions;
using Google.Android.Libraries.Identity.GoogleId;
using Maui.CredentialManager.Enums;
using Maui.CredentialManager.Models;
using Maui.CredentialManager.Models.Options;
using Maui.CredentialManager.Platforms.Android.Services;
using Maui.CredentialManager.Services.Browser;

namespace Maui.CredentialManager.Services;

public partial class CredentialManagerService
{
    /// <summary>
    /// Google reports an app it does not know (no Android OAuth client with the app's package name and signing key) as
    /// a cancellation with this message, although the user cancelled nothing.
    /// </summary>
    private const string GoogleReauthFailedMessage = "Account reauth failed";

    private readonly CredentialManagerAndroidService _androidService;

    public CredentialManagerService(CredentialManagerAndroidService androidService, CredentialManagerOptions options)
    {
        _androidService = androidService;
        _options = options;
    }

    public partial Task<CredentialManagerResultDto<bool>> CreatePasswordCredential(
        PasswordCredentialDto passwordCredential, CancellationToken cancellationToken)
    {
        return ReturnErrorsAsResult(async () =>
        {
            await _androidService.SavePasswordAsync(passwordCredential.Id, passwordCredential.Password, cancellationToken);
            return CredentialManagerResultDto<bool>.Success(true);
        });
    }

    public partial Task<CredentialManagerResultDto<CredentialDto>> GetPasswordCredential(CancellationToken cancellationToken)
    {
        return GetCredential(new GetCredentialOptionsDto { AreGoogleAccountsIncluded = false }, cancellationToken);
    }

    public async partial Task<CredentialManagerResultDto<CredentialDto>> GetSavedCredential(AccountOffer accountOffer, string? nonce, CancellationToken cancellationToken)
    {
        var usedInAppResult = await GetCredential(
            new GetCredentialOptionsDto
            {
                OnlyAuthorizedAccounts = true,
                IsCredentialAutoSelectEnabled = true,
                GoogleNonce = nonce,
                PreferImmediatelyAvailableCredentials = true
            },
            cancellationToken);
        if (accountOffer == AccountOffer.UsedInApp ||
            usedInAppResult.Error != CredentialManagerError.NoCredential)
        {
            return usedInAppResult;
        }

        if (string.IsNullOrEmpty(_options.GoogleServerClientId))
        {
            return Failure(CredentialManagerError.NotConfigured, "Offering the device's Google accounts requires GoogleServerClientId to be configured");
        }

        // Google's order: the authorized accounts first, every account only after NoCredentialException.
        // https://developer.android.com/identity/sign-in/credential-manager-siwg-implementation#use-other
        // The saved passwords go with the first request, so a saved password also keeps the second one from running.
        return await GetCredential(
            new GetCredentialOptionsDto
            {
                ArePasswordsIncluded = false,
                GoogleNonce = nonce,
                PreferImmediatelyAvailableCredentials = true
            },
            cancellationToken);
    }

    public async partial Task<CredentialManagerResultDto<CredentialDto>> ContinueWithSso(SsoProvider provider, string? nonce, CancellationToken cancellationToken)
    {
        var resolvedProvider = provider == SsoProvider.PlatformDefault ? SsoProvider.Google : provider;

        return resolvedProvider switch
        {
            SsoProvider.Google => _options.Android.GoogleAuthMethod switch
            {
                SsoAuthMethod.Browser => await HandleGoogleSignInBrowser(nonce, cancellationToken),
                _ => await HandleGoogleSignInNativeWithBrowserFallback(nonce, cancellationToken)
            },
            SsoProvider.Apple => await ReturnErrorsAsResult(() => BrowserSignIn.SignInWithAppleAsync(_options, nonce, cancellationToken)),
            _ => Failure(CredentialManagerError.NotSupported, $"Unsupported SSO provider: {resolvedProvider}")
        };
    }

    public partial Task<CredentialManagerResultDto<bool>> ClearCredentialState(CancellationToken cancellationToken)
    {
        return ReturnErrorsAsResult(async () =>
        {
            await _androidService.ClearCredentialStateAsync(cancellationToken);
            return CredentialManagerResultDto<bool>.Success(true);
        });
    }

    public partial Task<CredentialManagerResultDto<bool>> DeleteSavedCredential(CancellationToken cancellationToken)
    {
        return Task.FromResult(CredentialManagerResultDto<bool>.Failure(
            CredentialManagerError.NotSupported,
            "An Android app cannot delete the credentials in the user's password provider"));
    }

    public partial Task<CredentialManagerResultDto<bool>> RevokeGoogleAccess(string accountId, CancellationToken cancellationToken)
    {
        return ReturnErrorsAsResult(async () =>
        {
            var isRevoked = await _androidService.RevokeGoogleAccessAsync(accountId, cancellationToken);
            return isRevoked
                ? CredentialManagerResultDto<bool>.Success(true)
                : CredentialManagerResultDto<bool>.Failure(CredentialManagerError.NoCredential, "There is no Google access to revoke");
        });
    }

    public partial Task<CredentialManagerResultDto<bool>> ReportOtherSignIn(string? passwordId, CancellationToken cancellationToken)
    {
        return Task.FromResult(CredentialManagerResultDto<bool>.Success(true));
    }

    private Task<CredentialManagerResultDto<CredentialDto>> GetCredential(GetCredentialOptionsDto options, CancellationToken cancellationToken)
    {
        return ReturnErrorsAsResult(async () =>
        {
            var response = await _androidService.GetCredentialAsync(options, cancellationToken);
            return MapGetCredentialResponse(response);
        });
    }

    private async Task<CredentialManagerResultDto<CredentialDto>> HandleGoogleSignInNativeWithBrowserFallback(string? nonce, CancellationToken cancellationToken)
    {
        var nativeResult = await HandleGoogleSignInNative(nonce, cancellationToken);
        if (nativeResult.Error != CredentialManagerError.NotSupported)
        {
            return nativeResult;
        }

        var browserResult = await HandleGoogleSignInBrowser(nonce, cancellationToken);
        return browserResult.Error == CredentialManagerError.NotConfigured
            ? nativeResult
            : browserResult;
    }

    private Task<CredentialManagerResultDto<CredentialDto>> HandleGoogleSignInBrowser(string? nonce, CancellationToken cancellationToken)
    {
        return ReturnErrorsAsResult(() => BrowserSignIn.SignInWithGoogleThroughRelayAsync(_options, nonce, cancellationToken));
    }

    private async Task<CredentialManagerResultDto<CredentialDto>> HandleGoogleSignInNative(string? nonce, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(_options.GoogleServerClientId))
        {
            return Failure(CredentialManagerError.NotConfigured, "Google Sign-In requires GoogleServerClientId to be configured");
        }

        return await ReturnErrorsAsResult(async () =>
        {
            try
            {
                var response = await _androidService.SignInWithGoogleAsync(nonce, null, cancellationToken);
                return MapGetCredentialResponse(response);
            }
            catch (NoCredentialException e) when (CredentialManagerAndroidService.GooglePlayServicesStatus != ConnectionResult.Success)
            {
                // Android 14+ reports missing Play services with the same exception as a missing Google account;
                // older versions throw GetCredentialProviderConfigurationException, which is NotSupported already.
                return Failure(CredentialManagerError.NotSupported, $"Google Play services are not available: {DescribeError(e)}");
            }
        });
    }

    private static CredentialManagerResultDto<CredentialDto> MapGetCredentialResponse(GetCredentialResponse? response)
    {
        return response?.Credential switch
        {
            null => Failure(CredentialManagerError.NoCredential, "The Credential Manager returned no credential"),
            PublicKeyCredential publicKeyCredential => CredentialManagerResultDto<CredentialDto>.Success(new CredentialDto
            {
                PublicKeyCredential = new PublicKeyCredentialDto
                {
                    AuthenticationResponseJson = publicKeyCredential.AuthenticationResponseJson
                }
            }),
            PasswordCredential passwordCredential => CredentialManagerResultDto<CredentialDto>.Success(new CredentialDto
            {
                PasswordCredential = new PasswordCredentialDto
                {
                    Id = passwordCredential.Id,
                    Password = passwordCredential.Password
                }
            }),
            CustomCredential customCredential => MapGoogleIdToken(customCredential),
            _ => Failure(CredentialManagerError.Failed, $"Unexpected type of credential: {response.Credential.GetType().Name}")
        };
    }

    private static CredentialManagerResultDto<CredentialDto> MapGoogleIdToken(CustomCredential customCredential)
    {
        try
        {
            var googleIdTokenCredential = GoogleIdTokenCredential.CreateFrom(customCredential.Data);
            return CredentialManagerResultDto<CredentialDto>.Success(new CredentialDto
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
            });
        }
        catch (GoogleIdTokenParsingException)
        {
            return Failure(CredentialManagerError.Failed, "Received an invalid Google ID token response");
        }
    }

    private static partial CredentialManagerError ClassifyError(Exception exception)
    {
        return exception switch
        {
            GetCredentialCancellationException getCancellationException when IsGoogleReauthFailure(getCancellationException) => CredentialManagerError.Failed,
            GetCredentialCancellationException or CreateCredentialCancellationException => CredentialManagerError.Cancelled,
            NoCredentialException => CredentialManagerError.NoCredential,
            GetCredentialProviderConfigurationException or GetCredentialUnsupportedException => CredentialManagerError.NotSupported,
            CreateCredentialProviderConfigurationException or CreateCredentialUnsupportedException or CreateCredentialNoCreateOptionException => CredentialManagerError.NotSupported,
            ClearCredentialProviderConfigurationException or ClearCredentialUnsupportedException => CredentialManagerError.NotSupported,
            GooglePlayServicesNotAvailableException => CredentialManagerError.NotSupported,
            // Revoking Google access shows no UI to cancel: this says that the account is not on the phone.
            ApiException apiException when apiException.StatusCode == CommonStatusCodes.Canceled => CredentialManagerError.NoCredential,
            _ => CredentialManagerError.Failed
        };
    }

    private static bool IsGoogleReauthFailure(GetCredentialCancellationException exception)
    {
        return exception.ErrorMessage?.Contains(GoogleReauthFailedMessage, StringComparison.OrdinalIgnoreCase) ?? false;
    }

    /// <summary>
    /// androidx credential exceptions often carry no message, which .NET renders as "Exception of type '...' was
    /// thrown"; the exception's name says what happened.
    /// </summary>
    private static partial string DescribeError(Exception exception)
    {
        return exception switch
        {
            GetCredentialException getCredentialException => DescribeCredentialError(exception, getCredentialException.ErrorMessage),
            CreateCredentialException createCredentialException => DescribeCredentialError(exception, createCredentialException.ErrorMessage),
            ClearCredentialException clearCredentialException => DescribeCredentialError(exception, clearCredentialException.ErrorMessage),
            _ => exception.Message
        };
    }

    private static string DescribeCredentialError(Exception exception, string? errorMessage)
    {
        var name = exception.GetType().Name;
        return string.IsNullOrEmpty(errorMessage)
            ? name
            : $"{name}: {errorMessage}";
    }
}
