# Changelog

## [1.0.0](https://github.com/Kebechet/Maui.CredentialManager/compare/v1.0.0-preview.1...v1.0.0) (2026-12-06)


### ⚠ BREAKING CHANGES

* offer returning users their account and say why a call failed
* Android.GoogleCallbackScheme, Android.AppleCallbackScheme, Ios.AppleCallbackScheme and Ios.GoogleRedirectUri are removed. Set BrowserCallbackUri, point AppleRedirectUri and Android.GoogleRedirectUri at a relay endpoint (see the README) and register that URL at Apple and Google.
* **deps:** bump androidx credentials bindings to 1.6

### Features

* **android:** expose the credentials 1.6 surface on the android service ([b4a3406](https://github.com/Kebechet/Maui.CredentialManager/commit/b4a3406ac481c31f35ad6655b69f18c1c04b91a9))
* **ios:** close the native sign-in sheet on cancel and take a nonce ([1c68b9d](https://github.com/Kebechet/Maui.CredentialManager/commit/1c68b9dccbc43543febe92fae73ab3af84288ca1))
* offer returning users their account and say why a call failed ([f5e5877](https://github.com/Kebechet/Maui.CredentialManager/commit/f5e5877db7d4acbb447e62264cb9cbf26d297267))
* sign in with google and apple in the browser through a relay ([17eab9e](https://github.com/Kebechet/Maui.CredentialManager/commit/17eab9eb791a29de083ddd662c0fa9a401227a94))


### Bug Fixes

* **android:** fail the call, not the app, on a malformed provider reply ([7a17468](https://github.com/Kebechet/Maui.CredentialManager/commit/7a17468af93eb9cb3276259ff390b6d32ae1859b))
* **android:** report the credential error type, not an empty message ([48cff9d](https://github.com/Kebechet/Maui.CredentialManager/commit/48cff9d3a0f140af044301add6966c02d9ce8c92))
* end a sign-in as soon as its token is cancelled ([52fc218](https://github.com/Kebechet/Maui.CredentialManager/commit/52fc2186f677a192b395c6eb10d57be800744243))
* **ios:** show no sign-in sheet for an already cancelled token ([a8eb829](https://github.com/Kebechet/Maui.CredentialManager/commit/a8eb8299efa77c20113ea94ee36c943badddd515))


### Build

* **deps:** bump androidx credentials bindings to 1.6 ([528aee5](https://github.com/Kebechet/Maui.CredentialManager/commit/528aee5dc24b657f8370965dd0692b488618ad29))
