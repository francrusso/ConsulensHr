using CL.Domain.Paghe.Normativa;

namespace CL.Domain.Paghe.Ccnl;

/// <summary>
/// CCNL per i dipendenti di Centri Elaborazione Dati (CED), imprese ICT, professioni digitali e STP (ASSOCED, LAIT con
/// l'assistenza di Confterziario – UGL Terziario), codice CNEL H601. Rinnovo del 28 luglio 2025, in vigore dal 1.9.2025 al
/// 31.8.2028: minimi in quattro tranche (1.9.2025, 1.6.2026, 1.3.2027, 1.1.2028). Paga base nazionale conglobata, senza
/// contingenza; i quadri hanno l'indennità di funzione (×14), che sale ogni 1° settembre: nel motore è l'EDR del livello.
/// </summary>
public static class CcnlCed
{
    private static readonly string[] Livelli = ["QD", "Q", "I", "II", "IIIS", "III", "IV", "V", "VI"];

    /// <summary>Tabella in vigore da <paramref name="dal"/>: paghe base dei 9 livelli e indennità di funzione di QD e Q.</summary>
    private static TabellaMinimi Tabella(DateOnly dal, decimal funzioneQd, decimal funzioneQ, params decimal[] paga) => new(dal,
        Livelli.Select((l, i) => (l, new ElementiRetributivi(paga[i], 0, l switch { "QD" => funzioneQd, "Q" => funzioneQ, _ => 0 })))
            .ToDictionary(x => x.l, x => x.Item2));

    private static readonly decimal[] Da2024_09 = [2896.81m, 2632.64m, 2260.29m, 2023.58m, 1940.16m, 1816.30m, 1690.01m, 1609.07m, 1358.86m];
    private static readonly decimal[] Da2025_09 = [2969.23m, 2698.46m, 2316.80m, 2074.17m, 1988.66m, 1861.71m, 1732.26m, 1649.30m, 1392.83m];
    private static readonly decimal[] Da2026_06 = [3041.65m, 2764.28m, 2373.31m, 2124.76m, 2037.17m, 1907.12m, 1774.51m, 1689.53m, 1426.80m];
    private static readonly decimal[] Da2027_03 = [3114.07m, 2830.09m, 2429.81m, 2175.35m, 2085.67m, 1952.52m, 1816.76m, 1729.75m, 1460.77m];
    private static readonly decimal[] Da2028_01 = [3186.49m, 2895.91m, 2486.32m, 2225.94m, 2134.17m, 1997.93m, 1859.01m, 1769.98m, 1494.74m];

    public static readonly DefinizioneCcnl Definizione = new()
    {
        CodiceCnel = "H601",
        Nome = "Centri elaborazione dati, imprese ICT, professioni digitali e STP (CED)",
        Sinonimi = ["h601", "assoced", "centri elaborazione dati", "centro elaborazione dati", "centri di elaborazione dati", "ccnl ced "],
        Settore = SettoreInps.Terziario,
        Livelli = Livelli,
        Tabelle =
        [
            // Le date in cui cambia l'indennità di funzione dei quadri (1° settembre) diventano tabelle anche se la paga non cambia.
            Tabella(new(2024, 9, 1), 278m, 242m, Da2024_09),
            Tabella(new(2025, 9, 1), 287m, 250m, Da2025_09),
            Tabella(new(2026, 6, 1), 287m, 250m, Da2026_06),
            Tabella(new(2026, 9, 1), 296m, 258m, Da2026_06),
            Tabella(new(2027, 3, 1), 296m, 258m, Da2027_03),
            Tabella(new(2027, 9, 1), 306m, 266m, Da2027_03),
            Tabella(new(2028, 1, 1), 306m, 266m, Da2028_01),
        ],
        NomeEdr = "Indennità di funzione quadri",
        OreSettimanali = 40,
        DivisoreOrario = 173,
        DivisoreGiornaliero = 26,
        Mensilita = 14,
        // Scatti aboliti dal 2019: 5 biennali solo per chi era in forza al 31.12.2018 (art. 166).
        NumeroScatti = 5,
        AnniPerScatto = 2,
        ScattiSoloInForzaAl = new DateOnly(2018, 12, 31),
        ImportoScatto = new Dictionary<string, decimal>
        {
            ["QD"] = 52m, ["Q"] = 47m, ["I"] = 44m, ["II"] = 40m, ["IIIS"] = 36m, ["III"] = 33m, ["IV"] = 30m, ["V"] = 27m, ["VI"] = 24m,
        },
        // Straordinario dalla 41ª alla 48ª ora +15% (oltre +20%), festivo +30%, notturno +50%.
        Maggiorazioni = new(15, 30, 50),
        // Come il terziario: carenza al 100%, giorni 4-20 al 75% (INPS 50% + integrazione), dal 21° al 100%.
        Malattia = new(100, 75, 100),
        Contributi =
        [
            // EBCE: fino ad agosto 2025 8 + 3 € per 14 mensilità (qui ripartiti su 12), dal 1.9.2025 11 + 4 € per 12 mensilità.
            new("EBCE (ente bilaterale CED)") { DatoreFisso = Math.Round(8m * 14 / 12, 2), DipendenteFisso = Math.Round(3m * 14 / 12, 2), Al = new(2025, 8, 31) },
            new("EBCE (ente bilaterale CED)") { DatoreFisso = 11m, DipendenteFisso = 4m, Dal = new(2025, 9, 1) },
            new("Fondo EASI (assistenza sanitaria)") { DatoreFisso = 15m, DipendenteFisso = 2m, SoloTempoIndeterminato = true, Solidarieta10 = true, Al = new(2025, 9, 30) },
            new("Fondo EASI (assistenza sanitaria)") { DatoreFisso = 17m, DipendenteFisso = 2.50m, SoloTempoIndeterminato = true, Solidarieta10 = true, Dal = new(2025, 10, 1) },
            new("Fondo pensione \"Il Mio Domani\"") { DatorePercentuale = 1.55m, DipendentePercentuale = 0.55m, Base = BaseContributo.RetribuzioneUtileTfr,
                SoloAderentiFondoPensione = true, Solidarieta10 = true, DeducibileDipendente = true },
        ],
        DecorrenzaRinnovo = new(2025, 9, 1),
        Fonte = "Accordo di rinnovo del 28.7.2025 (Tabella A, artt. 11, 172, 268-270) e CCNL del 9.3.2022 per scatti (art. 166), malattia (artt. 144-149), maggiorazioni; testi su ccnlced.it.",
        QualificaPredefinita = l => l is "QD" or "Q" ? Qualifica.Quadro : Qualifica.Impiegato,
        Alias = new Dictionary<string, string>
        {
            ["QUADRIDIDIREZIONE"] = "QD", ["QUADRODIDIREZIONE"] = "QD", ["QUADRI"] = "Q", ["QUADRO"] = "Q",
            ["1"] = "I", ["2"] = "II", ["3S"] = "IIIS", ["3SUPER"] = "IIIS", ["IIISUPER"] = "IIIS", ["3"] = "III",
            ["4"] = "IV", ["5"] = "V", ["6"] = "VI",
        },
    };
}
