using AuthenticationServices;
using Foundation;
using LocalAuthentication;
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

    /// <summary>
    /// Stores the only password of <paramref name="server"/>, which is then read only after Face ID, Touch ID or the passcode.
    /// </summary>
    public SecStatusCode StorePassword(string server, string account, string password)
    {
        // Updating the entry in place would ask the user for Face ID; deleting and adding it does not.
        RemovePasswords(server);

        var record = new SecRecord(SecKind.InternetPassword)
        {
            Server = server,
            Account = account,
            ValueData = NSData.FromString(password, NSStringEncoding.UTF8),
            AccessControl = new SecAccessControl(SecAccessible.WhenUnlockedThisDeviceOnly, SecAccessControlCreateFlags.UserPresence)
        };

        return SecKeyChain.Add(record);
    }

    /// <summary>
    /// Reads the password stored by <see cref="StorePassword"/> after iOS has checked the user's presence.
    /// </summary>
    public async Task<(SecStatusCode Status, string? Account, string? Password)> RetrievePasswordAsync(string server, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var authenticationContext = new LAContext();
        var accessReason = _options.Ios.PasswordAccessReason?.Invoke();
        if (!string.IsNullOrEmpty(accessReason))
        {
            authenticationContext.LocalizedReason = accessReason;
        }

        var query = new SecRecord(SecKind.InternetPassword)
        {
            Server = server,
            AuthenticationContext = authenticationContext
        };

        using var cancellationRegistration = cancellationToken.Register(authenticationContext.Invalidate);

        // The query blocks its thread for as long as iOS asks the user, so it must not run on the main thread.
        var (status, record) = await Task.Run(() =>
        {
            var foundRecord = SecKeyChain.QueryAsRecord(query, out var queryStatus);
            return (queryStatus, foundRecord);
        }, CancellationToken.None);
        cancellationToken.ThrowIfCancellationRequested();

        var password = record?.ValueData is not null
            ? NSString.FromData(record.ValueData, NSStringEncoding.UTF8)?.ToString()
            : null;

        return (status, record?.Account?.ToString(), password);
    }

    /// <summary>
    /// Deletes every password stored for <paramref name="server"/>.
    /// </summary>
    public SecStatusCode RemovePasswords(string server)
    {
        return SecKeyChain.Remove(new SecRecord(SecKind.InternetPassword) { Server = server });
    }

    /// <summary>
    /// Shows the native Sign in with Apple sheet, asking for the user's name and email.
    /// </summary>
    public async Task<ASAuthorizationAppleIdCredential?> PerformAppleSignInAsync(CancellationToken cancellationToken)
    {
        return await PerformAppleSignInAsync(null, cancellationToken);
    }

    /// <summary>
    /// Shows the native Sign in with Apple sheet, asking for the user's name and email.
    /// </summary>
    /// <param name="nonce">
    /// Returned unchanged in the ID token's <c>nonce</c> claim so the backend can reject a replayed token. Apple
    /// recommends sending a SHA-256 hash of a random value the backend knows.
    /// </param>
    /// <param name="cancellationToken">Stops waiting for the user. iOS keeps the sheet open until the user closes it.</param>
    public async Task<ASAuthorizationAppleIdCredential?> PerformAppleSignInAsync(string? nonce, CancellationToken cancellationToken)
    {
        var provider = new ASAuthorizationAppleIdProvider();
        var request = provider.CreateRequest();
        request.RequestedScopes = [ASAuthorizationScope.Email, ASAuthorizationScope.FullName];
        if (nonce is not null)
        {
            request.Nonce = nonce;
        }

        var authorization = await PerformRequest(request, cancellationToken);
        return authorization.GetCredential<ASAuthorizationAppleIdCredential>();
    }

    public async Task<ASPasswordCredential?> PerformPasswordRequestAsync(CancellationToken cancellationToken)
    {
        var passwordProvider = new ASAuthorizationPasswordProvider();
        var request = passwordProvider.CreateRequest();

        var authorization = await PerformRequest(request, cancellationToken);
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

        var authorization = await PerformRequest(request, cancellationToken);
        return authorization.GetCredential<ASAuthorizationPlatformPublicKeyCredentialRegistration>();
    }

    public async Task<ASAuthorizationPlatformPublicKeyCredentialAssertion?> GetPasskeyAsync(
        string relyingPartyIdentifier, byte[] challenge, CancellationToken cancellationToken)
    {
        var provider = new ASAuthorizationPlatformPublicKeyCredentialProvider(relyingPartyIdentifier);
        var request = provider.CreateCredentialAssertionRequest(NSData.FromArray(challenge));

        var authorization = await PerformRequest(request, cancellationToken);
        return authorization.GetCredential<ASAuthorizationPlatformPublicKeyCredentialAssertion>();
    }

    private static async Task<ASAuthorization> PerformRequest(ASAuthorizationRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var authDelegate = new AuthorizationDelegate();
        var controller = await MainThread.InvokeOnMainThreadAsync(() =>
        {
            var authorizationController = new ASAuthorizationController([request])
            {
                Delegate = authDelegate,
                PresentationContextProvider = authDelegate
            };
            authorizationController.PerformRequests();
            return authorizationController;
        });

        // The user may still close the sheet after a cancelled call has ended; nobody awaits that error any more.
        _ = authDelegate.Task.ContinueWith(x => x.Exception, TaskContinuationOptions.OnlyOnFaulted);

        // iOS ignores Cancel for Sign in with Apple (seen on iOS 27.2): the sheet stays open and the delegate is called
        // only once the user closes it, so WaitAsync is what ends a cancelled call. Cancel is registered after it because
        // callbacks run in reverse order, and the ended call disposes the registration.
        var authorizationTask = authDelegate.Task.WaitAsync(cancellationToken);
        using var cancellationRegistration = cancellationToken.Register(() => MainThread.BeginInvokeOnMainThread(controller.Cancel));
        return await authorizationTask;
    }
}
