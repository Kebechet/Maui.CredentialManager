using Foundation;

namespace DemoApp;

/// <summary>
/// Named by <c>UISceneDelegateClassName</c> in Info.plist's scene manifest, so it is in use even though nothing in C#
/// references it. Apps built with the iOS 27 SDK must adopt the scene lifecycle or they crash at launch.
/// </summary>
[Register("SceneDelegate")]
public class SceneDelegate : MauiUISceneDelegate
{
}
