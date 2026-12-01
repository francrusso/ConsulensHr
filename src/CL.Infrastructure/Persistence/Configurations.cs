using CL.Domain.Assenze;
using CL.Domain.Aziende;
using CL.Domain.BustePaga;
using CL.Domain.Dipendenti;
using CL.Domain.Documenti;
using CL.Domain.Notifiche;
using CL.Domain.Organizzazione;
using CL.Domain.Presenze;
using CL.Infrastructure.Archivio;
using CL.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace CL.Infrastructure.Persistence;

// Mapping delle entità sulle tabelle dello schema "hr". Convenzioni comuni in AppDbContext.ConfigureConventions.
// Gli Id nascono nel dominio (Guid.NewGuid in Entity): con ValueGeneratedNever EF inserisce le entità nuove aggiunte
// a una collezione già caricata (es. un contratto), invece di scambiarle per esistenti perché hanno già un Id.
// Le proprietà calcolate (Ignore) non hanno colonna. Tra entità diverse solo chiavi esterne, senza navigazioni (il dominio
// lavora per Id); le collezioni interne a un'entità (contratti, righe presenze, familiari) si caricano sempre con AutoInclude.

internal sealed class AziendaConfig : IEntityTypeConfiguration<Azienda>
{
    public void Configure(EntityTypeBuilder<Azienda> b)
    {
        b.ToTable("Aziende");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.RagioneSociale).HasMaxLength(200);
        b.Property(x => x.CodiceFiscale).HasMaxLength(16);
        b.Property(x => x.Indirizzo).HasMaxLength(300);
        b.Property(x => x.Comune).HasMaxLength(100);
        b.Property(x => x.Email).HasMaxLength(256);
        b.Property(x => x.Cap).HasMaxLength(5);
        b.Property(x => x.Provincia).HasMaxLength(2);
        b.Property(x => x.LogoChiave).HasMaxLength(500);
        b.Property(x => x.RichiesteDisattivate).HasMaxLength(500);
        b.Ignore(x => x.SedeCompleta);
        b.HasIndex(x => x.PartitaIva).IsUnique();
    }
}

internal sealed class ProfiloAziendaConfig : IEntityTypeConfiguration<ProfiloAzienda>
{
    public void Configure(EntityTypeBuilder<ProfiloAzienda> b)
    {
        b.ToTable("ProfiliAzienda");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasOne<Azienda>().WithOne().HasForeignKey<ProfiloAzienda>(x => x.AziendaId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => x.AziendaId).IsUnique();
        b.Ignore(x => x.SedeLegale);
        b.Ignore(x => x.SedeOperativa);
        b.Ignore(x => x.Completato);
        b.Property(x => x.Csc).HasMaxLength(5);
        b.Property(x => x.CodiciAutorizzazione).HasMaxLength(100);
        b.Property(x => x.ContrattiIntegrativi).HasMaxLength(500);
        b.Property(x => x.ConsulentePrecedente).HasMaxLength(200);
        b.Property(x => x.ContattiPrecedente).HasMaxLength(300);
        b.OwnsMany(x => x.VociInail, v =>
        {
            v.ToTable("VociInail");
            v.WithOwner().HasForeignKey("ProfiloAziendaId");
            v.HasKey(x => x.Id);
            v.Property(x => x.Id).ValueGeneratedNever();
            v.Property(x => x.Voce).HasMaxLength(20);
            v.Property(x => x.Tasso).HasPrecision(8, 2);
        });
        b.OwnsMany(x => x.TitolariEffettivi, t =>
        {
            t.ToTable("TitolariEffettivi");
            t.WithOwner().HasForeignKey("ProfiloAziendaId");
            t.HasKey(x => x.Id);
            t.Property(x => x.Id).ValueGeneratedNever();
            t.Property(x => x.Nome).HasMaxLength(100);
            t.Property(x => x.Cognome).HasMaxLength(100);
            t.Property(x => x.Quota).HasPrecision(5, 2);
        });
        b.OwnsMany(x => x.UnitaLocali, u =>
        {
            u.ToTable("UnitaLocali");
            u.WithOwner().HasForeignKey("ProfiloAziendaId");
            u.HasKey(x => x.Id);
            u.Property(x => x.Id).ValueGeneratedNever();
            u.Ignore(x => x.Indirizzo);
            u.Property(x => x.Nome).HasMaxLength(150);
            u.Property(x => x.Via).HasMaxLength(300);
            u.Property(x => x.Cap).HasMaxLength(5);
            u.Property(x => x.Comune).HasMaxLength(150);
            u.Property(x => x.Provincia).HasMaxLength(2);
            u.Property(x => x.ReferenteNome).HasMaxLength(150);
            u.Property(x => x.ReferenteEmail).HasMaxLength(256);
            u.Property(x => x.ReferenteTelefono).HasMaxLength(30);
        });
        b.Navigation(x => x.VociInail).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.TitolariEffettivi).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.Navigation(x => x.UnitaLocali).UsePropertyAccessMode(PropertyAccessMode.Field);
        b.OwnsMany(x => x.Referenti, r =>
        {
            r.ToTable("ReferentiAzienda");
            r.WithOwner().HasForeignKey("ProfiloAziendaId");
            r.HasKey(x => x.Id);
            r.Property(x => x.Id).ValueGeneratedNever();
            r.Property(x => x.Ambito).HasConversion<string>().HasMaxLength(32);
            r.Property(x => x.Nome).HasMaxLength(150);
            r.Property(x => x.Ruolo).HasMaxLength(100);
            r.Property(x => x.Email).HasMaxLength(256);
            r.Property(x => x.Telefono).HasMaxLength(30);
        });
        b.Navigation(x => x.Referenti).UsePropertyAccessMode(PropertyAccessMode.Field);

        foreach (var p in new[] { nameof(ProfiloAzienda.FormaGiuridica), nameof(ProfiloAzienda.Ccnl), nameof(ProfiloAzienda.CassaEdile),
                     nameof(ProfiloAzienda.EnteBilaterale), nameof(ProfiloAzienda.FondoPensione), nameof(ProfiloAzienda.SedeLegaleComune),
                     nameof(ProfiloAzienda.SedeOperativaComune), nameof(ProfiloAzienda.LegaleNome), nameof(ProfiloAzienda.LegaleCognome),
                     nameof(ProfiloAzienda.ReferenteNome) })
            b.Property(p).HasMaxLength(150);
        foreach (var p in new[] { nameof(ProfiloAzienda.SedeLegaleVia), nameof(ProfiloAzienda.SedeOperativaVia) })
            b.Property(p).HasMaxLength(300);
        foreach (var p in new[] { nameof(ProfiloAzienda.Pec), nameof(ProfiloAzienda.LegaleEmail), nameof(ProfiloAzienda.ReferenteEmail),
                     nameof(ProfiloAzienda.CompletatoDa) })
            b.Property(p).HasMaxLength(256);
        foreach (var p in new[] { nameof(ProfiloAzienda.NumeroRea), nameof(ProfiloAzienda.CodiceAteco), nameof(ProfiloAzienda.Telefono),
                     nameof(ProfiloAzienda.LegaleTelefono), nameof(ProfiloAzienda.ReferenteTelefono), nameof(ProfiloAzienda.MatricolaInps),
                     nameof(ProfiloAzienda.InailCodiceDitta), nameof(ProfiloAzienda.InailPat) })
            b.Property(p).HasMaxLength(30);
        b.Property(x => x.SedeLegaleCap).HasMaxLength(5);
        b.Property(x => x.SedeOperativaCap).HasMaxLength(5);
        b.Property(x => x.SedeLegaleProvincia).HasMaxLength(2);
        b.Property(x => x.SedeOperativaProvincia).HasMaxLength(2);
        b.Property(x => x.NoteStudio).HasMaxLength(2000);
        b.Property(x => x.OreSettimanali).HasPrecision(5, 2);
    }
}

internal sealed class ComunicazioneMensileConfig : IEntityTypeConfiguration<ComunicazioneMensile>
{
    public void Configure(EntityTypeBuilder<ComunicazioneMensile> b)
    {
        b.ToTable("ComunicazioniPresenze");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Note).HasMaxLength(2000);
        b.Property(x => x.InviataDa).HasMaxLength(256);
        b.Property(x => x.ElaborataDa).HasMaxLength(256);
        b.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.AziendaId, x.Anno, x.Mese }).IsUnique();
        b.HasIndex(x => new { x.Anno, x.Mese, x.Stato });
        b.HasMany(x => x.Righe).WithOne().HasForeignKey(r => r.ComunicazioneId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Righe).HasField("_righe").UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
    }
}

internal sealed class RigaPresenzeConfig : IEntityTypeConfiguration<RigaPresenze>
{
    public void Configure(EntityTypeBuilder<RigaPresenze> b)
    {
        b.ToTable("RighePresenze");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Note).HasMaxLength(500);
        b.Ignore(x => x.Voci);
        b.Ignore(x => x.Assenze);
        b.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.DipendenteId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ComunicazioneId, x.DipendenteId }).IsUnique();
    }
}

internal sealed class ProfiloDipendenteConfig : IEntityTypeConfiguration<ProfiloDipendente>
{
    public void Configure(EntityTypeBuilder<ProfiloDipendente> b)
    {
        b.ToTable("ProfiliDipendente");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasOne<Dipendente>().WithOne().HasForeignKey<ProfiloDipendente>(x => x.DipendenteId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => x.DipendenteId).IsUnique();
        b.Ignore(x => x.Residenza);
        b.Ignore(x => x.Domicilio);
        b.Ignore(x => x.Completato);
        foreach (var p in new[] { nameof(ProfiloDipendente.ComuneNascita), nameof(ProfiloDipendente.Cittadinanza), nameof(ProfiloDipendente.ResidenzaComune),
                     nameof(ProfiloDipendente.DomicilioComune), nameof(ProfiloDipendente.IntestatarioConto), nameof(ProfiloDipendente.FondoPensione),
                     nameof(ProfiloDipendente.TipoDocumento) })
            b.Property(p).HasMaxLength(150);
        foreach (var p in new[] { nameof(ProfiloDipendente.ResidenzaVia), nameof(ProfiloDipendente.DomicilioVia) })
            b.Property(p).HasMaxLength(300);
        foreach (var p in new[] { nameof(ProfiloDipendente.EmailPersonale), nameof(ProfiloDipendente.AggiornatoDa) })
            b.Property(p).HasMaxLength(256);
        foreach (var p in new[] { nameof(ProfiloDipendente.Telefono), nameof(ProfiloDipendente.NumeroDocumento) })
            b.Property(p).HasMaxLength(30);
        foreach (var p in new[] { nameof(ProfiloDipendente.ProvinciaNascita), nameof(ProfiloDipendente.ResidenzaProvincia), nameof(ProfiloDipendente.DomicilioProvincia) })
            b.Property(p).HasMaxLength(2);
        b.Property(x => x.ResidenzaCap).HasMaxLength(5);
        b.Property(x => x.DomicilioCap).HasMaxLength(5);
        b.HasMany(x => x.Familiari).WithOne().HasForeignKey(f => f.ProfiloId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Familiari).HasField("_familiari").UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
    }
}

internal sealed class FamiliareACaricoConfig : IEntityTypeConfiguration<FamiliareACarico>
{
    public void Configure(EntityTypeBuilder<FamiliareACarico> b)
    {
        b.ToTable("FamiliariACarico");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Nome).HasMaxLength(100);
        b.Property(x => x.Cognome).HasMaxLength(100);
        b.Ignore(x => x.Descrizione);
    }
}

internal sealed class TeamConfig : IEntityTypeConfiguration<Team>
{
    public void Configure(EntityTypeBuilder<Team> b)
    {
        b.ToTable("Team");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Nome).HasMaxLength(100);
        b.Property(x => x.Colore).HasMaxLength(7).HasDefaultValue(Team.ColorePredefinito);
        b.Property(x => x.Emoji).HasMaxLength(16);
        b.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Team>().WithMany().HasForeignKey(x => x.PadreId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ResponsabileId).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(x => new { x.AziendaId, x.Nome }).IsUnique();
    }
}

internal sealed class DipendenteConfig : IEntityTypeConfiguration<Dipendente>
{
    public void Configure(EntityTypeBuilder<Dipendente> b)
    {
        b.ToTable("Dipendenti");
        b.Property(x => x.Esonero).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Nome).HasMaxLength(100);
        b.Property(x => x.Cognome).HasMaxLength(100);
        b.Property(x => x.Email).HasMaxLength(256);
        b.Property(x => x.Telefono).HasMaxLength(30);
        b.Property(x => x.Indirizzo).HasMaxLength(300);
        b.Property(x => x.Cap).HasMaxLength(5);
        b.Property(x => x.Comune).HasMaxLength(100);
        b.Property(x => x.Provincia).HasMaxLength(2);
        b.Property(x => x.Matricola).HasMaxLength(30);
        b.Property(x => x.UserId).HasMaxLength(450);
        b.Ignore(x => x.NomeCompleto);

        b.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(x => new { x.AziendaId, x.CodiceFiscale }).IsUnique();
        b.Property(x => x.Posizione).HasMaxLength(100);
        b.Property(x => x.FotoChiave).HasMaxLength(500);
        b.Ignore(x => x.Segnaposto);
        b.Ignore(x => x.Progressivi);
        b.Property(x => x.Ratei13).HasPrecision(5, 2);
        b.Property(x => x.Ratei14).HasPrecision(5, 2);
        b.Property(x => x.TfrAzienda).HasPrecision(12, 2);
        b.Property(x => x.TfrFondi).HasPrecision(12, 2);
        b.HasOne<Team>().WithMany().HasForeignKey(x => x.TeamId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.ResponsabileId).OnDelete(DeleteBehavior.SetNull);
        b.HasIndex(x => new { x.AziendaId, x.Cognome, x.Nome });

        b.HasMany(x => x.Contratti).WithOne().HasForeignKey(c => c.DipendenteId).OnDelete(DeleteBehavior.Cascade);
        b.Navigation(x => x.Contratti).HasField("_contratti").UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
    }
}

internal sealed class ContrattoConfig : IEntityTypeConfiguration<Contratto>
{
    public void Configure(EntityTypeBuilder<Contratto> b)
    {
        b.ToTable("Contratti");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Ccnl).HasMaxLength(100);
        b.Property(x => x.Livello).HasMaxLength(20);
        b.Property(x => x.Mansione).HasMaxLength(150);
        b.Property(x => x.DocumentoChiave).HasMaxLength(500);
        b.Property(x => x.DocumentoNome).HasMaxLength(200);
        b.Property(x => x.OreSettimanaliFullTime).HasPrecision(5, 2);
        b.Property(x => x.PercentualePartTime).HasPrecision(5, 2);
        b.Property(x => x.OreFerieAnnue).HasPrecision(7, 2);
        b.Property(x => x.OreRolAnnue).HasPrecision(7, 2);
        b.Ignore(x => x.OreSettimanali);
        b.Ignore(x => x.OreGiornaliere);
        b.Ignore(x => x.RetribuzioneMensileLorda);
        b.OwnsMany(x => x.Lettere, l =>
        {
            l.ToTable("LettereContratto");
            l.WithOwner().HasForeignKey("ContrattoId");
            l.HasKey(x => x.Id);
            l.Property(x => x.Id).ValueGeneratedNever();
            l.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(32);
            l.Property(x => x.Chiave).HasMaxLength(500);
            l.Property(x => x.NomeFile).HasMaxLength(200);
        });
        b.Navigation(x => x.Lettere).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class GiornoInUfficioConfig : IEntityTypeConfiguration<GiornoInUfficio>
{
    public void Configure(EntityTypeBuilder<GiornoInUfficio> b)
    {
        b.ToTable("GiorniInUfficio");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.DipendenteId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.DipendenteId, x.Giorno }).IsUnique();
        b.HasIndex(x => x.Giorno);
    }
}

internal sealed class GiornoSmartWorkingConfig : IEntityTypeConfiguration<GiornoSmartWorking>
{
    public void Configure(EntityTypeBuilder<GiornoSmartWorking> b)
    {
        b.ToTable("GiorniSmartWorking");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.DecisoDa).HasMaxLength(256);
        b.Property(x => x.MotivoRifiuto).HasMaxLength(500);
        b.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.DipendenteId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.DipendenteId, x.Giorno }).IsUnique();
        b.HasIndex(x => new { x.Stato, x.Giorno });
    }
}

internal sealed class StraordinarioConfig : IEntityTypeConfiguration<Straordinario>
{
    public void Configure(EntityTypeBuilder<Straordinario> b)
    {
        b.ToTable("Straordinari");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Note).HasMaxLength(500);
        b.Property(x => x.DecisoDa).HasMaxLength(256);
        b.Property(x => x.MotivoRifiuto).HasMaxLength(1000);
        b.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.DipendenteId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.DipendenteId, x.Giorno });
        b.HasIndex(x => new { x.Stato, x.Giorno });
    }
}

internal sealed class ChiusuraAziendaleConfig : IEntityTypeConfiguration<ChiusuraAziendale>
{
    public void Configure(EntityTypeBuilder<ChiusuraAziendale> b)
    {
        b.ToTable("ChiusureAziendali");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Descrizione).HasMaxLength(150);
        b.Property(x => x.CreataDa).HasMaxLength(256);
        b.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.AziendaId, x.Dal });
    }
}

internal sealed class RichiestaAssenzaConfig : IEntityTypeConfiguration<RichiestaAssenza>
{
    public void Configure(EntityTypeBuilder<RichiestaAssenza> b)
    {
        b.ToTable("RichiesteAssenza");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Ore).HasPrecision(7, 2);
        b.Property(x => x.Note).HasMaxLength(1000);
        b.Property(x => x.ProtocolloCertificato).HasMaxLength(50);
        b.Property(x => x.DecisaDa).HasMaxLength(256);
        b.Property(x => x.MotivoRifiuto).HasMaxLength(1000);
        b.Property(x => x.MotivoAnnullamento).HasMaxLength(500);
        b.Ignore(x => x.Attiva);
        b.Ignore(x => x.AnnullamentoInAttesa);

        b.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.DipendenteId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.DipendenteId, x.Dal, x.Al });
        b.HasIndex(x => x.Stato);
    }
}

internal sealed class SaldoInizialeConfig : IEntityTypeConfiguration<SaldoIniziale>
{
    public void Configure(EntityTypeBuilder<SaldoIniziale> b)
    {
        b.ToTable("SaldiIniziali");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Ore).HasPrecision(7, 2);
        b.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.DipendenteId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.DipendenteId, x.Anno, x.Tipo }).IsUnique();
    }
}

internal sealed class CertificazioneUnicaConfig : IEntityTypeConfiguration<CertificazioneUnica>
{
    public void Configure(EntityTypeBuilder<CertificazioneUnica> b)
    {
        b.ToTable("CertificazioniUniche");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.NomeFile).HasMaxLength(255);
        b.Property(x => x.ChiaveArchivio).HasMaxLength(500);
        b.Property(x => x.CaricataDa).HasMaxLength(256);
        // Come i cedolini: cancellare un dipendente non deve far sparire le CU.
        b.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.DipendenteId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.DipendenteId, x.AnnoImposta }).IsUnique();
    }
}

internal sealed class DocumentoPersonaleConfig : IEntityTypeConfiguration<DocumentoPersonale>
{
    public void Configure(EntityTypeBuilder<DocumentoPersonale> b)
    {
        b.ToTable("DocumentiPersonali");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Descrizione).HasMaxLength(150);
        b.Property(x => x.NomeFile).HasMaxLength(255);
        b.Property(x => x.TipoFile).HasMaxLength(50);
        b.Property(x => x.ChiaveArchivio).HasMaxLength(500);
        b.Property(x => x.CaricatoDa).HasMaxLength(256);
        b.Ignore(x => x.Titolo);
        b.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.DipendenteId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.DipendenteId, x.Tipo });
        b.HasIndex(x => x.Scadenza);
    }
}

internal sealed class DocumentoStoricoConfig : IEntityTypeConfiguration<DocumentoStorico>
{
    public void Configure(EntityTypeBuilder<DocumentoStorico> b)
    {
        b.ToTable("DocumentiStorici");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Descrizione).HasMaxLength(150);
        b.Property(x => x.NomeFile).HasMaxLength(255);
        b.Property(x => x.TipoFile).HasMaxLength(50);
        b.Property(x => x.ChiaveArchivio).HasMaxLength(500);
        b.Property(x => x.CaricatoDa).HasMaxLength(256);
        b.Ignore(x => x.Titolo);
        b.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.AziendaId, x.Anno });
    }
}

internal sealed class TrattenutaBenefitConfig : IEntityTypeConfiguration<TrattenutaBenefit>
{
    public void Configure(EntityTypeBuilder<TrattenutaBenefit> b)
    {
        b.ToTable("TrattenuteBenefit");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(32);
        b.Property(x => x.Descrizione).HasMaxLength(150);
        b.Property(x => x.ImportoMensile).HasPrecision(12, 2);
        b.Property(x => x.Residuo).HasPrecision(12, 2);
        b.Ignore(x => x.Titolo);
        b.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.DipendenteId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => x.DipendenteId);
    }
}

internal sealed class BustaPagaConfig : IEntityTypeConfiguration<BustaPaga>
{
    public void Configure(EntityTypeBuilder<BustaPaga> b)
    {
        b.ToTable("BustePaga");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.NomeFile).HasMaxLength(255);
        b.Property(x => x.ChiaveArchivio).HasMaxLength(500);
        b.Property(x => x.HashSha256).HasMaxLength(64);
        b.Ignore(x => x.Periodo);

        // Cancellare un dipendente non deve far sparire i cedolini (obbligo di conservazione).
        b.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.DipendenteId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.DipendenteId, x.Anno, x.Mese });
        b.HasIndex(x => new { x.AziendaId, x.Anno, x.Mese });
        b.HasIndex(x => x.HashSha256).IsUnique();
    }
}

internal sealed class ApplicationUserConfig : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> b)
    {
        b.Property(x => x.Nome).HasMaxLength(100);
        b.Property(x => x.Cognome).HasMaxLength(100);
        b.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Restrict);
        // DipendenteId senza FK: evita il ciclo con Dipendenti.UserId; la coerenza è garantita dal servizio di provisioning.
        b.HasIndex(x => x.DipendenteId).IsUnique();
    }
}

internal sealed class TurnoLavoroConfig : IEntityTypeConfiguration<TurnoLavoro>
{
    public void Configure(EntityTypeBuilder<TurnoLavoro> b)
    {
        b.ToTable("TurniLavoro");
        b.Ignore(x => x.OreLavorate);
        b.Ignore(x => x.TeamConsentiti);
        b.Property(x => x.VincoliTeam).HasMaxLength(4000);
        b.Property(x => x.Versione).IsConcurrencyToken();
        b.Property(x => x.Nome).HasMaxLength(80);
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Inizio).HasColumnType("timestamp without time zone");
        b.Property(x => x.Fine).HasColumnType("timestamp without time zone");
        b.Property(x => x.Note).HasMaxLength(500);
        b.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.DipendenteId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.DipendenteId, x.Inizio, x.Fine });
    }
}

internal sealed class TurnoSalvatoConfig : IEntityTypeConfiguration<TurnoSalvato>
{
    public void Configure(EntityTypeBuilder<TurnoSalvato> b)
    {
        b.ToTable("TurniSalvati");
        b.Ignore(x => x.Ciclico);
        b.Ignore(x => x.TeamConsentiti);
        b.OwnsMany(x => x.TeamAbilitati, t =>
        {
            t.ToTable("TeamAbilitatiTurni"); t.WithOwner().HasForeignKey("TurnoSalvatoId");
            t.HasKey(x => x.Id); t.Property(x => x.Id).ValueGeneratedNever();
            t.HasIndex("TurnoSalvatoId", nameof(TeamAbilitatoTurno.TeamId)).IsUnique();
        });
        b.Navigation(x => x.TeamAbilitati).HasField("_teamAbilitati").UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
        b.OwnsMany(x => x.Fasi, f =>
        {
            f.ToTable("FasiTurniSalvati");
            f.WithOwner().HasForeignKey("TurnoSalvatoId");
            f.HasKey(x => x.Id);
            f.Property(x => x.Id).ValueGeneratedNever();
            f.Property(x => x.Nome).HasMaxLength(80);
            f.HasIndex("TurnoSalvatoId", nameof(FaseTurno.Ordine));
        });
        b.Navigation(x => x.Fasi).HasField("_fasi").UsePropertyAccessMode(PropertyAccessMode.Field).AutoInclude();
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Nome).HasMaxLength(80);
        b.HasOne<Azienda>().WithMany().HasForeignKey(x => x.AziendaId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.AziendaId, x.Nome }).IsUnique();
    }
}

internal sealed class RichiestaCambioTurnoConfig : IEntityTypeConfiguration<RichiestaCambioTurno>
{
    public void Configure(EntityTypeBuilder<RichiestaCambioTurno> b)
    {
        b.ToTable("RichiesteCambioTurno");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.Stato).IsConcurrencyToken();
        b.Property(x => x.Note).HasMaxLength(1000);
        b.Property(x => x.DecisoDa).HasMaxLength(256);
        b.Property(x => x.MotivoRifiuto).HasMaxLength(1000);
        foreach (var nome in new[] { nameof(RichiestaCambioTurno.InizioOriginale), nameof(RichiestaCambioTurno.FineOriginale), nameof(RichiestaCambioTurno.NuovoInizio), nameof(RichiestaCambioTurno.NuovaFine) })
            b.Property<DateTime>(nome).HasColumnType("timestamp without time zone");
        b.HasOne<Dipendente>().WithMany().HasForeignKey(x => x.DipendenteId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.DipendenteId, x.Stato });
        b.HasIndex(x => x.TurnoId);
    }
}

internal sealed class NotificaConfig : IEntityTypeConfiguration<Notifica>
{
    public void Configure(EntityTypeBuilder<Notifica> b)
    {
        b.ToTable("Notifiche");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.UtenteId).HasMaxLength(450);
        b.Property(x => x.Titolo).HasMaxLength(Notifica.LunghezzaTitolo);
        b.Property(x => x.Testo).HasMaxLength(Notifica.LunghezzaTesto);
        b.Property(x => x.Link).HasMaxLength(Notifica.LunghezzaLink);
        b.Property(x => x.Chiave).HasMaxLength(Notifica.LunghezzaChiave);
        b.Ignore(x => x.Letta);
        // Un utente eliminato si porta via le sue notifiche.
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UtenteId).OnDelete(DeleteBehavior.Cascade);
        // Campanella (le più recenti e quante da leggere) e promemoria già mandati.
        b.HasIndex(x => new { x.UtenteId, x.CreataIl });
        b.HasIndex(x => new { x.UtenteId, x.LettaIl });
        b.HasIndex(x => new { x.Chiave, x.UtenteId });
    }
}

internal sealed class PreferenzaNotificaConfig : IEntityTypeConfiguration<PreferenzaNotifica>
{
    public void Configure(EntityTypeBuilder<PreferenzaNotifica> b)
    {
        b.ToTable("PreferenzeNotifiche");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.Property(x => x.UtenteId).HasMaxLength(450);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UtenteId).OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(x => new { x.UtenteId, x.Tipo }).IsUnique();
    }
}

internal sealed class FileArchivioConfig : IEntityTypeConfiguration<FileArchivio>
{
    public void Configure(EntityTypeBuilder<FileArchivio> b)
    {
        b.ToTable("FileArchivio");
        b.HasKey(x => x.Chiave);
        b.Property(x => x.Chiave).HasMaxLength(500);
    }
}
