using System.Globalization;
using System.Text;

namespace MidnightCommit.Api.Infrastructure.Igdb;

/// <summary>
/// Costruttore fluente di query APIcalypse (il linguaggio di query di IGDB).
/// Esempio di output: <c>fields id,name; where rating > 80; sort rating desc; limit 20; offset 0;</c>
///
/// Centralizzare la costruzione delle query ha due scopi:
/// 1. leggibilità (niente stringhe concatenate sparse nel codice);
/// 2. sicurezza: ogni valore proveniente dall'utente passa da <see cref="Quote"/>,
///    che impedisce la "query injection" (es. una ricerca contenente <c>"; fields *;</c>).
/// </summary>
public sealed class IgdbQuery
{
    /// <summary>Limite massimo di risultati per richiesta imposto da IGDB.</summary>
    public const int MaxLimit = 500;

    private readonly List<string> _fields = [];
    private readonly List<string> _conditions = [];
    private string? _search;
    private string? _sort;
    private int? _limit;
    private int? _offset;

    public IgdbQuery Fields(params string[] fields)
    {
        _fields.AddRange(fields.Where(f => !string.IsNullOrWhiteSpace(f)).Select(f => f.Trim()));
        return this;
    }

    /// <summary>Ricerca full-text. Il termine viene sempre quotato ed escapato.</summary>
    public IgdbQuery Search(string term)
    {
        _search = Quote(term);
        return this;
    }

    /// <summary>
    /// Aggiunge una condizione al <c>where</c> (le condizioni sono combinate in AND).
    /// ATTENZIONE: la condizione è inserita così com'è: non passare mai input dell'utente
    /// non validato; usare <see cref="Quote"/> per le stringhe e tipi numerici per gli id.
    /// </summary>
    public IgdbQuery Where(string condition)
    {
        if (!string.IsNullOrWhiteSpace(condition))
        {
            _conditions.Add(condition.Trim());
        }
        return this;
    }

    public IgdbQuery WhereIdIn(IEnumerable<long> ids) =>
        Where($"id = ({string.Join(',', ids.Select(id => id.ToString(CultureInfo.InvariantCulture)))})");

    public IgdbQuery Sort(string field, SortDirection direction)
    {
        _sort = $"{field} {(direction == SortDirection.Ascending ? "asc" : "desc")}";
        return this;
    }

    public IgdbQuery Limit(int limit)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, MaxLimit);
        _limit = limit;
        return this;
    }

    public IgdbQuery Offset(int offset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        _offset = offset;
        return this;
    }

    public string Build()
    {
        if (_fields.Count == 0)
        {
            throw new InvalidOperationException("Una query IGDB deve specificare almeno un campo.");
        }

        var sb = new StringBuilder();
        sb.Append("fields ").Append(string.Join(',', _fields)).Append(';');

        if (_search is not null)
        {
            sb.Append(" search ").Append(_search).Append(';');
        }
        if (_conditions.Count > 0)
        {
            sb.Append(" where ").Append(string.Join(" & ", _conditions)).Append(';');
        }
        // IGDB non permette di ordinare i risultati di una ricerca full-text:
        // in quel caso l'ordinamento è per rilevanza e il sort viene ignorato.
        if (_sort is not null && _search is null)
        {
            sb.Append(" sort ").Append(_sort).Append(';');
        }
        if (_limit is not null)
        {
            sb.Append(" limit ").Append(_limit.Value.ToString(CultureInfo.InvariantCulture)).Append(';');
        }
        if (_offset is not null)
        {
            sb.Append(" offset ").Append(_offset.Value.ToString(CultureInfo.InvariantCulture)).Append(';');
        }
        return sb.ToString();
    }

    public override string ToString() => Build();

    /// <summary>
    /// Restituisce una stringa letterale APIcalypse sicura: rimuove i caratteri di controllo,
    /// esegue l'escape di backslash e doppi apici e racchiude il tutto tra doppi apici.
    /// </summary>
    public static string Quote(string value)
    {
        ArgumentNullException.ThrowIfNull(value);

        var sb = new StringBuilder(value.Length + 2);
        sb.Append('"');
        foreach (var c in value)
        {
            if (char.IsControl(c))
            {
                continue;
            }
            if (c is '\\' or '"')
            {
                sb.Append('\\');
            }
            sb.Append(c);
        }
        sb.Append('"');
        return sb.ToString();
    }
}

public enum SortDirection
{
    Ascending,
    Descending,
}
