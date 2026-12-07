using Foundation;
using Security;

namespace Maui.CredentialManager.Platforms.iOS.Keychain;

/// <summary>
/// Remembers the last sign-in in the Keychain, where it survives reinstalling the app. iOS cannot say which account a
/// returning user had: asking for an Apple ID credential may offer a new user a new account, and reading the stored
/// password asks for Face ID.
/// </summary>
internal sealed class LastSignInStore
{
    /// <summary>
    /// The stored names of <see cref="LastSignInMethod"/>. They are on users' devices, so they never change.
    /// </summary>
    private const string PasswordMethodName = "password";
    private const string AppleMethodName = "apple";
    private const string GoogleMethodName = "google";

    private readonly string _keychainService;

    public LastSignInStore(string keychainServer)
    {
        _keychainService = $"{keychainServer}.last-sign-in";
    }

    public void Save(LastSignIn lastSignIn)
    {
        Remove();

        var methodName = lastSignIn.Method switch
        {
            LastSignInMethod.Apple => AppleMethodName,
            LastSignInMethod.Google => GoogleMethodName,
            _ => PasswordMethodName
        };
        SecKeyChain.Add(new SecRecord(SecKind.GenericPassword)
        {
            Service = _keychainService,
            Account = methodName,
            ValueData = NSData.FromString(lastSignIn.UserId, NSStringEncoding.UTF8),
            Accessible = SecAccessible.WhenUnlockedThisDeviceOnly
        });
    }

    public LastSignIn? Read()
    {
        var record = SecKeyChain.QueryAsRecord(new SecRecord(SecKind.GenericPassword) { Service = _keychainService }, out var status);
        if (status != SecStatusCode.Success || record?.ValueData is null)
        {
            return null;
        }

        var userId = NSString.FromData(record.ValueData, NSStringEncoding.UTF8)?.ToString();
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        return record.Account?.ToString() switch
        {
            PasswordMethodName => new LastSignIn(LastSignInMethod.Password, userId),
            AppleMethodName => new LastSignIn(LastSignInMethod.Apple, userId),
            GoogleMethodName => new LastSignIn(LastSignInMethod.Google, userId),
            _ => null
        };
    }

    public SecStatusCode Remove()
    {
        return SecKeyChain.Remove(new SecRecord(SecKind.GenericPassword) { Service = _keychainService });
    }
}
