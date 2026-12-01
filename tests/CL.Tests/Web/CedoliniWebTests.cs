using System.Net;
using CL.Domain.Aziende;
using CL.Domain.Dipendenti;
using CL.Domain.ValueObjects;
using CL.Infrastructure.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CL.Tests.Web;

public sealed class CedoliniWebTests : IDisposable
{
    private readonly AppFactory _app = new();
    public void Dispose() => _app.Dispose();

    private async Task<(Guid Azienda, Guid Rossi, Guid Bianchi)> Dati() => await _app.ConDb(async db =>
    {
        var acme = new Azienda("Acme S.r.l.", PartitaIva.Parse("01234567897"));
        var rossi = new Dipendente(acme.Id, "Mario", "Rossi", CodiceFiscale.Parse("RSSMRA85T10A562S"), new DateOnly(1985, 12, 10));
        rossi.Assumi(TipoContratto.TempoIndeterminato, "Commercio – Terziario Confcommercio", "4", new DateOnly(2020, 1, 1), null, 25_550.98m, mensilitaAnnue: 14);
        rossi.ImpostaResidenza(new Indirizzo("Via Roma 1", "20121", "Milano", "MI"));
        var bianchi = new Dipendente(acme.Id, "Anna", "Bianchi", CodiceFiscale.Parse("VRDLGU90A01H501S"), new DateOnly(1990, 1, 1));
        bianchi.Assumi(TipoContratto.TempoIndeterminato, "Edilizia industria", "3", new DateOnly(2024, 1, 1), null, 30_000m);
        db.AddRange(acme, rossi, bianchi);
        await db.SaveChangesAsync();
        return (acme.Id, rossi.Id, bianchi.Id);
    });

    private async Task<HttpClient> Consulente()
    {
        await _app.CreaUtente("consulente@studio.it", Ruoli.Consulente);
        var c = _app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = true });
        await c.Accedi("consulente@studio.it");
        return c;
    }

    [Fact]
    public async Task Il_consulente_calcola_il_cedolino_dal_contratto()
    {
        var (az, rossi, _) = await Dati();
        var c = await Consulente();
        var q = $"AziendaId={az}&DipendenteId={rossi}&Anno=2026&Mese=9";

        // Schermata: campi a sinistra compilati dal portale, anteprima a destra.
        var pagina = WebUtility.HtmlDecode(await c.GetStringAsync($"/Cedolini?{q}"));
        Assert.Empty(_app.ErroriServer);
        Assert.Contains("Variabili di settembre", pagina);
        Assert.Contains("id=\"cornice\"", pagina);
        Assert.Matches("name=\"AddizionaleRegionale\"[^>]*value=\"[1-9]", pagina); // stimata rielaborando il 2025

        // Documento A4 dell'anteprima (e del PDF).
        var doc = WebUtility.HtmlDecode(await c.GetStringAsync($"/Cedolini/Anteprima?{q}"));
        Assert.Contains("Busta paga", doc);
        Assert.Contains("Settembre 2026", doc);
        Assert.Contains("H011", doc);
        // Con 2 dipendenti il FIS è allo 0,50% (dipendente 0,17%): contributi 9,36% su 1.825 €.
        Assert.Contains("170,82", doc);
        Assert.Contains("Addizionale regionale (anno precedente)", doc);
        Assert.Contains("Netto in busta", doc);
        Assert.Contains("Ferie e permessi (ore)", doc);
        Assert.Contains("Goduto nel mese", doc);
    }

    [Fact]
    public async Task Le_variabili_corrette_a_mano_cambiano_l_anteprima()
    {
        var (az, rossi, _) = await Dati();
        var c = await Consulente();
        var q = $"AziendaId={az}&DipendenteId={rossi}&Anno=2026&Mese=9";
        Assert.DoesNotContain("Lavoro straordinario", WebUtility.HtmlDecode(await c.GetStringAsync($"/Cedolini/Anteprima?{q}")));

        var con = $"{q}&VariabiliModificate=true&OreStraordinario=10&Premi=100";
        var doc = WebUtility.HtmlDecode(await c.GetStringAsync($"/Cedolini/Anteprima?{con}"));
        Assert.Contains("Lavoro straordinario +15%", doc);
        Assert.Contains("Premi e gratifiche", doc);
    }

    [Fact]
    public async Task Il_pdf_si_scarica_e_si_salva_tra_le_buste_paga()
    {
        var (az, rossi, _) = await Dati();
        var c = await Consulente();
        var q = $"AziendaId={az}&DipendenteId={rossi}&Anno=2026&Mese=9";

        var pdf = await c.GetAsync($"/Cedolini/Pdf?{q}");
        Assert.Equal("application/pdf", pdf.Content.Headers.ContentType!.MediaType);
        var byte0 = await pdf.Content.ReadAsByteArrayAsync();
        Assert.True(byte0.AsSpan().StartsWith("%PDF-"u8));
        Assert.Contains("busta-paga-2026-09-RSSMRA85T10A562S", pdf.Content.Headers.ContentDisposition!.FileName); // abbinato al dipendente dal nome

        Dictionary<string, string> Campi() => new()
        {
            ["AziendaId"] = az.ToString(), ["DipendenteId"] = rossi.ToString(), ["Anno"] = "2026", ["Mese"] = "9", ["Tipo"] = "Ordinario",
            ["VariabiliModificate"] = "true", ["OreStraordinario"] = "5",
        };
        var html = WebUtility.HtmlDecode(await (await c.InviaForm($"/Cedolini?{q}", "/Cedolini/Salva?pubblica=false", Campi())).Content.ReadAsStringAsync());
        Assert.Empty(_app.ErroriServer);
        Assert.Contains("Busta paga salvata come bozza", html);
        Assert.Contains("value=\"5\"", html); // si torna alla schermata con gli stessi valori
        var busta = await _app.ConDb(db => db.BustePaga.SingleAsync());
        Assert.Equal(CL.Domain.BustePaga.StatoBustaPaga.Bozza, busta.Stato);
        Assert.True(busta.Netto > 0 && busta.Lordo > busta.Netto);

        // Stesso mese e tipo: non si duplica.
        html = WebUtility.HtmlDecode(await (await c.InviaForm($"/Cedolini?{q}", "/Cedolini/Salva?pubblica=true", Campi())).Content.ReadAsStringAsync());
        Assert.Contains("Esiste già una busta paga", html);
        Assert.Equal(1, await _app.ConDb(db => db.BustePaga.CountAsync()));

        // Eliminata la bozza, si pubblica direttamente.
        await _app.ConDb(async db => { db.BustePaga.RemoveRange(db.BustePaga); return await db.SaveChangesAsync(); });
        html = WebUtility.HtmlDecode(await (await c.InviaForm($"/Cedolini?{q}", "/Cedolini/Salva?pubblica=true", Campi())).Content.ReadAsStringAsync());
        Assert.Contains("Busta paga pubblicata", html);
        Assert.Equal(CL.Domain.BustePaga.StatoBustaPaga.Pubblicata, await _app.ConDb(db => db.BustePaga.Select(b => b.Stato).SingleAsync()));
    }

    [Fact]
    public async Task Il_logo_caricato_compare_e_uno_illeggibile_non_blocca_il_pdf()
    {
        var (az, rossi, _) = await Dati();
        var c = await Consulente();
        var q = $"AziendaId={az}&DipendenteId={rossi}&Anno=2026&Mese=9";
        // PNG 1×1 valido.
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
        async Task Logo(byte[] dati, string chiave)
        {
            using var scope = _app.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<CL.Infrastructure.Archivio.IArchivioDocumenti>().SalvaAsync(chiave, new MemoryStream(dati));
            await _app.ConDb(async db => { (await db.Aziende.SingleAsync(a => a.Id == az)).ImpostaLogo(chiave); return await db.SaveChangesAsync(); });
        }
        var senza = (await (await c.GetAsync($"/Cedolini/Pdf?{q}")).Content.ReadAsByteArrayAsync()).Length;
        await Logo(png, "loghi/prova.png");
        Assert.Contains($"/Aziende/Logo/{az}", WebUtility.HtmlDecode(await c.GetStringAsync($"/Cedolini/Anteprima?{q}")));
        var con = await (await c.GetAsync($"/Cedolini/Pdf?{q}")).Content.ReadAsByteArrayAsync();
        Assert.True(con.Length > senza); // l'immagine è nel PDF
        await Logo("non è un'immagine"u8.ToArray(), "loghi/rotto.png");
        var r = await c.GetAsync($"/Cedolini/Pdf?{q}");
        Assert.Equal(System.Net.HttpStatusCode.OK, r.StatusCode);
        Assert.Empty(_app.ErroriServer);
    }

    [Fact]
    public async Task Senza_dipendente_l_anteprima_invita_a_scegliere()
    {
        await Dati();
        var c = await Consulente();
        Assert.Contains("Scegli azienda, dipendente e mese", WebUtility.HtmlDecode(await c.GetStringAsync("/Cedolini/Anteprima")));
    }

    [Fact]
    public async Task Ccnl_non_gestito_spiegato()
    {
        var (az, _, bianchi) = await Dati();
        var c = await Consulente();
        var html = WebUtility.HtmlDecode(await c.GetStringAsync($"/Cedolini?AziendaId={az}&DipendenteId={bianchi}&Anno=2026&Mese=9"));
        Assert.Contains("non è ancora gestito dal motore paghe", html);
    }

    [Fact]
    public async Task Il_referente_azienda_non_accede()
    {
        var (az, _, _) = await Dati();
        await _app.CreaUtente("hr@acme.it", Ruoli.Azienda, az);
        var c = _app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await c.Accedi("hr@acme.it");
        var r = await c.GetAsync("/Cedolini");
        Assert.NotEqual(HttpStatusCode.OK, r.StatusCode);
    }
}

public sealed class CcnlWebTests : IDisposable
{
    private readonly AppFactory _app = new();
    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task La_ricerca_mette_prima_i_ccnl_con_calcolo_del_cedolino()
    {
        await _app.CreaUtente("consulente@studio.it", Ruoli.Consulente);
        var c = _app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = true });
        await c.Accedi("consulente@studio.it");
        var json = await c.GetStringAsync("/Ccnl/Cerca?q=");
        Assert.Contains("Con calcolo del cedolino", json);
        Assert.Contains("H011", json);
        var commercio = await c.GetStringAsync("/Ccnl/Cerca?q=commercio");
        Assert.Contains("Archivio CNEL", commercio);
    }

    [Fact]
    public async Task All_assunzione_il_ccnl_scritto_a_mano_non_passa()
    {
        var dipId = await _app.ConDb(async db =>
        {
            var acme = new Azienda("Acme S.r.l.", PartitaIva.Parse("01234567897"));
            var rossi = new Dipendente(acme.Id, "Mario", "Rossi", CodiceFiscale.Parse("RSSMRA85T10A562S"), new DateOnly(1985, 12, 10));
            db.AddRange(acme, rossi);
            await db.SaveChangesAsync();
            return rossi.Id;
        });
        await _app.CreaUtente("consulente@studio.it", Ruoli.Consulente);
        var c = _app.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = true });
        await c.Accedi("consulente@studio.it");
        Dictionary<string, string> Campi(string ccnl) => new()
        {
            ["contratto.DipendenteId"] = dipId.ToString(), ["contratto.Tipo"] = "TempoIndeterminato", ["contratto.DataInizio"] = "2026-01-01",
            ["contratto.Ccnl"] = ccnl, ["contratto.Livello"] = "4", ["contratto.RetribuzioneLordaAnnua"] = "28000", ["contratto.MensilitaAnnue"] = "14",
            ["contratto.OreSettimanaliFullTime"] = "40", ["contratto.PercentualePartTime"] = "100", ["contratto.GiorniLavorativiSettimana"] = "5",
            ["contratto.OreFerieAnnue"] = "160", ["contratto.OreRolAnnue"] = "72",
        };
        var html = WebUtility.HtmlDecode(await (await c.InviaForm($"/Dipendenti/Assumi/{dipId}", $"/Dipendenti/Assumi/{dipId}", Campi("Commercio"))).Content.ReadAsStringAsync());
        Assert.Contains("Il CCNL va scelto dall'archivio CNEL", html);
        Assert.Equal(0, await _app.ConDb(db => db.Contratti.CountAsync()));

        await c.InviaForm($"/Dipendenti/Assumi/{dipId}", $"/Dipendenti/Assumi/{dipId}", Campi("h011"));
        Assert.Equal("H011", await _app.ConDb(db => db.Contratti.Select(x => x.Ccnl).SingleAsync()));
    }
}

public sealed class DatiDiProvaTests : IDisposable
{
    private readonly AppFactory _app = new();
    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task L_azienda_fittizia_si_crea_e_tutti_i_cedolini_si_calcolano()
    {
        await _app.CreaUtente("consulente@studio.it", Ruoli.Consulente);
        await CL.Web.Infrastruttura.DatiDiProva.EseguiAsync(_app.Services, azzera: false, crea: true);
        var persone = await _app.ConDb(db => db.Dipendenti.Select(d => new { d.Id, d.Cognome }).ToListAsync());
        Assert.Equal(5, persone.Count);
        using var scope = _app.Services.CreateScope();
        var paghe = scope.ServiceProvider.GetRequiredService<CL.Web.Infrastruttura.ServizioPaghe>();
        foreach (var p in persone)
        {
            var esito = await paghe.CalcolaAsync(p.Id, 2026, 11, new CL.Web.Infrastruttura.OpzioniCalcolo());
            var cedolino = esito.DelMese(11).Single(c => c.Tipo == CL.Domain.BustePaga.TipoCedolino.Ordinario);
            Assert.True(cedolino.Netto > 0, $"Netto di {p.Cognome}");
        }
        // Davide Colombo: la malattia di novembre comunicata dall'azienda entra nel cedolino.
        var colombo = persone.Single(p => p.Cognome == "Colombo").Id;
        var nov = (await paghe.CalcolaAsync(colombo, 2026, 11, new CL.Web.Infrastruttura.OpzioniCalcolo())).DelMese(11).Last();
        Assert.Contains(nov.Voci, v => v.Codice == CL.Domain.Paghe.CodiciVoce.AssenzaMalattia);
        // Ferie: ad agosto 80 ore godute (comunicazione), maturato in dodicesimi della spettanza del contratto.
        var ferie = (await paghe.CalcolaAsync(colombo, 2026, 11, new CL.Web.Infrastruttura.OpzioniCalcolo())).FeriePermessi.Single(f => f.Voce == "Ferie");
        Assert.Equal(80m, ferie.GodutoAnno);
        Assert.Equal(0m, ferie.GodutoMese);
        Assert.Equal(Math.Round(173.33m * 11 / 12, 2), ferie.Maturato);
        // Ripetere non duplica; azzerare elimina tutto.
        await CL.Web.Infrastruttura.DatiDiProva.EseguiAsync(_app.Services, azzera: false, crea: true);
        Assert.Equal(1, await _app.ConDb(db => db.Aziende.CountAsync()));
        await CL.Web.Infrastruttura.DatiDiProva.EseguiAsync(_app.Services, azzera: true, crea: false);
        Assert.Equal(0, await _app.ConDb(db => db.Dipendenti.CountAsync()));
    }
}
