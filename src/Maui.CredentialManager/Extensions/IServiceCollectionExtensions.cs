using Maui.CredentialManager.Models.Options;
using Maui.CredentialManager.Services;
#if ANDROID
using Maui.CredentialManager.Platforms.Android.Services;
#elif IOS
using Maui.CredentialManager.Platforms.iOS.Services;
#endif

namespace Maui.CredentialManager.Extensions;

public static class IServiceCollectionExtensions
{
    public static IServiceCollection AddCredentialManagerService(
        this IServiceCollection services,
        Action<CredentialManagerOptions> configure)
    {
        var options = new CredentialManagerOptions();
        configure(options);

        services.AddSingleton(options);
#if ANDROID
        services.AddSingleton<CredentialManagerAndroidService>();
#elif IOS
        services.AddSingleton<CredentialManagerIosService>();
#endif
        services.AddSingleton<ICredentialManagerService, CredentialManagerService>();

        return services;
    }
}
