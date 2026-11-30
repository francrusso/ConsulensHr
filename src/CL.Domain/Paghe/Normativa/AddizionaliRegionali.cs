namespace CL.Domain.Paghe.Normativa;

/// <summary>
/// Addizionale regionale IRPEF: aliquote per scaglioni di ogni regione e provincia autonoma, per anno d'imposta
/// (tabelle del Dipartimento delle Finanze). Si calcola sul reddito imponibile dell'anno e si trattiene l'anno dopo in 11 rate.
/// Le agevolazioni legate ai figli a carico o alla disabilità non sono applicate: il motore lo segnala nella nota.
/// </summary>
public static class AddizionaliRegionali
{
    private const decimal Oltre = decimal.MaxValue;

    /// <summary>
    /// Regole di una regione: scaglioni progressivi oppure, con <see cref="SuTutto"/>, l'aliquota dello scaglione raggiunto su tutto il reddito;
    /// soglia di esenzione; detrazione fissa per una fascia di reddito.
    /// </summary>
    public sealed record Regola(IReadOnlyList<Scaglione> Scaglioni)
    {
        public bool SuTutto { get; init; }
        public decimal Esenzione { get; init; }
        /// <summary>Fino a questo reddito si applica <see cref="AliquotaSottoSoglia"/> su tutto il reddito (Lazio, Umbria).</summary>
        public decimal SogliaAliquotaUnica { get; init; }
        public decimal AliquotaSottoSoglia { get; init; }
        public Func<decimal, decimal>? Detrazione { get; init; }
        public string? Nota { get; init; }
    }

    public static decimal Calcola(Regione regione, decimal reddito, int anno)
    {
        var r = RegolaDi(regione, anno);
        if (reddito <= r.Esenzione) return 0;
        var imposta = reddito <= r.SogliaAliquotaUnica ? reddito * r.AliquotaSottoSoglia / 100m
            : r.SuTutto
            ? reddito * r.Scaglioni.First(s => reddito <= s.Fino).Aliquota / 100m
            : Irpef.Imposta(reddito, r.Scaglioni);
        return Irpef.Arrotonda(Math.Max(0, imposta - (r.Detrazione?.Invoke(reddito) ?? 0)));
    }

    public static Regola RegolaDi(Regione regione, int anno) =>
        (anno >= 2026 ? Anno2026 : Anno2025).TryGetValue(regione, out var r) ? r : Piatta(1.23m);

    private static Regola Piatta(decimal aliquota) => new([new(Oltre, aliquota)]);
    private static Regola Quattro(decimal a15, decimal a28, decimal a50, decimal oltre) =>
        new([new(15_000, a15), new(28_000, a28), new(50_000, a50), new(Oltre, oltre)]);
    private static Regola Tre(decimal a28, decimal a50, decimal oltre) => new([new(28_000, a28), new(50_000, a50), new(Oltre, oltre)]);

    /// <summary>Anno d'imposta 2026 (tabelle MEF consultate il 30.11.2026; Molise e Puglia nella versione di metà anno).</summary>
    private static readonly Dictionary<Regione, Regola> Anno2026 = new()
    {
        [Regione.Abruzzo] = Tre(1.67m, 2.87m, 3.33m),
        [Regione.Basilicata] = Piatta(1.23m),
        [Regione.Bolzano] = Tre(1.23m, 1.23m, 1.73m) with
        {
            // 430,50 € fino a 90.000 €; sopra 50.000 una detrazione aggiuntiva fino a 125 €. Non applicate quelle per i figli.
            Detrazione = r => r > 90_000 ? 0 : 430.50m + (r > 50_000 ? Math.Min(125m, 125m * (r - 50_000m) / 25_000m) : 0),
            Nota = "Detrazione per figli a carico (340 € ciascuno) non applicata.",
        },
        [Regione.Calabria] = Piatta(1.73m),
        [Regione.Campania] = Quattro(1.73m, 2.96m, 3.20m, 3.33m) with { Nota = "Detrazioni per figli fino a 28.000 € non applicate." },
        [Regione.EmiliaRomagna] = Quattro(1.33m, 1.93m, 2.78m, 3.33m),
        // Fino a 15.000 € 0,70% su tutto il reddito, oltre 1,23% su tutto.
        [Regione.FriuliVeneziaGiulia] = new([new(15_000, 0.70m), new(Oltre, 1.23m)]) { SuTutto = true },
        // Fino a 28.000 € 1,73% su tutto il reddito; oltre 1,73% fino a 15.000 e 3,33% sul resto; 60 € di detrazione tra 28.001 e 30.000.
        [Regione.Lazio] = new([new(15_000, 1.73m), new(Oltre, 3.33m)])
        {
            SogliaAliquotaUnica = 28_000m, AliquotaSottoSoglia = 1.73m,
            Detrazione = r => r is > 28_000 and <= 30_000 ? 60m : 0,
        },
        [Regione.Liguria] = Tre(1.23m, 3.18m, 3.23m),
        [Regione.Lombardia] = Quattro(1.23m, 1.58m, 1.72m, 1.73m),
        [Regione.Marche] = Quattro(1.23m, 1.53m, 1.70m, 1.73m) with { Nota = "Aliquota agevolata con figli disabili non applicata." },
        [Regione.Molise] = Quattro(2.03m, 2.23m, 3.63m, 3.63m),
        [Regione.Piemonte] = Quattro(1.62m, 2.68m, 3.31m, 3.33m) with { Nota = "Detrazioni per figli non applicate." },
        [Regione.Puglia] = Quattro(1.33m, 2.13m, 3.23m, 3.33m) with { Nota = "Detrazioni per famiglie con più di 3 figli non applicate." },
        [Regione.Sardegna] = Piatta(1.23m) with { Nota = "Detrazioni per figli minori non applicate." },
        [Regione.Sicilia] = Piatta(1.23m),
        [Regione.Toscana] = Quattro(1.42m, 1.43m, 3.32m, 3.33m),
        // Deduzione di 30.000 € per i redditi fino a 30.000: in pratica esenti.
        [Regione.Trento] = Quattro(1.23m, 1.23m, 1.23m, 1.73m) with { Esenzione = 30_000m, Nota = "Detrazioni per figli (246 €) non applicate." },
        [Regione.Umbria] = Quattro(1.73m, 3.02m, 3.12m, 3.33m) with
        {
            SogliaAliquotaUnica = 28_000m, AliquotaSottoSoglia = 1.23m,
            Detrazione = r => r is > 28_000 and <= 50_000 ? 150m : 0,
        },
        [Regione.ValleDAosta] = Piatta(1.23m) with { Esenzione = 15_000m },
        [Regione.Veneto] = Piatta(1.23m) with { Nota = "Aliquota 0,9% per disabili non applicata." },
    };

    /// <summary>Anno d'imposta 2025 (tabelle MEF, versione finale delle delibere; Molise e Trento cambiate a metà anno).</summary>
    private static readonly Dictionary<Regione, Regola> Anno2025 = new(Anno2026)
    {
        [Regione.EmiliaRomagna] = Quattro(1.33m, 1.93m, 2.93m, 3.33m),
        [Regione.Lazio] = Anno2026[Regione.Lazio] with { Detrazione = r => r is > 28_000 and <= 35_000 ? 60m : 0 },
        [Regione.Liguria] = Tre(1.23m, 3.18m, 3.23m) with { Nota = "Detrazioni per figli fino a 28.000 € non applicate." },
        [Regione.Piemonte] = Quattro(1.62m, 2.13m, 2.75m, 3.33m) with { Nota = "Detrazioni per figli non applicate." },
        [Regione.Puglia] = Quattro(1.33m, 1.43m, 1.63m, 1.85m) with { Nota = "Detrazioni per famiglie con più di 3 figli non applicate." },
    };


}
