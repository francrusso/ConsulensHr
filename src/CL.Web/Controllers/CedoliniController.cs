using CL.Domain.BustePaga;
using CL.Domain.Common;
using CL.Domain.Dipendenti;
using CL.Domain.Paghe;
using CL.Domain.Paghe.Ccnl;
using CL.Infrastructure.Persistence;
using CL.Web.Infrastruttura;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace CL.Web.Controllers;

/// <summary>
/// Tutti i campi della schermata del cedolino: la pagina, l'anteprima e il PDF leggono gli stessi parametri,
/// così l'anteprima si aggiorna ricaricandola con i valori del modulo.
/// </summary>
public sealed class CalcoloCedolinoForm
{
    public Guid? AziendaId { get; set; }
    public Guid? DipendenteId { get; set; }
    public int Anno { get; set; }
    public int Mese { get; set; }
    /// <summary>Quale cedolino del mese mostrare (ordinario, tredicesima, quattordicesima).</summary>
    public TipoCedolino Tipo { get; set; } = TipoCedolino.Ordinario;
    public Qualifica? Qualifica { get; set; }
    public decimal? ValoreBuonoPasto { get; set; }
    public bool BuoniCartacei { get; set; }
    public decimal? RedditoAnnuoPresunto { get; set; }
    public decimal? AddizionaleRegionale { get; set; }
    public decimal? AddizionaleComunale { get; set; }
    public decimal? RedditoAnnoPrecedente { get; set; }
    public bool RinunciaAgevolazioni { get; set; }
    public bool PremiDiRisultato { get; set; }

    /// <summary>Il consulente ha toccato le variabili del mese: vincono su quelle comunicate dall'azienda.</summary>
    public bool VariabiliModificate { get; set; }
    public decimal? OreStraordinario { get; set; }
    public decimal? OreStraordinarioFestivo { get; set; }
    public decimal? OreNonRetribuite { get; set; }
    public decimal? OreMalattia { get; set; }
    public int? BuoniPasto { get; set; }
    public decimal? Premi { get; set; }
    public decimal? Rimborsi { get; set; }
    public decimal? Anticipi { get; set; }
    public decimal? MaggiorazioniNotturne { get; set; }

    public static IEnumerable<SelectListItem> Qualifiche =>
        Enum.GetValues<Qualifica>().Select(q => new SelectListItem(q.ToString(), q.ToString()));

    public OpzioniCalcolo Opzioni() => new()
    {
        Qualifica = Qualifica,
        ValoreBuonoPasto = ValoreBuonoPasto ?? 0,
        BuoniPastoElettronici = !BuoniCartacei,
        RedditoAnnuoPresunto = RedditoAnnuoPresunto,
        AddizionaleRegionalePrecedente = AddizionaleRegionale,
        AddizionaleComunalePrecedente = AddizionaleComunale,
        RedditoAnnoPrecedente = RedditoAnnoPrecedente,
        RinunciaAgevolazioni = RinunciaAgevolazioni,
        PremiDiRisultato = PremiDiRisultato,
        Variabili = VariabiliModificate
            ? new VariabiliMese(OreStraordinario ?? 0, OreStraordinarioFestivo ?? 0, OreNonRetribuite ?? 0, OreMalattia ?? 0,
                BuoniPasto ?? 0, Premi ?? 0, Rimborsi ?? 0, Anticipi ?? 0, MaggiorazioniNotturne ?? 0)
            : null,
    };

    /// <summary>Riempie i campi lasciati vuoti con i valori usati dal calcolo (comunicazione presenze, stime delle addizionali).</summary>
    public void CompletaDa(EsitoCalcolo e)
    {
        var v = e.Variabili;
        OreStraordinario ??= v.OreStraordinario; OreStraordinarioFestivo ??= v.OreStraordinarioFestivo;
        OreNonRetribuite ??= v.OreNonRetribuite; OreMalattia ??= v.OreMalattia; BuoniPasto ??= v.BuoniPasto;
        Premi ??= v.Premi; Rimborsi ??= v.Rimborsi; Anticipi ??= v.Anticipi; MaggiorazioniNotturne ??= v.MaggiorazioniNotturne;
        RedditoAnnoPrecedente ??= e.Fisco.RedditoLavoroAnnoPrecedente;
        AddizionaleRegionale ??= e.AddizionaleRegionalePrecedente;
        AddizionaleComunale ??= e.AddizionaleComunalePrecedente;
        Qualifica ??= e.Rapporto.Qualifica;
    }
}

public sealed class CalcoloCedolinoViewModel
{
    public required CalcoloCedolinoForm Form { get; init; }
    public required List<SelectListItem> Aziende { get; init; }
    public required List<SelectListItem> Dipendenti { get; init; }
    public EsitoCalcolo? Esito { get; init; }
    public string? Errore { get; init; }

    /// <summary>Il cedolino scelto del mese (di solito l'ordinario).</summary>
    public Cedolino? Cedolino => Esito?.DelMese(Form.Mese).FirstOrDefault(c => c.Tipo == Form.Tipo) ?? Esito?.DelMese(Form.Mese).LastOrDefault();
}

/// <summary>
/// Motore paghe: schermata di emissione del cedolino con i campi a sinistra (dipendente, periodo, inquadramento, variabili
/// del mese, addizionali) e l'anteprima del documento a destra, aggiornata mentre si compila. Calcolo di prova: non salva.
/// </summary>
[Authorize(Policy = Policy.SoloConsulente)]
public sealed class CedoliniController(AppDbContext db, ServizioPaghe paghe, ServizioBustePaga buste,
    CL.Infrastructure.Archivio.IArchivioDocumenti archivio, IWebHostEnvironment ambiente, TimeProvider clock) : AppController
{
    public async Task<IActionResult> Index(CalcoloCedolinoForm form)
    {
        var (esito, errore) = await Calcola(form);
        var aziende = await db.Aziende.AsNoTracking().Where(a => a.Attiva || a.Id == form.AziendaId).OrderBy(a => a.RagioneSociale)
            .Select(a => new SelectListItem(a.RagioneSociale, a.Id.ToString(), a.Id == form.AziendaId)).ToListAsync();
        var dipendenti = form.AziendaId is { } az
            ? (await db.Dipendenti.AsNoTracking().Where(d => d.AziendaId == az).OrderBy(d => d.Cognome).ThenBy(d => d.Nome).ToListAsync())
                .Where(d => d.Contratti.Any(c => c.Tipo.IsSubordinato()))
                .Select(d => new SelectListItem(d.NomeCompleto + (d.Contratti.Any(c => CatalogoCcnl.Riconosci(c.Ccnl) is not null) ? "" : " (CCNL non gestito)"),
                    d.Id.ToString(), d.Id == form.DipendenteId)).ToList()
            : [];
        return View(new CalcoloCedolinoViewModel { Form = form, Aziende = aziende, Dipendenti = dipendenti, Esito = esito, Errore = errore });
    }

    /// <summary>Il documento del cedolino (foglio A4) per l'anteprima e per il PDF: stessa pagina, si stampa o si salva in PDF.</summary>
    public async Task<IActionResult> Anteprima(CalcoloCedolinoForm form)
    {
        var (esito, errore) = await Calcola(form);
        return View(new CalcoloCedolinoViewModel { Form = form, Aziende = [], Dipendenti = [], Esito = esito, Errore = errore });
    }

    /// <summary>Il PDF del cedolino scelto, con lo stesso disegno dell'anteprima.</summary>
    public async Task<IActionResult> Pdf(CalcoloCedolinoForm form)
    {
        var (esito, errore) = await Calcola(form);
        var c = new CalcoloCedolinoViewModel { Form = form, Aziende = [], Dipendenti = [], Esito = esito }.Cedolino;
        if (esito is null || c is null) return BadRequest(errore ?? "Scegli azienda, dipendente e mese.");
        return File(await GeneraPdf(esito, c), "application/pdf", NomeFile(esito, c));
    }

    /// <summary>
    /// Salva il PDF tra le buste paga del dipendente, come bozza o pubblicato (con l'avviso al dipendente), usando lo stesso
    /// caricamento delle buste paga. Un cedolino dello stesso mese e tipo già presente blocca: va eliminato o ritirato prima.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Salva(CalcoloCedolinoForm form, bool pubblica)
    {
        var (esito, errore) = await Calcola(form);
        var c = new CalcoloCedolinoViewModel { Form = form, Aziende = [], Dipendenti = [], Esito = esito }.Cedolino;
        if (esito is null || c is null) { Errore(errore ?? "Scegli azienda, dipendente e mese."); return RedirectToAction(nameof(Index), Parametri(form)); }
        var h = esito.Intestazione;
        if (await db.BustePaga.AnyAsync(b => b.DipendenteId == h.DipendenteId && b.Anno == c.Anno && b.Mese == c.Mese && b.Tipo == c.Tipo))
        {
            Errore($"Esiste già una busta paga {c.Tipo.Descrizione().ToLower()} di {ServizioBustePaga.NomeMese(c.Mese).ToLower()} {c.Anno} per {esito.Dipendente}: eliminalo dalle buste paga prima di salvarne un altro.");
            return RedirectToAction(nameof(Index), Parametri(form));
        }
        var pdf = await GeneraPdf(esito, c);
        var file = new FileCaricato(NomeFile(esito, c), () => new MemoryStream(pdf), pdf.Length);
        var esitoCaricamento = await buste.CaricaAsync(h.AziendaId, c.Anno, c.Mese, c.Tipo, [file], pubblica, h.DipendenteId, c.Netto, c.Lordo);
        if (esitoCaricamento.Caricati.Count == 0)
            Errore("Busta paga non salvata: " + string.Join("; ", esitoCaricamento.Scartati.Select(x => x.Motivo)));
        else
            Conferma(pubblica ? $"Busta paga pubblicata: {esito.Dipendente} la trova tra le sue buste paga e riceve un avviso."
                              : "Busta paga salvata come bozza: pubblicala dall'elenco delle buste paga quando è pronta.");
        return RedirectToAction(nameof(Index), Parametri(form));
    }

    private async Task<byte[]> GeneraPdf(EsitoCalcolo e, Cedolino c)
    {
        PdfCedolino.Prepara(Path.Combine(ambiente.WebRootPath, "assets", "fonts", "Quasimoda"));
        byte[]? logo = null;
        var chiave = await db.Aziende.Where(a => a.Id == e.Intestazione.AziendaId).Select(a => a.LogoChiave).FirstOrDefaultAsync();
        if (chiave is not null && await archivio.ApriAsync(chiave) is { } s)
            await using (s) { using var ms = new MemoryStream(); await s.CopyToAsync(ms); logo = ms.ToArray(); }
        return PdfCedolino.Genera(e, c, logo, clock.GetLocalNow().DateTime);
    }

    /// <summary>Es. "cedolino-2026-11-RSSMRA85T10A562S.pdf": il codice fiscale nel nome abbina il file al dipendente.</summary>
    private static string NomeFile(EsitoCalcolo e, Cedolino c) =>
        $"busta-paga-{c.Anno}-{c.Mese:00}{(c.Tipo == TipoCedolino.Ordinario ? "" : "-" + c.Tipo.ToString().ToLowerInvariant())}-{e.CodiceFiscale}.pdf";

    /// <summary>Dopo il salvataggio si torna alla stessa schermata con gli stessi valori.</summary>
    private static Dictionary<string, string> Parametri(CalcoloCedolinoForm f)
    {
        var d = new Dictionary<string, string>();
        void S(string k, object? v) { if (v is not null && v.ToString() is { Length: > 0 } t) d[k] = t; }
        S("AziendaId", f.AziendaId); S("DipendenteId", f.DipendenteId); S("Anno", f.Anno); S("Mese", f.Mese); S("Tipo", f.Tipo);
        S("Qualifica", f.Qualifica); S("ValoreBuonoPasto", f.ValoreBuonoPasto); S("RedditoAnnuoPresunto", f.RedditoAnnuoPresunto);
        S("AddizionaleRegionale", f.AddizionaleRegionale); S("AddizionaleComunale", f.AddizionaleComunale);
        if (f.BuoniCartacei) d["BuoniCartacei"] = "true";
        if (f.VariabiliModificate)
        {
            d["VariabiliModificate"] = "true";
            S("OreStraordinario", f.OreStraordinario); S("OreStraordinarioFestivo", f.OreStraordinarioFestivo); S("OreNonRetribuite", f.OreNonRetribuite);
            S("OreMalattia", f.OreMalattia); S("BuoniPasto", f.BuoniPasto); S("Premi", f.Premi); S("Rimborsi", f.Rimborsi); S("Anticipi", f.Anticipi);
        }
        return d;
    }

    private async Task<(EsitoCalcolo? Esito, string? Errore)> Calcola(CalcoloCedolinoForm form)
    {
        var oggi = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        if (form.Anno == 0) form.Anno = oggi.Year;
        if (form.Mese is < 1 or > 12) form.Mese = oggi.Month;
        if (form.DipendenteId is { } did && form.AziendaId is null)
            form.AziendaId = await db.Dipendenti.Where(d => d.Id == did).Select(d => (Guid?)d.AziendaId).FirstOrDefaultAsync();
        if (form.DipendenteId is not { } id || !await db.Dipendenti.AnyAsync(d => d.Id == id && d.AziendaId == form.AziendaId)) return (null, null);
        if (form.Anno is < 2025 or > 2030) return (null, "Il motore ha i parametri normativi dal 2025.");
        try
        {
            var esito = await paghe.CalcolaAsync(id, form.Anno, form.Mese, form.Opzioni());
            form.CompletaDa(esito);
            return (esito, null);
        }
        catch (DomainException ex) { return (null, ex.Message); }
    }
}
