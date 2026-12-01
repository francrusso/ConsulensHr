namespace CL.Domain.Paghe.Normativa;

/// <summary>Una tassazione agevolata: aliquota dell'imposta sostitutiva, reddito massimo dell'anno precedente, tetto annuo dei compensi.</summary>
public sealed record Agevolazione(decimal Aliquota, decimal SogliaReddito, decimal? Tetto = null);

/// <summary>Tassazioni agevolate dell'anno (null = non previste).</summary>
public sealed record ParametriAgevolazioni(Agevolazione? Rinnovi, Agevolazione? NotturniFestivi, Agevolazione? Premi);

/// <summary>
/// Imposte sostitutive sul lavoro dipendente privato. Si applicano sui compensi al netto dei contributi, che escono
/// dall'imponibile IRPEF e dalle addizionali; il dipendente può rinunciare per iscritto.
/// <list type="bullet">
/// <item>Aumenti da rinnovi CCNL firmati 2024-2026, erogati nel 2026: 5%, reddito di lavoro dipendente 2025 fino a 33.000 € (L. 199/2025, c. 7; circ. AdE 2/E 2026).</item>
/// <item>Straordinario festivo e notturno, maggiorazioni e indennità notturne, festive e di turno nel 2026: 15% fino a 1.500 € l'anno, reddito 2025 fino a 40.000 € (L. 199/2025, c. 8-9; circ. AdE 3/E 2026: per lo straordinario festivo vale l'intero compenso).</item>
/// <item>Premi di risultato da accordo depositato: 1% nel 2026-2027 (L. 199/2025, c. 10), 5% nel 2023-2025, fino a 5.000 € (3.000 € prima del 2026), reddito dell'anno prima fino a 80.000 € (L. 208/2015).</item>
/// </list>
/// </summary>
public static class TassazioniAgevolate
{
    public static ParametriAgevolazioni? Parametri(int anno) => anno switch
    {
        2026 => new(new(5m, 33_000m), new(15m, 40_000m, 1_500m), new(1m, 80_000m, 5_000m)),
        2027 => new(null, null, new(1m, 80_000m, 5_000m)),
        >= 2023 and <= 2025 => new(null, null, new(5m, 80_000m, 3_000m)),
        _ => null,
    };
}
