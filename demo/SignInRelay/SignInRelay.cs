#:sdk Microsoft.NET.Sdk.Web

// Relay for browser sign-ins whose provider only redirects to https: Apple always, Google on Android.
// The provider POSTs its result here (response_mode=form_post) and this endpoint redirects to the app's
// BrowserCallbackUri with every posted field as a query parameter, where MAUI's WebAuthenticator picks it up.
// The app checks state and nonce; the backend that receives the ID token must still verify it.
//
// Run: dotnet run SignInRelay.cs -- --urls http://localhost:5400 --CallbackUri com.kebechet.credentialmanager.demo://auth
// Register https://<public host>/signin-relay as the Apple Return URL and as a redirect URI on the Google web client.

var builder = WebApplication.CreateSlimBuilder(args);
var app = builder.Build();

var callbackUri = app.Configuration["CallbackUri"] ??
    throw new InvalidOperationException("Pass the app's BrowserCallbackUri as --CallbackUri");

app.MapPost("/signin-relay", async (HttpRequest request, HttpResponse response, ILogger<Program> logger) =>
{
    var form = await request.ReadFormAsync();
    var fields = form.Select(x => KeyValuePair.Create(x.Key, (string?)x.Value.ToString()));
    logger.LogInformation("Relaying a sign-in result with {Fields}", string.Join(", ", form.Keys));

    // Not Results.Redirect: it logs the URL, and this one holds the ID token.
    response.Headers.CacheControl = "no-store";
    response.Redirect($"{callbackUri}{QueryString.Create(fields)}");
});

app.MapGet("/", () => "Sign-in relay is running");

app.Run();
