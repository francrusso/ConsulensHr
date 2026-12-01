using System.Globalization;
using System.Text;

namespace CL.Domain.Paghe.Ccnl;

/// <summary>Contratto collettivo nazionale dell'archivio CNEL: codice alfanumerico unico (es. H011) e titolo.</summary>
public sealed record VoceCnel(string Codice, string Nome, string? Settore, string? Parti)
{
    /// <summary>Il motore paghe sa calcolare i cedolini di questo CCNL.</summary>
    public bool Gestito => CatalogoCcnl.Tutti.Any(c => c.CodiceCnel == Codice);
    public string Etichetta => $"{Codice} – {Nome}";
}

/// <summary>
/// Elenco dei CCNL dell'archivio nazionale del CNEL (file <c>ccnl_cnel.csv</c> incorporato). Nei contratti e nel profilo
/// dell'azienda il CCNL si sceglie da qui e si salva col codice CNEL, lo stesso che va in UniEmens: niente testo libero.
/// </summary>
public static class ArchivioCnel
{
    private static readonly Lazy<IReadOnlyDictionary<string, VoceCnel>> Dati = new(Carica);

    public static IReadOnlyCollection<VoceCnel> Tutti => (IReadOnlyCollection<VoceCnel>)Dati.Value.Values;

    public static VoceCnel? Trova(string? codice) =>
        codice is not null && Dati.Value.TryGetValue(codice.Trim().ToUpperInvariant(), out var v) ? v : null;

    /// <summary>
    /// CCNL che contengono tutte le parole cercate (nel codice, nel titolo o nelle parti firmatarie), prima quelli gestiti
    /// dal motore paghe e quelli col codice uguale al testo; senza testo, i soli gestiti.
    /// </summary>
    public static IReadOnlyList<VoceCnel> Cerca(string? testo, int massimo = 50)
    {
        var tutte = Normalizza(testo ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        // Radice delle parole lunghe: "metalmeccanico" trova anche "metalmeccaniche", "commercio" anche "commerciali".
        var parole = tutte.Select(p => p.Length > 6 ? p[..^2] : p).ToArray();
        if (parole.Length == 0) return Dati.Value.Values.Where(v => v.Gestito).OrderBy(v => v.Codice).ToList();
        var codice = tutte.Length == 1 ? tutte[0].ToUpperInvariant() : null;
        return Dati.Value.Values
            .Select(v => (v, testo: Normalizza($"{v.Codice} {v.Nome} {v.Parti}")))
            .Where(x => parole.All(x.testo.Contains))
            .OrderByDescending(x => x.v.Codice == codice).ThenByDescending(x => x.v.Gestito).ThenBy(x => x.v.Nome)
            .Take(massimo).Select(x => x.v).ToList();
    }

    /// <summary>Come mostrare il CCNL salvato: codice e titolo se è nell'archivio, altrimenti il testo com'era (contratti vecchi).</summary>
    public static string Descrizione(string? valore) =>
        string.IsNullOrWhiteSpace(valore) ? "—" : Trova(valore)?.Etichetta ?? valore;

    private static IReadOnlyDictionary<string, VoceCnel> Carica()
    {
        var d = new Dictionary<string, VoceCnel>();
        using var s = typeof(ArchivioCnel).Assembly.GetManifestResourceStream("CL.Domain.ccnl_cnel.csv")
                      ?? throw new InvalidOperationException("Manca l'elenco dei CCNL del CNEL.");
        using var reader = new StreamReader(s, Encoding.UTF8);
        while (reader.ReadLine() is { } riga)
        {
            if (riga.StartsWith('#') || riga.Length == 0) continue;
            var c = riga.Split(';');
            if (c.Length < 2 || c[0] == "codice") continue;
            static string? F(string[] c, int i) => c.Length > i && c[i].Trim().Length > 0 ? c[i].Trim() : null;
            d[c[0].Trim().ToUpperInvariant()] = new VoceCnel(c[0].Trim().ToUpperInvariant(), c[1].Trim(), F(c, 2), F(c, 3));
        }
        return d;
    }

    private static string Normalizza(string t)
    {
        var sb = new StringBuilder();
        foreach (var ch in t.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.IsLetterOrDigit(ch) ? char.ToLowerInvariant(ch) : ' ');
        }
        return sb.ToString();
    }
}
