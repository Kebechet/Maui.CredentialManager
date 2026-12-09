using AuthenticationServices;
using Foundation;
using Maui.CredentialManager.Enums;
using Maui.CredentialManager.Models;
using Maui.CredentialManager.Models.Options;
using Maui.CredentialManager.Platforms.iOS.Keychain;
using Maui.CredentialManager.Platforms.iOS.Services;
using Maui.CredentialManager.Services.Browser;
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

    private LastSignInStore LastSignInStore => new(KeychainServer);

    private GoogleRefreshTokenStore GoogleRefreshTokenStore => new(KeychainServer);

    public partial Task<CredentialManagerResultDto<bool>> CreatePasswordCredential(
        PasswordCredentialDto passwordCredential, CancellationToken cancellationToken)
    {
        return ReturnErrorsAsResult(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            var status = _iosService.StorePassword(KeychainServer, passwordCredential.Id, passwordCredential.Password);
            if (status != SecStatusCode.Success)
            {
                return Task.FromResult(KeychainFailure<bool>(status));
            }

            LastSignInStore.Save(new LastSignIn(LastSignInMethod.Password, passwordCredential.Id));
            return Task.FromResult(CredentialManagerResultDto<bool>.Success(true));
        });
    }

    public partial Task<CredentialManagerResultDto<CredentialDto>> GetPasswordCredential(CancellationToken cancellationToken)
    {
        return ReturnErrorsAsResult(() => ReadPasswordCredential(cancellationToken));
    }

    public partial Task<CredentialManagerResultDto<CredentialDto>> GetSavedCredential(AccountOffer accountOffer, string? nonce, CancellationToken cancellationToken)
    {
        return ReturnErrorsAsResult(async () =>
        {
            var lastSignIn = LastSignInStore.Read();
            if (lastSignIn is null)
            {
                return Failure(CredentialManagerError.NoCredential, "There is no sign-in on this device to offer");
            }

            if (lastSignIn.Method == LastSignInMethod.Password)
            {
                return await ReadPasswordCredential(cancellationToken);
            }

            if (lastSignIn.Method == LastSignInMethod.Google)
            {
                return await PerformGoogleSignIn(lastSignIn.UserId, nonce, cancellationToken);
            }

            var appleIdState = await _iosService.GetAppleIdCredentialStateAsync(lastSignIn.UserId);
            if (appleIdState != ASAuthorizationAppleIdProviderCredentialState.Authorized)
            {
                return Failure(CredentialManagerError.NoCredential, $"The Apple account of the last sign-in is {appleIdState}");
            }

            return await PerformAppleSignIn(nonce, cancellationToken);
        });
    }

    public async partial Task<CredentialManagerResultDto<CredentialDto>> ContinueWithSso(SsoProvider provider, string? nonce, CancellationToken cancellationToken)
    {
        var resolvedProvider = provider == SsoProvider.PlatformDefault ? SsoProvider.Apple : provider;

        return resolvedProvider switch
        {
            SsoProvider.Apple => _options.Ios.AppleAuthMethod switch
            {
                SsoAuthMethod.Browser => await ReturnErrorsAsResult(() => PerformAppleSignInInBrowser(nonce, cancellationToken)),
                _ => await ReturnErrorsAsResult(() => PerformAppleSignIn(nonce, cancellationToken))
            },
            SsoProvider.Google => await ReturnErrorsAsResult(() => PerformGoogleSignIn(null, nonce, cancellationToken)),
            _ => Failure(CredentialManagerError.NotSupported, $"Unsupported SSO provider: {resolvedProvider}")
        };
    }

    public partial Task<CredentialManagerResultDto<bool>> ClearCredentialState(CancellationToken cancellationToken)
    {
        return ReturnErrorsAsResult(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            var status = GoogleRefreshTokenStore.RemoveAll();
            return Task.FromResult(KeychainRemoval(status));
        });
    }

    public partial Task<CredentialManagerResultDto<bool>> DeleteSavedCredential(CancellationToken cancellationToken)
    {
        return ReturnErrorsAsResult(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            LastSignInStore.Remove();
            var status = _iosService.RemovePasswords(KeychainServer);
            return Task.FromResult(KeychainRemoval(status));
        });
    }

    public partial Task<CredentialManagerResultDto<bool>> RevokeGoogleAccess(string accountId, CancellationToken cancellationToken)
    {
        return ReturnErrorsAsResult(async () =>
        {
            var (status, refreshToken) = GoogleRefreshTokenStore.Read(accountId);
            var result = refreshToken is null
                ? KeychainFailure<bool>(status)
                : await BrowserSignIn.RevokeGoogleAccessAsync(refreshToken, cancellationToken);
            if (result.Error is not null and not CredentialManagerError.NoCredential)
            {
                return result;
            }

            GoogleRefreshTokenStore.Remove(accountId);
            if (LastSignInStore.Read() == new LastSignIn(LastSignInMethod.Google, accountId))
            {
                LastSignInStore.Remove();
            }

            return result;
        });
    }

    public partial Task<CredentialManagerResultDto<bool>> ReportOtherSignIn(string? passwordId, CancellationToken cancellationToken)
    {
        return ReturnErrorsAsResult(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            var lastSignIn = LastSignInStore.Read();
            var isPasswordOnOffer = lastSignIn?.Method == LastSignInMethod.Password &&
                string.Equals(lastSignIn.UserId, passwordId, StringComparison.OrdinalIgnoreCase);
            if (isPasswordOnOffer)
            {
                return Task.FromResult(CredentialManagerResultDto<bool>.Success(true));
            }

            var status = LastSignInStore.Remove();
            return Task.FromResult(KeychainRemoval(status));
        });
    }

    /// <summary>
    /// <see cref="GetSavedCredential(AccountOffer, string?, CancellationToken)"/> cannot offer an Apple sign-in made in
    /// the browser, so after one it must not offer the account from before either.
    /// </summary>
    private async Task<CredentialManagerResultDto<CredentialDto>> PerformAppleSignInInBrowser(string? nonce, CancellationToken cancellationToken)
    {
        var result = await BrowserSignIn.SignInWithAppleAsync(_options, nonce, cancellationToken);
        if (result.IsSuccess)
        {
            LastSignInStore.Remove();
        }

        return result;
    }

    private async Task<CredentialManagerResultDto<CredentialDto>> PerformGoogleSignIn(string? accountHint, string? nonce, CancellationToken cancellationToken)
    {
        var (result, refreshToken) = await BrowserSignIn.SignInWithGoogleWithPkceAsync(_options, accountHint, nonce, cancellationToken);
        var googleAccount = result.Data?.GoogleIdTokenCredential;
        if (googleAccount is not null)
        {
            LastSignInStore.Save(new LastSignIn(LastSignInMethod.Google, googleAccount.Id));
            if (!string.IsNullOrEmpty(refreshToken))
            {
                GoogleRefreshTokenStore.Save(googleAccount.Id, refreshToken);
            }
        }

        return result;
    }

    private async Task<CredentialManagerResultDto<CredentialDto>> ReadPasswordCredential(CancellationToken cancellationToken)
    {
        var (status, account, password) = await _iosService.RetrievePasswordAsync(KeychainServer, cancellationToken);
        if (status != SecStatusCode.Success)
        {
            return KeychainFailure<CredentialDto>(status);
        }

        if (account is null || password is null)
        {
            return Failure(CredentialManagerError.Failed, "The Keychain entry has no account or password");
        }

        LastSignInStore.Save(new LastSignIn(LastSignInMethod.Password, account));
        return CredentialManagerResultDto<CredentialDto>.Success(new CredentialDto
        {
            PasswordCredential = new PasswordCredentialDto
            {
                Id = account,
                Password = password
            }
        });
    }

    private async Task<CredentialManagerResultDto<CredentialDto>> PerformAppleSignIn(string? nonce, CancellationToken cancellationToken)
    {
        var appleCredential = await _iosService.PerformAppleSignInAsync(nonce, cancellationToken);
        var idToken = ReadText(appleCredential?.IdentityToken);
        if (appleCredential is null || string.IsNullOrEmpty(idToken))
        {
            return Failure(CredentialManagerError.Failed, "Apple Sign-In did not return an ID token");
        }

        LastSignInStore.Save(new LastSignIn(LastSignInMethod.Apple, appleCredential.User));
        return CredentialManagerResultDto<CredentialDto>.Success(new CredentialDto
        {
            AppleIdCredential = new AppleIdCredentialDto
            {
                UserId = appleCredential.User,
                IdToken = idToken,
                AuthorizationCode = ReadText(appleCredential.AuthorizationCode),
                Email = appleCredential.Email,
                GivenName = appleCredential.FullName?.GivenName,
                FamilyName = appleCredential.FullName?.FamilyName,
                RealUserStatus = appleCredential.RealUserStatus.ToString()
            }
        });
    }

    private static string? ReadText(NSData? data)
    {
        return data is null
            ? null
            : NSString.FromData(data, NSStringEncoding.UTF8)?.ToString();
    }

    private static CredentialManagerResultDto<bool> KeychainRemoval(SecStatusCode status)
    {
        return status is SecStatusCode.Success or SecStatusCode.ItemNotFound
            ? CredentialManagerResultDto<bool>.Success(true)
            : KeychainFailure<bool>(status);
    }

    private static CredentialManagerResultDto<TData> KeychainFailure<TData>(SecStatusCode status)
    {
        var error = status switch
        {
            SecStatusCode.ItemNotFound => CredentialManagerError.NoCredential,
            SecStatusCode.UserCanceled => CredentialManagerError.Cancelled,
            _ => CredentialManagerError.Failed
        };
        return CredentialManagerResultDto<TData>.Failure(error, $"Keychain: {status}");
    }

    private static partial CredentialManagerError ClassifyError(Exception exception)
    {
        var isCancelled = exception is NSErrorException errorException &&
            errorException.Domain == ASAuthorizationError.Canceled.GetDomain() &&
            errorException.Code == (nint)(long)ASAuthorizationError.Canceled;
        return isCancelled
            ? CredentialManagerError.Cancelled
            : CredentialManagerError.Failed;
    }

    private static partial string DescribeError(Exception exception)
    {
        return exception.Message;
    }
}
