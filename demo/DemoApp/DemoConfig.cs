using Maui.CredentialManager.Models.Options;

namespace DemoApp;

/// <summary>
/// Sign-in settings of the demo. The repository carries no client IDs: put yours in a <c>DemoConfig.Local.cs</c>
/// next to this file (gitignored) that implements <see cref="ApplyLocal"/>, as the demo README shows.
/// </summary>
public static partial class DemoConfig
{
    /// <summary>
    /// Scheme of <see cref="BrowserCallbackUri"/>, registered on Android by <c>WebAuthenticationCallbackActivity</c>.
    /// </summary>
    public const string CallbackScheme = "com.kebechet.credentialmanager.demo";

    public const string BrowserCallbackUri = $"{CallbackScheme}://auth";

    public static void Apply(CredentialManagerOptions options)
    {
        options.BrowserCallbackUri = BrowserCallbackUri;
        ApplyLocal(options);
    }

    static partial void ApplyLocal(CredentialManagerOptions options);
}
