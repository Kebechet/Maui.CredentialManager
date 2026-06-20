using AuthenticationServices;
using Foundation;
using Maui.CredentialManager.Models.Options;
using Maui.CredentialManager.Platforms.iOS.Delegates;
using Security;

namespace Maui.CredentialManager.Platforms.iOS.Services;

/// <summary>
/// Full, fully platform-dependent iOS credential surface backed by Keychain Services and
/// AuthenticationServices. Friendly methods return native iOS types. Inject directly inside
/// <c>#if IOS</c>; for portable DTO-based access use
/// <see cref="Maui.CredentialManager.Services.ICredentialManagerService"/>.
/// </summary>
public class CredentialManagerIosService
{
    private readonly CredentialManagerOptions _options;

    public CredentialManagerIosService(CredentialManagerOptions options)
    {
        _options = options;
    }

    public SecStatusCode StorePassword(string server, string account, string password)
    {
        var removeQuery = new SecRecord(SecKind.InternetPassword) { Server = server, Account = account };
        SecKeyChain.Remove(removeQuery);

        var record = new SecRecord(SecKind.InternetPassword)
        {
            Server = server,
            Account = account,
            ValueData = NSData.FromString(password, NSStringEncoding.UTF8),
            Accessible = SecAccessible.WhenUnlockedThisDeviceOnly
        };

        return SecKeyChain.Add(record);
    }

    public (string Account, string Password)? RetrievePassword(string server)
    {
        var query = new SecRecord(SecKind.InternetPassword) { Server = server };

        var record = SecKeyChain.QueryAsRecord(query, out var status);
        if (status != SecStatusCode.Success || record is null)
            return null;

        var password = record.ValueData is not null
            ? NSString.FromData(record.ValueData, NSStringEncoding.UTF8)?.ToString()
            : null;

        if (record.Account is null || password is null)
            return null;

        return (record.Account, password);
    }

    public SecStatusCode RemovePasswords(string? server = null)
    {
        var query = new SecRecord(SecKind.InternetPassword);
        if (server is not null)
            query.Server = server;

        return SecKeyChain.Remove(query);
    }

    public async Task<ASAuthorizationAppleIdCredential?> PerformAppleSignInAsync(CancellationToken cancellationToken)
    {
        var provider = new ASAuthorizationAppleIdProvider();
        var request = provider.CreateRequest();
        request.RequestedScopes = [ASAuthorizationScope.Email, ASAuthorizationScope.FullName];

        var authorization = await PerformRequest(request);
        return authorization.GetCredential<ASAuthorizationAppleIdCredential>();
    }

    public async Task<ASPasswordCredential?> PerformPasswordRequestAsync(CancellationToken cancellationToken)
    {
        var passwordProvider = new ASAuthorizationPasswordProvider();
        var request = passwordProvider.CreateRequest();

        var authorization = await PerformRequest(request);
        return authorization.GetCredential<ASPasswordCredential>();
    }

    public Task<ASAuthorizationAppleIdProviderCredentialState> GetAppleIdCredentialStateAsync(string userId)
    {
        var tcs = new TaskCompletionSource<ASAuthorizationAppleIdProviderCredentialState>();
        var provider = new ASAuthorizationAppleIdProvider();

        provider.GetCredentialState(userId, (state, error) =>
        {
            if (error is not null)
            {
                tcs.TrySetException(new NSErrorException(error));
                return;
            }

            tcs.TrySetResult(state);
        });

        return tcs.Task;
    }

    public async Task<ASAuthorizationPlatformPublicKeyCredentialRegistration?> CreatePasskeyAsync(
        string relyingPartyIdentifier, byte[] challenge, byte[] userId, string userName, CancellationToken cancellationToken)
    {
        var provider = new ASAuthorizationPlatformPublicKeyCredentialProvider(relyingPartyIdentifier);
        var request = provider.CreateCredentialRegistrationRequest(
            NSData.FromArray(challenge), userName, NSData.FromArray(userId));

        var authorization = await PerformRequest(request);
        return authorization.GetCredential<ASAuthorizationPlatformPublicKeyCredentialRegistration>();
    }

    public async Task<ASAuthorizationPlatformPublicKeyCredentialAssertion?> GetPasskeyAsync(
        string relyingPartyIdentifier, byte[] challenge, CancellationToken cancellationToken)
    {
        var provider = new ASAuthorizationPlatformPublicKeyCredentialProvider(relyingPartyIdentifier);
        var request = provider.CreateCredentialAssertionRequest(NSData.FromArray(challenge));

        var authorization = await PerformRequest(request);
        return authorization.GetCredential<ASAuthorizationPlatformPublicKeyCredentialAssertion>();
    }

    private async Task<ASAuthorization> PerformRequest(ASAuthorizationRequest request)
    {
        var authDelegate = new AuthorizationDelegate();
        var controller = new ASAuthorizationController([request])
        {
            Delegate = authDelegate,
            PresentationContextProvider = authDelegate
        };

        controller.PerformRequests();
        return await authDelegate.Task;
    }
}
