using Foundation;
using Security;

namespace Maui.CredentialManager.Platforms.iOS.Keychain;

/// <summary>
/// Keeps the refresh token of every Google account that signed in on this device in the Keychain. It is the only thing that
/// can take the account's access back without asking the user to sign in again, and is used for nothing else.
/// </summary>
internal sealed class GoogleRefreshTokenStore
{
    private readonly string _keychainService;

    public GoogleRefreshTokenStore(string keychainServer)
    {
        _keychainService = $"{keychainServer}.google-refresh-token";
    }

    public void Save(string accountId, string refreshToken)
    {
        Remove(accountId);

        var record = CreateQuery(accountId);
        record.ValueData = NSData.FromString(refreshToken, NSStringEncoding.UTF8);
        record.Accessible = SecAccessible.WhenUnlockedThisDeviceOnly;
        SecKeyChain.Add(record);
    }

    public (SecStatusCode Status, string? RefreshToken) Read(string accountId)
    {
        var record = SecKeyChain.QueryAsRecord(CreateQuery(accountId), out var status);
        var refreshToken = record?.ValueData is null
            ? null
            : NSString.FromData(record.ValueData, NSStringEncoding.UTF8)?.ToString();
        return (status, refreshToken);
    }

    public void Remove(string accountId)
    {
        SecKeyChain.Remove(CreateQuery(accountId));
    }

    public SecStatusCode RemoveAll()
    {
        return SecKeyChain.Remove(new SecRecord(SecKind.GenericPassword) { Service = _keychainService });
    }

    private SecRecord CreateQuery(string accountId)
    {
        return new SecRecord(SecKind.GenericPassword)
        {
            Service = _keychainService,
            Account = accountId
        };
    }
}
