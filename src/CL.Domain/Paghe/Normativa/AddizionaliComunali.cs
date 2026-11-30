using System.Globalization;
using System.Text;

namespace CL.Domain.Paghe.Normativa;

/// <summary>
/// Regole dell'addizionale comunale di un comune per un anno: soglia di esenzione (sotto non è dovuta, sopra
/// l'aliquota vale su tutto il reddito) e aliquote per scaglioni (una sola fascia = aliquota unica).
/// </summary>
public sealed record RegolaComunale(string Comune, string Provincia, int Anno, decimal Esenzione, IReadOnlyList<Scaglione> Scaglioni, bool DaVerificare)
{
    public decimal Calcola(decimal reddito) => reddito <= Esenzione ? 0 : Irpef.Imposta(reddito, Scaglioni);

    public string Descrizione => (Scaglioni.Count == 1 ? $"{Scaglioni[0].Aliquota:0.###}%" : string.Join(" / ", Scaglioni.Select(s => $"{s.Aliquota:0.###}%")))
                                 + (Esenzione > 0 ? $", esenzione fino a {Esenzione:N0} €" : "");
}

/// <summary>
/// Aliquote dell'addizionale comunale IRPEF di tutti i comuni (open data del Dipartimento delle Finanze, file
/// <c>addizionali_comunali.csv</c> incorporato). Le righe segnate "V" hanno esenzioni per categorie o regole particolari
/// che il file MEF descrive solo a parole: il motore le applica come scaglioni generali e lo segnala.
/// </summary>
public static class AddizionaliComunali
{
    private static readonly Lazy<Dictionary<(string, string, int), RegolaComunale>> Dati = new(Carica);

    /// <summary>Regole del comune (nome e sigla di provincia) per l'anno; se l'anno non c'è, l'ultimo disponibile precedente.</summary>
    public static RegolaComunale? Trova(string? comune, string? provincia, int anno)
    {
        if (string.IsNullOrWhiteSpace(comune) || string.IsNullOrWhiteSpace(provincia)) return null;
        var nome = Normalizza(comune);
        var pr = provincia.Trim().ToUpperInvariant();
        for (var a = anno; a >= anno - 3; a--)
            if (Dati.Value.TryGetValue((nome, pr, a), out var r)) return r;
        return null;
    }

    private static Dictionary<(string, string, int), RegolaComunale> Carica()
    {
        var d = new Dictionary<(string, string, int), RegolaComunale>();
        using var s = typeof(AddizionaliComunali).Assembly.GetManifestResourceStream("CL.Domain.addizionali_comunali.csv")
                      ?? throw new InvalidOperationException("Manca l'elenco delle addizionali comunali.");
        using var reader = new StreamReader(s, Encoding.UTF8);
        var it = CultureInfo.GetCultureInfo("it-IT");
        while (reader.ReadLine() is { } riga)
        {
            if (riga.StartsWith('#') || riga.Length == 0) continue;
            var c = riga.Split(';');
            var scaglioni = c[6].Split('|').Select(f =>
            {
                var p = f.Split(':');
                return new Scaglione(p[0].Length == 0 ? decimal.MaxValue : decimal.Parse(p[0], it), decimal.Parse(p[1], it));
            }).ToList();
            var anno = int.Parse(c[3], CultureInfo.InvariantCulture);
            d[(Normalizza(c[1]), c[2], anno)] = new RegolaComunale(c[1], c[2], anno, decimal.Parse(c[4], it), scaglioni, c[5] == "V");
        }
        return d;
    }

    /// <summary>Maiuscolo senza accenti, apostrofi e spazi: "Forlì" e "FORLI'" coincidono.</summary>
    private static string Normalizza(string nome)
    {
        var sb = new StringBuilder();
        foreach (var ch in nome.Normalize(NormalizationForm.FormD))
            if (char.IsLetterOrDigit(ch) && CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(char.ToUpperInvariant(ch));
        return sb.ToString();
    }
}
