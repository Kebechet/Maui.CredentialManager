# Changelog

## [2.0.0](https://github.com/Kebechet/Maui.CredentialManager/compare/v1.3.0...v2.0.0) (2026-12-09)


### ⚠ BREAKING CHANGES

* the four enums are in the Maui.CredentialManager.Enums namespace. Add `using Maui.CredentialManager.Enums;` where they are used.
* GetSavedCredential takes an AccountOffer as its first argument. Pass AccountOffer.UsedInApp to keep what 1.x offered.

### Features

* offer the device's Google accounts to sign up ([86c95d5](https://github.com/Kebechet/Maui.CredentialManager/commit/86c95d56b79b77bf5bed53374c4d40a370e45a89))


### Bug Fixes

* report a missing Google client ID from AllOnDevice ([0c49cc4](https://github.com/Kebechet/Maui.CredentialManager/commit/0c49cc4e997d3ff20667c44f4c07806386d465ca))


### Code Refactoring

* move the enums to Maui.CredentialManager.Enums ([13fd584](https://github.com/Kebechet/Maui.CredentialManager/commit/13fd584bcfbfc3c6fb86569a20cd4222b0f94549))

## [1.3.0](https://github.com/Kebechet/Maui.CredentialManager/compare/v1.2.0...v1.3.0) (2026-12-07)


### Features

* let an app revoke google access on account deletion ([cbb618d](https://github.com/Kebechet/Maui.CredentialManager/commit/cbb618dc902f88c56291f4ffed735fb5f7cd987d))


### Bug Fixes

* report a network timeout as failed instead of cancelled ([6c618de](https://github.com/Kebechet/Maui.CredentialManager/commit/6c618de07315cbd783b7316dbe5b400739ef4441))

## [1.2.0](https://github.com/Kebechet/Maui.CredentialManager/compare/v1.1.0...v1.2.0) (2026-12-07)


### Features

* **android:** open google in the browser without play services ([ae474f1](https://github.com/Kebechet/Maui.CredentialManager/commit/ae474f1c57d535f7999f6b7ed93bbd6ac918367e))
* **ios:** offer returning users their google account ([d9f2440](https://github.com/Kebechet/Maui.CredentialManager/commit/d9f24406d9928a52bde961649dc45cf642a98a07))

## [1.1.0](https://github.com/Kebechet/Maui.CredentialManager/compare/v1.0.0...v1.1.0) (2026-12-07)


### Features

* let an app report a sign-in made without the library ([41f2326](https://github.com/Kebechet/Maui.CredentialManager/commit/41f23264d4aeadd430b9ea2489867592d2c20dd2))


### Bug Fixes

* **ios:** count a sign-in through GetPasswordCredential as the last one ([59834f0](https://github.com/Kebechet/Maui.CredentialManager/commit/59834f0630fb9734d0e3893b899af6c57367dcff))
* **ios:** stop offering the account from before a browser sign-in ([2ede010](https://github.com/Kebechet/Maui.CredentialManager/commit/2ede01070b87e6edaf2970d023aae66e1bca6168))

## 1.0.0 (2026-12-06)


### ⚠ BREAKING CHANGES

* offer returning users their account and say why a call failed
* Android.GoogleCallbackScheme, Android.AppleCallbackScheme, Ios.AppleCallbackScheme and Ios.GoogleRedirectUri are removed. Set BrowserCallbackUri, point AppleRedirectUri and Android.GoogleRedirectUri at a relay endpoint (see the README) and register that URL at Apple and Google.
* **deps:** bump androidx credentials bindings to 1.6

### Features

* **android:** expose the credentials 1.6 surface on the android service ([b4a3406](https://github.com/Kebechet/Maui.CredentialManager/commit/b4a3406ac481c31f35ad6655b69f18c1c04b91a9))
* **ios:** take a nonce for the native apple sign-in ([1c68b9d](https://github.com/Kebechet/Maui.CredentialManager/commit/1c68b9dccbc43543febe92fae73ab3af84288ca1))
* offer returning users their account and say why a call failed ([f5e5877](https://github.com/Kebechet/Maui.CredentialManager/commit/f5e5877db7d4acbb447e62264cb9cbf26d297267))
* sign in with google and apple in the browser through a relay ([17eab9e](https://github.com/Kebechet/Maui.CredentialManager/commit/17eab9eb791a29de083ddd662c0fa9a401227a94))


### Bug Fixes

* **android:** fail the call, not the app, on a malformed provider reply ([7a17468](https://github.com/Kebechet/Maui.CredentialManager/commit/7a17468af93eb9cb3276259ff390b6d32ae1859b))
* **android:** report the credential error type, not an empty message ([48cff9d](https://github.com/Kebechet/Maui.CredentialManager/commit/48cff9d3a0f140af044301add6966c02d9ce8c92))
* end a sign-in as soon as its token is cancelled ([52fc218](https://github.com/Kebechet/Maui.CredentialManager/commit/52fc2186f677a192b395c6eb10d57be800744243))
* **ios:** show no sign-in sheet for an already cancelled token ([a8eb829](https://github.com/Kebechet/Maui.CredentialManager/commit/a8eb8299efa77c20113ea94ee36c943badddd515))


### Build

* **deps:** bump androidx credentials bindings to 1.6 ([528aee5](https://github.com/Kebechet/Maui.CredentialManager/commit/528aee5dc24b657f8370965dd0692b488618ad29))
