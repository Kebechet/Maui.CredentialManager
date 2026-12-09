using Maui.CredentialManager.Enums;
using Maui.CredentialManager.Models;
using Maui.CredentialManager.Models.Options;

namespace Maui.CredentialManager.Services;

public partial class CredentialManagerService
{
    private const string NotSupportedMessage = "Credential management is not supported on Windows";

    public CredentialManagerService(CredentialManagerOptions options)
    {
        _options = options;
    }

    public partial Task<CredentialManagerResultDto<bool>> CreatePasswordCredential(
        PasswordCredentialDto passwordCredential, CancellationToken cancellationToken)
    {
        return NotSupported<bool>();
    }

    public partial Task<CredentialManagerResultDto<CredentialDto>> GetPasswordCredential(
        CancellationToken cancellationToken)
    {
        return NotSupported<CredentialDto>();
    }

    public partial Task<CredentialManagerResultDto<CredentialDto>> GetSavedCredential(
        AccountOffer accountOffer, string? nonce, CancellationToken cancellationToken)
    {
        return NotSupported<CredentialDto>();
    }

    public partial Task<CredentialManagerResultDto<CredentialDto>> ContinueWithSso(
        SsoProvider provider, string? nonce, CancellationToken cancellationToken)
    {
        return NotSupported<CredentialDto>();
    }

    public partial Task<CredentialManagerResultDto<bool>> ClearCredentialState(
        CancellationToken cancellationToken)
    {
        return NotSupported<bool>();
    }

    public partial Task<CredentialManagerResultDto<bool>> DeleteSavedCredential(
        CancellationToken cancellationToken)
    {
        return NotSupported<bool>();
    }

    public partial Task<CredentialManagerResultDto<bool>> RevokeGoogleAccess(
        string accountId, CancellationToken cancellationToken)
    {
        return NotSupported<bool>();
    }

    public partial Task<CredentialManagerResultDto<bool>> ReportOtherSignIn(
        string? passwordId, CancellationToken cancellationToken)
    {
        return NotSupported<bool>();
    }

    private static partial CredentialManagerError ClassifyError(Exception exception)
    {
        return CredentialManagerError.Failed;
    }

    private static partial string DescribeError(Exception exception)
    {
        return exception.Message;
    }

    private static Task<CredentialManagerResultDto<TData>> NotSupported<TData>()
    {
        return Task.FromResult(CredentialManagerResultDto<TData>.Failure(CredentialManagerError.NotSupported, NotSupportedMessage));
    }
}
