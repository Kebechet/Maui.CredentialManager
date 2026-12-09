using System.Diagnostics.CodeAnalysis;
using Maui.CredentialManager.Enums;

namespace Maui.CredentialManager.Models;

/// <summary>
/// The outcome of an operation: <see cref="Data"/>, or the <see cref="Error"/> that prevented it.
/// </summary>
public class CredentialManagerResultDto<TData>
{
    /// <summary>
    /// Null when the operation succeeded.
    /// </summary>
    public CredentialManagerError? Error { get; init; }

    /// <summary>
    /// What went wrong, for logs. It comes from the platform or the provider, so branch on <see cref="Error"/> instead.
    /// </summary>
    public string? ErrorMessage { get; init; }

    /// <summary>
    /// Set when the operation succeeded.
    /// </summary>
    public TData? Data { get; init; }

    /// <summary>
    /// True when there is no <see cref="Error"/>.
    /// </summary>
    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Error is null;

    internal static CredentialManagerResultDto<TData> Success(TData data)
    {
        return new CredentialManagerResultDto<TData> { Data = data };
    }

    internal static CredentialManagerResultDto<TData> Failure(CredentialManagerError error, string errorMessage)
    {
        return new CredentialManagerResultDto<TData> { Error = error, ErrorMessage = errorMessage };
    }
}
