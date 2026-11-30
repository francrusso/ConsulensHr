namespace CL.Domain.Paghe.Normativa;

/// <summary>Soglie fiscali dell'anno per le voci in natura.</summary>
public sealed record ParametriFiscali(int Anno, decimal BuonoPastoElettronico, decimal BuonoPastoCartaceo, decimal SogliaFringe, decimal SogliaFringeConFigli);

public static class Fisco
{
    public static ParametriFiscali Parametri(int anno) => anno switch
    {
        // L. 199/2025: buoni pasto elettronici esenti fino a 10 € dal 2026. Fringe benefit (L. 207/2024, 2025-2027): 1.000 €, 2.000 € con figli a carico.
        >= 2026 => new(anno, 10m, 4m, 1_000m, 2_000m),
        _ => new(anno, 8m, 4m, 1_000m, 2_000m),
    };
}
