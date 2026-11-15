using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.DataProtection;
using MidnightCommit.Api.Data;
using MidnightCommit.Api.Infrastructure.Igdb;

namespace MidnightCommit.Api.Features.Auth;

/// <summary>
/// Credenziali dell'app Twitch per il login degli utenti (sezione "Auth:Twitch").
/// Se vuote si usano quelle di IGDB: è la stessa app registrata su dev.twitch.tv,
/// a cui va aggiunto l'indirizzo di ritorno (OAuth Redirect URL) …/signin-twitch.
/// </summary>
public sealed class TwitchAuthOptions
{
    public const string SectionName = "Auth:Twitch";
    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
}

public static class AuthSetup
{
    public const string TwitchScheme = TwitchProfile.Provider;
    public const string CookieName = ".MidnightCommit.Auth";
    public const string CallbackPath = "/signin-twitch";

    /// <summary>Dove torna il browser se il login fallisce o viene annullato su Twitch.</summary>
    public const string FailureRedirect = "/?login=failed";

    /// <summary>
    /// Due schemi di autenticazione:
    /// - "Cookies": la sessione. Il browser conserva un cookie HttpOnly (JavaScript non lo vede)
    ///   che il backend cifra e firma con le chiavi di Data Protection.
    /// - "Twitch": il flusso OAuth 2.0 authorization code. Al termine NON teniamo i token di
    ///   Twitch: creiamo/ritroviamo il nostro utente e firmiamo un cookie con il nostro id.
    /// </summary>
    public static IServiceCollection AddAppAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        // Le chiavi che cifrano il cookie. In Docker vanno salvate su un volume
        // (DataProtection__KeysPath), altrimenti ogni ricreazione del container scollega tutti.
        var dataProtection = services.AddDataProtection().SetApplicationName("MidnightCommit");
        if (configuration["DataProtection:KeysPath"] is { Length: > 0 } keysPath)
        {
            dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keysPath));
        }

        var igdb = configuration.GetSection(IgdbOptions.SectionName);
        var twitch = configuration.GetSection(TwitchAuthOptions.SectionName).Get<TwitchAuthOptions>() ?? new();
        var clientId = NonEmpty(twitch.ClientId) ?? igdb["ClientId"] ?? "";
        var clientSecret = NonEmpty(twitch.ClientSecret) ?? igdb["ClientSecret"] ?? "";

        services.AddScoped<UserAccounts>();

        services
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = CookieName;
                options.Cookie.HttpOnly = true;
                // Lax: il cookie non parte con richieste POST/PUT/DELETE avviate da altri siti (CSRF),
                // ma parte con il ritorno da Twitch, che è una normale navigazione GET.
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest; // Secure quando il sito è in HTTPS
                options.ExpireTimeSpan = TimeSpan.FromDays(14);
                options.SlidingExpiration = true;

                // È un'API: niente redirect a una pagina di login, solo codici di stato.
                options.Events.OnRedirectToLogin = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                options.Events.OnRedirectToAccessDenied = context =>
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
            })
            .AddOAuth(TwitchScheme, "Twitch", options =>
            {
                options.ClientId = clientId;
                options.ClientSecret = clientSecret;
                options.CallbackPath = CallbackPath;
                options.AuthorizationEndpoint = "https://id.twitch.tv/oauth2/authorize";
                options.TokenEndpoint = "https://id.twitch.tv/oauth2/token";
                options.UserInformationEndpoint = "https://api.twitch.tv/helix/users";
                options.Scope.Add("user:read:email");
                options.SaveTokens = false;

                // Il cookie temporaneo che lega la partenza verso Twitch al ritorno (anti-CSRF del flusso).
                options.CorrelationCookie.SameSite = SameSiteMode.Lax;
                options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;

                options.Events.OnCreatingTicket = CreateTicketAsync;
                options.Events.OnRemoteFailure = context =>
                {
                    var logger = context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                        .CreateLogger(typeof(AuthSetup));
                    logger.LogWarning(context.Failure, "Login con Twitch non riuscito.");
                    context.Response.Redirect(FailureRedirect);
                    context.HandleResponse();
                    return Task.CompletedTask;
                };
            });

        services.AddAuthorization();
        return services;
    }

    /// <summary>
    /// Chiamato dopo che Twitch ha restituito l'access token:
    /// 1) legge il profilo da Helix; 2) trova o crea l'utente nel database;
    /// 3) sostituisce l'identità di Twitch con la nostra (solo id e UserName dell'utente).
    /// </summary>
    private static async Task CreateTicketAsync(OAuthCreatingTicketContext context)
    {
        var cancellationToken = context.HttpContext.RequestAborted;

        using var request = new HttpRequestMessage(HttpMethod.Get, context.Options.UserInformationEndpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", context.AccessToken);
        request.Headers.Add("Client-Id", context.Options.ClientId);

        using var response = await context.Backchannel.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var json = await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken);
        var profile = TwitchProfile.Parse(json.RootElement)
            ?? throw new InvalidOperationException("Risposta di Twitch Helix senza id o login.");

        var accounts = context.HttpContext.RequestServices.GetRequiredService<UserAccounts>();
        var user = await accounts.SignInExternalAsync(profile, cancellationToken);

        context.Principal = CreatePrincipal(user);
    }

    internal static ClaimsPrincipal CreatePrincipal(User user) =>
        new(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Name, user.UserName!),
            ],
            CookieAuthenticationDefaults.AuthenticationScheme));

    /// <summary>Id del nostro utente dal cookie; null se assente o non valido.</summary>
    public static int? GetUserId(this ClaimsPrincipal principal) =>
        int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier),
            System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var id)
            ? id
            : null;

    /// <summary>
    /// Accetta solo percorsi locali ("/games/1942"): impedisce che il login venga usato per
    /// rimandare l'utente su un sito esterno (open redirect).
    /// </summary>
    public static string SafeReturnUrl(string? returnUrl)
    {
        if (string.IsNullOrEmpty(returnUrl) || returnUrl.Length > 2048 || returnUrl[0] != '/')
        {
            return "/";
        }
        if (returnUrl.Length > 1 && (returnUrl[1] == '/' || returnUrl[1] == '\\'))
        {
            return "/"; // "//evil.com" e "/\evil.com" sono URL assoluti per il browser
        }
        if (returnUrl.Any(c => char.IsControl(c) || c == '\\'))
        {
            return "/";
        }
        return returnUrl;
    }

    private static string? NonEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
