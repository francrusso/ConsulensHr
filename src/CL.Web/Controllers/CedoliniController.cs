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

public sealed class CalcoloCedolinoForm
{
    public Guid? AziendaId { get; set; }
    public Guid? DipendenteId { get; set; }
    public int Anno { get; set; }
    public int Mese { get; set; }
    public Qualifica? Qualifica { get; set; }
    public decimal? ValoreBuonoPasto { get; set; }
    public bool BuoniCartacei { get; set; }
    public decimal? RedditoAnnuoPresunto { get; set; }
    public decimal? AddizionaleRegionale { get; set; }
    public decimal? AddizionaleComunale { get; set; }

    public static IEnumerable<SelectListItem> Qualifiche =>
        Enum.GetValues<Qualifica>().Select(q => new SelectListItem(q.ToString(), q.ToString()));
}

public sealed class CalcoloCedolinoViewModel
{
    public required CalcoloCedolinoForm Form { get; init; }
    public required List<SelectListItem> Aziende { get; init; }
    public required List<SelectListItem> Dipendenti { get; init; }
    public EsitoCalcolo? Esito { get; init; }
    public string? Errore { get; init; }
}

/// <summary>
/// Motore paghe: il consulente sceglie dipendente e mese e ottiene il cedolino calcolato dai dati del portale
/// (contratto, CCNL, presenze comunicate, familiari, residenza). Per ora i CCNL gestiti sono commercio e metalmeccanico.
/// </summary>
[Authorize(Policy = Policy.SoloConsulente)]
public sealed class CedoliniController(AppDbContext db, ServizioPaghe paghe, TimeProvider clock) : AppController
{
    public async Task<IActionResult> Index(CalcoloCedolinoForm form)
    {
        var oggi = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        if (form.Anno == 0) form.Anno = oggi.Year;
        if (form.Mese is < 1 or > 12) form.Mese = oggi.Month;

        if (form.DipendenteId is { } did && form.AziendaId is null)
            form.AziendaId = await db.Dipendenti.Where(d => d.Id == did).Select(d => (Guid?)d.AziendaId).FirstOrDefaultAsync();

        EsitoCalcolo? esito = null;
        string? errore = null;
        if (form.DipendenteId is { } id && await db.Dipendenti.AnyAsync(d => d.Id == id && d.AziendaId == form.AziendaId))
        {
            if (form.Anno is < 2025 or > 2030) errore = "Il motore ha i parametri normativi dal 2025.";
            else
                try
                {
                    esito = await paghe.CalcolaAsync(id, form.Anno, form.Mese, new OpzioniCalcolo
                    {
                        Qualifica = form.Qualifica,
                        ValoreBuonoPasto = form.ValoreBuonoPasto ?? 0,
                        BuoniPastoElettronici = !form.BuoniCartacei,
                        RedditoAnnuoPresunto = form.RedditoAnnuoPresunto,
                        AddizionaleRegionalePrecedente = form.AddizionaleRegionale,
                        AddizionaleComunalePrecedente = form.AddizionaleComunale,
                    });
                }
                catch (DomainException ex) { errore = ex.Message; }
        }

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

    public static string NomeTipo(TipoCedolino t) => t.Descrizione();
}
