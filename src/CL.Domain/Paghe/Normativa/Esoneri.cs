namespace CL.Domain.Paghe.Normativa;

/// <summary>Esoneri contributivi INPS che il consulente può assegnare al dipendente (autorizzati dall'INPS dove serve la domanda).</summary>
public enum TipoEsonero
{
    /// <summary>Lavoratrici madri con 3 o più figli, contratto a tempo indeterminato: quota IVS del dipendente (L. 213/2023 c. 180), fino al 31.12.2026.</summary>
    MadriTreFigli,
    /// <summary>Assunzione di madri con almeno 3 figli minori senza lavoro da 6 mesi (L. 199/2025 c. 210-213, circ. INPS 82/2026).</summary>
    AssunzioneMadri,
    /// <summary>Stabilizzazione di under 35 da tempo determinato (DL 62/2026 art. 4, circ. INPS 72/2026).</summary>
    StabilizzazioneUnder35,
    /// <summary>Bonus giovani under 35 (DL 60/2024 art. 22, circ. INPS 90/2025; DL 62/2026 art. 2, circ. 55/2026).</summary>
    BonusGiovani,
    /// <summary>Bonus giovani con sede nella ZES unica del Mezzogiorno (tetto 650 €).</summary>
    BonusGiovaniZes,
    /// <summary>Bonus donne svantaggiate (DL 60/2024 art. 23, circ. INPS 91/2025; DL 62/2026, circ. 57/2026).</summary>
    BonusDonne,
    /// <summary>Bonus donne residenti nella ZES unica, assunte nel 2026 (tetto 800 €).</summary>
    BonusDonneZes,
    /// <summary>Under 30 assunti a tempo indeterminato (L. 205/2017 c. 100-108): 50% per 36 mesi.</summary>
    Under30,
    /// <summary>Decontribuzione Sud (L. 207/2024 c. 406-412): 20% nel 2026.</summary>
    DecontribuzioneSud,
}

/// <summary>Regola di un esonero: percentuale dei contributi, tetto mensile, lato (azienda o dipendente), durata tipica.</summary>
public sealed record RegolaEsonero(string Nome, decimal Percentuale, decimal TettoMensile, bool QuotaDipendente, int? DurataMesi, DateOnly? FinoAl = null);

/// <summary>
/// Esoneri contributivi INPS (regole comuni dalla circ. INPS 90/2025 §4, richiamata dalle circolari del 2026).
/// <para>
/// <b>Lato azienda.</b> L'esonero copre i contributi INPS del datore, compreso lo 0,50% IVS L. 297/1982. Restano dovuti:
/// <list type="bullet">
/// <item>INAIL;</item>
/// <item>Fondo di Tesoreria;</item>
/// <item>FIS e fondi di solidarietà;</item>
/// <item>lo 0,30% per i fondi interprofessionali;</item>
/// <item>i contributi di solidarietà.</item>
/// </list>
/// </para>
/// <para>
/// <b>Tetto.</b> È mensile e vale anche per la tredicesima e la quattordicesima del mese. Nel mese iniziato, finito o con
/// l'esonero solo in parte, si conta il tetto/31 per ogni giorno. Col part-time il tetto si riduce in proporzione.
/// </para>
/// </summary>
public static class Esoneri
{
    public static RegolaEsonero Regola(TipoEsonero t, int anno) => t switch
    {
        TipoEsonero.MadriTreFigli => new("Esonero IVS lavoratrici madri (L. 213/2023)", 100, 250m, true, null, new DateOnly(2026, 12, 31)),
        TipoEsonero.AssunzioneMadri => new("Esonero assunzione madri di 3 figli (L. 199/2025)", 100, 666.66m, false, 24),
        TipoEsonero.StabilizzazioneUnder35 => new("Esonero stabilizzazione under 35 (DL 62/2026)", 100, 500m, false, 24),
        TipoEsonero.BonusGiovani => new("Bonus giovani under 35", 100, 500m, false, 24),
        TipoEsonero.BonusGiovaniZes => new("Bonus giovani under 35 – ZES", 100, 650m, false, 24),
        TipoEsonero.BonusDonne => new("Bonus donne svantaggiate", 100, 650m, false, 24),
        TipoEsonero.BonusDonneZes => new("Bonus donne svantaggiate – ZES", 100, 800m, false, 24),
        TipoEsonero.Under30 => new("Esonero under 30 (L. 205/2017)", 50, 250m, false, 36),
        // 2025: 25% con tetto 145,83 €; 2026: 20% con tetto 125 €.
        TipoEsonero.DecontribuzioneSud => anno <= 2025 ? new("Decontribuzione Sud 25%", 25, 145.83m, false, null) : new("Decontribuzione Sud 20%", 20, 125m, false, null),
        _ => throw new ArgumentOutOfRangeException(nameof(t)),
    };

    public static string Descrizione(this TipoEsonero t) => Regola(t, 2026).Nome;

    /// <summary>
    /// Aliquota esonerabile a carico del datore: tutte le componenti INPS tranne il FIS e lo 0,30% per i fondi
    /// interprofessionali (compreso nella NASpI).
    /// </summary>
    public static decimal AliquotaEsonerabileDatore(AliquoteInps a) =>
        a.Componenti.Where(c => !c.Voce.Contains("FIS")).Sum(c => c.Datore)
        - (a.Componenti.Any(c => c.Voce.StartsWith("NASpI (compreso 0,30%")) ? 0.30m : 0);

    /// <summary>Quota IVS del dipendente (9,19%) per l'esonero delle lavoratrici madri.</summary>
    public static decimal AliquotaIvsDipendente(AliquoteInps a) =>
        a.Componenti.Where(c => c.Voce.Contains("IVS")).Sum(c => c.Dipendente);
}
