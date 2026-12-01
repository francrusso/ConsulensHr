using CL.Domain.BustePaga;

namespace CL.Domain.Paghe;

/// <summary>Qualifica del lavoratore: decide aliquote INPS (es. malattia per gli operai dell'industria) e trattamenti del CCNL.</summary>
public enum Qualifica { Operaio, Impiegato, Quadro, Apprendista }

/// <summary>Come concorre una competenza agli imponibili.</summary>
public enum Imponibilita
{
    /// <summary>Imponibile ai fini contributivi e fiscali (retribuzione ordinaria, straordinari, premi).</summary>
    Piena,
    /// <summary>Solo fiscale: es. indennità di malattia anticipata per conto dell'INPS.</summary>
    SoloFiscale,
    /// <summary>Né contributi né IRPEF: rimborsi spese, somma del cuneo fiscale, buoni pasto entro soglia.</summary>
    Esente,
}

public enum SegnoVoce { Competenza, Trattenuta }

/// <summary>Riga del cedolino: codice, descrizione, quantità × base = importo.</summary>
public sealed record VoceCedolino(string Codice, string Descrizione, decimal Importo, SegnoVoce Segno, Imponibilita Imponibilita = Imponibilita.Piena)
{
    public decimal? Quantita { get; init; }
    /// <summary>"ore", "gg", "%" …</summary>
    public string? Unita { get; init; }
    public decimal? Base { get; init; }
}

/// <summary>Contributo a carico del datore di lavoro (costo aziendale, non entra nel netto).</summary>
public sealed record OnereDatore(string Descrizione, decimal Base, decimal Aliquota, decimal Importo);

/// <summary>Dettaglio del calcolo dell'IRPEF del mese (o del conguaglio).</summary>
public sealed record CalcoloFiscale
{
    public decimal Imponibile { get; init; }
    public decimal RedditoAnnuoPresunto { get; init; }
    public decimal ImpostaLorda { get; init; }
    public decimal DetrazioneLavoro { get; init; }
    public decimal DetrazioneConiuge { get; init; }
    public decimal DetrazioneFigli { get; init; }
    public decimal DetrazioneAltri { get; init; }
    /// <summary>Ulteriore detrazione del cuneo fiscale (redditi tra 20.000 e 40.000 €).</summary>
    public decimal DetrazioneCuneo { get; init; }
    public decimal Detrazioni => DetrazioneLavoro + DetrazioneConiuge + DetrazioneFigli + DetrazioneAltri + DetrazioneCuneo;
    public decimal ImpostaNetta => Math.Max(0, ImpostaLorda - Detrazioni);
    /// <summary>Detrazioni che non hanno trovato capienza nell'imposta.</summary>
    public decimal DetrazioniIncapienti => Math.Max(0, Detrazioni - ImpostaLorda);
}

/// <summary>Cedolino calcolato dal motore: voci, imponibili, imposte, costo azienda, progressivi e avvisi per il consulente.</summary>
public sealed class Cedolino
{
    public required int Anno { get; init; }
    public required int Mese { get; init; }
    public required TipoCedolino Tipo { get; init; }
    public required string Ccnl { get; init; }
    public required string Livello { get; init; }
    public required Qualifica Qualifica { get; init; }

    public List<VoceCedolino> Voci { get; } = [];
    public List<OnereDatore> OneriDatore { get; } = [];
    public List<string> Avvisi { get; } = [];

    /// <summary>Retribuzione mensile contrattuale (100% della mensilità, già riproporzionata al part-time).</summary>
    public decimal RetribuzioneMensile { get; set; }
    public decimal QuotaOraria { get; set; }
    public decimal QuotaGiornaliera { get; set; }
    public int ScattiMaturati { get; set; }
    public int GiorniRapporto { get; set; }

    public decimal ImponibileInps { get; set; }
    public decimal ContributiDipendente { get; set; }
    /// <summary>Contributi e oneri deducibili dal reddito (quote dipendente a fondi sanitari e pensione complementare).</summary>
    public decimal OneriDeducibili { get; set; }
    public CalcoloFiscale Fisco { get; set; } = new();
    /// <summary>Imponibile fiscale di questo cedolino (al conguaglio <see cref="Fisco"/> riporta invece quello dell'anno).</summary>
    public decimal ImponibileFiscaleMese { get; set; }
    public decimal Irpef { get; set; }
    /// <summary>Conguaglio IRPEF di fine anno o di cessazione: positivo = da trattenere, negativo = a rimborso.</summary>
    public decimal? ConguaglioIrpef { get; set; }
    public decimal AddizionaleRegionale { get; set; }
    /// <summary>Addizionali dovute sul reddito dell'anno (calcolate al conguaglio, si trattengono l'anno dopo).</summary>
    public decimal? AddizionaleRegionaleAnno { get; set; }
    public decimal? AddizionaleComunaleAnno { get; set; }
    public decimal AddizionaleComunale { get; set; }
    public decimal SommaCuneo { get; set; }
    public decimal TrattamentoIntegrativo { get; set; }
    /// <summary>Somme tassate con imposta sostitutiva (al netto dei contributi): fuori dall'imponibile IRPEF e dalle addizionali.</summary>
    public decimal ImponibileAgevolato { get; set; }
    public decimal ImpostaSostitutiva { get; set; }
    /// <summary>Compensi lordi del mese ammessi al 15% (notturni, festivi, turni) e al 1% (premi di risultato): servono ai tetti annui.</summary>
    public decimal NotturniFestiviAgevolati { get; set; }
    public decimal PremiAgevolati { get; set; }
    /// <summary>Contributi non dovuti per l'esonero (azienda o dipendente) in questo cedolino.</summary>
    public decimal Esonero { get; set; }

    public decimal QuotaTfr { get; set; }
    public decimal ContributoTfr { get; set; }
    public string DestinazioneTfr { get; set; } = "Azienda";
    public decimal Inail { get; set; }

    public decimal TotaleCompetenze => Voci.Where(v => v.Segno == SegnoVoce.Competenza).Sum(v => v.Importo);
    public decimal TotaleTrattenute => Voci.Where(v => v.Segno == SegnoVoce.Trattenuta).Sum(v => v.Importo);
    public decimal Netto => TotaleCompetenze - TotaleTrattenute;
    /// <summary>Lordo: competenze soggette a contributi o a IRPEF (esclusi rimborsi e somme esenti).</summary>
    public decimal Lordo => Voci.Where(v => v.Segno == SegnoVoce.Competenza && v.Imponibilita != Imponibilita.Esente).Sum(v => v.Importo);
    public decimal ContributiDatore => OneriDatore.Sum(o => o.Importo);
    /// <summary>Competenze pagate dall'azienda (escluse le somme fiscali anticipate per conto dell'Erario e i valori figurativi) più oneri, INAIL e TFR.</summary>
    public decimal CostoAzienda => Voci.Where(v => v.Segno == SegnoVoce.Competenza && v.Codice is not CodiciVoce.SommaCuneo
                                                   and not CodiciVoce.TrattamentoIntegrativo and not CodiciVoce.RimborsoIrpef
                                                   and not CodiciVoce.FringeBenefit and not CodiciVoce.BuoniPasto
                                                   and not CodiciVoce.EsoneroDipendente).Sum(v => v.Importo)
                                   + ContributiDatore + Inail + QuotaTfr - ContributoTfr;

    /// <summary>Progressivi dell'anno dopo questo cedolino (servono al mese successivo e al conguaglio).</summary>
    public ProgressiviAnnui Progressivi { get; set; } = ProgressiviAnnui.Vuoti;

    public IEnumerable<VoceCedolino> Competenze => Voci.Where(v => v.Segno == SegnoVoce.Competenza);
    public IEnumerable<VoceCedolino> Trattenute => Voci.Where(v => v.Segno == SegnoVoce.Trattenuta);
}

/// <summary>Codici delle voci prodotte dal motore (stabili: servono a riconoscerle nei progressivi e nei test).</summary>
public static class CodiciVoce
{
    public const string PagaBase = "0001";
    public const string Contingenza = "0002";
    public const string Edr = "0003";
    public const string Scatti = "0004";
    public const string Superminimo = "0005";
    public const string OreNonRetribuite = "0050";
    public const string AssenzaMalattia = "0060";
    public const string MalattiaInps = "0061";
    public const string MalattiaAzienda = "0062";
    public const string Straordinario = "0100";
    public const string StraordinarioFestivo = "0101";
    public const string MaggiorazioniNotturne = "0102";
    public const string Premi = "0200";
    public const string ElementoPerequativo = "0210";
    public const string Tredicesima = "0300";
    public const string Quattordicesima = "0301";
    public const string BuoniPasto = "0400";
    public const string FringeBenefit = "0410";
    public const string Rimborsi = "0500";
    public const string SommaCuneo = "0600";
    public const string TrattamentoIntegrativo = "0610";
    public const string RimborsoIrpef = "0620";
    public const string ContributiInps = "1000";
    public const string ContributoAggiuntivo = "1001";
    public const string EsoneroDipendente = "1005";
    public const string ContributiContrattuali = "1010";
    public const string FondoPensione = "1020";
    public const string Irpef = "2000";
    public const string ConguaglioIrpef = "2001";
    public const string AddizionaleRegionale = "2100";
    public const string SostitutivaRinnovi = "2200";
    public const string SostitutivaNotturniFestivi = "2201";
    public const string SostitutivaPremi = "2202";
    public const string AddizionaleComunaleSaldo = "2110";
    public const string AddizionaleComunaleAcconto = "2111";
    public const string Anticipi = "3000";
    public const string TrattenuteVarie = "3100";
    public const string RecuperoBenefit = "3200";
}

/// <summary>Somme progressive dell'anno, da gennaio al cedolino corrente.</summary>
public sealed record ProgressiviAnnui
{
    public static readonly ProgressiviAnnui Vuoti = new();

    public decimal ImponibileInps { get; init; }
    public decimal ContributiDipendente { get; init; }
    public decimal ContributoAggiuntivo { get; init; }
    public decimal ImponibileFiscale { get; init; }
    /// <summary>Imponibile delle sole mensilità ordinarie: serve a stimare il reddito annuo e la tassazione della tredicesima.</summary>
    public decimal ImponibileFiscaleOrdinario { get; init; }
    public int MesiOrdinari { get; init; }
    public decimal IrpefTrattenuta { get; init; }
    public decimal SommaCuneo { get; init; }
    public decimal TrattamentoIntegrativo { get; init; }
    public decimal FringeBenefit { get; init; }
    public int GiorniDetrazione { get; init; }
    public decimal Tfr { get; init; }
    public decimal OneriDeducibili { get; init; }
    public decimal AddizionaliTrattenute { get; init; }
    public decimal Netto { get; init; }
    public decimal Lordo { get; init; }
    public decimal ImpostaSostitutiva { get; init; }
    public decimal NotturniFestiviAgevolati { get; init; }
    public decimal PremiAgevolati { get; init; }
    /// <summary>Esonero già usato nel mese <see cref="MeseEsonero"/> (il tetto mensile vale anche per tredicesima e quattordicesima).</summary>
    public int MeseEsonero { get; init; }
    public decimal EsoneroNelMese { get; init; }
    public decimal Esonero { get; init; }
}
