using CL.Domain.Dipendenti;

namespace CL.Domain.Paghe.Normativa;

/// <summary>Scaglione di reddito: fino a <see cref="Fino"/> euro si applica <see cref="Aliquota"/> (in percentuale).</summary>
public sealed record Scaglione(decimal Fino, decimal Aliquota);

/// <summary>Familiare a carico ai fini delle detrazioni (art. 12 TUIR).</summary>
public sealed record FamiliareFiscale(RelazioneFamiliare Relazione, DateOnly DataNascita, int PercentualeCarico, bool Disabile);

/// <summary>
/// IRPEF del lavoro dipendente: scaglioni, detrazioni (art. 12 e 13 TUIR), cuneo fiscale (L. 207/2024, art. 1 c. 4-9)
/// e trattamento integrativo (DL 3/2020). Tutte le formule sono annue; il motore le rapporta al mese.
/// </summary>
public static class Irpef
{
    private const decimal Oltre = decimal.MaxValue;

    /// <summary>Scaglioni IRPEF dell'anno d'imposta.</summary>
    public static IReadOnlyList<Scaglione> Scaglioni(int anno) => anno switch
    {
        // L. 199/2025 (bilancio 2026): il secondo scaglione scende dal 35% al 33%.
        >= 2026 => [new(28_000, 23), new(50_000, 33), new(Oltre, 43)],
        // D.Lgs. 216/2023 e L. 207/2024: tre scaglioni dal 2024.
        _ => [new(28_000, 23), new(50_000, 35), new(Oltre, 43)],
    };

    /// <summary>Imposta lorda per scaglioni; con <paramref name="frazione"/> = 12 gli scaglioni sono mensilizzati.</summary>
    public static decimal Imposta(decimal reddito, IReadOnlyList<Scaglione> scaglioni, decimal frazione = 1)
    {
        if (reddito <= 0) return 0;
        decimal imposta = 0, da = 0;
        foreach (var s in scaglioni)
        {
            var fino = s.Fino == Oltre ? Oltre : s.Fino / frazione;
            if (reddito <= da) break;
            imposta += (Math.Min(reddito, fino) - da) * s.Aliquota / 100m;
            da = fino;
        }
        return Arrotonda(imposta);
    }

    /// <summary>
    /// Detrazione annua per lavoro dipendente (art. 13 c. 1 TUIR, testo dal 2024) per un anno intero di lavoro;
    /// va rapportata ai giorni con <see cref="Rapporta"/>. I 65 € tra 25.000 e 35.000 € sono a parte
    /// (<see cref="MaggiorazioneDetrazioneLavoro"/>): non si rapportano al periodo (circ. AdE 4/E/2022).
    /// </summary>
    public static decimal DetrazioneLavoroDipendente(decimal reddito)
    {
        decimal d = reddito switch
        {
            <= 15_000 => 1_955m,
            <= 28_000 => 1_910m + 1_190m * (28_000m - reddito) / 13_000m,
            <= 50_000 => 1_910m * (50_000m - reddito) / 22_000m,
            _ => 0,
        };
        return Arrotonda(d);
    }

    public static decimal MaggiorazioneDetrazioneLavoro(decimal reddito) => reddito is > 25_000 and <= 35_000 ? 65m : 0;

    /// <summary>Minimo garantito della detrazione per i redditi fino a 15.000 €: 690 € (1.380 € a tempo determinato).</summary>
    public static decimal MinimoDetrazioneLavoro(decimal reddito, bool tempoDeterminato) =>
        reddito <= 15_000 ? (tempoDeterminato ? 1_380m : 690m) : 0;

    /// <summary>
    /// Cuneo fiscale, somma che non concorre al reddito (redditi complessivi fino a 20.000 €): percentuale
    /// del reddito di lavoro dipendente, 7,1% fino a 8.500 €, 5,3% fino a 15.000 €, 4,8% fino a 20.000 €.
    /// </summary>
    public static decimal PercentualeSommaCuneo(int anno, decimal redditoComplessivo) => anno < 2025 ? 0 : redditoComplessivo switch
    {
        <= 0 => 0,
        <= 8_500 => 7.1m,
        <= 15_000 => 5.3m,
        <= 20_000 => 4.8m,
        _ => 0,
    };

    /// <summary>Cuneo fiscale, ulteriore detrazione annua (redditi complessivi tra 20.000 e 40.000 €): 1.000 € fino a 32.000, poi a scalare fino a 40.000.</summary>
    public static decimal UlterioreDetrazioneCuneo(int anno, decimal redditoComplessivo) => anno < 2025 ? 0 : redditoComplessivo switch
    {
        <= 20_000 => 0,
        <= 32_000 => 1_000m,
        <= 40_000 => Arrotonda(1_000m * (40_000m - redditoComplessivo) / 8_000m),
        _ => 0,
    };

    /// <summary>Trattamento integrativo pieno annuo (1.200 €) per redditi fino a 15.000 €, se l'imposta lorda supera la detrazione per lavoro meno 75 €.</summary>
    public const decimal TrattamentoIntegrativoAnnuo = 1_200m;

    /// <summary>Detrazione annua per il coniuge a carico (art. 12 c. 1 lett. a TUIR).</summary>
    public static decimal DetrazioneConiuge(decimal reddito) => Arrotonda(reddito switch
    {
        <= 15_000 => 800m - 110m * reddito / 15_000m,
        <= 29_000 => 690m,
        <= 29_200 => 700m,
        <= 34_700 => 710m,
        <= 35_000 => 720m,
        <= 35_100 => 710m,
        <= 35_200 => 700m,
        <= 40_000 => 690m,
        <= 80_000 => 690m * (80_000m - reddito) / 40_000m,
        _ => 0,
    });

    /// <summary>
    /// Detrazioni annue per figli e altri familiari (art. 12 c. 1 lett. c e d TUIR, testo dal 2025): spettano solo per i figli
    /// dai 21 ai 29 anni e per i figli disabili dai 30 anni (sotto i 21 c'è l'assegno unico), e per gli altri familiari
    /// (dal 2025 i soli ascendenti conviventi). Già moltiplicate per la percentuale di carico.
    /// </summary>
    public static (decimal Figli, decimal Altri) DetrazioniFamiliari(decimal reddito, IEnumerable<FamiliareFiscale> familiari, DateOnly alGiorno)
    {
        var elenco = familiari.ToList();
        var figli = elenco.Where(f => f.Relazione == RelazioneFamiliare.Figlio && FiglioConDetrazione(f, alGiorno)).ToList();
        decimal dFigli = 0;
        if (figli.Count > 0)
        {
            // Il limite di 95.000 € cresce di 15.000 € per ogni figlio dopo il primo (contano tutti i figli con detrazione).
            var limite = 95_000m + 15_000m * (figli.Count - 1);
            var coeff = Math.Max(0, (limite - reddito) / limite);
            dFigli = figli.Sum(f => 950m * coeff * f.PercentualeCarico / 100m);
        }
        var altri = elenco.Where(f => f.Relazione == RelazioneFamiliare.AltroFamiliare).ToList();
        var coeffAltri = Math.Max(0, (80_000m - reddito) / 80_000m);
        var dAltri = altri.Sum(f => 750m * coeffAltri * f.PercentualeCarico / 100m);
        return (Arrotonda(dFigli), Arrotonda(dAltri));
    }

    public static bool FiglioConDetrazione(FamiliareFiscale f, DateOnly alGiorno)
    {
        var eta = Eta(f.DataNascita, alGiorno);
        return eta is >= 21 and < 30 || (f.Disabile && eta >= 30);
    }

    public static int Eta(DateOnly nascita, DateOnly alGiorno)
    {
        var e = alGiorno.Year - nascita.Year;
        if (alGiorno < nascita.AddYears(e)) e--;
        return e;
    }

    /// <summary>Detrazione rapportata ai giorni di lavoro nell'anno (base 365).</summary>
    public static decimal Rapporta(decimal annua, int giorni) => Arrotonda(annua * Math.Min(giorni, 365) / 365m);

    public static decimal Arrotonda(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
}
