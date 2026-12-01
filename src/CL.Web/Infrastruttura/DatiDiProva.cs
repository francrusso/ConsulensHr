using CL.Domain.Aziende;
using CL.Domain.Dipendenti;
using CL.Domain.Presenze;
using CL.Domain.ValueObjects;
using CL.Infrastructure.Identity;
using CL.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CL.Web.Infrastruttura;

/// <summary>
/// Strumento da riga di comando per preparare un ambiente di prova, sul database configurato (di solito quello di sviluppo):
/// <code>dotnet run --project src/CL.Web -- --dati-di-prova            (conta soltanto)
/// dotnet run --project src/CL.Web -- --dati-di-prova --azzera   (elimina TUTTE le aziende con i loro dati)
/// dotnet run --project src/CL.Web -- --dati-di-prova --crea     (crea l'azienda fittizia con 5 dipendenti)
/// CL_PASSWORD_PROVA=… dotnet run --project src/CL.Web -- --dati-di-prova --referente a@b.it --dipendente c@d.it</code>
/// Gli accessi di prova (referente dell'azienda fittizia e dipendente Giulia Bianchi) prendono la password dalla variabile
/// d'ambiente CL_PASSWORD_PROVA, così non finisce nel codice né nella cronologia del repository.
/// L'azzeramento usa la stessa eliminazione definitiva della pagina Aziende (personale, contratti, buste paga, CU, documenti,
/// presenze, accessi di referenti e dipendenti, file nell'archivio); gli utenti dello studio restano. Tutti i dati creati
/// sono inventati: codici fiscali e IBAN hanno solo le cifre di controllo giuste (banca 99999, inesistente).
/// </summary>
public static class DatiDiProva
{
    public const string RagioneSociale = "Bottega Aurora S.r.l.";

    public static async Task EseguiAsync(IServiceProvider servizi, bool azzera, bool crea, string? referente = null, string? dipendente = null)
    {
        using var scope = servizi.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        await Conta(db, "Prima");
        if (azzera)
        {
            var eliminazione = sp.GetRequiredService<EliminazioneAzienda>();
            foreach (var id in await db.Aziende.IgnoreQueryFilters().Select(a => a.Id).ToListAsync())
            {
                // Si rilegge a ogni giro: l'eliminazione precedente svuota il change tracker.
                var a = await db.Aziende.IgnoreQueryFilters().FirstAsync(x => x.Id == id);
                if (a.Attiva) { a.Disattiva(); await db.SaveChangesAsync(); }
                var errore = await eliminazione.EliminaAsync(a.Id, a.RagioneSociale);
                Console.WriteLine(errore is null ? $"  eliminata {a.RagioneSociale}" : $"  NON eliminata {a.RagioneSociale}: {errore}");
                db.ChangeTracker.Clear();
            }
        }
        if (crea) await CreaAsync(db, sp.GetRequiredService<UserManager<ApplicationUser>>());
        if (referente is not null || dipendente is not null)
            await AccessiAsync(db, sp.GetRequiredService<UserManager<ApplicationUser>>(), referente, dipendente);
        if (azzera || crea) await Conta(db, "Dopo");
    }

    private static async Task Conta(AppDbContext db, string quando)
    {
        var q = db.Aziende.IgnoreQueryFilters();
        Console.WriteLine($"{quando}: aziende {await q.CountAsync()}, dipendenti {await db.Dipendenti.IgnoreQueryFilters().CountAsync()}, " +
                          $"contratti {await db.Contratti.IgnoreQueryFilters().CountAsync()}, buste paga {await db.BustePaga.IgnoreQueryFilters().CountAsync()}, " +
                          $"CU {await db.CertificazioniUniche.IgnoreQueryFilters().CountAsync()}, documenti personali {await db.DocumentiPersonali.IgnoreQueryFilters().CountAsync()}, " +
                          $"archivio storico {await db.DocumentiStorici.IgnoreQueryFilters().CountAsync()}, comunicazioni presenze {await db.ComunicazioniPresenze.IgnoreQueryFilters().CountAsync()}, " +
                          $"utenti {await db.Users.CountAsync()} (di cui legati ad aziende o dipendenti {await db.Users.CountAsync(u => u.AziendaId != null || u.DipendenteId != null)})");
        foreach (var a in await q.OrderBy(a => a.RagioneSociale).Select(a => a.RagioneSociale).Take(50).ToListAsync()) Console.WriteLine($"  - {a}");
    }

    /// <summary>Accessi di prova con password: referente dell'azienda fittizia e dipendente Giulia Bianchi (crea o aggiorna).</summary>
    private static async Task AccessiAsync(AppDbContext db, UserManager<ApplicationUser> utenti, string? referente, string? dipendente)
    {
        var password = Environment.GetEnvironmentVariable("CL_PASSWORD_PROVA");
        if (string.IsNullOrWhiteSpace(password)) { Console.WriteLine("Imposta la password nella variabile d'ambiente CL_PASSWORD_PROVA."); return; }
        var azienda = await db.Aziende.IgnoreQueryFilters().FirstOrDefaultAsync(a => a.RagioneSociale == RagioneSociale);
        if (azienda is null) { Console.WriteLine($"Prima crea {RagioneSociale} (--crea)."); return; }
        var giulia = await db.Dipendenti.IgnoreQueryFilters().FirstAsync(d => d.AziendaId == azienda.Id && d.Cognome == "Bianchi");

        async Task Accesso(string email, string ruolo, string nome, string cognome, Guid? aziendaId, Guid? dipendenteId)
        {
            email = email.Trim().ToLowerInvariant();
            var u = await utenti.FindByEmailAsync(email);
            if (u is null)
            {
                u = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, Nome = nome, Cognome = cognome };
                var creato = await utenti.CreateAsync(u, password);
                if (!creato.Succeeded) { Console.WriteLine($"  {email}: {string.Join(" ", creato.Errors.Select(e => e.Description))}"); return; }
            }
            else
            {
                var token = await utenti.GeneratePasswordResetTokenAsync(u);
                var cambiata = await utenti.ResetPasswordAsync(u, token, password);
                if (!cambiata.Succeeded) { Console.WriteLine($"  {email}: {string.Join(" ", cambiata.Errors.Select(e => e.Description))}"); return; }
                foreach (var r in (await utenti.GetRolesAsync(u)).Where(r => r != ruolo)) await utenti.RemoveFromRoleAsync(u, r);
            }
            (u.AziendaId, u.DipendenteId, u.EmailConfirmed, u.Attivo, u.Nome, u.Cognome) = (aziendaId, dipendenteId, true, true, nome, cognome);
            await utenti.UpdateAsync(u);
            if (!await utenti.IsInRoleAsync(u, ruolo)) await utenti.AddToRoleAsync(u, ruolo);
            Console.WriteLine($"  accesso {ruolo.ToLowerInvariant()} pronto: {email}");
        }

        if (referente is not null) await Accesso(referente, Ruoli.Azienda, "Alberto", "Conti", azienda.Id, null);
        if (dipendente is not null) await Accesso(dipendente, Ruoli.Dipendente, giulia.Nome, giulia.Cognome, azienda.Id, giulia.Id);
    }

    private sealed record Persona(string Nome, string Cognome, string Cf, DateOnly Nascita, Genere Genere, string Matricola, string Iban,
        Indirizzo Residenza, string Comune, string Provincia, string Email, string Telefono);

    private static async Task CreaAsync(AppDbContext db, UserManager<ApplicationUser> utenti)
    {
        if (await db.Aziende.IgnoreQueryFilters().AnyAsync(a => a.RagioneSociale == RagioneSociale))
        {
            Console.WriteLine($"{RagioneSociale} esiste già: niente da creare.");
            return;
        }
        var adesso = DateTime.UtcNow;
        const string da = "dati di prova";

        // ── Azienda: negozio di abbigliamento a Milano, CCNL commercio ──
        var azienda = new Azienda(RagioneSociale, PartitaIva.Parse("08529510961"));
        azienda.AggiornaAnagrafica(RagioneSociale, null, "Via Paolo Sarpi 24", "20154", "Milano", "MI", "amministrazione@bottega-aurora.example");
        azienda.ImpostaTipoAvvio(TipoAvvio.NuovaAttivita);
        var profilo = new ProfiloAzienda(azienda.Id);
        profilo.ImpostaDatiSocietari(new("S.r.l.", "MI-2654321", "47.71.10", new DateOnly(2009, 4, 1), "bottega-aurora@pec.example", "02 8765 4321"));
        var negozio = new UnitaLocale(null, "Negozio di corso Buenos Aires", new Indirizzo("Corso Buenos Aires 33", "20124", "Milano", "MI"),
            "Giulia Bianchi", "giulia.bianchi@bottega-aurora.example", "333 120 4455");
        profilo.ImpostaSedi(new Indirizzo("Via Paolo Sarpi 24", "20154", "Milano", "MI"), [negozio]);
        profilo.ImpostaLegaleRappresentante(new("Alberto", "Conti", CodiceFiscale.Parse("CNTLRT65E17F205K"), "alberto.conti@bottega-aurora.example", "335 600 1122"));
        profilo.ImpostaPosizioni(new PosizioniLavoro("H011", "4912345678", "21345678", "90123456", null, "EBT Milano", "Fon.Te", 6, 40)
        {
            Csc = "70701", CodiciAutorizzazione = null, VociInail = [new VoceInail("0722", 7.0m)],
        });
        profilo.ImpostaPaghe(new DatiPaghe(Iban.Parse("IT79C9999901600000001100234"), 27, "Buoni pasto elettronici da 8 € per chi lavora a tempo pieno."));
        profilo.ImpostaReferenti([new ReferenteAzienda(AmbitoReferente.Amministrazione, "Alberto Conti", "Amministratore unico", "alberto.conti@bottega-aurora.example", null)]);
        profilo.Completa(true, da, adesso);
        db.AddRange(azienda, profilo);

        // ── Cinque persone con situazioni diverse per provare il calcolo ──
        var persone = new[]
        {
            new Persona("Giulia", "Bianchi", "BNCGLI88C54F205B", new(1988, 3, 14), Genere.Donna, "0001", "IT60B9999901600000004120017",
                new("Via Lorenteggio 120", "20146", "Milano", "MI"), "Milano", "MI", "giulia.bianchi@bottega-aurora.example", "333 120 4455"),
            new Persona("Luca", "Ferrari", "FRRLCU79S02A794W", new(1979, 11, 2), Genere.Uomo, "0002", "IT27I9999901600000007731552",
                new("Via Borgo Palazzo 45", "24125", "Bergamo", "BG"), "Bergamo", "BG", "luca.ferrari@bottega-aurora.example", "347 220 8810"),
            new Persona("Martina", "Esposito", "SPSMTN02H61F839W", new(2002, 6, 21), Genere.Donna, "0003", "IT13H9999901600000002208843",
                new("Via Toledo 210", "80134", "Napoli", "NA"), "Napoli", "NA", "martina.esposito@bottega-aurora.example", "320 554 9031"),
            new Persona("Davide", "Colombo", "CLMDVD91P08F704V", new(1991, 9, 8), Genere.Uomo, "0004", "IT52H9999901600000009904121",
                new("Via Italia 18", "20900", "Monza", "MB"), "Monza", "MB", "davide.colombo@bottega-aurora.example", "339 870 1123"),
            new Persona("Sara", "Ricci", "RCCSRA96A70B157W", new(1996, 1, 30), Genere.Donna, "0005", "IT66L9999901600000003317760",
                new("Corso Zanardelli 9", "25121", "Brescia", "BS"), "Brescia", "BS", "sara.ricci@bottega-aurora.example", "328 640 2207"),
        };
        var d = persone.Select(p =>
        {
            var x = new Dipendente(azienda.Id, p.Nome, p.Cognome, CodiceFiscale.Parse(p.Cf), p.Nascita);
            x.ImpostaMatricola(p.Matricola);
            x.AggiornaRecapiti(p.Email, p.Telefono);
            x.ImpostaResidenza(p.Residenza);
            x.ImpostaIban(Iban.Parse(p.Iban));
            x.ImpostaIdentita(p.Genere, null);
            x.ImpostaSede(SedeLavoro.UnitaLocale, negozio.Id);
            return x;
        }).ToArray();
        const decimal ferie = 173.33m, rol = 88m;
        // Giulia: impiegata amministrativa di III livello dal 2015 (scatti), superminimo, referente paghe.
        d[0].Assumi(TipoContratto.TempoIndeterminato, "H011", "III", new(2015, 3, 2), null, 30_000m, 14, 40, 100, 6, ferie, rol, "Impiegata amministrativa");
        d[0].ImpostaReferentePaghe(true);
        // Luca: responsabile vendite, quadro dal 2010, coniuge e figlio a carico, TFR a Fon.Te, cessione del quinto.
        d[1].Assumi(TipoContratto.TempoIndeterminato, "H011", "Q", new(2010, 9, 1), null, 52_000m, 14, 40, 100, 6, ferie, rol, "Responsabile vendite");
        // Martina: commessa part-time al 50% a tempo determinato, reddito basso (cuneo fiscale e trattamento integrativo).
        d[2].Assumi(TipoContratto.TempoDeterminato, "H011", "V", new(2026, 2, 1), new(2027, 1, 31), 11_700m, 14, 40, 50, 6, ferie, rol, "Addetta alle vendite");
        // Davide: magazziniere di IV livello ai minimi, straordinari e una malattia a novembre.
        d[3].Assumi(TipoContratto.TempoIndeterminato, "H011", "IV", new(2021, 5, 3), null, 25_000m, 14, 40, 100, 6, ferie, rol, "Magazziniere");
        // Sara: apprendista (inquadrata al VI livello nella prima metà del periodo, obiettivo IV).
        d[4].Assumi(TipoContratto.Apprendistato, "H011", "VI", new(2025, 9, 1), new(2028, 8, 31), 21_600m, 14, 40, 100, 6, ferie, rol, "Apprendista addetta e-commerce");
        db.Dipendenti.AddRange(d);

        // Dati personali per le paghe, come li avrebbe compilati ciascuno.
        for (var i = 0; i < d.Length; i++)
        {
            var p = persone[i];
            var pr = new ProfiloDipendente(d[i].Id);
            pr.ImpostaAnagrafica(new(i == 2 ? "Napoli" : i == 1 ? "Bergamo" : i == 3 ? "Monza" : i == 4 ? "Brescia" : "Milano",
                i == 2 ? "NA" : i == 1 ? "BG" : i == 3 ? "MB" : i == 4 ? "BS" : "MI", "Italiana", p.Telefono, null), da, adesso);
            pr.ImpostaResidenza(p.Residenza, i == 2 ? new Indirizzo("Via Padova 75", "20127", "Milano", "MI") : null, da, adesso);
            pr.ImpostaPagamento(Iban.Parse(p.Iban), null, i == 1 ? DestinazioneTfr.FondoPensione : DestinazioneTfr.Azienda, i == 1 ? "Fon.Te" : null, da, adesso);
            IReadOnlyCollection<DatiFamiliare> familiari = i == 1
                ? [new(RelazioneFamiliare.Coniuge, "Paola", "Ferrari", CodiceFiscale.Parse("FRRPLA81B45A794Z"), new(1981, 2, 5), 100, false),
                   new(RelazioneFamiliare.Figlio, "Tommaso", "Ferrari", CodiceFiscale.Parse("FRRTMS03D12A794P"), new(2003, 4, 12), 100, false)]
                : [];
            pr.ImpostaFamiglia(true, familiari, da, adesso);
            pr.ImpostaAltriDati(new(i == 4 ? TitoloStudio.LaureaTriennale : TitoloStudio.Diploma, "Carta d'identità", $"CA{40000 + i * 1111}AB",
                new DateOnly(2031, 6, 30), null), da, adesso);
            pr.Completa(true, da, adesso);
            db.ProfiliDipendente.Add(pr);
        }
        db.TrattenuteBenefit.Add(new TrattenutaBenefit(azienda.Id, d[1].Id, TipoTrattenuta.CessioneQuinto, "Finanziaria Esempio S.p.A.", 280m, 9_800m,
            new DateOnly(2025, 4, 1), new DateOnly(2029, 3, 31)));

        // Comunicazioni presenze 2026: buoni pasto ai full-time, qualche straordinario, un premio a luglio e la malattia di novembre.
        for (var mese = 1; mese <= 11; mese++)
        {
            var c = new ComunicazioneMensile(azienda.Id, 2026, mese);
            var assenze = new Dictionary<Guid, AssenzeDelMese>();
            foreach (var x in d)
            {
                if (x.Contratti.Single().DataInizio > new DateOnly(2026, mese, DateTime.DaysInMonth(2026, mese))) continue;
                var fullTime = x != d[2];
                var straordinario = x == d[3] && (mese == 3 || mese == 11) ? 8m : x == d[0] && mese == 6 ? 4m : 0;
                var premio = x == d[1] && mese == 7 ? 600m : 0;
                var rimborsi = x == d[1] && mese == 10 ? 145.60m : 0; // trasferta alla fiera di Firenze
                c.ImpostaVoci(x.Id, new VociMensili(straordinario, 0, 0, fullTime ? 20 : 0, premio, rimborsi, 0, null));
                // Ferie di agosto (due settimane) per chi lavora a tempo pieno; a novembre due giorni di malattia per Davide.
                assenze[x.Id] = mese == 8 && fullTime ? new AssenzeDelMese(80m, 0, 0, 0)
                    : mese == 11 && x == d[3] ? new AssenzeDelMese(0, 0, 16m, 0) : AssenzeDelMese.Nessuna;
            }
            c.Invia(assenze, da, adesso);
            if (mese < 11) c.SegnaElaborata(da, adesso);
            db.ComunicazioniPresenze.Add(c);
        }

        // Visibile a tutti i consulenti dello studio.
        foreach (var u in await utenti.GetUsersInRoleAsync(Ruoli.Consulente))
            db.AssegnazioniAziende.Add(new AssegnazioneAzienda { AziendaId = azienda.Id, UserId = u.Id, AssegnataIl = adesso });

        await db.SaveChangesAsync();
        Console.WriteLine($"Creata {RagioneSociale} con {d.Length} dipendenti, 11 comunicazioni presenze 2026 e una cessione del quinto.");
    }
}
