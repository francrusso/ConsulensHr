using CL.Domain.BustePaga;
using CL.Domain.Dipendenti;
using CL.Domain.Paghe;
using CL.Domain.Paghe.Ccnl;
using CL.Domain.Paghe.Normativa;

namespace CL.Tests.Domain;

public class PagheTests
{
    private static DatiRapporto Commercio(string livello = "IV", DateOnly? inizio = null, decimal ral = 0, decimal pt = 100,
        TipoContratto tipo = TipoContratto.TempoIndeterminato, DateOnly? fine = null) => new()
    {
        Ccnl = CcnlCommercio.Definizione, Livello = livello, Qualifica = Qualifica.Impiegato, Tipo = tipo,
        DataInizio = inizio ?? new DateOnly(2020, 1, 1), DataFine = fine, PercentualePartTime = pt,
        RetribuzioneLordaAnnua = ral, MensilitaContratto = 14,
    };

    private static DatiRapporto Metalmeccanico(string livello = "C3", Qualifica q = Qualifica.Operaio) => new()
    {
        Ccnl = CcnlMetalmeccanico.Definizione, Livello = livello, Qualifica = q, Tipo = TipoContratto.TempoIndeterminato,
        DataInizio = new DateOnly(2025, 1, 1), RetribuzioneLordaAnnua = 0, MensilitaContratto = 13,
    };

    private static Cedolino Calcola(DatiRapporto r, int anno, int mese, VociVariabili? voci = null, int dipendenti = 10, DatiFiscali? fisco = null) =>
        MotorePaghe.Calcola(new RichiestaCedolino
        {
            Anno = anno, Mese = mese, Rapporto = r, Azienda = new DatiAzienda { NumeroDipendenti = dipendenti, TassoInailPerMille = 10 },
            Voci = voci ?? VociVariabili.Nessuna, Fisco = fisco ?? new DatiFiscali(),
        });

    // Caso calcolato a mano: commercio IV livello, full-time, 2 scatti, settembre 2026, 10 dipendenti, nessuna variabile.
    [Fact]
    public void Commercio_quarto_livello_netto_calcolato_a_mano()
    {
        var c = Calcola(Commercio(), 2026, 9);
        Assert.Equal(1825.07m, c.RetribuzioneMensile); // 1257,46 + 524,22 + 2,07 + 2 × 20,66
        Assert.Equal(2, c.ScattiMaturati);
        Assert.Equal(1825m, c.ImponibileInps);
        Assert.Equal(172.65m, c.ContributiDipendente); // 9,19% IVS + 0,27% FIS
        Assert.Equal(1650.42m, c.Fisco.Imponibile); // meno 2 € di Fondo Est
        Assert.Equal(379.60m, c.Fisco.ImpostaLorda);
        Assert.Equal(193.60m, c.Fisco.DetrazioneLavoro);
        Assert.Equal(82.19m, c.Fisco.DetrazioneCuneo);
        Assert.Equal(103.81m, c.Irpef);
        Assert.Equal(1545.72m, c.Netto);
        Assert.Equal(29.51m, Inps.Aliquote(SettoreInps.Terziario, 10, Qualifica.Impiegato, false).Datore);
    }

    [Fact]
    public void Superminimo_dalla_retribuzione_pattuita_e_avviso_sotto_i_minimi()
    {
        var sopra = Calcola(Commercio(ral: 28_000), 2026, 9);
        Assert.Equal(Math.Round(28_000m / 14, 2) - 1825.07m, sopra.Voci.Single(v => v.Codice == CodiciVoce.Superminimo).Importo);
        var sotto = Calcola(Commercio(ral: 20_000), 2026, 9);
        Assert.DoesNotContain(sotto.Voci, v => v.Codice == CodiciVoce.Superminimo);
        Assert.Contains(sotto.Avvisi, a => a.Contains("sotto i minimi"));
    }

    [Fact]
    public void Tranche_di_novembre_2026_del_commercio()
    {
        Assert.Equal(1257.46m, CcnlCommercio.Definizione.Minimi("IV", new DateOnly(2026, 10, 1)).Minimo);
        Assert.Equal(1292.46m, CcnlCommercio.Definizione.Minimi("IV", new DateOnly(2026, 11, 1)).Minimo);
    }

    [Theory]
    [InlineData("2023-03-01", "2026-02-01", 0)]
    [InlineData("2023-03-01", "2026-03-01", 1)] // triennio compiuto il 28.2.2026, scatto dal 1° marzo
    [InlineData("2023-03-15", "2026-03-01", 0)]
    [InlineData("2023-03-15", "2026-04-01", 1)]
    [InlineData("1980-01-01", "2026-01-01", 10)]
    public void Scatti_triennali_del_commercio(string inizio, string data, int attesi) =>
        Assert.Equal(attesi, CcnlCommercio.Definizione.ScattiMaturati(DateOnly.Parse(inizio), DateOnly.Parse(data)));

    [Fact]
    public void Metalmeccanico_straordinario_ed_elemento_perequativo_a_giugno()
    {
        var c = Calcola(Metalmeccanico(), 2026, 6, new VociVariabili { OreStraordinario = 10 }, dipendenti: 60);
        // Minimo C3 da giugno 2026 + 1 scatto biennale (assunto 1.1.2025: nessuno scatto ancora).
        Assert.Equal(2211.43m, c.RetribuzioneMensile);
        Assert.Equal(12.78m, c.QuotaOraria); // 2211,43 / 173
        Assert.Equal(159.80m, c.Voci.Single(v => v.Codice == CodiciVoce.Straordinario).Importo); // 15,98 × 10
        Assert.Equal(485m, c.Voci.Single(v => v.Codice == CodiciVoce.ElementoPerequativo).Importo); // 12 mesi nel 2025
        Assert.Equal(9.49m, Inps.Aliquote(SettoreInps.Industria, 60, Qualifica.Operaio, false).Dipendente);
        Assert.Equal(31.58m, Inps.Aliquote(SettoreInps.Industria, 60, Qualifica.Operaio, false).Datore);
        Assert.Contains(c.OneriDatore, o => o.Descrizione.StartsWith("Metasalute") && o.Importo == 13m);
        Assert.Equal("Fondo di Tesoreria INPS", c.DestinazioneTfr);
    }

    [Fact]
    public void Elemento_perequativo_escluso_con_contrattazione_aziendale()
    {
        var c = MotorePaghe.Calcola(new RichiestaCedolino
        {
            Anno = 2026, Mese = 6, Rapporto = Metalmeccanico(), Azienda = new DatiAzienda { ContrattazioneSecondoLivello = true },
        });
        Assert.DoesNotContain(c.Voci, v => v.Codice == CodiciVoce.ElementoPerequativo);
    }

    [Fact]
    public void Malattia_commercio_carenza_e_integrazione_al_75()
    {
        // 10 giorni lavorativi (80 ore): 3 al 100%, 7 al 75% di cui 50% INPS.
        var c = Calcola(Commercio(), 2026, 9, new VociVariabili { OreMalattia = 80 });
        var q = c.QuotaGiornaliera;
        Assert.Equal(-Math.Round(q * 10, 2), c.Voci.Single(v => v.Codice == CodiciVoce.AssenzaMalattia).Importo);
        var assenza = c.Voci.Single(v => v.Codice == CodiciVoce.AssenzaMalattia);
        Assert.Equal((80m, "ore"), (assenza.Quantita!.Value, assenza.Unita!)); // in busta le ore comunicate, non i giorni
        var inps = c.Voci.Single(v => v.Codice == CodiciVoce.MalattiaInps);
        var azienda = c.Voci.Single(v => v.Codice == CodiciVoce.MalattiaAzienda);
        Assert.Equal(Math.Round(q * 7 * 0.5m, 2), inps.Importo);
        Assert.Equal(Imponibilita.SoloFiscale, inps.Imponibilita);
        Assert.Equal(Math.Round(q * (3 + 7 * 0.75m), 2), inps.Importo + azienda.Importo);
    }

    [Fact]
    public void Assunzione_a_meta_mese_in_ventiseiesimi()
    {
        // Dal 16 settembre 2026 (mercoledì): 13 giornate non domenicali su 26.
        var c = Calcola(Commercio(inizio: new DateOnly(2026, 9, 16)), 2026, 9);
        Assert.Equal(Math.Round(1257.46m * 13 / 26, 2), c.Voci.Single(v => v.Codice == CodiciVoce.PagaBase).Importo);
        Assert.Equal(15, c.GiorniRapporto);
    }

    [Fact]
    public void Part_time_riproporziona_retribuzione_non_la_paga_oraria()
    {
        var c = Calcola(Commercio(pt: 50), 2026, 9);
        Assert.Equal(Math.Round(1257.46m * 0.5m, 2), c.Voci.Single(v => v.Codice == CodiciVoce.PagaBase).Importo);
        Assert.Equal(Calcola(Commercio(), 2026, 9).QuotaOraria, c.QuotaOraria);
    }

    [Fact]
    public void Reddito_basso_somma_cuneo_e_trattamento_integrativo()
    {
        var c = Calcola(Commercio("VII", pt: 70), 2026, 9); // reddito ~12.400 €, imposta capiente
        Assert.True(c.SommaCuneo > 0);
        Assert.Equal(Math.Round(1200m * 30 / 365, 2), c.TrattamentoIntegrativo);
        Assert.Contains(c.Voci, v => v.Codice == CodiciVoce.SommaCuneo && v.Imponibilita == Imponibilita.Esente);
    }

    [Fact]
    public void Anno_intero_commercio_conguaglio_pari_all_imposta_annua()
    {
        var fisco = new DatiFiscali { RegioneResidenza = Regione.Lombardia, Comune = AddizionaliComunali.Trova("Milano", "MI", 2026) };
        var anno = ElaborazioneAnnua.Elabora(2026, 12, Commercio(), new DatiAzienda { NumeroDipendenti = 10 }, fisco, _ => VociVariabili.Nessuna);
        Assert.Equal(14, anno.Count);
        Assert.Single(anno, c => c.Tipo == TipoCedolino.Quattordicesima && c.Mese == 7);
        Assert.Single(anno, c => c.Tipo == TipoCedolino.Tredicesima && c.Mese == 12);
        var dicembre = anno[^1];
        Assert.NotNull(dicembre.ConguaglioIrpef);
        var p = dicembre.Progressivi;
        Assert.Equal(dicembre.Fisco.ImpostaNetta, p.IrpefTrattenuta);
        Assert.Equal(365, p.GiorniDetrazione);
        Assert.True(dicembre.AddizionaleRegionaleAnno > 0);
        Assert.True(dicembre.AddizionaleComunaleAnno > 0); // Milano 0,8% oltre 23.000 €
    }

    [Fact]
    public void Cessazione_paga_ratei_e_conguaglia()
    {
        var r = Commercio(tipo: TipoContratto.TempoDeterminato, inizio: new DateOnly(2026, 1, 1), fine: new DateOnly(2026, 4, 30));
        var anno = ElaborazioneAnnua.Elabora(2026, 12, r, new DatiAzienda(), new DatiFiscali(), _ => VociVariabili.Nessuna);
        Assert.Equal(TipoCedolino.Ordinario, anno[^1].Tipo);
        Assert.Equal(4, anno[^1].Mese);
        var tredicesima = anno.Single(c => c.Tipo == TipoCedolino.Tredicesima);
        Assert.Equal(Math.Round(tredicesima.RetribuzioneMensile * 4 / 12, 2), tredicesima.Lordo);
        Assert.Contains(anno, c => c.Tipo == TipoCedolino.Quattordicesima);
        Assert.NotNull(anno[^1].ConguaglioIrpef);
        Assert.Contains(anno[0].OneriDatore, o => o.Descrizione.Contains("contratti a termine"));
    }

    [Fact]
    public void Scaglioni_irpef_2026_e_2025()
    {
        Assert.Equal(18_000m, Irpef.Imposta(60_000, Irpef.Scaglioni(2026)));
        Assert.Equal(18_440m, Irpef.Imposta(60_000, Irpef.Scaglioni(2025)));
        Assert.Equal(1_500m, Irpef.Imposta(5_000, Irpef.Scaglioni(2026), 12)); // scaglioni mensilizzati
    }

    [Fact]
    public void Detrazioni_familiari()
    {
        Assert.Equal(690m, Irpef.DetrazioneConiuge(20_000));
        Assert.Equal(710m, Irpef.DetrazioneConiuge(30_000));
        var oggi = new DateOnly(2026, 12, 31);
        var figli = new[]
        {
            new FamiliareFiscale(RelazioneFamiliare.Figlio, new DateOnly(2001, 1, 1), 100, false), // 25 anni: detrazione
            new FamiliareFiscale(RelazioneFamiliare.Figlio, new DateOnly(2010, 1, 1), 100, false), // 16 anni: assegno unico
        };
        Assert.Equal(550m, Irpef.DetrazioniFamiliari(40_000, figli, oggi).Figli); // 950 × 55.000 / 95.000
    }

    [Fact]
    public void Detrazione_lavoro_e_65_euro_non_riproporzionati()
    {
        Assert.Equal(1_955m, Irpef.DetrazioneLavoroDipendente(10_000));
        Assert.Equal(1_910m, Irpef.DetrazioneLavoroDipendente(28_000));
        Assert.Equal(65m, Irpef.MaggiorazioneDetrazioneLavoro(30_000));
        Assert.Equal(1_000m, Irpef.UlterioreDetrazioneCuneo(2026, 30_000));
        Assert.Equal(500m, Irpef.UlterioreDetrazioneCuneo(2026, 36_000));
        Assert.Equal(4.8m, Irpef.PercentualeSommaCuneo(2026, 18_000));
    }

    [Theory]
    [InlineData(Regione.Lombardia, 30_000, 2026, 424.30)] // 184,50 + 205,40 + 34,40
    [InlineData(Regione.Lazio, 25_000, 2026, 432.50)] // sotto 28.000: 1,73% su tutto
    [InlineData(Regione.Trento, 29_000, 2026, 0)]
    [InlineData(Regione.FriuliVeneziaGiulia, 20_000, 2026, 246)] // 1,23% su tutto
    [InlineData(Regione.Puglia, 30_000, 2025, 418.00)] // 199,50 + 185,90 + 32,60
    public void Addizionale_regionale(Regione regione, decimal reddito, int anno, decimal attesa) =>
        Assert.Equal(attesa, AddizionaliRegionali.Calcola(regione, reddito, anno));

    [Fact]
    public void Addizionale_comunale_dal_file_mef()
    {
        var milano = AddizionaliComunali.Trova("Milano", "MI", 2026)!;
        Assert.Equal(23_000m, milano.Esenzione);
        Assert.Equal(0, milano.Calcola(22_000));
        Assert.Equal(200m, milano.Calcola(25_000)); // sopra soglia: 0,8% su tutto
        Assert.NotNull(AddizionaliComunali.Trova("forlì", "FC", 2026));
        Assert.Null(AddizionaliComunali.Trova("Milano", "RM", 2026));
    }

    [Theory]
    [InlineData("Commercio – Terziario Confcommercio", "H011")]
    [InlineData("CCNL Metalmeccanici industria", "C011")]
    [InlineData("h011", "H011")]
    public void Riconoscimento_ccnl(string testo, string codice) => Assert.Equal(codice, CatalogoCcnl.Riconosci(testo)!.CodiceCnel);

    [Theory]
    [InlineData("4", "IV")]
    [InlineData("IV livello", "IV")]
    [InlineData("Quadro", "Q")]
    public void Livelli_commercio(string testo, string livello) => Assert.Equal(livello, CcnlCommercio.Definizione.NormalizzaLivello(testo));

    [Theory]
    [InlineData("5S", "B1")]
    [InlineData("5°", "C3")]
    [InlineData("c3", "C3")]
    [InlineData("8Q", "A1")]
    public void Livelli_metalmeccanico_vecchia_e_nuova_classificazione(string testo, string livello) =>
        Assert.Equal(livello, CcnlMetalmeccanico.Definizione.NormalizzaLivello(testo));

    [Fact]
    public void Contributo_aggiuntivo_oltre_la_prima_fascia()
    {
        var c = Calcola(Commercio("Q", ral: 14 * 6_000m), 2026, 1);
        // Fascia mensile 2026: 56.224 / 12 = 4.685,33 €; imponibile 6.000 €.
        Assert.Equal(Math.Round((6_000m - 56_224m / 12) * 0.01m, 2), c.Voci.Single(v => v.Codice == CodiciVoce.ContributoAggiuntivo).Importo);
    }
}

public class CcnlCedTests
{
    private static DatiRapporto Ced(string livello, DateOnly inizio) => new()
    {
        Ccnl = CcnlCed.Definizione, Livello = livello, Qualifica = CcnlCed.Definizione.QualificaPredefinita(livello),
        Tipo = TipoContratto.TempoIndeterminato, DataInizio = inizio, RetribuzioneLordaAnnua = 0, MensilitaContratto = 14,
    };

    private static Cedolino Calcola(DatiRapporto r, int anno, int mese) =>
        MotorePaghe.Calcola(new RichiestaCedolino { Anno = anno, Mese = mese, Rapporto = r, Azienda = new DatiAzienda { NumeroDipendenti = 8 } });

    [Fact]
    public void Terzo_livello_tranche_di_giugno_2026_senza_scatti_per_i_nuovi_assunti()
    {
        Assert.Equal(1861.71m, Calcola(Ced("III", new(2020, 1, 1)), 2026, 5).RetribuzioneMensile);
        var c = Calcola(Ced("III", new(2020, 1, 1)), 2026, 6);
        Assert.Equal(1907.12m, c.RetribuzioneMensile);
        Assert.Equal(0, c.ScattiMaturati); // assunto dopo il 31.12.2018
        Assert.Equal(11.02m, c.QuotaOraria); // 1907,12 / 173
        Assert.Contains(c.Voci, v => v.Descrizione.StartsWith("EBCE") && v.Importo == 4m);
        Assert.Contains(c.Voci, v => v.Descrizione.StartsWith("Fondo EASI") && v.Importo == 2.50m);
        Assert.Contains(c.OneriDatore, o => o.Descrizione.StartsWith("Fondo EASI") && o.Importo == 17m);
    }

    [Fact]
    public void Scatti_solo_per_chi_era_in_forza_nel_2018()
    {
        var c = Calcola(Ced("III", new(2015, 1, 1)), 2026, 6);
        Assert.Equal(5, c.ScattiMaturati);
        Assert.Equal(1907.12m + 5 * 33m, c.RetribuzioneMensile);
    }

    [Fact]
    public void Indennita_di_funzione_dei_quadri_sale_a_settembre()
    {
        Assert.Equal(2764.28m + 250m, Calcola(Ced("Q", new(2020, 1, 1)), 2026, 8).RetribuzioneMensile);
        var c = Calcola(Ced("Q", new(2020, 1, 1)), 2026, 9);
        Assert.Equal(2764.28m + 258m, c.RetribuzioneMensile);
        Assert.Equal(Qualifica.Quadro, c.Qualifica);
        Assert.Contains(c.Voci, v => v.Descrizione == "Indennità di funzione quadri" && v.Importo == 258m);
    }

    [Theory]
    [InlineData("3S", "IIIS")]
    [InlineData("III super", "IIIS")]
    [InlineData("Quadri di direzione", "QD")]
    [InlineData("5", "V")]
    public void Livelli_ced(string testo, string livello) => Assert.Equal(livello, CcnlCed.Definizione.NormalizzaLivello(testo));

    [Fact]
    public void Anno_ced_con_quattordicesima_e_conguaglio()
    {
        var anno = ElaborazioneAnnua.Elabora(2026, 12, Ced("IV", new(2022, 3, 1)), new DatiAzienda(), new DatiFiscali(), _ => VociVariabili.Nessuna);
        Assert.Equal(14, anno.Count);
        Assert.Equal(anno[^1].Fisco.ImpostaNetta, anno[^1].Progressivi.IrpefTrattenuta);
        Assert.Equal("H601", CatalogoCcnl.Riconosci("h601")!.CodiceCnel);
        Assert.Equal("H601", CatalogoCcnl.Riconosci("CED")!.CodiceCnel);
    }
}

public class ArchivioCnelTests
{
    [Fact]
    public void Elenco_completo_con_i_ccnl_gestiti()
    {
        Assert.True(ArchivioCnel.Tutti.Count > 500);
        Assert.True(ArchivioCnel.Trova("h011")!.Gestito);
        Assert.True(ArchivioCnel.Trova("C011")!.Gestito);
        Assert.Null(ArchivioCnel.Trova("Commercio"));
    }

    [Fact]
    public void Senza_testo_propone_i_gestiti_e_con_il_codice_lo_mette_primo()
    {
        Assert.Equal(["C011", "H011", "H601"], ArchivioCnel.Cerca("").Select(v => v.Codice));
        Assert.Equal("H011", ArchivioCnel.Cerca("h011")[0].Codice);
        Assert.Contains(ArchivioCnel.Cerca("metalmeccanico"), v => v.Codice == "C011");
        Assert.Contains(ArchivioCnel.Cerca("Confcommercio terziario"), v => v.Codice == "H011");
    }

    [Fact]
    public void Descrizione_di_un_valore_vecchio_scritto_a_mano() =>
        Assert.Equal("Commercio", ArchivioCnel.Descrizione("Commercio"));
}

public class AgevolazioniRegionaliTests
{
    private static FamiliareFiscale Figlio(int anno, bool disabile = false, int perc = 100) =>
        new(RelazioneFamiliare.Figlio, new DateOnly(anno, 1, 1), perc, disabile);

    [Fact]
    public void Trento_246_euro_per_figlio_senza_credito() =>
        Assert.Equal(0m, AddizionaliRegionali.Calcola(Regione.Trento, 40_000, 2026, [Figlio(2015), Figlio(2018)])); // 492 − 2×246 = 0

    [Fact]
    public void Campania_30_euro_per_figlio_con_almeno_due_figli_fino_a_28000() =>
        Assert.Equal(495.50m, AddizionaliRegionali.Calcola(Regione.Campania, 25_000, 2026, [Figlio(2015), Figlio(2018)])); // 555,50 − 60

    [Fact]
    public void Sardegna_200_euro_per_figlio_minorenne()
    {
        Assert.Equal(169m, AddizionaliRegionali.Calcola(Regione.Sardegna, 30_000, 2026, [Figlio(2016)])); // 369 − 200
        Assert.Equal(369m, AddizionaliRegionali.Calcola(Regione.Sardegna, 30_000, 2026, [Figlio(2000)])); // maggiorenne: niente
    }

    [Fact]
    public void Veneto_e_Marche_aliquota_agevolata_con_familiare_disabile()
    {
        Assert.Equal(270m, AddizionaliRegionali.Calcola(Regione.Veneto, 30_000, 2026, [Figlio(2010, disabile: true)])); // 0,9%
        Assert.Equal(369m, AddizionaliRegionali.Calcola(Regione.Marche, 30_000, 2026, [Figlio(2010, disabile: true)])); // 1,23% su tutto
    }

    [Fact]
    public void Percentuale_di_carico_al_50() =>
        Assert.Equal(246.01m, AddizionaliRegionali.Calcola(Regione.Trento, 30_001, 2026, [Figlio(2015, perc: 50)])); // 369,01 − 246 × 50%
}

public class MassimaleTests
{
    private static DatiRapporto Quadro(bool massimale) => new()
    {
        Ccnl = CcnlCommercio.Definizione, Livello = "Q", Qualifica = Qualifica.Quadro, Tipo = TipoContratto.TempoIndeterminato,
        DataInizio = new DateOnly(2020, 1, 1), RetribuzioneLordaAnnua = 180_000m, MensilitaContratto = 14, SoggettoMassimale = massimale,
    };

    [Fact]
    public void Con_il_massimale_l_imponibile_annuo_si_ferma_al_tetto()
    {
        var con = ElaborazioneAnnua.Elabora(2026, 12, Quadro(true), new DatiAzienda(), new DatiFiscali(), _ => VociVariabili.Nessuna);
        Assert.Equal(122_295m, con[^1].Progressivi.ImponibileInps);
        Assert.Contains(con, c => c.Avvisi.Any(a => a.Contains("massimale contributivo")));
        Assert.Contains(con, c => c.ImponibileInps == 0); // dopo il tetto, mesi senza contributi
        var senza = ElaborazioneAnnua.Elabora(2026, 12, Quadro(false), new DatiAzienda(), new DatiFiscali(), _ => VociVariabili.Nessuna);
        Assert.True(senza[^1].Progressivi.ImponibileInps > 170_000m);
    }

    [Theory]
    [InlineData(1975, null, false)]
    [InlineData(1985, null, true)]
    [InlineData(1985, false, false)]
    [InlineData(1970, true, true)]
    public void Stima_dall_eta_o_valore_indicato(int nascita, bool? indicato, bool atteso)
    {
        var d = new Dipendente(Guid.NewGuid(), "A", "B", CL.Domain.ValueObjects.CodiceFiscale.Parse("RSSMRA85T10A562S"), new DateOnly(nascita, 1, 1));
        d.ImpostaContributiDal1996(indicato);
        Assert.Equal(atteso, d.SoggettoMassimale);
    }
}

public class TassazioniAgevolateTests
{
    private static RichiestaCedolino Richiesta(int anno, decimal? redditoPrec, VociVariabili? voci = null, bool rinuncia = false) => new()
    {
        Anno = anno, Mese = 3,
        Rapporto = new DatiRapporto
        {
            Ccnl = CcnlCommercio.Definizione, Livello = "IV", Qualifica = Qualifica.Impiegato, Tipo = TipoContratto.TempoIndeterminato,
            DataInizio = new DateOnly(2020, 1, 1), RetribuzioneLordaAnnua = 0, MensilitaContratto = 14,
        },
        Fisco = new DatiFiscali { RedditoLavoroAnnoPrecedente = redditoPrec, RinunciaAgevolazioni = rinuncia },
        Voci = voci ?? VociVariabili.Nessuna,
    };

    private static VoceCedolino? Voce(Cedolino c, string codice) => c.Voci.SingleOrDefault(v => v.Codice == codice);

    [Fact]
    public void Aumenti_da_rinnovo_al_5_per_cento_fuori_dall_imponibile_irpef()
    {
        var agevolato = MotorePaghe.Calcola(Richiesta(2026, 25_000m));
        var ordinario = MotorePaghe.Calcola(Richiesta(2026, 25_000m, rinuncia: true));
        var v = Voce(agevolato, CodiciVoce.SostitutivaRinnovi);
        Assert.NotNull(v);
        // Aumento commercio IV dal rinnovo 2024: 1.257,46 − 1.122,46 = 135,00 lordi, al netto dei contributi del dipendente.
        Assert.Equal(Math.Round(135.00m * (1 - agevolato.ContributiDipendente / agevolato.ImponibileInps), 2), v.Quantita);
        Assert.Equal(Math.Round(v.Quantita!.Value * 0.05m, 2), v.Importo);
        Assert.Equal(ordinario.Fisco.Imponibile - v.Quantita, agevolato.Fisco.Imponibile);
        Assert.True(agevolato.Netto > ordinario.Netto);
        Assert.Null(Voce(ordinario, CodiciVoce.SostitutivaRinnovi));
        Assert.Contains(ordinario.Avvisi, a => a.Contains("rinunciato"));
    }

    [Fact]
    public void Sopra_la_soglia_di_reddito_o_senza_reddito_noto_non_si_applica()
    {
        var oltre = MotorePaghe.Calcola(Richiesta(2026, 34_000m));
        Assert.Null(Voce(oltre, CodiciVoce.SostitutivaRinnovi));
        Assert.Contains(oltre.Avvisi, a => a.Contains("33.000"));
        var ignoto = MotorePaghe.Calcola(Richiesta(2026, null));
        Assert.Null(Voce(ignoto, CodiciVoce.SostitutivaRinnovi));
        Assert.Contains(ignoto.Avvisi, a => a.Contains("non noto"));
        Assert.Null(Voce(MotorePaghe.Calcola(Richiesta(2025, 25_000m)), CodiciVoce.SostitutivaRinnovi));
    }

    [Fact]
    public void Festivo_e_notturno_al_15_per_cento_fino_a_1500_euro_l_anno()
    {
        var voci = new VociVariabili { OreStraordinarioFestivo = 20, MaggiorazioniNotturneTurno = 100 };
        var anno = ElaborazioneAnnua.Elabora(2026, 12, Richiesta(2026, 30_000m).Rapporto, new DatiAzienda(),
            new DatiFiscali { RedditoLavoroAnnoPrecedente = 30_000m }, _ => voci);
        Assert.Equal(1_500m, anno[^1].Progressivi.NotturniFestiviAgevolati);
        Assert.Contains(anno, c => c.Avvisi.Any(a => a.Contains("limite annuo di 1.500")));
        var primo = anno[0];
        var v = Voce(primo, CodiciVoce.SostitutivaNotturniFestivi)!;
        Assert.Equal(Math.Round(v.Quantita!.Value * 0.15m, 2), v.Importo);
    }

    [Fact]
    public void Premio_di_risultato_all_1_per_cento_solo_con_accordo()
    {
        var con = MotorePaghe.Calcola(Richiesta(2026, 50_000m, new VociVariabili { Premi = 1_000m, PremiDiRisultato = true }));
        var v = Voce(con, CodiciVoce.SostitutivaPremi)!;
        Assert.Equal(Math.Round(v.Quantita!.Value * 0.01m, 2), v.Importo);
        Assert.Equal(1_000m, con.PremiAgevolati);
        var senza = MotorePaghe.Calcola(Richiesta(2026, 50_000m, new VociVariabili { Premi = 1_000m }));
        Assert.Null(Voce(senza, CodiciVoce.SostitutivaPremi));
    }
}

public class EsoneriTests
{
    private static DatiRapporto Rapporto(EsoneroRapporto? esonero, decimal partTime = 100) => new()
    {
        Ccnl = CcnlCommercio.Definizione, Livello = "IV", Qualifica = Qualifica.Impiegato, Tipo = TipoContratto.TempoIndeterminato,
        DataInizio = new DateOnly(2025, 1, 1), RetribuzioneLordaAnnua = 0, MensilitaContratto = 14, PercentualePartTime = partTime,
        Esonero = esonero,
    };

    private static Cedolino Marzo(DatiRapporto rap) => MotorePaghe.Calcola(new RichiestaCedolino { Anno = 2026, Mese = 3, Rapporto = rap });

    [Fact]
    public void Bonus_giovani_toglie_i_contributi_azienda_fino_a_500_euro_e_si_dimezza_col_part_time()
    {
        var senza = Marzo(Rapporto(null));
        var pieno = Marzo(Rapporto(new EsoneroRapporto(TipoEsonero.BonusGiovani, new DateOnly(2025, 1, 1))));
        Assert.Equal(500m, pieno.Esonero);
        Assert.Equal(senza.ContributiDatore - 500m, pieno.ContributiDatore);
        Assert.Equal(senza.Netto, pieno.Netto);
        var meta = Marzo(Rapporto(new EsoneroRapporto(TipoEsonero.BonusGiovani, new DateOnly(2025, 1, 1)), 50));
        Assert.True(meta.Esonero <= 250m);
    }

    [Fact]
    public void Esonero_iniziato_a_meta_mese_tetto_in_trentunesimi_e_finito_dopo_la_durata()
    {
        var c = Marzo(Rapporto(new EsoneroRapporto(TipoEsonero.BonusGiovani, new DateOnly(2026, 3, 16))));
        Assert.Equal(Math.Round(500m / 31 * 16, 2), c.Esonero);
        var scaduto = Marzo(Rapporto(new EsoneroRapporto(TipoEsonero.BonusGiovani, new DateOnly(2024, 1, 1))));
        Assert.Equal(0m, scaduto.Esonero); // 24 mesi finiti a dicembre 2025
    }

    [Fact]
    public void Madri_con_tre_figli_esonero_ivs_del_dipendente_imponibile_irpef()
    {
        var senza = Marzo(Rapporto(null));
        var madre = Marzo(Rapporto(new EsoneroRapporto(TipoEsonero.MadriTreFigli, new DateOnly(2025, 1, 1))));
        var atteso = Math.Min(250m, Math.Round(madre.ImponibileInps * 0.0919m, 2));
        Assert.Equal(atteso, madre.Esonero);
        Assert.Equal(senza.ContributiDipendente - atteso, madre.ContributiDipendente);
        Assert.Equal(senza.Fisco.Imponibile + atteso, madre.Fisco.Imponibile);
        Assert.Equal(senza.CostoAzienda, madre.CostoAzienda);
        Assert.True(madre.Netto > senza.Netto);
    }

    [Fact]
    public void A_dicembre_il_tetto_e_condiviso_con_la_tredicesima()
    {
        var anno = ElaborazioneAnnua.Elabora(2026, 12, Rapporto(new EsoneroRapporto(TipoEsonero.BonusGiovani, new DateOnly(2025, 1, 1))),
            new DatiAzienda(), new DatiFiscali(), _ => VociVariabili.Nessuna);
        Assert.Equal(500m, anno.Where(c => c.Mese == 12).Sum(c => c.Esonero));
        Assert.Equal(6_000m, anno[^1].Progressivi.Esonero);
    }
}
