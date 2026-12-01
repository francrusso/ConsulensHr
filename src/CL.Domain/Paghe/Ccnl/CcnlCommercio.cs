using CL.Domain.Paghe.Normativa;

namespace CL.Domain.Paghe.Ccnl;

/// <summary>
/// CCNL Terziario, distribuzione e servizi (Confcommercio – Filcams, Fisascat, Uiltucs), codice CNEL H011.
/// Rinnovo del 22 marzo 2024 (parte economica 1.4.2023–31.3.2027), tabelle con l'arrotondamento dell'accordo del 28.3.2024.
/// La contingenza è ferma dal 1995; l'EDR del motore contiene il terzo elemento nazionale (2,07 €, nelle province senza
/// terzo elemento provinciale), l'indennità di funzione dei quadri (260,76 €) e l'elemento distinto del VII livello (5,16 €).
/// </summary>
public static class CcnlCommercio
{
    private static readonly string[] Livelli = ["Q", "I", "II", "III", "IV", "V", "VI", "VII"];

    private static readonly decimal[] Contingenza = [540.37m, 537.52m, 532.54m, 527.90m, 524.22m, 521.94m, 519.76m, 517.51m];
    private static readonly decimal[] Edr = [2.07m + 260.76m, 2.07m, 2.07m, 2.07m, 2.07m, 2.07m, 2.07m, 2.07m + 5.16m];

    private static TabellaMinimi Tabella(DateOnly dal, params decimal[] pagaBase) => new(dal,
        Livelli.Select((l, i) => (l, new ElementiRetributivi(pagaBase[i], Contingenza[i], Edr[i]))).ToDictionary(x => x.l, x => x.Item2));

    public static readonly DefinizioneCcnl Definizione = new()
    {
        CodiceCnel = "H011",
        Nome = "Terziario, distribuzione e servizi (Confcommercio)",
        Sinonimi = ["commercio", "terziario", "confcommercio", "h011", "distribuzione e servizi"],
        Settore = SettoreInps.Terziario,
        Livelli = Livelli,
        Tabelle =
        [
            Tabella(new(2023, 4, 1), 1948.72m, 1755.41m, 1518.43m, 1297.84m, 1122.46m, 1014.11m, 910.44m, 779.47m),
            Tabella(new(2024, 4, 1), 2070.25m, 1864.88m, 1613.11m, 1378.78m, 1192.46m, 1077.35m, 967.22m, 828.08m),
            Tabella(new(2025, 3, 1), 2122.33m, 1911.80m, 1653.69m, 1413.47m, 1222.46m, 1104.45m, 991.55m, 848.91m),
            Tabella(new(2025, 11, 1), 2183.09m, 1966.54m, 1701.04m, 1453.94m, 1257.46m, 1136.07m, 1019.94m, 873.22m),
            Tabella(new(2026, 11, 1), 2243.85m, 2021.28m, 1748.39m, 1494.41m, 1292.46m, 1167.69m, 1048.33m, 897.53m),
            Tabella(new(2027, 2, 1), 2313.29m, 2083.84m, 1802.50m, 1540.66m, 1332.46m, 1203.83m, 1080.77m, 925.31m),
        ],
        OreSettimanali = 40,
        DivisoreOrario = 168,
        DivisoreGiornaliero = 26,
        Mensilita = 14,
        NumeroScatti = 10,
        AnniPerScatto = 3,
        ImportoScatto = new Dictionary<string, decimal>
        {
            ["Q"] = 25.46m, ["I"] = 24.84m, ["II"] = 22.83m, ["III"] = 21.95m,
            ["IV"] = 20.66m, ["V"] = 20.30m, ["VI"] = 19.73m, ["VII"] = 19.47m,
        },
        // Straordinario dalla 41ª alla 48ª ora +15% (oltre +20%), festivo/domenicale +30%, notturno +50%.
        Maggiorazioni = new(15, 30, 50),
        // Giorni 1-3 al 100% a carico azienda, 4-20 al 75% (INPS 50% + integrazione), dal 21° al 100% (INPS 66,67% + integrazione).
        Malattia = new(100, 75, 100),
        Contributi =
        [
            new("Fondo Est (assistenza sanitaria)") { DatoreFisso = 10m, DipendenteFisso = 2m, SoloTempoIndeterminato = true, Solidarieta10 = true,
                Qualifiche = [Qualifica.Operaio, Qualifica.Impiegato, Qualifica.Apprendista], Al = new(2025, 3, 31) },
            new("Fondo Est (assistenza sanitaria)") { DatoreFisso = 15m, DipendenteFisso = 2m, SoloTempoIndeterminato = true, Solidarieta10 = true,
                Qualifiche = [Qualifica.Operaio, Qualifica.Impiegato, Qualifica.Apprendista], Dal = new(2025, 4, 1) },
            new("Ente bilaterale terziario") { DatorePercentuale = 0.10m, DipendentePercentuale = 0.05m },
            new("QuAS (assistenza quadri)") { DatoreFisso = Math.Round(370m / 12, 2), DipendenteFisso = Math.Round(56m / 12, 2), Solidarieta10 = true,
                Qualifiche = [Qualifica.Quadro], Al = new(2025, 12, 31) },
            new("QuAS (assistenza quadri)") { DatoreFisso = Math.Round(390m / 12, 2), DipendenteFisso = Math.Round(56m / 12, 2), Solidarieta10 = true,
                Qualifiche = [Qualifica.Quadro], Dal = new(2026, 1, 1) },
            new("Quadrifor (formazione quadri)") { DatoreFisso = Math.Round(50m / 12, 2), DipendenteFisso = Math.Round(25m / 12, 2), Qualifiche = [Qualifica.Quadro] },
            new("Fon.Te (previdenza complementare)") { DatorePercentuale = 1.55m, DipendentePercentuale = 0.55m, Base = BaseContributo.RetribuzioneUtileTfr,
                SoloAderentiFondoPensione = true, Solidarieta10 = true, DeducibileDipendente = true },
        ],
        DecorrenzaRinnovo = new(2024, 4, 1),
        Fonte = "Rinnovo 22.3.2024 (art. 213), scheda CNEL H011 aggiornata all'accordo del 31.10.2024; CCNL 30.3.2015 per scatti (art. 205), malattia (art. 187), maggiorazioni.",
        // Nel terziario le aliquote INPS di operai e impiegati coincidono: si propone impiegato, quadro per il livello Q.
        QualificaPredefinita = l => l == "Q" ? Qualifica.Quadro : Qualifica.Impiegato,
        Alias = new Dictionary<string, string> { ["1"] = "I", ["2"] = "II", ["3"] = "III", ["4"] = "IV", ["5"] = "V", ["6"] = "VI", ["7"] = "VII" },
    };
}
