// Schermata del cedolino: i campi a sinistra aggiornano l'anteprima A4 a destra (iframe su /Cedolini/Anteprima)
// mentre si scrive. Azienda, dipendente e periodo ricaricano la pagina con i soli dati di
// partenza, perché cambiano contratto e comunicazione presenze da cui si parte.
(function () {
    const editor = document.getElementById('cedolinoEditor');
    const form = document.getElementById('formCedolino');
    if (!editor || !form) return;
    const cornice = document.getElementById('cornice');
    const foglio = document.getElementById('foglioAnteprima');
    const scroll = foglio.parentElement;
    const apri = document.getElementById('apriAnteprima');
    const pdf = document.getElementById('scaricaPdf');
    const larghezzaA4 = 794; // 210 mm a 96 dpi
    let zoom = null; // null = adatta alla larghezza del pannello

    const parametri = () => {
        const p = new URLSearchParams();
        for (const [k, v] of new FormData(form)) if (v !== '' && k !== '__RequestVerificationToken') p.append(k, v);
        return p.toString();
    };

    // Il foglio si scala per stare nel pannello; l'iframe prende l'altezza del documento.
    function adatta() {
        const doc = cornice.contentDocument;
        const altezza = doc ? doc.documentElement.scrollHeight : 1123;
        const s = zoom ?? Math.min(1, (scroll.clientWidth - 32) / larghezzaA4);
        cornice.style.width = larghezzaA4 + 'px';
        cornice.style.height = altezza + 'px';
        cornice.style.transform = `scale(${s})`;
        foglio.style.width = (larghezzaA4 * s) + 'px';
        foglio.style.height = (altezza * s) + 'px';
    }
    cornice.addEventListener('load', adatta);
    // Il pannello cambia larghezza (griglia, menù laterale, interruttore dell'anteprima): il foglio si riadatta.
    new ResizeObserver(() => { if (zoom === null) adatta(); }).observe(scroll);
    adatta();
    document.getElementById('zoomPiu').addEventListener('click', () => { zoom = Math.min(1.5, (zoom ?? 1) + 0.1); adatta(); });
    document.getElementById('zoomMeno').addEventListener('click', () => { zoom = Math.max(0.4, (zoom ?? 1) - 0.1); adatta(); });

    // Passi a fisarmonica: uno aperto per volta; "Conferma dati" chiude il passo e apre il successivo.
    const passi = [...form.querySelectorAll('[data-passo]')];
    function apriPasso(passo) {
        passi.forEach(p => {
            const aperto = p === passo;
            p.classList.toggle('aperto', aperto);
            p.querySelector('.testa-passo').setAttribute('aria-expanded', aperto ? 'true' : 'false');
            p.querySelector('.corpo-passo').hidden = !aperto;
        });
    }
    passi.forEach((p, i) => {
        p.querySelector('.testa-passo').addEventListener('click', () => apriPasso(p));
        p.querySelector('[data-conferma]')?.addEventListener('click', () => {
            const prossimo = passi[i + 1];
            if (!prossimo) return;
            apriPasso(prossimo);
            prossimo.scrollIntoView({ block: 'nearest', behavior: 'smooth' });
            prossimo.querySelector('input:not([type=hidden]), select')?.focus({ preventScroll: true });
        });
    });

    // Interruttore "Mostra anteprima": senza anteprima i campi prendono tutta la larghezza.
    const mostra = document.getElementById('mostraAnteprima');
    mostra.addEventListener('change', () => { editor.classList.toggle('senza-anteprima', !mostra.checked); adatta(); });

    // Dati di partenza: si ricarica la pagina (cambiare azienda azzera il dipendente; le variabili tornano dalla comunicazione).
    form.querySelectorAll('[data-ricarica]').forEach(campo => campo.addEventListener('change', () => {
        const p = new URLSearchParams();
        ['AziendaId', 'DipendenteId', 'Mese', 'Anno'].forEach(k => {
            const v = form.elements[k]?.value;
            if (v && !(campo.dataset.azzera || '').split(' ').includes(k)) p.set(k, v);
        });
        location.search = p.toString();
    }));

    let attesa = null, richiesta = 0;
    function aggiorna() {
        const qs = parametri();
        const n = ++richiesta;
        cornice.src = cornice.dataset.base + '?' + qs;
        apri.href = cornice.dataset.base + '?' + qs;
        if (pdf) pdf.href = pdf.dataset.base + '?' + qs;
        history.replaceState(null, '', location.pathname + '?' + qs);
    }
    form.addEventListener('input', ev => {
        if (ev.target.matches('[data-ricarica]')) return;
        if (ev.target.closest('[data-variabili]')) form.elements['VariabiliModificate'].value = 'true';
        clearTimeout(attesa);
        attesa = setTimeout(aggiorna, 400);
    });
    form.addEventListener('change', ev => {
        if (ev.target.matches('select:not([data-ricarica]), input[type=checkbox]')) { clearTimeout(attesa); aggiorna(); }
    });
    // Invio con Invio da tastiera: solo aggiornamento; i pulsanti di salvataggio (POST) inviano davvero il modulo.
    form.addEventListener('submit', ev => { if ((ev.submitter?.getAttribute('formmethod') || '').toLowerCase() !== 'post') { ev.preventDefault(); aggiorna(); } });
})();
