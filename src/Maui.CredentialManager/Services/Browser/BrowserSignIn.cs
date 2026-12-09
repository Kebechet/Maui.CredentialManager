using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Maui.CredentialManager.Enums;
using Maui.CredentialManager.Models;
using Maui.CredentialManager.Models.Options;

namespace Maui.CredentialManager.Services.Browser;

/// <summary>
/// Google and Apple sign-in in the system browser through MAUI's <see cref="WebAuthenticator"/>, shared by Android and iOS.
/// </summary>
internal static class BrowserSignIn
{
    private const string AppleAuthorizationEndpoint = "https://appleid.apple.com/auth/authorize";
    private const string GoogleAuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
    private const string GoogleTokenEndpoint = "https://oauth2.googleapis.com/token";
    private const string GoogleRevocationEndpoint = "https://oauth2.googleapis.com/revoke";
    private const string GoogleInvalidTokenError = "invalid_token";
    private const string GoogleClientIdSuffix = ".apps.googleusercontent.com";
    private const string GoogleReversedClientIdPrefix = "com.googleusercontent.apps.";
    private const string GoogleScopes = "openid email profile";
    private const string MauiWrongCallbackMessage = "Invalid Redirect URI";

    /// <summary>
    /// What Google and Apple send back as the error when the user cancels on their page.
    /// </summary>
    private static readonly string[] _cancelledErrors = ["access_denied", "user_cancelled_authorize"];

    private static readonly HttpClient _httpClient = new();

    /// <summary>
    /// Apple returns the user's name and email only with <c>response_mode=form_post</c>, so the result is POSTed to
    /// <see cref="CredentialManagerOptions.AppleRedirectUri"/>, which relays it to <see cref="CredentialManagerOptions.BrowserCallbackUri"/>.
    /// </summary>
    public static async Task<CredentialManagerResultDto<CredentialDto>> SignInWithAppleAsync(CredentialManagerOptions options, string? requestedNonce, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(options.AppleServiceId) ||
            string.IsNullOrEmpty(options.AppleRedirectUri) ||
            string.IsNullOrEmpty(options.BrowserCallbackUri))
        {
            return Error(CredentialManagerError.NotConfigured, "Apple Sign-In in the browser requires AppleServiceId, AppleRedirectUri and BrowserCallbackUri to be configured");
        }

        var state = CreateRandomValue();
        var nonce = requestedNonce ?? CreateRandomValue();
        var authorizationUrl = BuildUrl(AppleAuthorizationEndpoint, new Dictionary<string, string>
        {
            ["client_id"] = options.AppleServiceId,
            ["redirect_uri"] = options.AppleRedirectUri,
            ["response_type"] = "code id_token",
            ["response_mode"] = "form_post",
            ["scope"] = "name email",
            ["state"] = state,
            ["nonce"] = nonce
        });

        var result = await AuthenticateInBrowser(authorizationUrl, options.BrowserCallbackUri, cancellationToken);
        var callbackError = ReadCallbackError(result, state);
        if (callbackError is not null)
        {
            return callbackError;
        }

        var idToken = result.Properties.GetValueOrDefault("id_token");
        if (string.IsNullOrEmpty(idToken))
        {
            return Error(CredentialManagerError.Failed, "Apple Sign-In did not return an ID token");
        }

        using var claims = JsonDocument.Parse(DecodeJwtPayload(idToken));
        var claimsRoot = claims.RootElement;
        if (GetString(claimsRoot, "nonce") != nonce)
        {
            return Error(CredentialManagerError.Failed, "Apple Sign-In returned an ID token for another request (nonce mismatch)");
        }

        var appleUser = ReadAppleUser(result.Properties.GetValueOrDefault("user"));
        return CredentialManagerResultDto<CredentialDto>.Success(new CredentialDto
        {
            AppleIdCredential = new AppleIdCredentialDto
            {
                UserId = GetString(claimsRoot, "sub") ?? "",
                IdToken = idToken,
                AuthorizationCode = result.Properties.GetValueOrDefault("code"),
                Email = GetString(claimsRoot, "email"),
                GivenName = appleUser.GivenName,
                FamilyName = appleUser.FamilyName,
                RealUserStatus = ReadRealUserStatus(claimsRoot)
            }
        });
    }

    /// <summary>
    /// Google sign-in for Android without Credential Manager. Google no longer accepts custom URI scheme redirects
    /// from Android apps, so it signs in with the web client and POSTs the ID token to
    /// <see cref="AndroidCredentialOptions.GoogleRedirectUri"/>, which relays it to <see cref="CredentialManagerOptions.BrowserCallbackUri"/>.
    /// </summary>
    public static async Task<CredentialManagerResultDto<CredentialDto>> SignInWithGoogleThroughRelayAsync(CredentialManagerOptions options, string? requestedNonce, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(options.GoogleServerClientId) ||
            string.IsNullOrEmpty(options.Android.GoogleRedirectUri) ||
            string.IsNullOrEmpty(options.BrowserCallbackUri))
        {
            return Error(CredentialManagerError.NotConfigured, "Google Sign-In in the browser on Android requires GoogleServerClientId, Android.GoogleRedirectUri and BrowserCallbackUri to be configured");
        }

        var state = CreateRandomValue();
        var nonce = requestedNonce ?? CreateRandomValue();
        var authorizationUrl = BuildUrl(GoogleAuthorizationEndpoint, new Dictionary<string, string>
        {
            ["client_id"] = options.GoogleServerClientId,
            ["redirect_uri"] = options.Android.GoogleRedirectUri,
            ["response_type"] = "id_token",
            ["response_mode"] = "form_post",
            ["scope"] = GoogleScopes,
            ["prompt"] = "select_account",
            ["state"] = state,
            ["nonce"] = nonce
        });

        var result = await AuthenticateInBrowser(authorizationUrl, options.BrowserCallbackUri, cancellationToken);
        var callbackError = ReadCallbackError(result, state);
        if (callbackError is not null)
        {
            return callbackError;
        }

        return MapGoogleIdToken(result.Properties.GetValueOrDefault("id_token"), nonce);
    }

    /// <summary>
    /// Google sign-in for iOS: authorization code with PKCE against the iOS client, redirecting to its reversed client ID,
    /// then the code is exchanged for the ID token. iOS clients have no secret, so no server is involved.
    /// </summary>
    /// <param name="options">Needs <see cref="IosCredentialOptions.GoogleClientId"/>.</param>
    /// <param name="accountHint">
    /// The email of the account to sign in, or null to let the user choose. Google's refresh token would sign it in without
    /// a browser, but Google puts no nonce into a refreshed ID token, so a backend that checks it would reject the token.
    /// </param>
    /// <param name="requestedNonce">Put into the ID token; a random one when null.</param>
    /// <param name="cancellationToken">Cancels the sign-in.</param>
    /// <returns>The sign-in, and the token that <see cref="RevokeGoogleAccessAsync"/> takes it back with.</returns>
    public static async Task<(CredentialManagerResultDto<CredentialDto> Result, string? RefreshToken)> SignInWithGoogleWithPkceAsync(CredentialManagerOptions options, string? accountHint, string? requestedNonce, CancellationToken cancellationToken)
    {
        var clientId = options.Ios.GoogleClientId;
        if (string.IsNullOrEmpty(clientId) || !clientId.EndsWith(GoogleClientIdSuffix, StringComparison.Ordinal))
        {
            return (Error(CredentialManagerError.NotConfigured, $"Google Sign-In on iOS requires Ios.GoogleClientId to be an iOS OAuth client ID ending with {GoogleClientIdSuffix}"), null);
        }

        var redirectUri = $"{GoogleReversedClientIdPrefix}{clientId[..^GoogleClientIdSuffix.Length]}:/oauth2redirect";
        var state = CreateRandomValue();
        var nonce = requestedNonce ?? CreateRandomValue();
        var codeVerifier = CreateRandomValue();
        var codeChallenge = Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(codeVerifier)));
        var parameters = new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["redirect_uri"] = redirectUri,
            ["response_type"] = "code",
            ["scope"] = GoogleScopes,
            ["code_challenge"] = codeChallenge,
            ["code_challenge_method"] = "S256",
            ["state"] = state,
            ["nonce"] = nonce
        };
        if (string.IsNullOrEmpty(accountHint))
        {
            parameters["prompt"] = "select_account";
        }
        else
        {
            parameters["login_hint"] = accountHint;
        }

        var authorizationUrl = BuildUrl(GoogleAuthorizationEndpoint, parameters);
        var result = await AuthenticateInBrowser(authorizationUrl, redirectUri, cancellationToken);
        var callbackError = ReadCallbackError(result, state);
        if (callbackError is not null)
        {
            return (callbackError, null);
        }

        var code = result.Properties.GetValueOrDefault("code");
        if (string.IsNullOrEmpty(code))
        {
            return (Error(CredentialManagerError.Failed, "Google Sign-In did not return an authorization code"), null);
        }

        using var tokenRequest = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["client_id"] = clientId,
            ["code"] = code,
            ["code_verifier"] = codeVerifier,
            ["grant_type"] = "authorization_code",
            ["redirect_uri"] = redirectUri
        });
        using var tokenResponse = await _httpClient.PostAsync(GoogleTokenEndpoint, tokenRequest, cancellationToken);
        var tokenResponseBody = await tokenResponse.Content.ReadAsStringAsync(cancellationToken);
        if (!tokenResponse.IsSuccessStatusCode)
        {
            return (Error(CredentialManagerError.Failed, $"Google token exchange failed with {(int)tokenResponse.StatusCode}: {tokenResponseBody}"), null);
        }

        using var tokens = JsonDocument.Parse(tokenResponseBody);
        var signInResult = MapGoogleIdToken(GetString(tokens.RootElement, "id_token"), nonce);
        return (signInResult, GetString(tokens.RootElement, "refresh_token"));
    }

    /// <summary>
    /// Takes back the access the user gave with the Google sign-in the token is from.
    /// </summary>
    public static async Task<CredentialManagerResultDto<bool>> RevokeGoogleAccessAsync(string refreshToken, CancellationToken cancellationToken)
    {
        using var revocationRequest = new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = refreshToken });
        using var revocationResponse = await _httpClient.PostAsync(GoogleRevocationEndpoint, revocationRequest, cancellationToken);
        if (revocationResponse.IsSuccessStatusCode)
        {
            return CredentialManagerResultDto<bool>.Success(true);
        }

        var responseBody = await revocationResponse.Content.ReadAsStringAsync(cancellationToken);
        var error = responseBody.Contains(GoogleInvalidTokenError, StringComparison.Ordinal)
            ? CredentialManagerError.NoCredential
            : CredentialManagerError.Failed;
        return CredentialManagerResultDto<bool>.Failure(error, $"Google did not revoke the access, {(int)revocationResponse.StatusCode}: {responseBody}");
    }

    private static async Task<WebAuthenticatorResult> AuthenticateInBrowser(string authorizationUrl, string callbackUri, CancellationToken cancellationToken)
    {
        // MAUI opens the browser on iOS even when the token is already cancelled.
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            return await MainThread.InvokeOnMainThreadAsync(
                () => WebAuthenticator.Default.AuthenticateAsync(new Uri(authorizationUrl), new Uri(callbackUri), cancellationToken));
        }
        catch (InvalidOperationException e) when (e.Message.StartsWith(MauiWrongCallbackMessage, StringComparison.Ordinal))
        {
            // MAUI's message holds the whole URL the browser came back with, tokens included.
            throw new InvalidOperationException($"The browser came back to another URL than {callbackUri}");
        }
    }

    private static CredentialManagerResultDto<CredentialDto> MapGoogleIdToken(string? idToken, string nonce)
    {
        if (string.IsNullOrEmpty(idToken))
        {
            return Error(CredentialManagerError.Failed, "Google Sign-In did not return an ID token");
        }

        using var claims = JsonDocument.Parse(DecodeJwtPayload(idToken));
        var claimsRoot = claims.RootElement;
        if (GetString(claimsRoot, "nonce") != nonce)
        {
            return Error(CredentialManagerError.Failed, "Google Sign-In returned an ID token for another request (nonce mismatch)");
        }

        return CredentialManagerResultDto<CredentialDto>.Success(new CredentialDto
        {
            GoogleIdTokenCredential = new GoogleIdTokenCredentialDto
            {
                Id = GetString(claimsRoot, "email") ?? GetString(claimsRoot, "sub") ?? "",
                IdToken = idToken,
                DisplayName = GetString(claimsRoot, "name"),
                GivenName = GetString(claimsRoot, "given_name"),
                FamilyName = GetString(claimsRoot, "family_name"),
                ProfilePictureUri = GetString(claimsRoot, "picture")
            }
        });
    }

    /// <summary>
    /// Returns why the callback cannot be trusted or reports a failure, or null when it is a valid answer to this request.
    /// </summary>
    private static CredentialManagerResultDto<CredentialDto>? ReadCallbackError(WebAuthenticatorResult result, string expectedState)
    {
        var error = result.Properties.GetValueOrDefault("error");
        if (!string.IsNullOrEmpty(error))
        {
            var callbackError = _cancelledErrors.Contains(error)
                ? CredentialManagerError.Cancelled
                : CredentialManagerError.Failed;
            return Error(callbackError, $"Sign-in failed: {error}");
        }

        if (result.Properties.GetValueOrDefault("state") != expectedState)
        {
            return Error(CredentialManagerError.Failed, "Sign-in returned a different state than it was started with, so the response is not for this request");
        }

        return null;
    }

    /// <summary>
    /// Apple sends <c>{"name":{"firstName","lastName"},"email"}</c> only on the user's first authorization. Its email is
    /// not signed, so it is read from the ID token instead.
    /// </summary>
    private static (string? GivenName, string? FamilyName) ReadAppleUser(string? userJson)
    {
        if (string.IsNullOrEmpty(userJson))
        {
            return (null, null);
        }

        using var user = JsonDocument.Parse(userJson);
        if (!user.RootElement.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.Object)
        {
            return (null, null);
        }

        return (GetString(name, "firstName"), GetString(name, "lastName"));
    }

    /// <summary>
    /// Maps the <c>real_user_status</c> claim (0, 1, 2) to the names of iOS's <c>ASUserDetectionStatus</c>, so the
    /// browser and native flows report it the same way.
    /// </summary>
    private static string? ReadRealUserStatus(JsonElement claimsRoot)
    {
        if (!claimsRoot.TryGetProperty("real_user_status", out var status) || status.ValueKind != JsonValueKind.Number)
        {
            return null;
        }

        return status.GetInt32() switch
        {
            0 => "Unsupported",
            1 => "Unknown",
            2 => "LikelyReal",
            _ => null
        };
    }

    private static string? GetString(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;
    }

    /// <summary>
    /// Reads the claims without verifying the signature: the token is only checked for this request's nonce here,
    /// the backend that receives it must verify it.
    /// </summary>
    private static string DecodeJwtPayload(string jwt)
    {
        var payload = jwt.Split('.').ElementAtOrDefault(1) ??
            throw new FormatException("The ID token is not a JWT");

        var base64 = payload.Replace('-', '+').Replace('_', '/');
        base64 = base64.PadRight(base64.Length + (4 - base64.Length % 4) % 4, '=');
        return Encoding.UTF8.GetString(Convert.FromBase64String(base64));
    }

    private static string CreateRandomValue()
    {
        return Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
    }

    private static string Base64UrlEncode(byte[] bytes)
    {
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static string BuildUrl(string endpoint, Dictionary<string, string> parameters)
    {
        var query = string.Join("&", parameters.Select(x => $"{x.Key}={Uri.EscapeDataString(x.Value)}"));
        return $"{endpoint}?{query}";
    }

    private static CredentialManagerResultDto<CredentialDto> Error(CredentialManagerError error, string message)
    {
        return CredentialManagerResultDto<CredentialDto>.Failure(error, message);
    }
}
