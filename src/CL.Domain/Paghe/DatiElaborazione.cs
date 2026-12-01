using CL.Domain.BustePaga;
using CL.Domain.Dipendenti;
using CL.Domain.Paghe.Ccnl;
using CL.Domain.Paghe.Normativa;

namespace CL.Domain.Paghe;

/// <summary>Rapporto di lavoro come lo vede il motore paghe (dal contratto del dipendente).</summary>
public sealed record DatiRapporto
{
    public required DefinizioneCcnl Ccnl { get; init; }
    /// <summary>Livello già normalizzato sul CCNL (es. "IV", "C3").</summary>
    public required string Livello { get; init; }
    public required Qualifica Qualifica { get; init; }
    public required TipoContratto Tipo { get; init; }
    public required DateOnly DataInizio { get; init; }
    /// <summary>Ultimo giorno del rapporto (scadenza o cessazione), se noto.</summary>
    public DateOnly? DataFine { get; init; }
    /// <summary>Da quando si contano gli scatti di anzianità (di norma la data di assunzione).</summary>
    public DateOnly? InizioAnzianita { get; init; }
    public decimal PercentualePartTime { get; init; } = 100;
    public int GiorniSettimana { get; init; } = 5;
    /// <summary>Retribuzione lorda annua pattuita (già riproporzionata al part-time) e mensilità su cui è divisa.</summary>
    public required decimal RetribuzioneLordaAnnua { get; init; }
    public required int MensilitaContratto { get; init; }
    /// <summary>Il lavoratore destina il TFR al fondo pensione di categoria (e quindi versa anche i contributi al fondo).</summary>
    public bool TfrAlFondo { get; init; }
    /// <summary>Primo contributo dopo il 1995: i contributi si fermano al massimale annuo.</summary>
    public bool SoggettoMassimale { get; init; }
    public string? FondoPensione { get; init; }
    /// <summary>Esonero contributivo del dipendente, se ne ha uno.</summary>
    public EsoneroRapporto? Esonero { get; init; }

    public bool TempoDeterminato => Tipo == TipoContratto.TempoDeterminato;
    public decimal FattorePartTime => PercentualePartTime / 100m;
    public decimal OreGiornaliere => Ccnl.OreSettimanali * FattorePartTime / GiorniSettimana;

    /// <summary>Giorni di calendario del rapporto nell'intervallo (estremi inclusi).</summary>
    public int GiorniNelPeriodo(DateOnly dal, DateOnly al)
    {
        var inizio = DataInizio > dal ? DataInizio : dal;
        var fine = DataFine is { } f && f < al ? f : al;
        return fine < inizio ? 0 : fine.DayNumber - inizio.DayNumber + 1;
    }
}

/// <summary>Esonero contributivo nel periodo indicato (fine facoltativa: altrimenti la durata tipica dell'esonero).</summary>
public sealed record EsoneroRapporto(TipoEsonero Tipo, DateOnly Dal, DateOnly? Al = null)
{
    public DateOnly Fine(int anno)
    {
        var regola = Esoneri.Regola(Tipo, anno);
        var fine = Al ?? (regola.DurataMesi is { } m ? Dal.AddMonths(m).AddDays(-1) : DateOnly.MaxValue);
        return regola.FinoAl is { } limite && limite < fine ? limite : fine;
    }
}

/// <summary>Dati dell'azienda che incidono sul cedolino.</summary>
public sealed record DatiAzienda
{
    /// <summary>Dipendenti in forza (media): decide le aliquote INPS (CIGS, FIS) e il Fondo di Tesoreria (da 50).</summary>
    public int NumeroDipendenti { get; init; } = 1;
    /// <summary>Tasso INAIL della voce di tariffa, per mille.</summary>
    public decimal TassoInailPerMille { get; init; }
    /// <summary>Contrattazione aziendale o territoriale con premi: esclude l'elemento perequativo dei metalmeccanici.</summary>
    public bool ContrattazioneSecondoLivello { get; init; }
}

/// <summary>Addizionali IRPEF dell'anno precedente da trattenere nell'anno (rate da gennaio a novembre) e acconto comunale (da marzo).</summary>
public sealed record AddizionaliDaTrattenere(decimal Regionale, decimal ComunaleSaldo, decimal ComunaleAcconto)
{
    public static readonly AddizionaliDaTrattenere Nessuna = new(0, 0, 0);
}

/// <summary>Dati fiscali del dipendente.</summary>
public sealed record DatiFiscali
{
    public Regione? RegioneResidenza { get; init; }
    /// <summary>Regole dell'addizionale comunale del comune di domicilio fiscale al 1° gennaio (null = non calcolata).</summary>
    public RegolaComunale? Comune { get; init; }
    /// <summary>Il dipendente ha chiesto le detrazioni (dichiarazione al datore): senza, niente detrazioni né trattamento integrativo.</summary>
    public bool RichiedeDetrazioni { get; init; } = true;
    public IReadOnlyList<FamiliareFiscale> Familiari { get; init; } = [];
    /// <summary>Reddito annuo complessivo dichiarato o stimato dal consulente; se manca il motore lo stima dal contratto.</summary>
    public decimal? RedditoAnnuoPresunto { get; init; }
    public AddizionaliDaTrattenere Addizionali { get; init; } = AddizionaliDaTrattenere.Nessuna;
    /// <summary>Reddito di lavoro dipendente dell'anno precedente: decide se spettano le tassazioni agevolate (null = non noto).</summary>
    public decimal? RedditoLavoroAnnoPrecedente { get; init; }
    /// <summary>Il dipendente ha rinunciato per iscritto alle tassazioni agevolate: tutto a tassazione ordinaria.</summary>
    public bool RinunciaAgevolazioni { get; init; }
}

/// <summary>Voce ricorrente: trattenuta (cessione del quinto, sindacato…) o benefit (fringe benefit, auto aziendale) del mese.</summary>
public sealed record VoceRicorrente(TipoTrattenuta Tipo, string Descrizione, decimal Importo);

/// <summary>Variabili del mese: presenze comunicate dall'azienda e voci ricorrenti.</summary>
public sealed record VociVariabili
{
    public static readonly VociVariabili Nessuna = new();

    public decimal OreStraordinario { get; init; }
    public decimal OreStraordinarioFestivo { get; init; }
    public decimal OreNonRetribuite { get; init; }
    public decimal OreMalattia { get; init; }
    public int BuoniPasto { get; init; }
    public decimal ValoreBuonoPasto { get; init; }
    public bool BuoniPastoElettronici { get; init; } = true;
    public decimal Premi { get; init; }
    /// <summary>I premi sono premi di risultato previsti da un accordo aziendale o territoriale depositato (imposta sostitutiva).</summary>
    public bool PremiDiRisultato { get; init; }
    /// <summary>Maggiorazioni e indennità per lavoro notturno, festivo e a turni del mese, in euro.</summary>
    public decimal MaggiorazioniNotturneTurno { get; init; }
    public decimal Rimborsi { get; init; }
    public decimal Anticipi { get; init; }
    public IReadOnlyList<VoceRicorrente> Ricorrenti { get; init; } = [];
}

/// <summary>Tutto ciò che serve per calcolare un cedolino.</summary>
public sealed record RichiestaCedolino
{
    public required int Anno { get; init; }
    public required int Mese { get; init; }
    public TipoCedolino Tipo { get; init; } = TipoCedolino.Ordinario;
    public required DatiRapporto Rapporto { get; init; }
    public DatiAzienda Azienda { get; init; } = new();
    public DatiFiscali Fisco { get; init; } = new();
    public VociVariabili Voci { get; init; } = VociVariabili.Nessuna;
    public ProgressiviAnnui Progressivi { get; init; } = ProgressiviAnnui.Vuoti;
    /// <summary>Esegue il conguaglio fiscale annuo (dicembre o mese di cessazione).</summary>
    public bool Conguaglio { get; init; }

    public DateOnly PrimoGiorno => new(Anno, Mese, 1);
    public DateOnly UltimoGiorno => new(Anno, Mese, DateTime.DaysInMonth(Anno, Mese));
}
