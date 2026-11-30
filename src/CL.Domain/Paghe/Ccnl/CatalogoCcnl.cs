namespace CL.Domain.Paghe.Ccnl;

/// <summary>CCNL gestiti dal motore paghe e riconoscimento dal testo libero scritto nel contratto.</summary>
public static class CatalogoCcnl
{
    public static readonly IReadOnlyList<DefinizioneCcnl> Tutti = [CcnlCommercio.Definizione, CcnlMetalmeccanico.Definizione];

    /// <summary>CCNL riconosciuto dal nome o dal codice CNEL (es. "Commercio – Terziario Confcommercio", "H011"); null se non gestito.</summary>
    public static DefinizioneCcnl? Riconosci(string? testo)
    {
        if (string.IsNullOrWhiteSpace(testo)) return null;
        var t = testo.Trim().ToLowerInvariant();
        return Tutti.FirstOrDefault(c => c.CodiceCnel.Equals(t, StringComparison.OrdinalIgnoreCase))
               ?? Tutti.FirstOrDefault(c => c.Sinonimi.Any(t.Contains));
    }
}
