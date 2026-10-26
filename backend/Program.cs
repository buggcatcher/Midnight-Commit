using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

// HttpClient per chiamare RAWG dal server
builder.Services.AddHttpClient();

// --- CORS: consente al frontend Angular (localhost:4200) di chiamare l'API ---
const string AngularCors = "AngularDev";
builder.Services.AddCors(options =>
{
    options.AddPolicy(AngularCors, policy =>
        policy.WithOrigins("http://localhost:4200")
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();

app.UseCors(AngularCors);

// --- Endpoint 1: Hello World ---
app.MapGet("/api/hello", () => Results.Ok(new { message = "Hello World" }));

// --- Endpoint 2: Somma server-authoritative ---
app.MapGet("/api/sum", () =>
{
    const int a = 2;
    const int b = 2;
    int result = a + b; // calcolo autorevole lato server
    return Results.Ok(new { a, b, result });
});

app.MapPost("/api/sum", (SumRequest req) =>
{
    int result = req.A + req.B;
    return Results.Ok(new { req.A, req.B, result });
});

// --- Endpoint 3: Gioco casuale da RAWG ---
// La chiave RAWG resta qui, lato server: il browser non la vede mai.
// Il server chiama RAWG, pesca un gioco a caso e restituisce solo cio' che serve.
app.MapGet("/api/games/random", async (IHttpClientFactory httpFactory, IConfiguration config) =>
{
    var apiKey = config["Rawg:ApiKey"];
    if (string.IsNullOrWhiteSpace(apiKey))
        return Results.Problem("Chiave RAWG mancante. Impostala con user-secrets (vedi README).");

    var http = httpFactory.CreateClient();
    var rnd = Random.Shared;
    int page = rnd.Next(1, 101); // una pagina a caso tra le prime 100

    var url = $"https://api.rawg.io/api/games?key={apiKey}&page={page}&page_size=40";

    try
    {
        var data = await http.GetFromJsonAsync<RawgList>(url);
        var games = data?.Results;
        if (games is null || games.Count == 0)
            return Results.Problem("Nessun gioco restituito da RAWG.");

        var g = games[rnd.Next(games.Count)]; // un gioco a caso nella pagina
        return Results.Ok(new { g.Id, g.Name, backgroundImage = g.BackgroundImage });
    }
    catch (HttpRequestException ex)
    {
        return Results.Problem("Errore chiamando RAWG: " + ex.Message);
    }
});

app.Run();

// DTO della nostra API
record SumRequest(int A, int B);

// Forma (parziale) della risposta di RAWG che ci interessa
record RawgList(
    [property: JsonPropertyName("results")] List<RawgGame> Results
);

record RawgGame(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("background_image")] string? BackgroundImage
);
