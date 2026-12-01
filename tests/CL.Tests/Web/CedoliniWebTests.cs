using System.Net;
using CL.Domain.Aziende;
using CL.Domain.Dipendenti;
using CL.Domain.ValueObjects;
using CL.Infrastructure.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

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
        var html = WebUtility.HtmlDecode(await c.GetStringAsync($"/Cedolini?AziendaId={az}&DipendenteId={rossi}&Anno=2026&Mese=9"));
        Assert.Empty(_app.ErroriServer);
        Assert.Contains("Cedolino di Settembre 2026", html);
        Assert.Contains("Terziario, distribuzione e servizi", html);
        // Con 2 dipendenti il FIS è allo 0,50% (dipendente 0,17%): contributi 9,36% su 1.825 €.
        Assert.Contains("170,82", html);
        Assert.Contains("Addizionale regionale (anno precedente)", html); // stimata rielaborando il 2025
        Assert.Contains("Addizionale comunale di MILANO", html);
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
