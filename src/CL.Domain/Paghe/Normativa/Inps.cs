namespace CL.Domain.Paghe.Normativa;

/// <summary>Inquadramento INPS del datore di lavoro (codice statistico contributivo): industria 1.xx.xx, terziario 7.xx.xx.</summary>
public enum SettoreInps { Industria, Terziario }

/// <summary>Voce contributiva con l'aliquota a carico del datore e del dipendente (in percentuale).</summary>
public sealed record ComponenteContributiva(string Voce, decimal Datore, decimal Dipendente);

public sealed record AliquoteInps(IReadOnlyList<ComponenteContributiva> Componenti)
{
    public decimal Datore => Componenti.Sum(c => c.Datore);
    public decimal Dipendente => Componenti.Sum(c => c.Dipendente);
}

/// <summary>Minimali e massimali dell'anno (circolare INPS annuale) e contributo dello 0,50% recuperato sul TFR (L. 297/1982).</summary>
public sealed record ParametriInps(int Anno, decimal MinimaleGiornaliero, decimal MinimaleOrario, decimal PrimaFasciaAnnua, decimal Massimale)
{
    public decimal ContributoTfr => 0.50m;
}

/// <summary>
/// Aliquote contributive INPS dei lavoratori dipendenti non agricoli, ricostruite per componenti (circ. INPS 117/2022 all. 1,
/// circ. 5/2025 per la CIGS ai datori del FIS oltre 15 dipendenti). Non esiste una tabella INPS annua unica: i totali sono
/// verificati con le tabelle delle associazioni datoriali 2026. Le aliquote effettive dell'azienda dipendono dal suo CSC
/// e dai codici di autorizzazione: il consulente le confronta col cassetto previdenziale.
/// </summary>
public static class Inps
{
    public static ParametriInps Parametri(int anno) => anno switch
    {
        // Circ. INPS 6 del 30.1.2026: trattamento minimo 611,85 €, minimale 58,13 € al giorno, prima fascia 56.224 €, massimale 122.295 €.
        >= 2026 => new(2026, 58.13m, 8.72m, 56_224m, 122_295m),
        // Circ. INPS 26 del 30.1.2025.
        _ => new(2025, 57.32m, 8.60m, 55_448m, 120_607m),
    };

    /// <param name="annoApprendistato">Anno del contratto di apprendistato (1, 2, 3…): conta solo per i datori fino a 9 dipendenti.</param>
    public static AliquoteInps Aliquote(SettoreInps settore, int dipendenti, Qualifica qualifica, bool tempoDeterminato, int annoApprendistato = 3)
    {
        var c = new List<ComponenteContributiva>();
        var cigs = dipendenti > 15; // CIGS: oltre 15 dipendenti di media nel semestre (industria e, dal 2022, datori del FIS)

        if (qualifica == Qualifica.Apprendista)
        {
            // Apprendisti: 10% (ridotto a 1,5% e 3% nei primi due anni per chi ha fino a 9 dipendenti) più NASpI 1,61%; dipendente 5,84%.
            var base10 = dipendenti <= 9 ? annoApprendistato switch { 1 => 1.5m, 2 => 3m, _ => 10m } : 10m;
            c.Add(new("Contribuzione apprendisti (IVS, malattia, maternità, CUAF)", base10, 5.84m));
            c.Add(new("NASpI (compreso 0,30% fondi interprofessionali)", 1.61m, 0));
        }
        else
        {
            c.Add(new("Fondo pensioni lavoratori dipendenti (IVS)", 23.81m, 9.19m));
            c.Add(new("NASpI (compreso 0,30% fondi interprofessionali)", 1.61m, 0));
            c.Add(new("CUAF (assegni familiari)", 0.68m, 0));
            c.Add(new("Fondo di garanzia TFR", 0.20m, 0));
            if (settore == SettoreInps.Industria)
            {
                c.Add(new("Maternità", 0.46m, 0));
                // Nell'industria la malattia la versano solo gli operai: per impiegati e quadri la paga direttamente l'azienda.
                if (qualifica == Qualifica.Operaio) c.Add(new("Malattia", 2.22m, 0));
            }
            else
            {
                c.Add(new("Maternità", 0.24m, 0));
                c.Add(new("Malattia", 2.44m, 0));
            }
        }

        if (settore == SettoreInps.Industria)
            c.Add(new("Cassa integrazione ordinaria (CIGO)", dipendenti > 50 ? 2.00m : 1.70m, 0));
        else
            // FIS: 0,50% fino a 5 dipendenti, 0,80% oltre; 2/3 datore e 1/3 dipendente.
            c.Add(dipendenti <= 5 ? new("Fondo di integrazione salariale (FIS)", 0.33m, 0.17m) : new("Fondo di integrazione salariale (FIS)", 0.53m, 0.27m));
        if (cigs) c.Add(new("Cassa integrazione straordinaria (CIGS)", 0.60m, 0.30m));
        if (tempoDeterminato) c.Add(new("Contributo addizionale NASpI contratti a termine", 1.40m, 0));
        return new AliquoteInps(c);
    }
}
