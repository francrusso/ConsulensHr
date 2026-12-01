// Select del CCNL con ricerca nell'archivio CNEL (CcnlController): <select data-ccnl="idCampoLivello">.
// Aperta senza testo mostra i CCNL con calcolo del cedolino; scegliendone uno il campo del livello suggerisce i suoi livelli.
(function ($) {
    const lingua = { noResults: () => 'Nessun CCNL trovato', searching: () => 'Cerco…', errorLoading: () => 'Impossibile caricare l\'elenco' };

    function suggerisciLivelli(idLivello, livelli) {
        const input = idLivello && document.getElementById(idLivello);
        if (!input) return;
        let lista = document.getElementById(idLivello + '_livelli');
        if (!lista) { lista = document.createElement('datalist'); lista.id = idLivello + '_livelli'; input.after(lista); }
        lista.replaceChildren(...(livelli || []).map(l => new Option(l, l)));
        if (livelli && livelli.length) input.setAttribute('list', lista.id); else input.removeAttribute('list');
    }

    function prepara(sel) {
        if ($(sel).data('select2')) return;
        const idLivello = sel.dataset.ccnl;
        suggerisciLivelli(idLivello, (sel.dataset.livelli || '').split(',').filter(Boolean));
        $(sel).select2({
            width: '100%', language: lingua, placeholder: 'Cerca per nome, settore o codice…', allowClear: true,
            ajax: { url: '/Ccnl/Cerca', delay: 200, dataType: 'json', data: p => ({ q: p.term || '' }), processResults: d => ({ results: d }) },
            templateResult: v => v.parti ? $('<div>').append($('<div>').text(v.text), $('<div class="small text-muted">').text(v.parti)) : v.text,
        }).on('select2:select', e => suggerisciLivelli(idLivello, e.params.data.livelli))
          .on('select2:clear', () => suggerisciLivelli(idLivello, []));
    }

    $(function () {
        if (!$.fn.select2) return;
        document.querySelectorAll('select[data-ccnl]').forEach(prepara);
    });
})(jQuery);
