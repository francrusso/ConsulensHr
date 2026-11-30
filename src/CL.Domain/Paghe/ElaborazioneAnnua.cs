using CL.Domain.BustePaga;

namespace CL.Domain.Paghe;

/// <summary>
/// Elabora in sequenza i cedolini di un anno, da gennaio (o dall'assunzione) fino al mese richiesto, passando i
/// progressivi da un mese all'altro. Ogni mese ha il suo cedolino ordinario; a luglio la quattordicesima (se il CCNL la
/// prevede), a dicembre la tredicesima e il conguaglio fiscale. Alla cessazione si pagano i ratei maturati e si conguaglia.
/// </summary>
public static class ElaborazioneAnnua
{
    public static IReadOnlyList<Cedolino> Elabora(int anno, int finoAlMese, DatiRapporto rapporto, DatiAzienda azienda, DatiFiscali fisco,
        Func<int, VociVariabili> vociDelMese)
    {
        var cedolini = new List<Cedolino>();
        var progressivi = ProgressiviAnnui.Vuoti;
        for (var mese = 1; mese <= finoAlMese; mese++)
        {
            var primo = new DateOnly(anno, mese, 1);
            var ultimo = primo.AddMonths(1).AddDays(-1);
            if (rapporto.GiorniNelPeriodo(primo, ultimo) == 0) continue;
            var cessa = rapporto.DataFine is { } f && f >= primo && f <= ultimo;

            RichiestaCedolino Richiesta(TipoCedolino tipo) => new()
            {
                Anno = anno, Mese = mese, Tipo = tipo, Rapporto = rapporto, Azienda = azienda, Fisco = fisco,
                Voci = tipo == TipoCedolino.Ordinario ? vociDelMese(mese) : VociVariabili.Nessuna,
                Progressivi = progressivi,
                Conguaglio = tipo == TipoCedolino.Ordinario && (mese == 12 || cessa),
            };
            void Aggiungi(TipoCedolino tipo)
            {
                var c = MotorePaghe.Calcola(Richiesta(tipo));
                progressivi = c.Progressivi;
                cedolini.Add(c);
            }

            // Mensilità aggiuntive prima dell'ordinario, così il conguaglio di dicembre (o della cessazione) le comprende.
            if (rapporto.Ccnl.Quattordicesima && (mese == 7 || (cessa && mese < 7)) && HaRatei(rapporto, new(anno - 1, 7, 1), Min(ultimo, new(anno, 6, 30))))
                Aggiungi(TipoCedolino.Quattordicesima);
            if (rapporto.Ccnl.Quattordicesima && cessa && mese > 7 && HaRatei(rapporto, new(anno, 7, 1), ultimo))
                Aggiungi(TipoCedolino.Quattordicesima);
            if ((mese == 12 || cessa) && HaRatei(rapporto, new(anno, 1, 1), ultimo))
                Aggiungi(TipoCedolino.Tredicesima);
            Aggiungi(TipoCedolino.Ordinario);
            if (cessa) break;
        }
        return cedolini;
    }

    private static bool HaRatei(DatiRapporto r, DateOnly dal, DateOnly al) => al >= dal && MotorePaghe.MesiConAlmeno15Giorni(r, dal, al) > 0;
    private static DateOnly Min(DateOnly a, DateOnly b) => a < b ? a : b;
}
