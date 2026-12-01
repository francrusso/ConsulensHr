using CL.Domain.BustePaga;
using CL.Domain.Common;
using CL.Domain.Dipendenti;
using CL.Domain.Paghe.Ccnl;
using CL.Domain.Paghe.Normativa;

namespace CL.Domain.Paghe;

/// <summary>
/// Motore di calcolo del cedolino: dalla retribuzione contrattuale e dalle variabili del mese ricava competenze,
/// contributi INPS, IRPEF con detrazioni e cuneo fiscale, addizionali, netto, TFR e costo azienda.
/// È deterministico e senza stato: i progressivi dei mesi precedenti arrivano nella richiesta
/// (li accumula <see cref="ElaborazioneAnnua"/>).
/// </summary>
public static class MotorePaghe
{
    public static Cedolino Calcola(RichiestaCedolino r) => r.Tipo switch
    {
        TipoCedolino.Ordinario => Ordinario(r),
        TipoCedolino.Tredicesima or TipoCedolino.Quattordicesima => MensilitaAggiuntiva(r),
        _ => throw new DomainException("Il motore calcola solo cedolini mensili, tredicesima e quattordicesima."),
    };

    // ───────────────────────── Retribuzione contrattuale ─────────────────────────

    /// <summary>Elementi mensili della retribuzione (già riproporzionati al part-time).</summary>
    private sealed record Retribuzione(ElementiRetributivi Minimi, decimal Scatti, int NumeroScatti, decimal Superminimo, decimal Fattore)
    {
        public decimal PagaBase => A(Minimi.Minimo * Fattore);
        public decimal Contingenza => A(Minimi.Contingenza * Fattore);
        public decimal Edr => A(Minimi.Edr * Fattore);
        public decimal ScattiPt => A(Scatti * Fattore);
        public decimal Totale => PagaBase + Contingenza + Edr + ScattiPt + Superminimo;
    }

    private static Retribuzione RetribuzioneAl(DatiRapporto rap, DateOnly data, Cedolino? c)
    {
        var ccnl = rap.Ccnl;
        var minimi = ccnl.Minimi(rap.Livello, data);
        var n = ccnl.ScattiMaturati(rap.InizioAnzianita ?? rap.DataInizio, data);
        var scatti = n * ccnl.ImportoScatto.GetValueOrDefault(rap.Livello);
        var tabellare = A((minimi.Totale + scatti) * rap.FattorePartTime);
        var pattuita = rap.MensilitaContratto > 0 ? A(rap.RetribuzioneLordaAnnua / rap.MensilitaContratto) : 0;
        var superminimo = Math.Max(0, pattuita - tabellare);
        if (c is not null)
        {
            if (pattuita > 0 && pattuita < tabellare - 0.5m)
                c.Avvisi.Add($"La retribuzione pattuita ({pattuita:N2} € al mese) è sotto i minimi del CCNL ({tabellare:N2} €): il cedolino applica i minimi.");
            if (rap.MensilitaContratto != ccnl.Mensilita)
                c.Avvisi.Add($"Il contratto indica {rap.MensilitaContratto} mensilità, il CCNL ne prevede {ccnl.Mensilita}: la retribuzione mensile è la RAL divisa per {rap.MensilitaContratto}.");
        }
        return new Retribuzione(minimi, scatti, n, superminimo, rap.FattorePartTime);
    }

    // ───────────────────────── Cedolino ordinario ─────────────────────────

    private static Cedolino Ordinario(RichiestaCedolino r)
    {
        var rap = r.Rapporto;
        var ccnl = rap.Ccnl;
        var giorniRapporto = rap.GiorniNelPeriodo(r.PrimoGiorno, r.UltimoGiorno);
        if (giorniRapporto == 0) throw new DomainException($"Nel mese {r.Mese}/{r.Anno} il rapporto di lavoro non è in corso.");

        var c = Nuovo(r);
        c.GiorniRapporto = giorniRapporto;
        var ret = RetribuzioneAl(rap, r.PrimoGiorno, c);
        c.ScattiMaturati = ret.NumeroScatti;
        c.RetribuzioneMensile = ret.Totale;
        // Quota oraria sul full-time (la paga oraria non cambia col part-time); giornaliera in 26esimi.
        c.QuotaOraria = A(rap.FattorePartTime > 0 ? ret.Totale / rap.FattorePartTime / ccnl.DivisoreOrario : 0);
        c.QuotaGiornaliera = A(ret.Totale / ccnl.DivisoreGiornaliero);

        // Mese iniziato o finito a metà: retribuzione in 26esimi per le giornate (escluse le domeniche) del rapporto.
        var giorniMese = DateTime.DaysInMonth(r.Anno, r.Mese);
        var frazione = 1m;
        if (giorniRapporto < giorniMese)
        {
            var giornate = GiornateNonDomenicali(Max(rap.DataInizio, r.PrimoGiorno), Min(rap.DataFine ?? r.UltimoGiorno, r.UltimoGiorno));
            frazione = Math.Min(1, giornate / ccnl.DivisoreGiornaliero);
        }
        string Desc(string d) => frazione < 1 ? $"{d} ({frazione * ccnl.DivisoreGiornaliero:0}/26)" : d;
        Competenza(c, CodiciVoce.PagaBase, Desc("Paga base"), A(ret.PagaBase * frazione));
        Competenza(c, CodiciVoce.Contingenza, Desc("Indennità di contingenza"), A(ret.Contingenza * frazione));
        if (ret.Edr > 0) Competenza(c, CodiciVoce.Edr, Desc(ccnl.NomeEdr ?? (ccnl.Settore == SettoreInps.Terziario ? "Terzo elemento ed elementi distinti" : "Elemento distinto della retribuzione")), A(ret.Edr * frazione));
        if (ret.ScattiPt > 0) Competenza(c, CodiciVoce.Scatti, Desc($"Scatti di anzianità ({ret.NumeroScatti})"), A(ret.ScattiPt * frazione));
        if (ret.Superminimo > 0) Competenza(c, CodiciVoce.Superminimo, Desc("Superminimo individuale"), A(ret.Superminimo * frazione));
        var retribuzioneOrdinaria = c.TotaleCompetenze;

        var v = r.Voci;
        if (v.OreNonRetribuite > 0)
            Trattenuta(c, CodiciVoce.OreNonRetribuite, "Ore di assenza non retribuita", A(v.OreNonRetribuite * c.QuotaOraria), v.OreNonRetribuite, "ore", c.QuotaOraria, competenzaNegativa: true);

        if (v.OreMalattia > 0) Malattia(c, r, v.OreMalattia);

        if (v.OreStraordinario > 0)
        {
            var b = A(c.QuotaOraria * (1 + ccnl.Maggiorazioni.StraordinarioFeriale / 100m));
            Competenza(c, CodiciVoce.Straordinario, $"Lavoro straordinario +{ccnl.Maggiorazioni.StraordinarioFeriale:0.##}%", A(b * v.OreStraordinario), v.OreStraordinario, "ore", b);
        }
        if (v.OreStraordinarioFestivo > 0)
        {
            var b = A(c.QuotaOraria * (1 + ccnl.Maggiorazioni.StraordinarioFestivo / 100m));
            Competenza(c, CodiciVoce.StraordinarioFestivo, $"Straordinario festivo +{ccnl.Maggiorazioni.StraordinarioFestivo:0.##}%", A(b * v.OreStraordinarioFestivo), v.OreStraordinarioFestivo, "ore", b);
        }
        if (v.MaggiorazioniNotturneTurno > 0) Competenza(c, CodiciVoce.MaggiorazioniNotturne, "Maggiorazioni notturne, festive e di turno", A(v.MaggiorazioniNotturneTurno));
        if (v.Premi > 0) Competenza(c, CodiciVoce.Premi, v.PremiDiRisultato ? "Premio di risultato" : "Premi e gratifiche", A(v.Premi));

        if (ccnl.ElementoPerequativoAnnuo > 0 && r.Mese == ccnl.MeseElementoPerequativo)
        {
            if (r.Azienda.ContrattazioneSecondoLivello)
                c.Avvisi.Add("Elemento perequativo non erogato: l'azienda applica una contrattazione di secondo livello.");
            else
            {
                // Spetta ai lavoratori in forza a giugno, in dodicesimi per i mesi di servizio dell'anno precedente.
                var mesi = MesiConAlmeno15Giorni(rap, new DateOnly(r.Anno - 1, 1, 1), new DateOnly(r.Anno - 1, 12, 31));
                if (mesi > 0)
                    Competenza(c, CodiciVoce.ElementoPerequativo, $"Elemento perequativo ({mesi}/12)",
                        A(ccnl.ElementoPerequativoAnnuo * mesi / 12m * rap.FattorePartTime));
            }
        }

        var dettagli = Fisco.Parametri(r.Anno);
        if (v.BuoniPasto > 0 && v.ValoreBuonoPasto > 0)
        {
            var soglia = v.BuoniPastoElettronici ? dettagli.BuonoPastoElettronico : dettagli.BuonoPastoCartaceo;
            var eccedenza = Math.Max(0, v.ValoreBuonoPasto - soglia);
            if (eccedenza > 0)
                Figurativa(c, CodiciVoce.BuoniPasto, $"Buoni pasto: quota oltre {soglia:N2} €", A(eccedenza * v.BuoniPasto), v.BuoniPasto, "n.", eccedenza);
        }

        var figliACarico = r.Fisco.Familiari.Any(f => f.Relazione == RelazioneFamiliare.Figlio);
        foreach (var x in v.Ricorrenti.Where(x => x.Tipo.IsBenefit() && x.Importo > 0))
        {
            if (x.Tipo == TipoTrattenuta.AutoAziendale) { Figurativa(c, CodiciVoce.FringeBenefit, x.Descrizione, A(x.Importo)); continue; }
            // Fringe benefit: esenti finché il totale dell'anno resta entro la soglia; superata, tutto l'anno diventa imponibile.
            var soglia = figliACarico ? dettagli.SogliaFringeConFigli : dettagli.SogliaFringe;
            var prima = r.Progressivi.FringeBenefit;
            var dopo = prima + x.Importo;
            if (dopo <= soglia)
                Competenza(c, CodiciVoce.FringeBenefit, $"{x.Descrizione} (esente, {dopo:N2} su {soglia:N0} € annui)", 0, imp: Imponibilita.Esente);
            else
                Figurativa(c, CodiciVoce.FringeBenefit, prima <= soglia && prima > 0 ? $"{x.Descrizione} (soglia superata: imponibili anche i mesi precedenti)" : x.Descrizione,
                    A(prima <= soglia ? dopo : x.Importo));
        }

        if (v.Rimborsi > 0) Competenza(c, CodiciVoce.Rimborsi, "Rimborsi spese", A(v.Rimborsi), imp: Imponibilita.Esente);

        // ── Contributi INPS ──
        var parametri = Inps.Parametri(r.Anno);
        var aliquote = Inps.Aliquote(ccnl.Settore, r.Azienda.NumeroDipendenti, rap.Qualifica, rap.TempoDeterminato, AnnoApprendistato(rap, r.PrimoGiorno));
        var imponibile = Math.Round(c.Competenze.Where(x => x.Imponibilita == Imponibilita.Piena).Sum(x => x.Importo), 0, MidpointRounding.AwayFromZero);
        var minimale = Math.Round(parametri.MinimaleGiornaliero * ccnl.DivisoreGiornaliero * rap.FattorePartTime * frazione, 0, MidpointRounding.AwayFromZero);
        if (imponibile < minimale && v.OreNonRetribuite == 0 && v.OreMalattia == 0)
        {
            c.Avvisi.Add($"Imponibile sotto il minimale contributivo ({minimale:N0} €): i contributi si calcolano sul minimale.");
            imponibile = minimale;
        }
        imponibile = Massimale(c, r, imponibile, parametri);
        c.ImponibileInps = imponibile;
        var contributiDip = A(imponibile * aliquote.Dipendente / 100m);
        Trattenuta(c, CodiciVoce.ContributiInps, $"Contributi INPS a carico del dipendente {aliquote.Dipendente:0.00}%", contributiDip, imponibile, "€", aliquote.Dipendente);
        var aggiuntivo = ContributoAggiuntivo(r, imponibile, parametri);
        if (aggiuntivo > 0) Trattenuta(c, CodiciVoce.ContributoAggiuntivo, "Contributo aggiuntivo IVS 1% (oltre la prima fascia pensionabile)", aggiuntivo);
        c.ContributiDipendente = contributiDip + aggiuntivo;
        foreach (var comp in aliquote.Componenti.Where(x => x.Datore != 0))
            c.OneriDatore.Add(new OnereDatore(comp.Voce, imponibile, comp.Datore, A(imponibile * comp.Datore / 100m)));
        Esonero(c, r, aliquote);

        ContributiContrattuali(c, r, retribuzioneOrdinaria, frazione);

        // ── TFR ──
        Tfr(c, r, retribuzioneOrdinaria, parametri);

        // ── Tassazioni agevolate (imposte sostitutive) ──
        TassazioniAgevolate(c, r, A(AumentoRinnovo(rap, r.PrimoGiorno) * frazione));

        // ── IRPEF ──
        c.Fisco = Irpef(c, r);
        c.ImponibileFiscaleMese = c.Fisco.Imponibile;
        if (r.Conguaglio) ConguaglioFiscale(c, r);
        else
        {
            c.Irpef = c.Fisco.ImpostaNetta;
            if (c.Irpef > 0) Trattenuta(c, CodiciVoce.Irpef, "Ritenuta IRPEF", c.Irpef, c.Fisco.Imponibile, "€");
            if (c.SommaCuneo > 0) Competenza(c, CodiciVoce.SommaCuneo, "Somma esente cuneo fiscale (L. 207/2024)", c.SommaCuneo, imp: Imponibilita.Esente);
            if (c.TrattamentoIntegrativo > 0) Competenza(c, CodiciVoce.TrattamentoIntegrativo, "Trattamento integrativo (DL 3/2020)", c.TrattamentoIntegrativo, imp: Imponibilita.Esente);
        }

        Addizionali(c, r);

        // ── Trattenute varie ──
        if (v.Anticipi > 0) Trattenuta(c, CodiciVoce.Anticipi, "Recupero anticipi", A(v.Anticipi));
        foreach (var x in v.Ricorrenti.Where(x => !x.Tipo.IsBenefit() && x.Importo > 0))
            Trattenuta(c, CodiciVoce.TrattenuteVarie, x.Descrizione, A(x.Importo));

        c.Inail = A(c.ImponibileInps * r.Azienda.TassoInailPerMille / 1000m);
        if (r.Azienda.TassoInailPerMille == 0) c.Avvisi.Add("Tasso INAIL non indicato nel profilo dell'azienda: premio non calcolato nel costo.");
        if (c.Netto < 0) c.Avvisi.Add("Netto negativo: le trattenute superano le competenze, verificare anticipi e trattenute.");

        c.Progressivi = Accumula(r.Progressivi, c, ordinario: true);
        return c;
    }

    private static void Malattia(Cedolino c, RichiestaCedolino r, decimal ore)
    {
        var rap = r.Rapporto;
        var t = rap.Ccnl.Malattia;
        var giorni = rap.OreGiornaliere > 0 ? Math.Round(ore / rap.OreGiornaliere, 2) : 0;
        if (giorni <= 0) return;
        // Ipotesi: un solo evento che inizia nel mese. Giorni 1-3 di carenza, 4-20 e dal 21° con le percentuali del CCNL.
        var g13 = Math.Min(giorni, 3);
        var g420 = Math.Clamp(giorni - 3, 0, 17);
        var g21 = Math.Max(0, giorni - 20);
        var q = c.QuotaGiornaliera;
        // L'INPS indennizza operai e impiegati del terziario e gli operai dell'industria; non gli impiegati dell'industria.
        var coperturaInps = rap.Ccnl.Settore == SettoreInps.Terziario || rap.Qualifica is Qualifica.Operaio or Qualifica.Apprendista;
        var inps = coperturaInps ? A(q * (g420 * 0.50m + g21 * 0.6667m)) : 0;
        var spettante = A(q * (g13 * t.GiorniCarenza + g420 * t.Dal4Al20 + g21 * t.Dal21) / 100m);
        var azienda = Math.Max(0, spettante - inps);
        // In busta le quantità sono le ore comunicate (non i giorni ricavati), con la paga oraria equivalente come base.
        var baseOraria = A(q / rap.OreGiornaliere);
        var oreInps = Math.Round((giorni - g13) * rap.OreGiornaliere, 2);
        Trattenuta(c, CodiciVoce.AssenzaMalattia, "Assenza per malattia", A(q * giorni), ore, "ore", baseOraria, competenzaNegativa: true);
        if (inps > 0) Competenza(c, CodiciVoce.MalattiaInps, "Indennità di malattia a carico INPS", inps, oreInps, "ore", imp: Imponibilita.SoloFiscale);
        if (azienda > 0) Competenza(c, CodiciVoce.MalattiaAzienda, "Malattia a carico azienda (carenza e integrazione)", azienda, ore, "ore");
        if (inps > 0) c.Avvisi.Add("Indennità di malattia INPS anticipata dall'azienda: si recupera nella denuncia UniEmens. Calcolo con un solo evento iniziato nel mese.");
    }

    /// <summary>
    /// Massimale contributivo annuo (art. 2 c. 18 L. 335/1995) per chi ha il primo contributo dopo il 1995: oltre il tetto,
    /// cumulato da gennaio, non si versano contributi (né del dipendente né dell'azienda).
    /// </summary>
    private static decimal Massimale(Cedolino c, RichiestaCedolino r, decimal imponibile, ParametriInps p)
    {
        if (!r.Rapporto.SoggettoMassimale) return imponibile;
        var residuo = Math.Max(0, p.Massimale - r.Progressivi.ImponibileInps);
        if (imponibile <= residuo) return imponibile;
        c.Avvisi.Add($"Raggiunto il massimale contributivo annuo ({p.Massimale:N0} €): contributi solo su {residuo:N0} € di questo mese.");
        return residuo;
    }

    /// <summary>
    /// Esonero contributivo: percentuale dei contributi esonerabili, fino al tetto mensile. Il tetto si riduce col part-time
    /// e a 1/31 per giorno nei mesi coperti solo in parte, ed è condiviso con tredicesima e quattordicesima dello stesso mese.
    /// L'esonero sulla quota del dipendente aumenta il netto ed è imponibile IRPEF.
    /// </summary>
    private static void Esonero(Cedolino c, RichiestaCedolino r, AliquoteInps aliquote)
    {
        if (r.Rapporto.Esonero is not { } e || c.ImponibileInps <= 0) return;
        var regola = Esoneri.Regola(e.Tipo, r.Anno);
        var dal = Max(Max(e.Dal, r.Rapporto.DataInizio), r.PrimoGiorno);
        var al = Min(Min(e.Fine(r.Anno), r.Rapporto.DataFine ?? r.UltimoGiorno), r.UltimoGiorno);
        if (al < dal) return;
        var giorni = al.DayNumber - dal.DayNumber + 1;
        var tetto = (giorni >= DateTime.DaysInMonth(r.Anno, r.Mese) ? regola.TettoMensile : A(regola.TettoMensile / 31m * giorni)) * r.Rapporto.FattorePartTime;
        var giaUsato = r.Progressivi.MeseEsonero == r.Mese ? r.Progressivi.EsoneroNelMese : 0;
        var disponibile = Math.Max(0, A(tetto) - giaUsato);
        var aliquota = regola.QuotaDipendente ? Esoneri.AliquotaIvsDipendente(aliquote) : Esoneri.AliquotaEsonerabileDatore(aliquote);
        var esonerabile = A(c.ImponibileInps * aliquota / 100m * regola.Percentuale / 100m);
        var esonero = Math.Min(esonerabile, disponibile);
        if (esonero <= 0) return;
        if (esonero < esonerabile) c.Avvisi.Add($"{regola.Nome}: raggiunto il tetto del mese ({A(tetto):N2} €).");
        c.Esonero = esonero;
        if (regola.QuotaDipendente)
        {
            c.ContributiDipendente -= esonero;
            Competenza(c, CodiciVoce.EsoneroDipendente, regola.Nome, esonero, c.ImponibileInps, "€", imp: Imponibilita.Esente);
        }
        else
            c.OneriDatore.Add(new OnereDatore(regola.Nome, esonerabile, -regola.Percentuale, -esonero));
    }

    private static decimal ContributoAggiuntivo(RichiestaCedolino r, decimal imponibile, ParametriInps p)
    {
        // 1% sulla parte di imponibile annuo oltre la prima fascia pensionabile, con verifica progressiva mese per mese.
        var fasciaAlMese = p.PrimaFasciaAnnua / 12m * (r.Progressivi.MesiOrdinari + 1);
        var dovuto = A(Math.Max(0, r.Progressivi.ImponibileInps + imponibile - fasciaAlMese) * 0.01m);
        return Math.Max(0, dovuto - r.Progressivi.ContributoAggiuntivo);
    }

    private static void ContributiContrattuali(Cedolino c, RichiestaCedolino r, decimal retribuzioneOrdinaria, decimal frazione)
    {
        var rap = r.Rapporto;
        var ret = RetribuzioneAl(rap, r.PrimoGiorno, null);
        var baseMinimi = A((ret.Minimi.Minimo + ret.Minimi.Contingenza) * rap.FattorePartTime * frazione);
        foreach (var k in rap.Ccnl.Contributi.Where(k => k.SiApplica(rap.Qualifica) && k.ValidoIl(r.PrimoGiorno)))
        {
            if (k.SoloTempoIndeterminato && rap.Tipo != TipoContratto.TempoIndeterminato && rap.Tipo != TipoContratto.Apprendistato) continue;
            if (k.SoloAderentiFondoPensione && !rap.TfrAlFondo) continue;
            var b = k.Base == BaseContributo.MinimoContingenza ? baseMinimi : retribuzioneOrdinaria;
            var dip = A(k.DipendenteFisso + b * k.DipendentePercentuale / 100m);
            var dat = A(k.DatoreFisso + b * k.DatorePercentuale / 100m);
            if (dip > 0)
            {
                Trattenuta(c, k.SoloAderentiFondoPensione ? CodiciVoce.FondoPensione : CodiciVoce.ContributiContrattuali,
                    $"{k.Descrizione} – quota dipendente", dip);
                if (k.DeducibileDipendente || k.Solidarieta10) c.OneriDeducibili += dip;
            }
            if (dat > 0)
            {
                c.OneriDatore.Add(new OnereDatore(k.Descrizione, b, k.DatorePercentuale, dat));
                if (k.Solidarieta10) c.OneriDatore.Add(new OnereDatore($"Contributo di solidarietà 10% su {k.Descrizione}", dat, 10, A(dat * 0.10m)));
                // I versamenti del datore a fondi pensione sono reddito del dipendente ma deducibili: si neutralizzano a vicenda.
            }
        }
    }

    private static void Tfr(Cedolino c, RichiestaCedolino r, decimal retribuzioneUtile, ParametriInps p)
    {
        var rap = r.Rapporto;
        // Retribuzione utile: elementi ordinari (esclusi straordinari, premi, rimborsi e benefit); in malattia e per gli eventi
        // tutelati vale la retribuzione che sarebbe spettata (art. 2120 c. 3 c.c.), quindi non si tolgono le assenze per malattia.
        var nonRetribuite = c.Voci.Where(v => v.Codice == CodiciVoce.OreNonRetribuite).Sum(v => v.Importo);
        c.QuotaTfr = A(Math.Max(0, retribuzioneUtile - nonRetribuite) / 13.5m);
        c.ContributoTfr = A(c.ImponibileInps * p.ContributoTfr / 100m);
        c.DestinazioneTfr = rap.TfrAlFondo ? $"Fondo pensione{(rap.FondoPensione is { } f ? $" ({f})" : "")}"
            : r.Azienda.NumeroDipendenti >= 50 ? "Fondo di Tesoreria INPS" : "Azienda";
    }

    // ───────────────────────── Tassazioni agevolate ─────────────────────────

    /// <summary>Aumento mensile dei minimi dovuto all'ultimo rinnovo del CCNL (minimi alla data meno quelli del giorno prima della decorrenza).</summary>
    private static decimal AumentoRinnovo(DatiRapporto rap, DateOnly data)
    {
        if (rap.Ccnl.DecorrenzaRinnovo is not { } d || data < d) return 0;
        var prima = rap.Ccnl.Minimi(rap.Livello, d.AddDays(-1)).Totale;
        return A(Math.Max(0, rap.Ccnl.Minimi(rap.Livello, data).Totale - prima) * rap.FattorePartTime);
    }

    /// <summary>
    /// Imposte sostitutive della L. 199/2025 e dei premi di risultato: le somme agevolate, al netto dei contributi del
    /// dipendente, escono dall'imponibile IRPEF (e quindi dalle addizionali) e pagano l'aliquota agevolata.
    /// </summary>
    private static void TassazioniAgevolate(Cedolino c, RichiestaCedolino r, decimal aumentoRinnovo)
    {
        if (Normativa.TassazioniAgevolate.Parametri(r.Anno) is not { } par) return;
        var notturni = c.Competenze.Where(x => x.Codice is CodiciVoce.StraordinarioFestivo or CodiciVoce.MaggiorazioniNotturne).Sum(x => x.Importo);
        var premi = r.Voci.PremiDiRisultato ? c.Competenze.Where(x => x.Codice == CodiciVoce.Premi).Sum(x => x.Importo) : 0;
        if (par.Rinnovi is null) aumentoRinnovo = 0;
        if (par.NotturniFestivi is null) notturni = 0;
        if (par.Premi is null) premi = 0;
        if (aumentoRinnovo <= 0 && notturni <= 0 && premi <= 0) return;
        if (r.Fisco.RinunciaAgevolazioni)
        {
            c.Avvisi.Add("Il dipendente ha rinunciato alle tassazioni agevolate: aumenti da rinnovo, maggiorazioni e premi a tassazione ordinaria.");
            return;
        }
        if (r.Fisco.RedditoLavoroAnnoPrecedente is not { } reddito)
        {
            c.Avvisi.Add($"Reddito di lavoro dipendente {r.Anno - 1} non noto: tassazioni agevolate non applicate. Indicalo nella schermata.");
            return;
        }
        // Quota di contributi del dipendente sulla retribuzione imponibile: la base dell'imposta sostitutiva è al netto.
        var quotaContributi = c.ImponibileInps > 0 ? c.ContributiDipendente / c.ImponibileInps : 0;

        decimal Applica(Agevolazione? a, string codice, string cosa, decimal lordo, decimal usatoAnno)
        {
            if (a is null || lordo <= 0) return 0;
            if (reddito > a.SogliaReddito)
            {
                c.Avvisi.Add($"Tassazione agevolata {cosa} non spettante: reddito {r.Anno - 1} oltre {a.SogliaReddito:N0} €.");
                return 0;
            }
            var quota = a.Tetto is { } t ? Math.Min(lordo, Math.Max(0, t - usatoAnno)) : lordo;
            if (quota < lordo) c.Avvisi.Add($"Tassazione agevolata {cosa}: raggiunto il limite annuo di {a.Tetto:N0} €, la parte eccedente è tassata normalmente.");
            if (quota <= 0) return 0;
            var netto = A(quota * (1 - quotaContributi));
            var imposta = A(netto * a.Aliquota / 100m);
            c.ImponibileAgevolato += netto;
            c.ImpostaSostitutiva += imposta;
            if (imposta > 0) Trattenuta(c, codice, $"Imposta sostitutiva {a.Aliquota:0.##}% {cosa}", imposta, netto, "€", a.Aliquota);
            return quota;
        }

        Applica(par.Rinnovi, CodiciVoce.SostitutivaRinnovi, "sugli aumenti da rinnovo CCNL", aumentoRinnovo, 0);
        c.NotturniFestiviAgevolati = Applica(par.NotturniFestivi, CodiciVoce.SostitutivaNotturniFestivi, "su lavoro festivo, notturno e a turni",
            notturni, r.Progressivi.NotturniFestiviAgevolati);
        c.PremiAgevolati = Applica(par.Premi, CodiciVoce.SostitutivaPremi, "sul premio di risultato", premi, r.Progressivi.PremiAgevolati);
    }

    // ───────────────────────── IRPEF ─────────────────────────

    private static CalcoloFiscale Irpef(Cedolino c, RichiestaCedolino r)
    {
        // Le assenze sono competenze negative: la somma le comprende già.
        var imponibile = A(c.Competenze.Where(v => v.Imponibilita != Imponibilita.Esente).Sum(v => v.Importo)
                           - c.ContributiDipendente - c.OneriDeducibili - c.ImponibileAgevolato);
        imponibile = Math.Max(0, imponibile);
        var reddito = RedditoPresunto(r, c, imponibile);
        var giorni = c.GiorniRapporto;
        var lorda = Normativa.Irpef.Imposta(imponibile, Normativa.Irpef.Scaglioni(r.Anno), 12);
        var calcolo = new CalcoloFiscale { Imponibile = imponibile, RedditoAnnuoPresunto = reddito, ImpostaLorda = lorda };
        if (!r.Fisco.RichiedeDetrazioni)
        {
            c.Avvisi.Add("Il dipendente non ha chiesto le detrazioni: IRPEF senza detrazioni né cuneo fiscale.");
            return calcolo;
        }
        var detrLavoro = Normativa.Irpef.Rapporta(Normativa.Irpef.DetrazioneLavoroDipendente(reddito) + Normativa.Irpef.MaggiorazioneDetrazioneLavoro(reddito), giorni);
        var (figli, altri) = Normativa.Irpef.DetrazioniFamiliari(reddito, r.Fisco.Familiari, r.UltimoGiorno);
        var coniuge = r.Fisco.Familiari.FirstOrDefault(f => f.Relazione == RelazioneFamiliare.Coniuge);
        calcolo = calcolo with
        {
            DetrazioneLavoro = detrLavoro,
            DetrazioneConiuge = coniuge is null ? 0 : A(Normativa.Irpef.DetrazioneConiuge(reddito) * coniuge.PercentualeCarico / 100m / 12m),
            DetrazioneFigli = A(figli / 12m),
            DetrazioneAltri = A(altri / 12m),
            DetrazioneCuneo = Normativa.Irpef.Rapporta(Normativa.Irpef.UlterioreDetrazioneCuneo(r.Anno, reddito), giorni),
        };
        c.SommaCuneo = A(imponibile * Normativa.Irpef.PercentualeSommaCuneo(r.Anno, reddito) / 100m);
        // Trattamento integrativo mensile solo nella fascia fino a 15.000 € e con imposta capiente; tra 15.000 e 28.000 si valuta a conguaglio.
        if (reddito <= 15_000 && lorda > detrLavoro - Normativa.Irpef.Rapporta(75, giorni))
            c.TrattamentoIntegrativo = Normativa.Irpef.Rapporta(Normativa.Irpef.TrattamentoIntegrativoAnnuo, giorni);
        return calcolo;
    }

    /// <summary>
    /// Reddito annuo presunto per scegliere le fasce di detrazioni e cuneo: quello dichiarato, altrimenti la retribuzione
    /// contrattuale di un anno (mensilità del CCNL) al netto dei contributi, riproporzionata ai giorni di rapporto nell'anno.
    /// </summary>
    private static decimal RedditoPresunto(RichiestaCedolino r, Cedolino c, decimal imponibileMese)
    {
        if (r.Fisco.RedditoAnnuoPresunto is { } dichiarato) return dichiarato;
        var rap = r.Rapporto;
        var anno = new DateOnly(r.Anno, 1, 1);
        var fine = new DateOnly(r.Anno, 12, 31);
        var giorniAnno = rap.GiorniNelPeriodo(anno, fine);
        var aliquota = c.ImponibileInps > 0 ? c.ContributiDipendente / c.ImponibileInps : 0.0919m;
        var annuo = c.RetribuzioneMensile * rap.Ccnl.Mensilita * (1 - aliquota) * giorniAnno / (decimal)(fine.DayNumber - anno.DayNumber + 1);
        return A(Math.Max(annuo, imponibileMese));
    }

    /// <summary>Conguaglio di fine anno o di cessazione: imposta e benefici ricalcolati sull'anno intero, meno quanto già trattenuto o erogato.</summary>
    private static void ConguaglioFiscale(Cedolino c, RichiestaCedolino r)
    {
        var p = r.Progressivi;
        var reddito = p.ImponibileFiscale + c.Fisco.Imponibile;
        var giorni = Math.Min(365, p.GiorniDetrazione + c.GiorniRapporto);
        var mesi = p.MesiOrdinari + 1;
        var lorda = Normativa.Irpef.Imposta(reddito, Normativa.Irpef.Scaglioni(r.Anno));
        var annuo = new CalcoloFiscale { Imponibile = reddito, RedditoAnnuoPresunto = reddito, ImpostaLorda = lorda };
        decimal somma = 0, ti = 0;
        if (r.Fisco.RichiedeDetrazioni)
        {
            var lavoroPieno = Normativa.Irpef.Rapporta(Normativa.Irpef.DetrazioneLavoroDipendente(reddito), giorni);
            var lavoro = Math.Max(lavoroPieno, Normativa.Irpef.MinimoDetrazioneLavoro(reddito, r.Rapporto.TempoDeterminato))
                         + Normativa.Irpef.MaggiorazioneDetrazioneLavoro(reddito);
            var (figli, altri) = Normativa.Irpef.DetrazioniFamiliari(reddito, r.Fisco.Familiari, r.UltimoGiorno);
            var coniuge = r.Fisco.Familiari.FirstOrDefault(f => f.Relazione == RelazioneFamiliare.Coniuge);
            annuo = annuo with
            {
                DetrazioneLavoro = lavoro,
                DetrazioneConiuge = coniuge is null ? 0 : A(Normativa.Irpef.DetrazioneConiuge(reddito) * coniuge.PercentualeCarico / 100m * mesi / 12m),
                DetrazioneFigli = A(figli * mesi / 12m),
                DetrazioneAltri = A(altri * mesi / 12m),
                DetrazioneCuneo = Normativa.Irpef.Rapporta(Normativa.Irpef.UlterioreDetrazioneCuneo(r.Anno, reddito), giorni),
            };
            somma = A(reddito * Normativa.Irpef.PercentualeSommaCuneo(r.Anno, reddito) / 100m);
            var tiPieno = Normativa.Irpef.Rapporta(Normativa.Irpef.TrattamentoIntegrativoAnnuo, giorni);
            if (reddito <= 15_000 && lorda > lavoro - Normativa.Irpef.Rapporta(75, giorni)) ti = tiPieno;
            else if (reddito is > 15_000 and <= 28_000 && annuo.Detrazioni > lorda)
                ti = Math.Min(tiPieno, A(annuo.Detrazioni - lorda)); // detrazioni (lavoro e familiari) eccedenti l'imposta
        }
        var dovuta = annuo.ImpostaNetta;
        var conguaglio = A(dovuta - p.IrpefTrattenuta);
        c.Fisco = annuo;
        c.ConguaglioIrpef = conguaglio;
        c.Irpef = conguaglio;
        if (conguaglio > 0) Trattenuta(c, CodiciVoce.ConguaglioIrpef, "IRPEF a conguaglio (imposta annua meno ritenute dei mesi precedenti)", conguaglio, reddito, "€");
        else if (conguaglio < 0) Competenza(c, CodiciVoce.RimborsoIrpef, "Rimborso IRPEF a conguaglio", -conguaglio, imp: Imponibilita.Esente);

        var diffSomma = A(somma - p.SommaCuneo);
        if (diffSomma > 0) Competenza(c, CodiciVoce.SommaCuneo, "Somma esente cuneo fiscale (conguaglio annuo)", diffSomma, imp: Imponibilita.Esente);
        else if (diffSomma < 0) Trattenuta(c, CodiciVoce.SommaCuneo, "Recupero somma cuneo fiscale non spettante", -diffSomma);
        c.SommaCuneo = diffSomma;
        var diffTi = A(ti - p.TrattamentoIntegrativo);
        if (diffTi > 0) Competenza(c, CodiciVoce.TrattamentoIntegrativo, "Trattamento integrativo (conguaglio annuo)", diffTi, imp: Imponibilita.Esente);
        else if (diffTi < 0) Trattenuta(c, CodiciVoce.TrattamentoIntegrativo, "Recupero trattamento integrativo non spettante", -diffTi);
        c.TrattamentoIntegrativo = diffTi;

        // Addizionali dell'anno, trattenute nel corso dell'anno successivo; non dovute se l'IRPEF netta è zero.
        if (dovuta > 0)
        {
            if (r.Fisco.RegioneResidenza is { } reg) c.AddizionaleRegionaleAnno = AddizionaliRegionali.Calcola(reg, reddito, r.Anno, r.Fisco.Familiari);
            if (r.Fisco.Comune is { } com) c.AddizionaleComunaleAnno = com.Calcola(reddito);
        }
        else { c.AddizionaleRegionaleAnno = 0; c.AddizionaleComunaleAnno = 0; }
        c.Avvisi.Add($"Conguaglio di fine anno su un reddito di {reddito:N2} € ({giorni} giorni di detrazione).");
    }

    private static void Addizionali(Cedolino c, RichiestaCedolino r)
    {
        var a = r.Fisco.Addizionali;
        var cessato = r.Rapporto.DataFine is { } f && f <= r.UltimoGiorno && r.Mese < 11;
        // Saldi dell'anno precedente in 11 rate (gennaio-novembre); alla cessazione si trattiene tutto il residuo.
        if (r.Mese <= 11)
        {
            var rateRestanti = cessato ? 12 - r.Mese : 1;
            decimal Rata(decimal annuo) => A(annuo / 11m * rateRestanti);
            if (a.Regionale > 0) { c.AddizionaleRegionale = Rata(a.Regionale); Trattenuta(c, CodiciVoce.AddizionaleRegionale, "Addizionale regionale (anno precedente)", c.AddizionaleRegionale, rateRestanti, "rate"); }
            if (a.ComunaleSaldo > 0) { var x = Rata(a.ComunaleSaldo); c.AddizionaleComunale += x; Trattenuta(c, CodiciVoce.AddizionaleComunaleSaldo, "Addizionale comunale – saldo anno precedente", x, rateRestanti, "rate"); }
        }
        // Acconto comunale (30% dell'anno precedente) in 9 rate da marzo a novembre.
        if (a.ComunaleAcconto > 0 && r.Mese is >= 3 and <= 11)
        {
            var rate = cessato ? 12 - r.Mese : 1;
            var x = A(a.ComunaleAcconto / 9m * rate);
            c.AddizionaleComunale += x;
            Trattenuta(c, CodiciVoce.AddizionaleComunaleAcconto, "Addizionale comunale – acconto anno corrente", x, rate, "rate");
        }
    }

    // ───────────────────────── Tredicesima e quattordicesima ─────────────────────────

    private static Cedolino MensilitaAggiuntiva(RichiestaCedolino r)
    {
        var rap = r.Rapporto;
        var tredicesima = r.Tipo == TipoCedolino.Tredicesima;
        if (!tredicesima && !rap.Ccnl.Quattordicesima) throw new DomainException($"Il CCNL {rap.Ccnl.Nome} non prevede la quattordicesima.");
        var c = Nuovo(r);
        // Tredicesima: anno solare; quattordicesima: dal 1° luglio dell'anno prima al 30 giugno (pagata a luglio).
        var (dal, al) = tredicesima ? (new DateOnly(r.Anno, 1, 1), new DateOnly(r.Anno, 12, 31)) : (new DateOnly(r.Anno - 1, 7, 1), new DateOnly(r.Anno, 6, 30));
        var fine = rap.DataFine is { } f && f < al ? f : al;
        var mesi = MesiConAlmeno15Giorni(rap, dal, fine);
        if (mesi == 0) throw new DomainException("Nessun rateo maturato per questa mensilità.");
        var riferimento = Min(fine, tredicesima ? r.UltimoGiorno : new DateOnly(r.Anno, 6, 30));
        var ret = RetribuzioneAl(rap, new DateOnly(riferimento.Year, riferimento.Month, 1), c);
        c.RetribuzioneMensile = ret.Totale;
        c.ScattiMaturati = ret.NumeroScatti;
        var importo = A(ret.Totale * mesi / 12m);
        Competenza(c, tredicesima ? CodiciVoce.Tredicesima : CodiciVoce.Quattordicesima,
            $"{(tredicesima ? "Tredicesima" : "Quattordicesima")} mensilità ({mesi}/12)", importo, mesi, "ratei", ret.Totale);

        var parametri = Inps.Parametri(r.Anno);
        var aliquote = Inps.Aliquote(rap.Ccnl.Settore, r.Azienda.NumeroDipendenti, rap.Qualifica, rap.TempoDeterminato, AnnoApprendistato(rap, r.PrimoGiorno));
        c.ImponibileInps = Massimale(c, r, Math.Round(importo, 0, MidpointRounding.AwayFromZero), parametri);
        var dip = A(c.ImponibileInps * aliquote.Dipendente / 100m);
        Trattenuta(c, CodiciVoce.ContributiInps, $"Contributi INPS a carico del dipendente {aliquote.Dipendente:0.00}%", dip, c.ImponibileInps, "€", aliquote.Dipendente);
        var fasciaAnnua = parametri.PrimaFasciaAnnua;
        var aggiuntivo = Math.Max(0, A(Math.Max(0, r.Progressivi.ImponibileInps + c.ImponibileInps - fasciaAnnua / 12m * Math.Max(1, r.Progressivi.MesiOrdinari)) * 0.01m) - r.Progressivi.ContributoAggiuntivo);
        if (aggiuntivo > 0) Trattenuta(c, CodiciVoce.ContributoAggiuntivo, "Contributo aggiuntivo IVS 1%", aggiuntivo);
        c.ContributiDipendente = dip + aggiuntivo;
        foreach (var comp in aliquote.Componenti.Where(x => x.Datore != 0))
            c.OneriDatore.Add(new OnereDatore(comp.Voce, c.ImponibileInps, comp.Datore, A(c.ImponibileInps * comp.Datore / 100m)));
        Esonero(c, r, aliquote);

        // IRPEF sulla sola mensilità con gli scaglioni annui ragguagliati a mese, senza detrazioni (art. 23 c. 2 lett. b DPR 600/1973):
        // le detrazioni si danno nei mesi ordinari e tutto si sistema al conguaglio.
        TassazioniAgevolate(c, r, A(AumentoRinnovo(rap, riferimento) * mesi / 12m));
        var imponibile = Math.Max(0, A(importo - c.ContributiDipendente - c.ImponibileAgevolato));
        var imposta = Normativa.Irpef.Imposta(imponibile, Normativa.Irpef.Scaglioni(r.Anno), 12);
        c.Fisco = new CalcoloFiscale { Imponibile = imponibile, ImpostaLorda = imposta, RedditoAnnuoPresunto = 0 };
        c.ImponibileFiscaleMese = imponibile;
        c.Irpef = imposta;
        if (imposta > 0) Trattenuta(c, CodiciVoce.Irpef, "Ritenuta IRPEF (aliquota marginale, senza detrazioni)", imposta, imponibile, "€");

        c.QuotaTfr = A(importo / 13.5m);
        c.ContributoTfr = A(c.ImponibileInps * parametri.ContributoTfr / 100m);
        c.DestinazioneTfr = rap.TfrAlFondo ? "Fondo pensione" : r.Azienda.NumeroDipendenti >= 50 ? "Fondo di Tesoreria INPS" : "Azienda";
        c.Inail = A(c.ImponibileInps * r.Azienda.TassoInailPerMille / 1000m);
        c.Progressivi = Accumula(r.Progressivi, c, ordinario: false);
        return c;
    }

    // ───────────────────────── Progressivi ─────────────────────────

    private static ProgressiviAnnui Accumula(ProgressiviAnnui p, Cedolino c, bool ordinario)
    {
        var aggiuntivo = c.Voci.Where(v => v.Codice == CodiciVoce.ContributoAggiuntivo).Sum(v => v.Importo);
        return p with
        {
            ImponibileInps = p.ImponibileInps + c.ImponibileInps,
            ContributiDipendente = p.ContributiDipendente + c.ContributiDipendente,
            ContributoAggiuntivo = p.ContributoAggiuntivo + aggiuntivo,
            ImponibileFiscale = p.ImponibileFiscale + c.ImponibileFiscaleMese,
            ImponibileFiscaleOrdinario = p.ImponibileFiscaleOrdinario + (ordinario ? c.ImponibileFiscaleMese : 0),
            MesiOrdinari = p.MesiOrdinari + (ordinario ? 1 : 0),
            IrpefTrattenuta = p.IrpefTrattenuta + c.Irpef,
            SommaCuneo = p.SommaCuneo + c.SommaCuneo,
            TrattamentoIntegrativo = p.TrattamentoIntegrativo + c.TrattamentoIntegrativo,
            FringeBenefit = p.FringeBenefit + c.Voci.Where(v => v.Codice == CodiciVoce.FringeBenefit && v.Segno == SegnoVoce.Competenza).Sum(v => v.Importo),
            GiorniDetrazione = p.GiorniDetrazione + c.GiorniRapporto,
            Tfr = p.Tfr + c.QuotaTfr - c.ContributoTfr,
            OneriDeducibili = p.OneriDeducibili + c.OneriDeducibili,
            AddizionaliTrattenute = p.AddizionaliTrattenute + c.AddizionaleRegionale + c.AddizionaleComunale,
            Netto = p.Netto + c.Netto,
            Lordo = p.Lordo + c.Lordo,
            ImpostaSostitutiva = p.ImpostaSostitutiva + c.ImpostaSostitutiva,
            NotturniFestiviAgevolati = p.NotturniFestiviAgevolati + c.NotturniFestiviAgevolati,
            PremiAgevolati = p.PremiAgevolati + c.PremiAgevolati,
            MeseEsonero = c.Mese,
            EsoneroNelMese = (p.MeseEsonero == c.Mese ? p.EsoneroNelMese : 0) + c.Esonero,
            Esonero = p.Esonero + c.Esonero,
        };
    }

    // ───────────────────────── Utilità ─────────────────────────

    private static Cedolino Nuovo(RichiestaCedolino r) => new()
    {
        Anno = r.Anno, Mese = r.Mese, Tipo = r.Tipo,
        Ccnl = r.Rapporto.Ccnl.Nome, Livello = r.Rapporto.Livello, Qualifica = r.Rapporto.Qualifica,
    };

    /// <summary>Mesi dell'intervallo in cui il rapporto copre almeno 15 giorni (ratei di tredicesima, quattordicesima, elemento perequativo).</summary>
    public static int MesiConAlmeno15Giorni(DatiRapporto rap, DateOnly dal, DateOnly al)
    {
        var n = 0;
        for (var m = new DateOnly(dal.Year, dal.Month, 1); m <= al; m = m.AddMonths(1))
            if (rap.GiorniNelPeriodo(Max(m, dal), Min(m.AddMonths(1).AddDays(-1), al)) >= 15) n++;
        return n;
    }

    private static decimal GiornateNonDomenicali(DateOnly dal, DateOnly al)
    {
        var n = 0;
        for (var d = dal; d <= al; d = d.AddDays(1)) if (d.DayOfWeek != DayOfWeek.Sunday) n++;
        return n;
    }

    private static void Competenza(Cedolino c, string codice, string descrizione, decimal importo, decimal? quantita = null, string? unita = null,
        decimal? @base = null, Imponibilita imp = Imponibilita.Piena) =>
        c.Voci.Add(new VoceCedolino(codice, descrizione, importo, SegnoVoce.Competenza, imp) { Quantita = quantita, Unita = unita, Base = @base });

    /// <summary>
    /// Trattenuta sul netto. Con <paramref name="competenzaNegativa"/> è una riduzione della retribuzione (assenze):
    /// riduce anche gli imponibili, perché si registra come competenza negativa.
    /// </summary>
    private static void Trattenuta(Cedolino c, string codice, string descrizione, decimal importo, decimal? quantita = null, string? unita = null,
        decimal? @base = null, bool competenzaNegativa = false)
    {
        if (competenzaNegativa)
            c.Voci.Add(new VoceCedolino(codice, descrizione, -importo, SegnoVoce.Competenza) { Quantita = quantita, Unita = unita, Base = @base });
        else
            c.Voci.Add(new VoceCedolino(codice, descrizione, importo, SegnoVoce.Trattenuta, Imponibilita.Esente) { Quantita = quantita, Unita = unita, Base = @base });
    }

    /// <summary>Valore in natura (benefit, buoni pasto oltre soglia): entra negli imponibili ma non nel netto, perché si recupera subito.</summary>
    private static void Figurativa(Cedolino c, string codice, string descrizione, decimal importo, decimal? quantita = null, string? unita = null, decimal? @base = null)
    {
        Competenza(c, codice, descrizione, importo, quantita, unita, @base);
        c.Voci.Add(new VoceCedolino(CodiciVoce.RecuperoBenefit, $"Recupero valore figurativo: {descrizione}", importo, SegnoVoce.Trattenuta, Imponibilita.Esente));
    }

    private static int AnnoApprendistato(DatiRapporto rap, DateOnly data) =>
        (data.Year - rap.DataInizio.Year) * 12 + data.Month - rap.DataInizio.Month is var mesi && mesi > 0 ? mesi / 12 + 1 : 1;

    private static decimal A(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
    private static DateOnly Max(DateOnly a, DateOnly b) => a > b ? a : b;
    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;
}
