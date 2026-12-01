using CL.Domain.Paghe.Normativa;

namespace CL.Domain.Paghe.Ccnl;

/// <summary>Importi mensili full-time di un livello: minimo tabellare (paga base), contingenza ed elemento distinto (EDR).</summary>
public sealed record ElementiRetributivi(decimal Minimo, decimal Contingenza = 0, decimal Edr = 0)
{
    public decimal Totale => Minimo + Contingenza + Edr;
}

/// <summary>Tabella dei minimi in vigore da una data (ogni tranche di aumento del rinnovo è una tabella).</summary>
public sealed record TabellaMinimi(DateOnly Dal, IReadOnlyDictionary<string, ElementiRetributivi> Livelli);

/// <summary>Percentuali della retribuzione giornaliera garantite in malattia (somma di indennità INPS e integrazione dell'azienda).</summary>
public sealed record TrattamentoMalattia(decimal GiorniCarenza, decimal Dal4Al20, decimal Dal21);

/// <summary>
/// Contributo previsto dal CCNL (assistenza sanitaria, ente bilaterale, fondo pensione): importo fisso mensile
/// e/o percentuale di una base (minimo+contingenza o imponibile). Il versamento del datore ai fondi sanitari
/// è soggetto al contributo di solidarietà INPS del 10%.
/// </summary>
public sealed record ContributoContrattuale(string Descrizione)
{
    public decimal DatoreFisso { get; init; }
    public decimal DipendenteFisso { get; init; }
    /// <summary>Percentuali (es. 0,10 = 0,10%) sulla base indicata.</summary>
    public decimal DatorePercentuale { get; init; }
    public decimal DipendentePercentuale { get; init; }
    public BaseContributo Base { get; init; } = BaseContributo.MinimoContingenza;
    /// <summary>Quote che spettano solo a certe qualifiche (es. QuAS ai quadri); null = a tutti.</summary>
    public IReadOnlyList<Qualifica>? Qualifiche { get; init; }
    /// <summary>Il contributo del datore è soggetto al contributo di solidarietà INPS del 10% (fondi sanitari e pensionistici).</summary>
    public bool Solidarieta10 { get; init; }
    /// <summary>La quota del dipendente è deducibile dal reddito (fondi sanitari "integrativi del SSN" e previdenza complementare).</summary>
    public bool DeducibileDipendente { get; init; }
    /// <summary>Si versa solo per chi ha scelto il fondo pensione di categoria (TFR al fondo).</summary>
    public bool SoloAderentiFondoPensione { get; init; }

    /// <summary>Solo per i contratti a tempo indeterminato (es. Fondo Est).</summary>
    public bool SoloTempoIndeterminato { get; init; }
    /// <summary>Periodo di validità dell'importo (null = sempre).</summary>
    public DateOnly? Dal { get; init; }
    public DateOnly? Al { get; init; }

    public bool SiApplica(Qualifica q) => Qualifiche is null || Qualifiche.Contains(q);
    public bool ValidoIl(DateOnly data) => (Dal is null || data >= Dal) && (Al is null || data <= Al);
}

public enum BaseContributo { MinimoContingenza, RetribuzioneUtileTfr }

/// <summary>Maggiorazioni percentuali sulla quota oraria.</summary>
public sealed record Maggiorazioni(decimal StraordinarioFeriale, decimal StraordinarioFestivo, decimal Notturno);

/// <summary>
/// Regole economiche di un CCNL usate dal motore paghe: livelli con le tabelle dei minimi nel tempo, scatti di anzianità,
/// divisori, mensilità aggiuntive, maggiorazioni, malattia, contributi contrattuali.
/// I valori sono aggiornati a mano alla firma di un rinnovo; <see cref="Fonte"/> dice da dove vengono.
/// </summary>
public sealed class DefinizioneCcnl
{
    /// <summary>Codice dell'archivio nazionale dei CCNL del CNEL (es. H011).</summary>
    public required string CodiceCnel { get; init; }
    public required string Nome { get; init; }
    /// <summary>Parole che riconoscono il CCNL scritto a mano nel contratto (in minuscolo).</summary>
    public required IReadOnlyList<string> Sinonimi { get; init; }
    public required SettoreInps Settore { get; init; }
    public required IReadOnlyList<string> Livelli { get; init; }
    public required IReadOnlyList<TabellaMinimi> Tabelle { get; init; }
    public required decimal OreSettimanali { get; init; }
    public required decimal DivisoreOrario { get; init; }
    public required decimal DivisoreGiornaliero { get; init; }
    /// <summary>12 + tredicesima (+ quattordicesima).</summary>
    public required int Mensilita { get; init; }
    public bool Quattordicesima => Mensilita >= 14;
    /// <summary>Numero massimo di scatti e anni tra uno scatto e l'altro.</summary>
    public required int NumeroScatti { get; init; }
    public required int AnniPerScatto { get; init; }
    public required IReadOnlyDictionary<string, decimal> ImportoScatto { get; init; }
    /// <summary>Scatti aboliti per i nuovi assunti: maturano solo per chi era in forza a questa data (CCNL CED: 31.12.2018).</summary>
    public DateOnly? ScattiSoloInForzaAl { get; init; }
    /// <summary>Nome in busta dell'elemento fisso oltre al minimo (EDR del motore), se il CCNL lo chiama in modo suo.</summary>
    public string? NomeEdr { get; init; }
    public required Maggiorazioni Maggiorazioni { get; init; }
    public required TrattamentoMalattia Malattia { get; init; }
    public required IReadOnlyList<ContributoContrattuale> Contributi { get; init; }
    /// <summary>Elemento perequativo annuo per chi non ha contrattazione di secondo livello (metalmeccanici), pagato a giugno.</summary>
    public decimal ElementoPerequativoAnnuo { get; init; }
    public int MeseElementoPerequativo { get; init; } = 6;
    /// <summary>
    /// Decorrenza dei primi aumenti dell'ultimo rinnovo (firmato tra il 2024 e il 2026): la differenza tra i minimi in vigore
    /// e quelli del giorno prima è l'aumento da rinnovo tassato al 5% nel 2026 (L. 199/2025, c. 7).
    /// </summary>
    public DateOnly? DecorrenzaRinnovo { get; init; }
    public required string Fonte { get; init; }
    /// <summary>Qualifica proposta per un livello quando il contratto non la indica.</summary>
    public required Func<string, Qualifica> QualificaPredefinita { get; init; }

    public string? NormalizzaLivello(string? livello)
    {
        if (string.IsNullOrWhiteSpace(livello)) return null;
        var l = livello.Trim().ToUpperInvariant().Replace("LIVELLO", "").Replace("°", "").Replace("LIV.", "").Replace(" ", "");
        if (l is "Q" or "QUADRO" or "QUADRI") l = Livelli.Contains("Q") ? "Q" : l;
        return Livelli.FirstOrDefault(x => x == l) ?? Alias.GetValueOrDefault(l);
    }

    /// <summary>Nomi alternativi dei livelli (es. vecchia classificazione dei metalmeccanici: 5S → B1).</summary>
    public IReadOnlyDictionary<string, string> Alias { get; init; } = new Dictionary<string, string>();

    /// <summary>Minimi del livello in vigore alla data (l'ultima tranche già decorsa).</summary>
    public ElementiRetributivi Minimi(string livello, DateOnly data)
    {
        var tabella = Tabelle.Where(t => t.Dal <= data).MaxBy(t => t.Dal) ?? Tabelle.MinBy(t => t.Dal)!;
        return tabella.Livelli.TryGetValue(livello, out var e) ? e
            : throw new Common.DomainException($"Il livello {livello} non esiste nel CCNL {Nome}.");
    }

    /// <summary>
    /// Scatti di anzianità maturati alla data: uno ogni <see cref="AnniPerScatto"/> anni di servizio, con decorrenza dal primo
    /// giorno del mese successivo al compimento del periodo, fino a <see cref="NumeroScatti"/>.
    /// </summary>
    public int ScattiMaturati(DateOnly inizioAnzianita, DateOnly data)
    {
        if (ScattiSoloInForzaAl is { } limite && inizioAnzianita > limite) return 0;
        var n = 0;
        while (n < NumeroScatti)
        {
            // Ultimo giorno del periodo: assunto il 1° marzo 2023, il triennio si compie il 28 febbraio 2026 e lo scatto decorre dal 1° marzo.
            var compimento = inizioAnzianita.AddYears(AnniPerScatto * (n + 1)).AddDays(-1);
            var decorrenza = new DateOnly(compimento.Year, compimento.Month, 1).AddMonths(1);
            if (decorrenza > data) break;
            n++;
        }
        return n;
    }
}
