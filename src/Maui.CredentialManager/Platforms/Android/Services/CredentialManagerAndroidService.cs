using Android.Annotation;
using Android.App;
using Android.Content;
using Android.OS;
using AndroidX.Core.Content;
using AndroidX.Credentials;
using AndroidX.Credentials.Exceptions;
using Maui.CredentialManager.Models.Options;
using Maui.CredentialManager.Platforms.Android.Callbacks;
using SatisFIT.Client.App.Platforms.Android.Services.Test;
using Xamarin.GoogleAndroid.Libraries.Identity.GoogleId;

namespace Maui.CredentialManager.Platforms.Android.Services;

//https://developer.android.com/training/sign-in/passkeys
//https://developer.android.com/reference/androidx/credentials/CredentialManager
/// <summary>
/// Full, fully platform-dependent Android credential surface backed by <c>androidx.credentials</c>.
/// Friendly methods return native AndroidX/Google types; raw plumbing is exposed for full control.
/// Inject directly inside <c>#if ANDROID</c>; for portable DTO-based access use
/// <see cref="Maui.CredentialManager.Services.ICredentialManagerService"/>.
/// </summary>
public class CredentialManagerAndroidService
{
    private readonly ICredentialManager _credentialManager;
    private readonly CredentialManagerOptions _options;

    private Context _activityContext => Platform.CurrentActivity ??
        throw new Exception("Current activity is null");

    public CredentialManagerAndroidService(CredentialManagerOptions options)
    {
        _options = options;
        _credentialManager = AndroidX.Credentials.CredentialManager.Create(_activityContext);
    }

    public async Task<CreatePasswordResponse?> SavePasswordAsync(string id, string password, CancellationToken cancellationToken)
    {
        var request = new CreatePasswordRequest(id, password);
        return (CreatePasswordResponse?)await CreateCredentialAsync(request, cancellationToken);
    }

    public async Task<GetCredentialResponse?> GetCredentialAsync(GetPasswordCredentialOptionsDto options, CancellationToken cancellationToken)
    {
        return await GetCredentialAsync(BuildPasswordRequest(options), cancellationToken);
    }

    //https://developers.google.com/identity/android-credential-manager/android/reference/com/google/android/libraries/identity/googleid/GetSignInWithGoogleOption
    public async Task<GetCredentialResponse?> SignInWithGoogleAsync(CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(_options.GoogleServerClientId))
        {
            throw new InvalidOperationException("Google Sign-In requires GoogleServerClientId to be configured");
        }

        var option = new GetSignInWithGoogleOption(_options.GoogleServerClientId, "", Guid.NewGuid().ToString());
        var request = new GetCredentialRequest.Builder().AddCredentialOption(option).Build();
        return await GetCredentialAsync(request, cancellationToken);
    }

    public async Task<CreatePublicKeyCredentialResponse?> CreatePasskeyAsync(string requestJson, CancellationToken cancellationToken)
    {
        var request = new CreatePublicKeyCredentialRequest(requestJson);
        return (CreatePublicKeyCredentialResponse?)await CreateCredentialAsync(request, cancellationToken);
    }

    public async Task<GetCredentialResponse?> GetPasskeyAsync(string requestJson, CancellationToken cancellationToken)
    {
        var option = new GetPublicKeyCredentialOption(requestJson);
        var request = new GetCredentialRequest.Builder().AddCredentialOption(option).Build();
        return await GetCredentialAsync(request, cancellationToken);
    }

    [TargetApi(Value = 34)]
    public async Task<PrepareGetCredentialResponse?> PrepareGetCredentialAsync(GetPasswordCredentialOptionsDto options, CancellationToken cancellationToken)
    {
        var callback = new CredentialManagerCallback<PrepareGetCredentialResponse, GetCredentialException>(cancellationToken);

        _credentialManager.PrepareGetCredentialAsync(
            BuildPasswordRequest(options), null, ContextCompat.GetMainExecutor(_activityContext), callback);

        return await callback.Task;
    }

    public async Task ClearCredentialStateAsync(CancellationToken cancellationToken)
    {
        var request = new ClearCredentialStateRequest();
        var callback = new CredentialManagerVoidCallback<ClearCredentialException>(cancellationToken);

        var cancellationSignal = new CancellationSignal();
        cancellationToken.Register(() => cancellationSignal.Cancel());

        _credentialManager.ClearCredentialStateAsync(
            request, cancellationSignal, ContextCompat.GetMainExecutor(_activityContext), callback);

        await callback.Task;
    }

    [TargetApi(Value = 34)]
    public PendingIntent CreateSettingsPendingIntent()
    {
        return _credentialManager.CreateSettingsPendingIntent();
    }

    public async Task<GetCredentialResponse?> GetCredentialAsync(GetCredentialRequest request, CancellationToken cancellationToken)
    {
        var callback = new CredentialManagerCallback<GetCredentialResponse, GetCredentialException>(cancellationToken);

        _credentialManager.GetCredentialAsync(
            _activityContext, request, null, ContextCompat.GetMainExecutor(_activityContext), callback);

        return await callback.Task;
    }

    public async Task<CreateCredentialResponse?> CreateCredentialAsync(CreateCredentialRequest request, CancellationToken cancellationToken)
    {
        var callback = new CredentialManagerCallback<CreateCredentialResponse, CreateCredentialException>(cancellationToken);

        _credentialManager.CreateCredentialAsync(
            _activityContext, request, null, ContextCompat.GetMainExecutor(_activityContext), callback);

        return await callback.Task;
    }

    private GetCredentialRequest BuildPasswordRequest(GetPasswordCredentialOptionsDto options)
    {
        var builder = new GetCredentialRequest.Builder()
            .AddCredentialOption(new GetPasswordOption());

        if (!string.IsNullOrEmpty(_options.GoogleServerClientId))
        {
            var googleIdOption = new GetGoogleIdOption.Builder()
                .SetFilterByAuthorizedAccounts(options.OnlyAuthorizedAccounts)
                .SetServerClientId(_options.GoogleServerClientId)
                .SetNonce(Guid.NewGuid().ToString())
                .SetAutoSelectEnabled(options.IsCredentialAutoSelectEnabled)
                .SetRequestVerifiedPhoneNumber(options.RequestVerifiedPhoneNumber)
                .Build();

            builder.AddCredentialOption(googleIdOption);
        }

        return builder
            .SetPreferIdentityDocUi(options.PreferIdentityDocUi)
            .SetPreferImmediatelyAvailableCredentials(options.PreferImmediatelyAvailableCredentials)
            .Build();
    }
}
