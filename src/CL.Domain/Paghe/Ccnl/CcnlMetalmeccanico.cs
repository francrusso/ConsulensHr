using CL.Domain.Paghe.Normativa;

namespace CL.Domain.Paghe.Ccnl;

/// <summary>
/// CCNL Metalmeccanica industria e installazione impianti (Federmeccanica, Assistal – Fim, Fiom, Uilm), codice CNEL C011.
/// Rinnovo del 22 novembre 2025 (vigenza fino al 30.6.2028): minimi adeguati ogni giugno, con clausola di salvaguardia IPCA
/// (verbale del 16.6.2026: confermati i minimi di giugno 2026). Il minimo tabellare è unico, senza contingenza né EDR separati.
/// Inquadramento unico dal 2021 (D1…A1) per operai e impiegati.
/// </summary>
public static class CcnlMetalmeccanico
{
    private static readonly string[] Livelli = ["D1", "D2", "C1", "C2", "C3", "B1", "B2", "B3", "A1"];

    private static TabellaMinimi Tabella(DateOnly dal, params decimal[] minimi) => new(dal,
        Livelli.Select((l, i) => (l, new ElementiRetributivi(minimi[i]))).ToDictionary(x => x.l, x => x.Item2));

    public static readonly DefinizioneCcnl Definizione = new()
    {
        CodiceCnel = "C011",
        Nome = "Metalmeccanica industria e installazione impianti (Federmeccanica)",
        Sinonimi = ["metalmeccan", "federmeccanica", "c011", "installazione impianti"],
        Settore = SettoreInps.Industria,
        Livelli = Livelli,
        Tabelle =
        [
            // Prima tabella disponibile: per i mesi precedenti al giugno 2025 il motore la usa comunque (e lo segnala).
            Tabella(new(2025, 6, 1), 1742.03m, 1931.78m, 1973.51m, 2015.24m, 2158.26m, 2313.34m, 2481.84m, 2770.74m, 2837.12m),
            Tabella(new(2026, 6, 1), 1784.94m, 1979.37m, 2022.12m, 2064.88m, 2211.43m, 2370.33m, 2542.98m, 2838.99m, 2907.01m),
            Tabella(new(2027, 6, 1), 1833.02m, 2032.70m, 2076.59m, 2120.52m, 2271.01m, 2434.19m, 2611.49m, 2915.48m, 2985.33m),
            Tabella(new(2028, 6, 1), 1885.37m, 2090.76m, 2135.89m, 2181.09m, 2335.88m, 2503.72m, 2686.08m, 2998.76m, 3070.61m),
        ],
        OreSettimanali = 40,
        DivisoreOrario = 173,
        DivisoreGiornaliero = 26,
        Mensilita = 13,
        NumeroScatti = 5,
        AnniPerScatto = 2,
        ImportoScatto = new Dictionary<string, decimal>
        {
            ["D1"] = 21.59m, ["D2"] = 25.05m, ["C1"] = 25.05m, ["C2"] = 26.75m, ["C3"] = 29.64m,
            ["B1"] = 32.43m, ["B2"] = 36.41m, ["B3"] = 40.96m, ["A1"] = 40.96m,
        },
        // Straordinario diurno 25% le prime 2 ore (30% le successive: il motore applica il 25%), festivo 55%, notturno 50%.
        Maggiorazioni = new(25, 55, 50),
        // Carenza pagata al 100% dall'azienda; poi integrazione fino alla retribuzione intera nei limiti di anzianità (122/153/214 giorni).
        Malattia = new(100, 100, 100),
        Contributi =
        [
            new("Metasalute (assistenza sanitaria)") { DatoreFisso = 13m, Solidarieta10 = true },
            new("Cometa (previdenza complementare)") { DatorePercentuale = 2.0m, DipendentePercentuale = 1.2m, Base = BaseContributo.MinimoContingenza,
                SoloAderentiFondoPensione = true, Solidarieta10 = true, DeducibileDipendente = true },
        ],
        ElementoPerequativoAnnuo = 485m,
        MeseElementoPerequativo = 6,
        DecorrenzaRinnovo = new(2026, 6, 1),
        Fonte = "Accordo di rinnovo del 22.11.2025 (testo in ADAPT University Press, dicembre 2025), verbale IPCA del 16.6.2026; CCNL 5.2.2021 per malattia e maggiorazioni.",
        QualificaPredefinita = l => l switch
        {
            "A1" => Qualifica.Quadro,
            "D1" or "D2" or "C1" or "C2" or "C3" => Qualifica.Operaio,
            _ => Qualifica.Impiegato,
        },
        // Vecchia classificazione (fino al 2021): 2° → D1, 3° → D2, 3°S → C1, 4° → C2, 5° → C3, 5°S → B1, 6° → B2, 7° → B3, 8°Q → A1.
        Alias = new Dictionary<string, string>
        {
            ["1"] = "D1", ["2"] = "D1", ["3"] = "D2", ["3S"] = "C1", ["4"] = "C2", ["5"] = "C3", ["5S"] = "B1",
            ["6"] = "B2", ["7"] = "B3", ["8"] = "A1", ["8Q"] = "A1", ["Q"] = "A1",
        },
    };
}
