using CL.Domain.BustePaga;
using CL.Domain.Dipendenti;
using CL.Domain.Paghe;
using CL.Domain.Paghe.Ccnl;
using CL.Domain.Paghe.Normativa;
using CL.Domain.Presenze;
using CL.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CL.Web.Infrastruttura;

/// <summary>Scelte del consulente che il portale non conosce (o che vuole forzare) per il calcolo.</summary>
public sealed record OpzioniCalcolo
{
    public Qualifica? Qualifica { get; init; }
    /// <summary>Valore facciale del buono pasto (0 = buoni non considerati).</summary>
    public decimal ValoreBuonoPasto { get; init; }
    public bool BuoniPastoElettronici { get; init; } = true;
    public decimal? RedditoAnnuoPresunto { get; init; }
    /// <summary>Addizionali dell'anno precedente da trattenere: se mancano le stima il motore simulando l'anno precedente.</summary>
    public decimal? AddizionaleRegionalePrecedente { get; init; }
    public decimal? AddizionaleComunalePrecedente { get; init; }
    /// <summary>Variabili del mese scritte (o corrette) dal consulente: se mancano si prendono dalla comunicazione presenze.</summary>
    public VariabiliMese? Variabili { get; init; }
    /// <summary>Reddito di lavoro dipendente dell'anno precedente per le tassazioni agevolate: se manca si stima rielaborando l'anno prima.</summary>
    public decimal? RedditoAnnoPrecedente { get; init; }
    public bool RinunciaAgevolazioni { get; init; }
    /// <summary>I premi dell'anno sono premi di risultato da accordo aziendale o territoriale depositato.</summary>
    public bool PremiDiRisultato { get; init; }
}

/// <summary>Le variabili del mese modificabili nella schermata del cedolino.</summary>
public sealed record VariabiliMese(decimal OreStraordinario, decimal OreStraordinarioFestivo, decimal OreNonRetribuite, decimal OreMalattia,
    int BuoniPasto, decimal Premi, decimal Rimborsi, decimal Anticipi, decimal MaggiorazioniNotturne = 0);

/// <summary>
/// Ferie o permessi in ore per la busta paga: residuo dell'anno prima (scheda della persona), maturato fino al mese
/// (spettanza del contratto in dodicesimi, mesi con almeno 15 giorni), goduto nel mese e nell'anno (comunicazioni presenze).
/// </summary>
public sealed record SaldoFeriePermessi(string Voce, decimal ResiduoPrecedente, decimal Maturato, decimal GodutoMese, decimal GodutoAnno)
{
    public decimal Residuo => ResiduoPrecedente + Maturato - GodutoAnno;
}

/// <summary>Dati anagrafici e di posizione stampati nell'intestazione del cedolino.</summary>
public sealed record IntestazioneCedolino
{
    public Guid AziendaId { get; init; }
    public Guid DipendenteId { get; init; }
    public bool LogoAzienda { get; init; }
    public string? SedeAzienda { get; init; }
    public string PartitaIva { get; init; } = "";
    public string? MatricolaInps { get; init; }
    public string? PatInail { get; init; }
    public DateOnly DataNascita { get; init; }
    public string? Iban { get; init; }
    public string? Mansione { get; init; }
    public string LivelloContratto { get; init; } = "";
    public string TipoContratto { get; init; } = "";
}

/// <summary>Esito del calcolo: i cedolini dell'anno fino al mese scelto e i dati usati, per mostrarli al consulente.</summary>
public sealed record EsitoCalcolo(
    string Dipendente, string Azienda, string? Matricola, string CodiceFiscale, DefinizioneCcnl Ccnl, DatiRapporto Rapporto,
    DatiAzienda DatiAzienda, DatiFiscali Fisco, IReadOnlyList<Cedolino> Anno, IReadOnlyList<string> Note)
{
    public required IntestazioneCedolino Intestazione { get; init; }
    /// <summary>Variabili usate per il mese scelto (dalla comunicazione o dal consulente): riempiono i campi della schermata.</summary>
    public required VariabiliMese Variabili { get; init; }
    public IReadOnlyList<SaldoFeriePermessi> FeriePermessi { get; init; } = [];
    public decimal AddizionaleRegionalePrecedente => Fisco.Addizionali.Regionale;
    public decimal AddizionaleComunalePrecedente => Fisco.Addizionali.ComunaleSaldo;

    public IEnumerable<Cedolino> DelMese(int mese) => Anno.Where(c => c.Mese == mese);
}

/// <summary>
/// Prepara i dati per il motore paghe dal database (contratto, profilo del dipendente, profilo dell'azienda, presenze
/// comunicate, trattenute e benefit) ed elabora l'anno fino al mese richiesto. Non salva nulla: è un calcolo di prova
/// che il consulente controlla prima di produrre il cedolino definitivo.
/// </summary>
public sealed class ServizioPaghe(AppDbContext db)
{
    public async Task<EsitoCalcolo> CalcolaAsync(Guid dipendenteId, int anno, int mese, OpzioniCalcolo opzioni)
    {
        var d = await db.Dipendenti.AsNoTracking().FirstOrDefaultAsync(x => x.Id == dipendenteId)
                ?? throw new CL.Domain.Common.DomainException("Dipendente non trovato.");
        var azienda = await db.Aziende.AsNoTracking().FirstAsync(a => a.Id == d.AziendaId);
        var profiloAzienda = await db.ProfiliAzienda.AsNoTracking().FirstOrDefaultAsync(p => p.AziendaId == d.AziendaId);
        var profilo = await db.ProfiliDipendente.AsNoTracking().FirstOrDefaultAsync(p => p.DipendenteId == d.Id);
        var note = new List<string>();

        var fineMese = new DateOnly(anno, mese, DateTime.DaysInMonth(anno, mese));
        var inizioMese = new DateOnly(anno, mese, 1);
        // Il contratto subordinato in corso nel mese (l'ultimo iniziato, se ce ne sono due).
        var contratto = d.Contratti.Where(c => c.Tipo.IsSubordinato() && c.DataInizio <= fineMese && (c.DataFine is null || c.DataFine >= inizioMese))
                            .MaxBy(c => c.DataInizio)
                        ?? throw new CL.Domain.Common.DomainException($"{d.NomeCompleto} non ha un contratto di lavoro dipendente in corso nel mese.");
        var ccnl = CatalogoCcnl.Riconosci(contratto.Ccnl)
                   ?? throw new CL.Domain.Common.DomainException($"Il CCNL \"{contratto.Ccnl}\" non è ancora gestito dal motore paghe (per ora: {string.Join(", ", CatalogoCcnl.Tutti.Select(c => c.Nome))}).");
        var livello = ccnl.NormalizzaLivello(contratto.Livello)
                      ?? throw new CL.Domain.Common.DomainException($"Il livello \"{contratto.Livello}\" non esiste nel CCNL {ccnl.Nome} (livelli: {string.Join(", ", ccnl.Livelli)}).");
        var qualifica = opzioni.Qualifica ?? (contratto.Tipo == TipoContratto.Apprendistato ? Qualifica.Apprendista : ccnl.QualificaPredefinita(livello));
        if (contratto.Tipo == TipoContratto.Apprendistato)
            note.Add("Apprendistato: il livello del contratto deve essere già quello di inquadramento del periodo (sottoinquadramento o percentuale del CCNL).");
        if (contratto.OreSettimanaliFullTime != ccnl.OreSettimanali)
            note.Add($"Orario full-time del contratto ({contratto.OreSettimanaliFullTime:0.##} h) diverso da quello del CCNL ({ccnl.OreSettimanali:0.##} h): il calcolo usa il divisore del CCNL.");

        // Anzianità: dall'inizio del primo contratto subordinato senza interruzioni con la stessa azienda.
        var inizioAnzianita = contratto.DataInizio;
        foreach (var c in d.Contratti.Where(c => c.Tipo.IsSubordinato()).OrderByDescending(c => c.DataInizio))
            if (c.DataFine is { } f && f.AddDays(1) >= inizioAnzianita && c.DataInizio < inizioAnzianita) inizioAnzianita = c.DataInizio;

        var rapporto = new DatiRapporto
        {
            Ccnl = ccnl, Livello = livello, Qualifica = qualifica, Tipo = contratto.Tipo,
            DataInizio = contratto.DataInizio, DataFine = contratto.DataFine, InizioAnzianita = inizioAnzianita,
            PercentualePartTime = contratto.PercentualePartTime, GiorniSettimana = contratto.GiorniLavorativiSettimana,
            RetribuzioneLordaAnnua = contratto.RetribuzioneLordaAnnua, MensilitaContratto = contratto.MensilitaAnnue,
            TfrAlFondo = profilo?.Tfr == DestinazioneTfr.FondoPensione, FondoPensione = profilo?.FondoPensione,
            SoggettoMassimale = d.SoggettoMassimale,
            Esonero = d.Esonero is { } es && d.EsoneroDal is { } esDal ? new EsoneroRapporto(es, esDal, d.EsoneroAl) : null,
        };

        var dipendenti = await db.Contratti.AsNoTracking()
            .Where(c => db.Dipendenti.Any(x => x.Id == c.DipendenteId && x.AziendaId == d.AziendaId)
                        && c.DataInizio <= fineMese && (c.DataFine == null || c.DataFine >= inizioMese))
            .Select(c => new { c.DipendenteId, c.Tipo }).ToListAsync();
        var numero = Math.Max(1, dipendenti.Where(x => x.Tipo.IsSubordinato()).Select(x => x.DipendenteId).Distinct().Count());
        var tasso = profiloAzienda?.VociInail.FirstOrDefault()?.Tasso ?? 0;
        if (profiloAzienda?.VociInail.Count > 1) note.Add($"L'azienda ha più voci INAIL: il costo usa la prima ({profiloAzienda.VociInail.First().Voce}, {tasso:0.##}‰).");
        var datiAzienda = new DatiAzienda
        {
            NumeroDipendenti = numero, TassoInailPerMille = tasso,
            ContrattazioneSecondoLivello = !string.IsNullOrWhiteSpace(profiloAzienda?.ContrattiIntegrativi),
        };
        note.Add($"Dimensione aziendale: {numero} dipendenti in forza nel mese (decide CIGS, FIS e Fondo di Tesoreria).");

        // Domicilio fiscale: residenza dal profilo del dipendente, altrimenti quella in anagrafica.
        var provincia = profilo?.ResidenzaProvincia ?? d.Provincia;
        var comune = profilo?.ResidenzaComune ?? d.Comune;
        var regione = Regioni.DaProvincia(provincia);
        if (regione is null) note.Add("Residenza del dipendente non indicata: addizionali regionale e comunale non calcolate.");
        var familiari = profilo?.Familiari.Select(f => new FamiliareFiscale(f.Relazione, f.DataNascita, f.PercentualeCarico, f.Disabile)).ToList() ?? [];
        if (profilo?.RichiedeDetrazioni is null) note.Add("Il dipendente non ha ancora compilato la richiesta di detrazioni: il calcolo le applica (lavoro dipendente, senza familiari).");

        decimal? redditoPrec = opzioni.RedditoAnnoPrecedente;
        DatiFiscali Fisco(int a, AddizionaliDaTrattenere add) => new()
        {
            RegioneResidenza = regione,
            Comune = AddizionaliComunali.Trova(comune, provincia, a),
            RichiedeDetrazioni = profilo?.RichiedeDetrazioni ?? true,
            Familiari = profilo?.RichiedeDetrazioni == false ? [] : familiari,
            RedditoAnnuoPresunto = a == anno ? opzioni.RedditoAnnuoPresunto : null,
            Addizionali = add,
            RedditoLavoroAnnoPrecedente = a == anno ? redditoPrec : null,
            RinunciaAgevolazioni = opzioni.RinunciaAgevolazioni,
        };

        // Variabili del mese dalle comunicazioni presenze e dalle trattenute/benefit attivi.
        var comunicazioni = await db.ComunicazioniPresenze.AsNoTracking()
            .Where(c => c.AziendaId == d.AziendaId && (c.Anno == anno || c.Anno == anno - 1)).ToListAsync();
        var ricorrenti = await db.TrattenuteBenefit.AsNoTracking().Where(t => t.DipendenteId == d.Id).ToListAsync();
        // Per il mese scelto valgono le variabili scritte dal consulente; per gli altri mesi quelle comunicate dall'azienda.
        VariabiliMese Variabili(int a, int m)
        {
            if (a == anno && m == mese && opzioni.Variabili is { } scritte) return scritte;
            var riga = comunicazioni.FirstOrDefault(c => c.Anno == a && c.Mese == m)?.Righe.FirstOrDefault(r => r.DipendenteId == d.Id);
            return new VariabiliMese(riga?.OreStraordinario ?? 0, riga?.OreStraordinarioFestivo ?? 0, riga?.OreNonRetribuite ?? 0,
                riga?.OreMalattia ?? 0, riga?.BuoniPasto ?? 0, riga?.Premi ?? 0, riga?.Rimborsi ?? 0, riga?.Anticipi ?? 0);
        }
        VociVariabili Voci(int a, int m)
        {
            var meta = new DateOnly(a, m, 15);
            var v = Variabili(a, m);
            return new VociVariabili
            {
                OreStraordinario = v.OreStraordinario, OreStraordinarioFestivo = v.OreStraordinarioFestivo,
                OreNonRetribuite = v.OreNonRetribuite, OreMalattia = v.OreMalattia,
                BuoniPasto = v.BuoniPasto, ValoreBuonoPasto = opzioni.ValoreBuonoPasto, BuoniPastoElettronici = opzioni.BuoniPastoElettronici,
                Premi = v.Premi, PremiDiRisultato = opzioni.PremiDiRisultato, MaggiorazioniNotturneTurno = v.MaggiorazioniNotturne,
                Rimborsi = v.Rimborsi, Anticipi = v.Anticipi,
                Ricorrenti = ricorrenti.Where(t => t.AttivaIl(meta) && t.ImportoMensile > 0)
                    .Select(t => new VoceRicorrente(t.Tipo, t.Titolo, t.ImportoMensile!.Value)).ToList(),
            };
        }
        // Ferie e permessi per la busta: maturato in dodicesimi, goduto dalle comunicazioni presenze dell'anno.
        var iniziali = await db.SaldiIniziali.AsNoTracking().Where(x => x.DipendenteId == d.Id && x.Anno == anno).ToListAsync();
        var mesiMaturati = MotorePaghe.MesiConAlmeno15Giorni(rapporto, new DateOnly(anno, 1, 1), fineMese);
        var righeAnno = comunicazioni.Where(c => c.Anno == anno && c.Mese <= mese)
            .Select(c => (c.Mese, Riga: c.Righe.FirstOrDefault(r => r.DipendenteId == d.Id))).Where(x => x.Riga is not null).ToList();
        SaldoFeriePermessi Saldo(CL.Domain.Assenze.TipoAssenza tipo, string voce, Func<RigaPresenze, decimal> ore) => new(voce,
            iniziali.FirstOrDefault(x => x.Tipo == tipo)?.Ore ?? 0,
            Math.Round(contratto.SpettanzaAnnua(tipo) * mesiMaturati / 12m, 2),
            righeAnno.Where(x => x.Mese == mese).Sum(x => ore(x.Riga!)),
            righeAnno.Sum(x => ore(x.Riga!)));
        var feriePermessi = new[] { Saldo(CL.Domain.Assenze.TipoAssenza.Ferie, "Ferie", r => r.OreFerie), Saldo(CL.Domain.Assenze.TipoAssenza.Rol, "Permessi ROL", r => r.OreRol) };

        var com0 = comunicazioni.FirstOrDefault(c => c.Anno == anno && c.Mese == mese);
        if (opzioni.Variabili is not null) note.Add("Variabili del mese corrette nella schermata: il calcolo usa quelle, non la comunicazione presenze.");
        else if (com0 is null) note.Add("L'azienda non ha comunicato le presenze del mese: il cedolino è senza variabili.");
        else if (com0.Stato == StatoComunicazione.Bozza) note.Add("Comunicazione presenze del mese ancora in bozza: le ore di assenza saranno fotografate all'invio.");

        // Addizionali dell'anno precedente: indicate dal consulente o stimate rielaborando l'anno prima.
        var add = AddizionaliDaTrattenere.Nessuna;
        var regPrec = opzioni.AddizionaleRegionalePrecedente;
        var comPrec = opzioni.AddizionaleComunalePrecedente;
        if ((regPrec is null || comPrec is null || redditoPrec is null) && rapporto.GiorniNelPeriodo(new(anno - 1, 1, 1), new(anno - 1, 12, 31)) > 0)
        {
            var precedente = ElaborazioneAnnua.Elabora(anno - 1, 12, rapporto, datiAzienda, Fisco(anno - 1, AddizionaliDaTrattenere.Nessuna), m => Voci(anno - 1, m));
            var ultimo = precedente.LastOrDefault(c => c.ConguaglioIrpef is not null);
            if (ultimo is not null && (ultimo.Anno == anno - 1 && ultimo.Mese == 12))
            {
                if (redditoPrec is null)
                {
                    redditoPrec = ultimo.Fisco.Imponibile;
                    note.Add($"Reddito di lavoro dipendente {anno - 1} stimato dall'anno precedente: {redditoPrec:N2} € (decide le tassazioni agevolate). Se ha avuto altri redditi da lavoro, indicalo a mano.");
                }
                regPrec ??= ultimo.AddizionaleRegionaleAnno ?? 0;
                comPrec ??= ultimo.AddizionaleComunaleAnno ?? 0;
                note.Add($"Addizionali {anno - 1} stimate rielaborando l'anno precedente con i dati del portale: regionale {regPrec:N2} €, comunale {comPrec:N2} €. Se il conguaglio reale è diverso, indicale a mano.");
            }
        }
        // Acconto comunale: 30% dell'addizionale calcolata sul reddito dell'anno prima, con le regole dell'anno corrente.
        var accontoComunale = comPrec is > 0 ? Math.Round(comPrec.Value * 0.30m, 2) : 0;
        add = new AddizionaliDaTrattenere(regPrec ?? 0, comPrec ?? 0, accontoComunale);

        var fisco = Fisco(anno, add);
        if (fisco.Comune is { DaVerificare: true } rc) note.Add($"Il comune di {rc.Comune} ha esenzioni o regole particolari nella delibera: verificare l'addizionale comunale.");
        if (regione is { } reg && AddizionaliRegionali.RegolaDi(reg, anno).Nota is { } nr) note.Add($"Addizionale regionale {reg.Nome()}: {nr}");

        var cedolini = ElaborazioneAnnua.Elabora(anno, mese, rapporto, datiAzienda, fisco, m => Voci(anno, m));
        return new EsitoCalcolo(d.NomeCompleto, azienda.RagioneSociale, d.Matricola, d.CodiceFiscale.Valore, ccnl, rapporto, datiAzienda, fisco, cedolini, note)
        {
            Variabili = Variabili(anno, mese),
            FeriePermessi = feriePermessi,
            Intestazione = new IntestazioneCedolino
            {
                AziendaId = azienda.Id, DipendenteId = d.Id, LogoAzienda = azienda.LogoChiave is not null, SedeAzienda = azienda.SedeCompleta,
                PartitaIva = azienda.PartitaIva.Valore, MatricolaInps = profiloAzienda?.MatricolaInps, PatInail = profiloAzienda?.InailPat,
                DataNascita = d.DataNascita, Iban = profilo?.Iban?.Valore ?? d.Iban?.Valore, Mansione = contratto.Mansione,
                LivelloContratto = contratto.Livello, TipoContratto = contratto.Tipo.Descrizione(),
            },
        };
    }
}
