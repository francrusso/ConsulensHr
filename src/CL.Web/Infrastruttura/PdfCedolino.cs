using System.Globalization;
using CL.Domain.BustePaga;
using CL.Domain.Paghe;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CL.Web.Infrastruttura;

/// <summary>
/// PDF del cedolino calcolato dal motore paghe (QuestPDF, licenza Community). Ricalca il documento dell'anteprima
/// (Views/Cedolini/Anteprima.cshtml): intestazione con logo e periodo, riquadri dipendente e inquadramento, tabella delle
/// voci, fascia del netto, riquadri di contributi, IRPEF e progressivi. Se si cambia il disegno, va cambiato in entrambi.
/// </summary>
public static class PdfCedolino
{
    private static readonly CultureInfo It = CultureInfo.GetCultureInfo("it-IT");
    private const string Prugna = "#512d38", Bordeaux = "#98494e", Beige = "#f8f3ee", BeigeScuro = "#efe6dd", Testo = "#3b2a30", Tenue = "#8a7680", Linea = "#e6dbd2";
    private static string Font = "Lato";
    private static int _pronto;

    /// <summary>Licenza e font dell'app (Quasimoda) registrati una volta sola; senza font si resta sul Lato di QuestPDF.</summary>
    public static void Prepara(string cartellaFont)
    {
        if (Interlocked.Exchange(ref _pronto, 1) == 1) return;
        QuestPDF.Settings.License = LicenseType.Community;
        try
        {
            foreach (var f in new[] { "Quasimoda Regular.otf", "Quasimoda Medium.otf", "Quasimoda SemiBold.otf" })
            {
                using var s = File.OpenRead(Path.Combine(cartellaFont, f));
                QuestPDF.Drawing.FontManager.RegisterFontFromStream(s);
            }
            Font = "Quasimoda";
        }
        catch (IOException) { } // font mancanti: resta Lato
    }

    public static byte[] Genera(EsitoCalcolo e, Cedolino c, byte[]? logo, DateTime adesso) =>
        Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(13, Unit.Millimetre);
            page.PageColor(Colors.White);
            page.DefaultTextStyle(t => t.FontFamily(Font).FontSize(8.5f).FontColor(Testo));
            page.Header().Element(x => Testata(x, e, c, logo));
            page.Content().PaddingTop(10).Column(col =>
            {
                col.Spacing(10);
                col.Item().Row(r =>
                {
                    r.Spacing(8);
                    r.RelativeItem(1.3f).Element(x => Dipendente(x, e));
                    r.RelativeItem(1f).Element(x => Inquadramento(x, e, c));
                });
                col.Item().Element(x => Voci(x, c));
                col.Item().Element(x => Netto(x, e, c));
                if (c.Tipo == TipoCedolino.Ordinario && e.FeriePermessi.Count > 0) col.Item().Element(x => FeriePermessi(x, e));
                col.Item().Row(r =>
                {
                    r.Spacing(8);
                    r.RelativeItem().Element(x => Riquadro(x, "Contributi", [("Imponibile INPS", E(c.ImponibileInps)),
                        ("Contributi dipendente", E(c.ContributiDipendente)), ("Contributi azienda", E(c.ContributiDatore)), ("Premio INAIL", E(c.Inail))]));
                    var irpef = new List<(string, string)> { ("Imponibile fiscale", E(c.Fisco.Imponibile)), ("Imposta lorda", E(c.Fisco.ImpostaLorda)),
                        ("Detrazioni", E(c.Fisco.Detrazioni)), ("Imposta netta", E(c.Fisco.ImpostaNetta)) };
                    if (c.AddizionaleRegionale + c.AddizionaleComunale > 0) irpef.Add(("Addizionali", E(c.AddizionaleRegionale + c.AddizionaleComunale)));
                    r.RelativeItem().Element(x => Riquadro(x, c.ConguaglioIrpef is null ? "IRPEF" : "IRPEF · conguaglio", irpef));
                    r.RelativeItem().Element(x => Riquadro(x, $"Progressivi {c.Anno}", [("Imponibile INPS", E(c.Progressivi.ImponibileInps)),
                        ("Imponibile fiscale", E(c.Progressivi.ImponibileFiscale)), ("IRPEF trattenuta", E(c.Progressivi.IrpefTrattenuta))]));
                    r.RelativeItem().Element(x => Riquadro(x, "TFR", [("Quota del mese", E(c.QuotaTfr)), ("Contributo 0,50%", E(c.ContributoTfr)),
                        ("Maturato nell'anno", E(c.Progressivi.Tfr)), ("Destinazione", c.DestinazioneTfr)]));
                });
            });
            page.Footer().BorderTop(0.5f).BorderColor(Linea).PaddingTop(5).Row(r =>
            {
                r.RelativeItem().AlignRight().Text($"Elaborato con Consulens HR il {adesso:dd/MM/yyyy}").FontSize(7.5f).FontColor(Tenue);
            });
        })).WithMetadata(new DocumentMetadata
        {
            Title = $"Busta paga {ServizioBustePaga.NomeMese(c.Mese)} {c.Anno} – {e.Dipendente}",
            Author = e.Azienda, Creator = "Consulens HR", CreationDate = adesso, ModifiedDate = adesso,
        }).GeneratePdf();

    private static string E(decimal v) => v.ToString("N2", It);

    private static string Titolo(Cedolino c) => c.Tipo switch
    {
        TipoCedolino.Tredicesima => "TREDICESIMA MENSILITÀ",
        TipoCedolino.Quattordicesima => "QUATTORDICESIMA MENSILITÀ",
        _ => "BUSTA PAGA",
    };

    private static void Testata(IContainer x, EsitoCalcolo e, Cedolino c, byte[]? logo)
    {
        var h = e.Intestazione;
        x.BorderBottom(1.5f).BorderColor(Prugna).PaddingBottom(9).Row(r =>
        {
            // Logo dell'azienda (se caricato) sopra la ragione sociale. Si legge subito: un file non valido non blocca il PDF.
            Image? immagine = null;
            if (logo is not null) try { immagine = Image.FromBinaryData(logo); } catch (Exception) { immagine = null; }
            r.RelativeItem().Row(a =>
            {
                a.RelativeItem().Column(col =>
                {
                    if (immagine is not null) col.Item().PaddingBottom(6).Height(34).AlignLeft().Image(immagine).FitHeight();
                    col.Item().Text(e.Azienda).FontSize(13).SemiBold().FontColor(Prugna);
                    if (h.SedeAzienda is { } sede) col.Item().Text(sede).FontSize(7.5f).FontColor(Tenue);
                    var pos = $"P.IVA {h.PartitaIva}" + (h.MatricolaInps is null ? "" : $" · Matricola INPS {h.MatricolaInps}") + (h.PatInail is null ? "" : $" · PAT INAIL {h.PatInail}");
                    col.Item().Text(pos).FontSize(7.5f).FontColor(Tenue);
                });
            });
            r.ConstantItem(170).AlignRight().Column(col =>
            {
                col.Item().AlignRight().Text(Titolo(c)).FontSize(7).LetterSpacing(0.12f).SemiBold().FontColor(Bordeaux);
                col.Item().AlignRight().Text($"{ServizioBustePaga.NomeMese(c.Mese)} {c.Anno}").FontSize(17).SemiBold().FontColor(Prugna);
            });
        });
    }

    private static void Etichetta(IContainer x, string titolo) =>
        x.PaddingBottom(5).Text(titolo.ToUpperInvariant()).FontSize(6.5f).LetterSpacing(0.12f).SemiBold().FontColor(Bordeaux);

    private static void Campi(IContainer x, IEnumerable<(string Nome, string Valore)> campi, int colonne = 2) => x.Table(t =>
    {
        t.ColumnsDefinition(c => { for (var i = 0; i < colonne; i++) c.RelativeColumn(); });
        foreach (var (nome, valore) in campi)
            t.Cell().PaddingBottom(4).Column(col =>
            {
                col.Item().Text(nome.ToUpperInvariant()).FontSize(6).LetterSpacing(0.06f).FontColor(Tenue);
                col.Item().Text(valore).Medium();
            });
    });

    private static void Dipendente(IContainer x, EsitoCalcolo e)
    {
        var h = e.Intestazione;
        var r = e.Rapporto;
        x.Background(Beige).CornerRadius(6).Padding(9).Column(col =>
        {
            col.Item().Element(c => Etichetta(c, "Dipendente"));
            col.Item().PaddingBottom(4).Text(e.Dipendente).FontSize(11).SemiBold().FontColor(Prugna);
            col.Item().Element(c => Campi(c, [
                ("Codice fiscale", e.CodiceFiscale), ("Matricola", e.Matricola ?? "—"),
                ("Data di nascita", h.DataNascita.ToString("dd/MM/yyyy")),
                ("Assunzione", r.DataInizio.ToString("dd/MM/yyyy") + (r.DataFine is { } f ? $" – {f:dd/MM/yyyy}" : "")),
                ("Rapporto", h.TipoContratto + (r.PercentualePartTime < 100 ? $", part-time {r.PercentualePartTime:0.##}%" : "")),
                ("Mansione", h.Mansione ?? "—"),
            ]));
        });
    }

    private static void Inquadramento(IContainer x, EsitoCalcolo e, Cedolino c) =>
        x.Background(Beige).CornerRadius(6).Padding(9).Column(col =>
        {
            col.Item().Element(k => Etichetta(k, "Inquadramento"));
            col.Item().PaddingBottom(4).Column(k =>
            {
                k.Item().Text("CCNL").FontSize(6).LetterSpacing(0.06f).FontColor(Tenue);
                k.Item().Text($"{e.Ccnl.CodiceCnel} · {e.Ccnl.Nome}").Medium();
            });
            var campi = new List<(string, string)> { ("Livello", c.Livello), ("Qualifica", c.Qualifica.ToString()) };
            if (c.Tipo == TipoCedolino.Ordinario)
            {
                campi.Add(("Scatti di anzianità", c.ScattiMaturati.ToString()));
                campi.Add(("Paga oraria / giornaliera", $"{E(c.QuotaOraria)} / {E(c.QuotaGiornaliera)} €"));
            }
            col.Item().Element(k => Campi(k, campi));
            // Retribuzione mensile del contratto in evidenza.
            col.Item().PaddingTop(4).Background(BeigeScuro).CornerRadius(5).PaddingVertical(6).PaddingHorizontal(8).Row(r =>
            {
                r.RelativeItem().AlignMiddle().Text("RETRIBUZIONE MENSILE").FontSize(6.5f).LetterSpacing(0.08f).FontColor(Bordeaux).SemiBold();
                r.AutoItem().Text($"{E(c.RetribuzioneMensile)} €").FontSize(12).SemiBold().FontColor(Prugna);
            });
        });

    private static void Voci(IContainer x, Cedolino c) => x.Table(t =>
    {
        t.ColumnsDefinition(k =>
        {
            k.ConstantColumn(40); k.RelativeColumn(5); k.RelativeColumn(1.4f); k.RelativeColumn(1.2f); k.RelativeColumn(1.5f); k.RelativeColumn(1.5f);
        });
        t.Header(h =>
        {
            void Intestazione(string testo, bool destra = false) =>
                h.Cell().Background(Prugna).PaddingVertical(5).PaddingHorizontal(5)
                    .Element(k => destra ? k.AlignRight() : k.AlignLeft())
                    .Text(testo.ToUpperInvariant()).FontSize(6.5f).LetterSpacing(0.06f).SemiBold().FontColor(Colors.White);
            Intestazione("Cod."); Intestazione("Descrizione"); Intestazione("Quantità", true); Intestazione("Base", true);
            Intestazione("Competenze", true); Intestazione("Trattenute", true);
        });
        var pari = false;
        foreach (var v in c.Voci)
        {
            string sfondo = pari ? "#fcfaf7" : "#ffffff";
            pari = !pari;
            IContainer Cella(IContainer k) => k.Background(sfondo).BorderBottom(0.5f).BorderColor(Linea).PaddingVertical(4).PaddingHorizontal(5);
            t.Cell().Element(Cella).Text(v.Codice).FontColor(Tenue);
            t.Cell().Element(Cella).Text(d =>
            {
                d.Span(v.Descrizione);
                if (v.Imponibilita == Imponibilita.SoloFiscale) d.Span("  solo IRPEF").FontSize(6.5f).FontColor(Tenue);
                else if (v.Imponibilita == Imponibilita.Esente && v.Segno == SegnoVoce.Competenza) d.Span("  esente").FontSize(6.5f).FontColor(Tenue);
            });
            t.Cell().Element(Cella).AlignRight().Text(v.Quantita is { } q ? $"{q.ToString("0.##", It)} {v.Unita}".Trim() : "");
            t.Cell().Element(Cella).AlignRight().Text(v.Base is { } b ? E(b) : "");
            t.Cell().Element(Cella).AlignRight().Text(v.Segno == SegnoVoce.Competenza ? E(v.Importo) : "");
            t.Cell().Element(Cella).AlignRight().Text(v.Segno == SegnoVoce.Trattenuta ? E(v.Importo) : "");
        }
        IContainer Totale(IContainer k) => k.PaddingTop(6).PaddingHorizontal(5);
        t.Cell().Element(Totale).Text("");
        t.Cell().Element(Totale).Text("Totali").SemiBold();
        t.Cell().Element(Totale).Text("");
        t.Cell().Element(Totale).Text("");
        t.Cell().Element(Totale).AlignRight().Text(E(c.TotaleCompetenze)).SemiBold();
        t.Cell().Element(Totale).AlignRight().Text(E(c.TotaleTrattenute)).SemiBold();
    });

    private static void Netto(IContainer x, EsitoCalcolo e, Cedolino c)
    {
        var iban = e.Intestazione.Iban;
        var testoIban = string.IsNullOrEmpty(iban) || iban.Length < 8 ? "IBAN non indicato" : $"Accredito su IBAN {iban[..4]} •••• •••• {iban[^4..]}";
        x.Background(Prugna).CornerRadius(8).PaddingVertical(9).PaddingHorizontal(12).Row(r =>
        {
            r.RelativeItem().Column(col =>
            {
                col.Item().Text("NETTO IN BUSTA").FontSize(7).LetterSpacing(0.12f).FontColor(Colors.White);
                col.Item().Text(testoIban).FontSize(7.5f).FontColor(BeigeScuro);
            });
            r.AutoItem().AlignMiddle().Text($"{E(c.Netto)} €").FontSize(16).SemiBold().FontColor(Colors.White);
        });
    }

    /// <summary>Ferie e permessi in ore: residuo dell'anno prima, maturato, goduto nel mese e nell'anno, residuo.</summary>
    private static void FeriePermessi(IContainer x, EsitoCalcolo e) =>
        x.Background(Beige).CornerRadius(6).Padding(9).Column(col =>
        {
            col.Item().Element(k => Etichetta(k, "Ferie e permessi (ore)"));
            col.Item().Table(t =>
            {
                t.ColumnsDefinition(k => { k.RelativeColumn(1.6f); for (var i = 0; i < 5; i++) k.RelativeColumn(); });
                string O(decimal v) => v.ToString("0.##", It);
                t.Header(h =>
                {
                    h.Cell().Text("");
                    foreach (var titolo in new[] { "Residuo anno prec.", "Maturato", "Goduto nel mese", "Goduto nell'anno", "Residuo" })
                        h.Cell().PaddingBottom(3).AlignRight().Text(titolo.ToUpperInvariant()).FontSize(6).LetterSpacing(0.06f).FontColor(Tenue);
                });
                foreach (var fp in e.FeriePermessi)
                {
                    IContainer Cella(IContainer k) => k.BorderTop(0.5f).BorderColor(Linea).PaddingVertical(3);
                    t.Cell().Element(Cella).Text(fp.Voce).Medium();
                    t.Cell().Element(Cella).AlignRight().Text(O(fp.ResiduoPrecedente));
                    t.Cell().Element(Cella).AlignRight().Text(O(fp.Maturato));
                    t.Cell().Element(Cella).AlignRight().Text(O(fp.GodutoMese));
                    t.Cell().Element(Cella).AlignRight().Text(O(fp.GodutoAnno));
                    t.Cell().Element(Cella).AlignRight().Text(O(fp.Residuo)).SemiBold().FontColor(Prugna);
                }
            });
        });

    private static void Riquadro(IContainer x, string titolo, IEnumerable<(string Nome, string Valore)> righe) =>
        x.Background(Beige).CornerRadius(6).Padding(9).Column(col =>
        {
            col.Item().Element(k => Etichetta(k, titolo));
            foreach (var (nome, valore) in righe)
                col.Item().PaddingBottom(2).Row(r =>
                {
                    r.RelativeItem().Text(nome.ToUpperInvariant()).FontSize(6).LetterSpacing(0.06f).FontColor(Tenue);
                    r.AutoItem().Text(valore).Medium();
                });
        });
}
