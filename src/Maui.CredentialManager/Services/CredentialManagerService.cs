using Maui.CredentialManager.Enums;
using Maui.CredentialManager.Models;
using Maui.CredentialManager.Models.Options;

namespace Maui.CredentialManager.Services;

public partial class CredentialManagerService : ICredentialManagerService
{
    private readonly CredentialManagerOptions _options;

    public partial Task<CredentialManagerResultDto<bool>> CreatePasswordCredential(
        PasswordCredentialDto passwordCredential, CancellationToken cancellationToken);

    public partial Task<CredentialManagerResultDto<CredentialDto>> GetPasswordCredential(
        CancellationToken cancellationToken);

    public Task<CredentialManagerResultDto<CredentialDto>> GetSavedCredential(
        AccountOffer accountOffer, CancellationToken cancellationToken)
    {
        return GetSavedCredential(accountOffer, null, cancellationToken);
    }

    public partial Task<CredentialManagerResultDto<CredentialDto>> GetSavedCredential(
        AccountOffer accountOffer, string? nonce, CancellationToken cancellationToken);

    public Task<CredentialManagerResultDto<CredentialDto>> ContinueWithSso(
        SsoProvider provider, CancellationToken cancellationToken)
    {
        return ContinueWithSso(provider, null, cancellationToken);
    }

    public partial Task<CredentialManagerResultDto<CredentialDto>> ContinueWithSso(
        SsoProvider provider, string? nonce, CancellationToken cancellationToken);

    public partial Task<CredentialManagerResultDto<bool>> ClearCredentialState(
        CancellationToken cancellationToken);

    public partial Task<CredentialManagerResultDto<bool>> DeleteSavedCredential(
        CancellationToken cancellationToken);

    public partial Task<CredentialManagerResultDto<bool>> RevokeGoogleAccess(
        string accountId, CancellationToken cancellationToken);

    public Task<CredentialManagerResultDto<bool>> ReportOtherSignIn(
        CancellationToken cancellationToken)
    {
        return ReportOtherSignIn(null, cancellationToken);
    }

    public partial Task<CredentialManagerResultDto<bool>> ReportOtherSignIn(
        string? passwordId, CancellationToken cancellationToken);

    /// <summary>
    /// Names the platform's own exceptions. Cancelled tasks are handled before it.
    /// </summary>
    private static partial CredentialManagerError ClassifyError(Exception exception);

    private static partial string DescribeError(Exception exception);

    /// <summary>
    /// Turns any exception into <see cref="CredentialManagerResultDto{TData}.Error"/>, so the wrapper never throws.
    /// </summary>
    private static async Task<CredentialManagerResultDto<TData>> ReturnErrorsAsResult<TData>(Func<Task<CredentialManagerResultDto<TData>>> run)
    {
        try
        {
            return await run();
        }
        // HttpClient reports its timeout as a cancelled task.
        catch (OperationCanceledException e) when (e.InnerException is not TimeoutException)
        {
            return CredentialManagerResultDto<TData>.Failure(CredentialManagerError.Cancelled, e.Message);
        }
        catch (Exception e)
        {
            return CredentialManagerResultDto<TData>.Failure(ClassifyError(e), DescribeError(e));
        }
    }

    private static CredentialManagerResultDto<CredentialDto> Failure(CredentialManagerError error, string errorMessage)
    {
        return CredentialManagerResultDto<CredentialDto>.Failure(error, errorMessage);
    }
}
