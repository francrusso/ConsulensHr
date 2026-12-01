using CL.Domain.Paghe.Ccnl;
using Microsoft.AspNetCore.Mvc;

namespace CL.Web.Controllers;

/// <summary>
/// Ricerca nell'archivio CNEL per la select del CCNL (wwwroot/js/ccnl.js): prima i CCNL che il motore paghe sa calcolare,
/// poi gli altri; per quelli gestiti anche i livelli, suggeriti nel campo del livello.
/// </summary>
public sealed class CcnlController : Controller
{
    [HttpGet]
    public IActionResult Cerca(string? q)
    {
        var trovati = ArchivioCnel.Cerca(q);
        object Voce(VoceCnel v) => new
        {
            id = v.Codice,
            text = v.Etichetta,
            parti = v.Parti,
            livelli = CatalogoCcnl.Tutti.FirstOrDefault(c => c.CodiceCnel == v.Codice)?.Livelli ?? [],
        };
        var gestiti = trovati.Where(v => v.Gestito).Select(Voce).ToList();
        var altri = trovati.Where(v => !v.Gestito).Select(Voce).ToList();
        var gruppi = new List<object>();
        if (gestiti.Count > 0) gruppi.Add(new { text = "Con calcolo del cedolino", children = gestiti });
        if (altri.Count > 0) gruppi.Add(new { text = "Archivio CNEL", children = altri });
        return Json(gruppi);
    }
}
