namespace CL.Domain.Paghe.Normativa;

/// <summary>Regioni e province autonome ai fini dell'addizionale regionale IRPEF (Trento e Bolzano hanno aliquote proprie).</summary>
public enum Regione
{
    Abruzzo, Basilicata, Calabria, Campania, EmiliaRomagna, FriuliVeneziaGiulia, Lazio, Liguria, Lombardia, Marche, Molise,
    Piemonte, Puglia, Sardegna, Sicilia, Toscana, Trento, Bolzano, Umbria, ValleDAosta, Veneto,
}

public static class Regioni
{
    public static string Nome(this Regione r) => r switch
    {
        Regione.EmiliaRomagna => "Emilia-Romagna",
        Regione.FriuliVeneziaGiulia => "Friuli-Venezia Giulia",
        Regione.Trento => "Provincia autonoma di Trento",
        Regione.Bolzano => "Provincia autonoma di Bolzano",
        Regione.ValleDAosta => "Valle d'Aosta",
        _ => r.ToString(),
    };

    /// <summary>Regione (o provincia autonoma) della provincia con la sigla data; null se la sigla non è italiana.</summary>
    public static Regione? DaProvincia(string? sigla) =>
        sigla is not null && PerProvincia.TryGetValue(sigla.Trim().ToUpperInvariant(), out var r) ? r : null;

    private static readonly Dictionary<string, Regione> PerProvincia = Costruisci();

    private static Dictionary<string, Regione> Costruisci()
    {
        var d = new Dictionary<string, Regione>();
        void Aggiungi(Regione r, string sigle) { foreach (var s in sigle.Split(' ')) d[s] = r; }
        Aggiungi(Regione.Abruzzo, "AQ CH PE TE");
        Aggiungi(Regione.Basilicata, "MT PZ");
        Aggiungi(Regione.Calabria, "CS CZ KR RC VV");
        Aggiungi(Regione.Campania, "AV BN CE NA SA");
        Aggiungi(Regione.EmiliaRomagna, "BO FC FE MO PC PR RA RE RN");
        Aggiungi(Regione.FriuliVeneziaGiulia, "GO PN TS UD");
        Aggiungi(Regione.Lazio, "FR LT RI RM VT");
        Aggiungi(Regione.Liguria, "GE IM SP SV");
        Aggiungi(Regione.Lombardia, "BG BS CO CR LC LO MB MI MN PV SO VA");
        Aggiungi(Regione.Marche, "AN AP FM MC PU");
        Aggiungi(Regione.Molise, "CB IS");
        Aggiungi(Regione.Piemonte, "AL AT BI CN NO TO VB VC");
        Aggiungi(Regione.Puglia, "BA BR BT FG LE TA");
        // Sardegna: sigle dell'elenco ISTAT in uso (più quelle storiche che possono trovarsi in anagrafiche vecchie).
        Aggiungi(Regione.Sardegna, "CA NU OR SS SU CI VS OT OG");
        Aggiungi(Regione.Sicilia, "AG CL CT EN ME PA RG SR TP");
        Aggiungi(Regione.Toscana, "AR FI GR LI LU MS PI PO PT SI");
        Aggiungi(Regione.Trento, "TN");
        Aggiungi(Regione.Bolzano, "BZ");
        Aggiungi(Regione.Umbria, "PG TR");
        Aggiungi(Regione.ValleDAosta, "AO");
        Aggiungi(Regione.Veneto, "BL PD RO TV VE VI VR");
        return d;
    }
}
