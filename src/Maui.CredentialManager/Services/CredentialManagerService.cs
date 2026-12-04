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

    public partial Task<CredentialManagerResultDto<CredentialDto>> ContinueWithSso(
        SsoProvider provider, CancellationToken cancellationToken);

    public partial Task<CredentialManagerResultDto<bool>> ClearCredentialState(
        CancellationToken cancellationToken);

    /// <summary>
    /// Turns any exception into <see cref="CredentialManagerResultDto{TData}.ErrorMessage"/>, so the wrapper never throws.
    /// </summary>
    private static async Task<CredentialManagerResultDto<TData>> ReturnErrorsAsResult<TData>(Func<Task<CredentialManagerResultDto<TData>>> run)
    {
        try
        {
            return await run();
        }
        catch (Exception e)
        {
            return new CredentialManagerResultDto<TData> { ErrorMessage = e.Message };
        }
    }
}
