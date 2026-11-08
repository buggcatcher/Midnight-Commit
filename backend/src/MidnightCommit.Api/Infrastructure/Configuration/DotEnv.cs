using System.Text;
using System.Text.RegularExpressions;

namespace MidnightCommit.Api.Infrastructure.Configuration;

/// <summary>
/// Caricatore minimale di file <c>.env</c> (formato CHIAVE=valore), senza dipendenze esterne.
///
/// .NET non legge i file .env: questa classe ne copia il contenuto nelle variabili d'ambiente
/// del processo PRIMA che venga creato il WebApplicationBuilder, così il provider standard
/// delle variabili d'ambiente le vede come qualsiasi altra variabile.
///
/// Regole:
/// - le variabili già definite nell'ambiente reale NON vengono sovrascritte (hanno la precedenza);
/// - le righe vuote e quelle che iniziano con # sono ignorate; è ammesso il prefisso "export ";
/// - i valori possono essere racchiusi tra apici singoli o doppi;
/// - un valore vuoto equivale a "non impostato".
/// </summary>
public static partial class DotEnv
{
    public const string FileName = ".env";

    /// <summary>File che identifica la radice del backend: la ricerca verso l'alto si ferma lì.</summary>
    public const string BackendRootMarker = "MidnightCommit.slnx";

    /// <summary>
    /// Cerca il file .env, nell'ordine:
    /// 1. nella cartella corrente;
    /// 2. nella cartella dell'eseguibile e nelle cartelle superiori, fino alla radice del backend
    ///    (quella che contiene <see cref="BackendRootMarker"/>). Se la radice non viene trovata
    ///    (es. applicazione pubblicata) si controlla solo la cartella dell'eseguibile, per non
    ///    caricare per errore un .env estraneo in una cartella genitore.
    /// </summary>
    public static string? Find(string currentDirectory, string baseDirectory)
    {
        var inCurrent = Path.Combine(currentDirectory, FileName);
        if (File.Exists(inCurrent))
        {
            return inCurrent;
        }

        var chain = new List<DirectoryInfo>();
        for (var dir = new DirectoryInfo(baseDirectory); dir is not null; dir = dir.Parent)
        {
            chain.Add(dir);
            if (File.Exists(Path.Combine(dir.FullName, BackendRootMarker)))
            {
                return chain
                    .Select(d => Path.Combine(d.FullName, FileName))
                    .FirstOrDefault(File.Exists);
            }
        }

        var inBase = Path.Combine(baseDirectory, FileName);
        return File.Exists(inBase) ? inBase : null;
    }

    /// <summary>Interpreta il contenuto di un file .env. Lancia <see cref="FormatException"/> sulle righe non valide.</summary>
    public static IReadOnlyDictionary<string, string> Parse(IEnumerable<string> lines)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        var lineNumber = 0;

        foreach (var raw in lines)
        {
            lineNumber++;
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }
            if (line.StartsWith("export ", StringComparison.Ordinal))
            {
                line = line["export ".Length..].TrimStart();
            }

            var separator = line.IndexOf('=');
            var key = separator > 0 ? line[..separator].Trim() : string.Empty;
            if (!ValidKey().IsMatch(key))
            {
                // Il messaggio non include il contenuto della riga: potrebbe contenere un segreto.
                throw new FormatException($"File .env: riga {lineNumber} non valida (atteso CHIAVE=valore).");
            }

            result[key] = ParseValue(line[(separator + 1)..].Trim(), lineNumber);
        }

        return result;
    }

    /// <summary>
    /// Copia nelle variabili d'ambiente del processo le chiavi del file che non sono già definite.
    /// </summary>
    public static DotEnvResult Load(string path)
    {
        var values = Parse(File.ReadLines(path, Encoding.UTF8));
        var loaded = 0;
        var skipped = 0;

        foreach (var (key, value) in values)
        {
            if (value.Length == 0)
            {
                continue; // valore vuoto = non impostato
            }
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(key)))
            {
                skipped++;
                continue;
            }
            Environment.SetEnvironmentVariable(key, value);
            loaded++;
        }

        return new DotEnvResult(path, loaded, skipped);
    }

    /// <summary>Cerca e carica il file .env, se presente. Restituisce null se non esiste.</summary>
    public static DotEnvResult? LoadIfPresent(string currentDirectory, string baseDirectory)
    {
        var path = Find(currentDirectory, baseDirectory);
        return path is null ? null : Load(path);
    }

    private static string ParseValue(string value, int lineNumber)
    {
        if (value.StartsWith('\''))
        {
            // Tra apici singoli il valore è letterale.
            var closing = value.IndexOf('\'', 1);
            return closing > 0
                ? value[1..closing]
                : throw new FormatException($"File .env: riga {lineNumber}, apice di chiusura mancante.");
        }

        if (value.StartsWith('"'))
        {
            // Tra apici doppi sono ammessi gli escape \" \\ \n.
            var sb = new StringBuilder();
            for (var i = 1; i < value.Length; i++)
            {
                var c = value[i];
                if (c == '"')
                {
                    return sb.ToString();
                }
                if (c == '\\' && i + 1 < value.Length)
                {
                    var next = value[++i];
                    sb.Append(next == 'n' ? '\n' : next);
                    continue;
                }
                sb.Append(c);
            }
            throw new FormatException($"File .env: riga {lineNumber}, apice di chiusura mancante.");
        }

        // Valore senza apici: " #" inizia un commento in linea.
        var comment = value.IndexOf(" #", StringComparison.Ordinal);
        return (comment >= 0 ? value[..comment] : value).TrimEnd();
    }

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex ValidKey();
}

/// <param name="Path">File caricato.</param>
/// <param name="Loaded">Variabili impostate dal file.</param>
/// <param name="SkippedExisting">Variabili ignorate perché già definite nell'ambiente.</param>
public sealed record DotEnvResult(string Path, int Loaded, int SkippedExisting);
