# Funzionalità

Cosa fa Consulens HR, sezione per sezione, e chi può fare cosa.
Per come è fatto il codice vedi [architettura.md](architettura.md).

Consulens HR è il portale di uno studio di consulenza del lavoro e delle aziende sue clienti: anagrafica e contratti del
personale, ferie e permessi con i saldi in ore, presenze mensili da passare al consulente, distribuzione di buste paga,
CU e contratti. **Non calcola i cedolini**: i PDF arrivano dal gestionale paghe dello studio.

## Ruoli

| Ruolo | Chi è | Cosa fa |
|---|---|---|
| **Super amministratore** | Il titolare dello studio | Tutto ciò che fa un consulente, su tutte le aziende. In più crea i consulenti, assegna loro le aziende e gestisce gli accessi di tutti. |
| **Consulente** | Personale dello studio | Lavora solo sulle aziende che gli sono assegnate (e su quelle che crea). Crea aziende, gestisce personale e contratti, carica buste paga e CU, riceve e elabora le presenze. Non decide le richieste di ferie. |
| **Referente azienda** | Chi gestisce il portale per l'azienda | Solo la propria azienda: completa il profilo, gestisce personale, team e organigramma, approva le richieste, compila e invia le presenze del mese. |
| **Dipendente** | La persona | Solo sé stesso: completa i propri dati, chiede ferie e permessi, segna i giorni in ufficio, vede contratto, buste paga e CU. |

### Menù per ruolo

- **Dipendente**: I miei dati, Il mio contratto, Calendario, Richieste, Documenti (buste paga e CU).
- **Referente**: Panoramica, Profilo azienda, Personale (elenco, team, organigramma), Presenze e assenze, Documenti (anche Contratti).
- **Consulente**: Panoramica, Aziende, Personale, Presenze e assenze, Turni di lavoro, Documenti (anche Calcola busta paga); il super amministratore anche Utenti (consulenti compresi).
- Durante il **percorso guidato** (referente o dipendente al primo accesso) c'è solo la voce del profilo da completare.

Il pulsante in alto a destra cambia con la sezione ("Aggiungi persona", "Nuova azienda", "Nuova richiesta", "Carica busta paga"…).

Negli elenchi ogni filtro applicato (ricerca, azienda, consulente, team, sezione…) compare come chip sotto la barra dei
filtri: la ✕ lo toglie e torna a mostrare tutto. Nel percorso in alto i livelli sono cliccabili (es. Aziende › nome
dell'azienda › Organigramma): non ci sono link "indietro" sopra il titolo.

## Accesso

- Login con email e password (almeno 10 caratteri, con maiuscole, minuscole e numeri). Dopo 5 tentativi falliti
  l'account si blocca per 15 minuti. "Ricorda accesso" mantiene la sessione anche chiudendo il browser.
- Nessuno si registra da solo: gli accessi nascono da un **invito**. L'invito crea l'utente senza password e manda un
  link per sceglierla, valido 3 giorni e utilizzabile una volta sola. Se l'email non è configurata, il link compare a chi
  invita, che lo comunica da sé.
- "Password dimenticata?" usa lo stesso link e risponde allo stesso modo che l'email esista o no.
- Un utente disattivato non entra più e le sue sessioni aperte decadono entro 5 minuti.

## Aziende

- **Elenco** (studio): tutte le aziende, anche le archiviate, con la colonna Stato e le pillole Tutte, Attive,
  Profilo da completare, Archiviate; ricerca per ragione sociale o partita IVA; il super amministratore filtra per
  consulente e vede la colonna "Consulente".
- **Nuova azienda**: la partita IVA viene verificata sul registro europeo VIES, che precompila ragione sociale e sede.
- **Scheda e modifica**: una sola schermata, il **Profilo azienda**, da qualunque punto si arrivi (nome o matita
  nell'elenco, notifiche, utenti, menù del referente; il vecchio indirizzo `/Aziende/Modifica` porta lì). È la stessa
  pagina del referente (intestazione con logo e stato, sezioni a schede), con in più le azioni dello studio: personale, organigramma, archiviazione,
  consulente assegnato (per il super amministratore) e i referenti con accesso al portale (con invito).
- **Archiviazione**: il consulente archivia un'azienda (non è più tra le attive, i dati restano) e la ripristina, sia
  dall'elenco (icona nella colonna Azioni) sia dal suo profilo.
- **Eliminazione**: un'azienda archiviata si può eliminare per sempre dall'elenco o dal suo profilo ("Elimina", scrivendo
  la ragione sociale come conferma). Si cancellano anche personale, contratti, buste paga, CU, documenti e archivio storico,
  presenze, richieste, turni, team e gli accessi di referenti e dipendenti, con i file nell'archivio.

### Profilo azienda

Il referente lo compila al primo accesso; il consulente può farlo per conto dell'azienda. La pagina è sempre la stessa,
a schede, in ogni stato: le sezioni si aprono in qualsiasi ordine, ognuna si salva da sé, quelle ancora da compilare hanno
un pallino giallo e, finché il profilo non è completo, "Salva" porta alla sezione successiva. Il Riepilogo è l'ultima
scheda: da lì si conferma, solo quando non manca nulla.

1. **Dati societari**: ragione sociale, forma giuridica, codice fiscale, REA, ATECO, inizio attività, PEC (facoltativa), email, telefono.
2. **Sedi**: sede legale obbligatoria, sede operativa facoltativa (validate sull'elenco ISTAT dei comuni).
3. **Legale rappresentante**.
4. **Contratto e posizioni**: CCNL, matricola INPS, codice ditta e PAT INAIL, Cassa Edile, ente bilaterale, fondo
   pensione, orario; oppure "nessun contratto attivo".
5. **Paghe**: IBAN di addebito, giorno di pagamento, note.
   **Cambio consulente** (solo per le aziende già operative che arrivano da un altro consulente): consulente precedente,
   contatti, data del cambio, ultimo mese elaborato; tutti facoltativi, non serve per completare il profilo.
6. **Riepilogo e conferma privacy** (art. 28 GDPR): il profilo diventa completo e i consulenti dell'azienda ricevono un'email.

La scheda **Tipi di richiesta**: l'azienda sceglie quali richieste
offrire ai dipendenti (ferie e malattia ci sono sempre; smart working, presenza in ufficio, straordinari e le altre
assenze si possono disattivare).

## Personale

### Elenco (`/Dipendenti`)

- Due schede: **Personale dipendente** e **Professionisti esterni**, in base al tipo del contratto più recente.
- Stati: Attivo (contratto in corso), Firmato (inizia in futuro), Scaduto (finito senza cessazione), Cessato, Tutti.
- Ricerca per nome, cognome e codice fiscale; lo studio filtra anche per azienda.
- Ogni riga: team, retribuzione annua e mensile del contratto di riferimento, PDF del contratto ("Apri" o "Da caricare"),
  scadenza e stato.

### Assunzione

"Aggiungi persona" apre la scheda vuota; dopo il salvataggio si apre la scheda **Contratto** della persona con il
modulo del nuovo contratto o incarico. È lo stesso modulo con cui si corregge un contratto ("Modifica dati" nella stessa
scheda): un'unica schermata per vedere, registrare e modificare. Ci si arriva anche dal pulsante "Nuovo contratto" della
scheda Contratto e da Documenti › Nuovo contratto, scegliendo una persona esistente o creandone una.

Regole: CCNL e livello obbligatori solo per il lavoro dipendente; i professionisti esterni non maturano ferie né ROL;
almeno 16 anni alla data di inizio; niente contratti sovrapposti; il codice fiscale è unico nell'azienda.

**CCNL dall'archivio CNEL**: nel contratto e nel profilo dell'azienda (passo "Contratto e posizioni") il CCNL non si
scrive a mano ma si sceglie da una select con ricerca sui CCNL vigenti del settore privato depositati al CNEL (circa
1.100, file `src/CL.Domain/Paghe/Ccnl/ccnl_cnel.csv`, aggiornamento CNEL al 31.10.2026; `CDIV` per i contratti senza
codice). Aperta senza testo propone i CCNL con calcolo del cedolino; si cerca per titolo, parti firmatarie o codice.
Si salva il codice CNEL (es. H011), lo stesso di UniEmens: un testo diverso viene rifiutato. Per i CCNL gestiti dal
motore paghe il campo del livello suggerisce i livelli. Il nuovo contratto propone il CCNL del profilo dell'azienda.
I contratti vecchi con il CCNL scritto a mano lo mostrano com'era; alla prima modifica va scelto dall'elenco.

### Scheda della persona

Una sola pagina per vedere e modificare (per studio e referente non esistono altre schermate con gli stessi dati:
anche il vecchio indirizzo "Dati personali" della persona e la notifica dei dati aggiornati portano qui), con le sezioni:

- **Anagrafica**: dati personali, residenza, IBAN, foto, genere e pronomi (da cui nasce l'avatar segnaposto), sede di
  lavoro, team, posizione, responsabile diretto, team di cui è responsabile, referente paghe (uno per azienda), accesso
  al portale e i **dati per le paghe** compilati dal dipendente.
- **Contratto**: nuovo contratto e correzione con lo stesso modulo, cessazione, PDF firmato (massimo 10 MB), contratti precedenti.
- **Assenze e presenze**: saldi di ferie e ROL con il residuo dell'anno precedente (modificabile da studio e referente),
  giorni in ufficio, da remoto e di assenza mese per mese, elenco delle richieste.
- **Buste paga** della persona.

### Contratto: modalità di lavoro

Ogni contratto indica la modalità: **in presenza**, **ibrido** (con i giorni in ufficio a settimana) o **full remote**.
A chi lavora in presenza si possono concedere giorni di smart working a settimana o al mese.

## Area del dipendente

- **Marchio**: in alto a sinistra, al posto di Consulens, c'è il logo dell'azienda del dipendente (senza logo, il suo
  nome), così il portale sembra quello interno dell'azienda.
- **I miei dati**: percorso in 6 passi (anagrafica, residenza, stipendio e TFR, detrazioni e familiari a carico, altri
  dati, riepilogo con dichiarazione). Finché non è completo il portale mostra solo questo. IBAN, residenza e cellulare
  vanno anche nell'anagrafica usata dallo studio. I consulenti e i referenti dell'azienda ricevono un'email al completamento
  e a ogni modifica.
- **Il mio contratto**: in sola lettura, con sede, team, responsabile (o chi approva le sue richieste) e contratti precedenti.
- **Calendario** (`/Ufficio`): il mese con le proprie richieste; da qui si segnano i giorni in ufficio o si chiede lo smart working.

## Team e organigramma

- Team con nome, team superiore, responsabile, colore ed emoji. I sotto-team ereditano il colore, più chiaro a ogni
  livello. Un team con sotto-team o con membri non si elimina.
- **Organigramma**: albero azienda → team → persone, con zoom (con il logo, in cima solo il logo e il numero di persone;
  sotto il nome la posizione o, se manca, la mansione del contratto). Si trascina una persona sul badge di un altro team
  (o su una persona di quel team) per spostarla; su "Senza team", sempre presente quando ci sono team, le si toglie il
  team. Il badge "+ Nuovo team" apre lo stesso modulo della pagina Team e poi torna all'organigramma.
- **Chi approva ferie e permessi**: il responsabile diretto; altrimenti il responsabile del team, salendo ai team
  superiori se è la persona stessa; altrimenti il referente dell'azienda.

## Richieste: ferie, permessi e malattia

### Nuova richiesta

Un modulo unico, con i gruppi **Presenze** (smart working, presenza in ufficio, straordinario) e **Assenze** (ferie,
ROL, malattia, L. 104, congedi, lutto, permesso non retribuito, altro). Compaiono solo i tipi abilitati dall'azienda.

- Le ore si calcolano sui giorni lavorativi del contratto, escluse domeniche, festività nazionali e santo patrono
  (il sabato è lavorativo solo con la settimana di 6 giorni). Un permesso a ore vale un solo giorno.
- Servono un contratto attivo per tutto il periodo e nessuna sovrapposizione (ammessi più permessi a ore nello stesso
  giorno entro l'orario). Una richiesta a cavallo d'anno va divisa in due.
- **Malattia**: protocollo del certificato obbligatorio, approvata subito.
- **Ferie e permessi**: restano in attesa. Il dipendente non può superare il saldo disponibile; l'azienda sì. Il referente
  può approvarli subito mentre li registra.

### Decisioni e cancellazioni

- Ferie e permessi li approva il **referente** (per tutta l'azienda) o il **responsabile** indicato dall'organigramma.
  Lo studio non decide. Un rifiuto richiede un motivo, visibile al dipendente.
- **Annulla**: una richiesta in attesa, o approvata e non ancora iniziata.
- **Chiedi cancellazione**: su una richiesta già approvata (anche passata) il dipendente lo chiede con un motivo; il
  referente o il responsabile conferma o respinge.
- **Revoca**: il referente può annullare qualunque richiesta attiva, anche approvata e passata (es. registrata per errore).

### Saldi di ferie e ROL

- Ogni mese con almeno 15 giorni di rapporto matura 1/12 della spettanza annua del contratto (riproporzionata al part-time).
- **Residuo** = residuo dell'anno precedente + maturato − approvate. **Disponibile** = residuo − richieste in attesa.

### Elenco richieste (`/Assenze`)

Un elenco unico di assenze, smart working e straordinari dell'anno scelto, più quelle in attesa di qualunque anno; in
cima ciò che è da decidere. Filtri per stato e anno, ricerca per nome; lo studio filtra anche per azienda. Il dipendente
vede in cima i propri saldi e, se è responsabile di qualcuno, le richieste del suo team da approvare.

### Calendario aziendale (`/Assenze/Calendario`)

Per studio e referente: il mese a settimane intere con presenti (col colore del team), in ufficio, in smart working,
assenti per categoria (approvati e in attesa), chiusure e festività. Filtri per azienda, team (con i sotto-team) e luogo.

### Chiusure aziendali

Si creano dal calendario (es. ferie estive, ponte di Natale): registrano ferie già approvate per chi ha un contratto
nel periodo, saltando chi è già assente. Eliminando la chiusura si tolgono anche quelle ferie. Una chiusura sta in un
solo anno e dura al massimo due mesi.

## Smart working, giorni in ufficio e straordinari

- **Chi lavora da remoto** (contratto ibrido o full remote, o sede "Smart working") segna i giorni in cui va in ufficio,
  senza approvazione, dal primo del mese in corso.
- **Chi lavora in presenza** chiede lo smart working da oggi in poi, entro i giorni concessi dal contratto; lo approva
  il referente.
- **Straordinari**: dal mese scorso fino a 31 giorni da oggi, da 0,5 a 12 ore a mezz'ore, in un giorno coperto da
  contratto. Li approva il referente; una volta approvati compaiono già nelle presenze del mese, separati in feriali e festivi.

## Presenze del mese (`/Presenze`)

- Il **referente** compila il foglio della sua azienda: per persona giorni lavorati, in ufficio e da remoto, ore di
  assenza prese dal portale e variazioni (straordinari, buoni pasto, premi, rimborsi, anticipi). Buoni pasto e
  straordinari approvati sono già proposti. Si salva in bozza o si **invia**: le assenze vengono fotografate e il foglio
  non è più modificabile.
- Lo **studio** ha il cruscotto delle aziende attive: sollecita, esporta in CSV (una o tutte), segna il mese come
  elaborato, riapre per correzioni.
- Nei primi 10 giorni del mese si propone il mese precedente, poi quello in corso.

## Documenti

### Buste paga (`/BustePaga`)

- **Caricamento in blocco** (studio o referente): ogni PDF viene abbinato alla persona dal nome del file, per codice
  fiscale o per matricola (gli zeri iniziali non contano). Massimo 10 MB a file e 200 MB in tutto; i doppioni (stessa
  impronta SHA-256) vengono scartati. Si pubblica subito o si lascia in bozza.
- Lo studio può caricare un singolo cedolino dalla scheda, pubblicare, ritirare o eliminare (solo le bozze).
- Alla pubblicazione la persona riceve un'email (senza allegato). La prima apertura vale come presa visione.
- Il dipendente vede solo i propri cedolini pubblicati.

### Calcola busta paga (`/Cedolini`, solo studio)

Motore paghe che calcola il cedolino dai dati del portale. Per ora gestisce tre CCNL, riconosciuti dal codice CNEL del
contratto: **Terziario, distribuzione e servizi Confcommercio** (H011, rinnovo 22.3.2024), **Metalmeccanica industria**
(C011, rinnovo 22.11.2025) e **CED, imprese ICT, professioni digitali e STP** (H601, Assoced/LAIT – UGL Terziario, rinnovo
28.7.2025: scatti solo per chi era in forza al 31.12.2018, indennità di funzione dei quadri, EBCE e Fondo EASI). Il livello
si può scrivere anche alla vecchia maniera ("4", "5S", "3S").

- **Dati usati**: contratto in corso (CCNL, livello, part-time, RAL, data di assunzione per gli scatti), profilo del
  dipendente (residenza al 1° gennaio, familiari a carico, richiesta detrazioni, TFR al fondo), profilo dell'azienda
  (voce INAIL, contratti integrativi), presenze comunicate (straordinari, ore non retribuite, malattia, buoni pasto, premi,
  rimborsi, anticipi), trattenute e benefit attivi. Il numero di dipendenti in forza decide CIGS, FIS e Fondo di Tesoreria.
- **Calcolo**: paga base, contingenza, terzo elemento/EDR, scatti, superminimo (RAL oltre i minimi; sotto i minimi c'è un
  avviso); malattia con carenza e integrazione del CCNL (un solo evento nel mese); straordinari con le maggiorazioni;
  elemento perequativo dei metalmeccanici a giugno; contributi INPS per settore, dimensione e qualifica, con l'1% oltre
  la prima fascia e il massimale annuo per chi ha il primo contributo dopo il 1995 (dato nella card "Contribuzione INPS"
  della scheda, altrimenti stimato dall'età); esoneri contributivi assegnati nella stessa card (bonus giovani e donne,
  stabilizzazione under 35, assunzione madri, under 30, Decontribuzione Sud lato azienda; madri con 3 figli sulla quota
  del dipendente), con tetto mensile ridotto col part-time e in trentunesimi, condiviso con tredicesima e quattordicesima,
  senza toccare INAIL, FIS, Fondo di Tesoreria e 0,30% fondi interprofessionali; Fondo Est, ente bilaterale, QuAS, Metasalute, Fon.Te/Cometa per chi ha il TFR al fondo; IRPEF 2026
  (23/33/43%) con detrazioni per lavoro e familiari, cuneo fiscale (somma esente fino a 20.000 €, ulteriore detrazione fino
  a 40.000 €), trattamento integrativo; tassazioni agevolate L. 199/2025 (5% sugli aumenti da rinnovo CCNL con reddito
  dell'anno prima fino a 33.000 €, 15% su festivo, notturno e turni fino a 1.500 € con reddito fino a 40.000 €, 1% sui
  premi di risultato da accordo depositato fino a 5.000 € con reddito fino a 80.000 €), sulle somme al netto dei
  contributi e fuori da IRPEF e addizionali, con rinuncia del dipendente; addizionali regionali con le agevolazioni per
  figli e disabilità (Bolzano, Campania, Liguria 2025, Marche, Piemonte, Puglia, Sardegna, Trento, Veneto) e comunali con
  esenzioni e soglie delle delibere; addizionali dell'anno precedente in rate; TFR e costo azienda.
- **Anno intero**: si elaborano in sequenza i mesi da gennaio, con quattordicesima a luglio (commercio), tredicesima e
  conguaglio fiscale a dicembre o alla cessazione. Le addizionali dell'anno prima si stimano rielaborando l'anno
  precedente, oppure il consulente le scrive a mano.
- **Schermata di emissione** (menù Documenti › Calcola busta paga): a sinistra i campi in cinque sezioni (dipendente e periodo, inquadramento con qualifica e
  reddito presunto, variabili del mese con premi di risultato e maggiorazioni notturne, addizionali dell'anno precedente,
  tassazioni agevolate con reddito dell'anno prima stimato e rinuncia) già compilati dal portale e modificabili; a
  destra l'anteprima della busta paga su foglio A4 (con il logo dell'azienda sopra la ragione sociale, se caricato, e
  il riquadro di ferie e permessi in ore: residuo dell'anno prima, maturato, goduto nel mese e nell'anno, residuo), con zoom, apertura in una nuova scheda e "Scarica PDF" (stampa del
  documento dal browser). Ogni modifica aggiorna l'anteprima senza ricaricare; azienda, dipendente e periodo ricaricano la pagina. Le variabili corrette a mano
  valgono solo per il mese mostrato ("Riprendi dalla comunicazione presenze" le annulla).
- **Avvisi**: tutto ciò che il calcolo non sa o approssima (CCNL non gestito, comunicazione presenze mancante, comuni
  con esenzioni legate a condizioni personali, reddito dell'anno prima non noto, tetti raggiunti…).
- **PDF ed emissione**: "Scarica PDF" genera il PDF sul server (QuestPDF, licenza Community), con lo stesso disegno
  dell'anteprima. "Salva come bozza" e "Pubblica al dipendente" lo mettono tra le buste paga della persona (stesso
  percorso del caricamento, con lordo e netto; la pubblicazione manda l'avviso). Un cedolino dello stesso mese e tipo già
  presente blocca il salvataggio: va eliminato prima dalle buste paga.

Parametri normativi in `src/CL.Domain/Paghe/Normativa` (INPS circ. 6/2026, IRPEF L. 199/2025, addizionali regionali
MEF 2025-2026, addizionali comunali dall'open data MEF in `addizionali_comunali.csv`) e CCNL in `src/CL.Domain/Paghe/Ccnl`:
si aggiornano lì a ogni rinnovo o circolare, con la fonte nel commento.

### CU (`/Documenti/Cu`)

Una riga per persona per anno d'imposta (di norma l'anno precedente). Studio e referente caricano, sostituiscono (una
CU per persona e anno) ed eliminano; la sostituzione azzera la presa visione. Il dipendente vede tutte le sue CU.

### Contratti (`/Documenti/Contratti`)

Tutti i contratti con stato e PDF, oppure "Da caricare". Il dipendente viene portato a "Il mio contratto".

### Archivio storico (`/Documenti/Storico`)

Solo per le aziende che arrivano da un altro consulente (tipo di attività "Attività già operativa"): i documenti degli anni
precedenti al subentro, per anno (CU, Modello 770, UniEmens, DM10, autoliquidazione INAIL, F24, verbali ispettivi,
contenziosi, altro). Lo vedono studio e referente, non i dipendenti; per le aziende nuove la voce di menù non c'è.

Tutti i file stanno nell'archivio privato e si aprono solo passando dal portale, che controlla chi li chiede.

## Panoramica (home)

Per studio e referente: cose da fare, indicatori, chi c'è oggi (in ufficio, da remoto, assenti), richieste in attesa
(il referente le approva da lì), grafici delle assenze degli ultimi 12 mesi e delle ferie per persona, contratti in
scadenza entro 60 giorni, scadenze dei prossimi due mesi (contratti, chiusure, consegna CU del 16 marzo).
Il dipendente viene portato al suo calendario.

## Utenti e consulenti

- **Utenti** (solo super amministratore): l'elenco di tutti gli accessi, consulenti compresi, con le pillole per tipologia
  (Tutti, Super amministratori, Consulenti, Referenti azienda, Personale) e la ricerca. Azioni: reinvio del link,
  attiva/disattiva (non su sé stessi), cambio email; per i consulenti anche le aziende assegnate.
- **Aggiungi altro utente** (solo super amministratore): referente di un'azienda, accesso per una persona del personale
  (anche come referente), consulente.
- Il **consulente** gestisce gli accessi delle sue aziende dal profilo dell'azienda (referenti, con invito) e dalla scheda
  di ogni persona (accesso del dipendente, anche come referente): stesse azioni, solo per le aziende assegnate.
- **Aziende di un consulente** (dalla pagina Utenti): il super amministratore assegna le aziende con le caselle di spunta.
  I consulenti si creano da "Aggiungi altro utente".

## Notifiche

Ogni evento importante genera una **notifica in piattaforma** per chi è coinvolto: la campanella in alto mostra le
ultime e quante sono da leggere, la pagina **Notifiche** (`/Notifiche`) le elenca tutte con ricerca, filtro per sezione,
"Segna come letta" / "Segna tutte come lette" e "Vai alla sezione", che apre la pagina dell'evento e la segna come letta.
Chi compie un'azione non riceve la notifica della propria azione.

Le notifiche in piattaforma sono **sempre attive**. In **Impostazioni notifiche** (`/Notifiche/Impostazioni`, anche dalla
campanella e dal profilo) ognuno sceglie per quali tipologie ricevere **anche l'email**: interruttore per tipologia,
"Disattiva tutte" per sezione e interruttore generale del canale Email; ogni scelta si salva subito. Senza scelta l'email è
attiva. Compaiono solo le tipologie che il ruolo può ricevere.

**WhatsApp**: ognuno collega il proprio cellulare dalle impostazioni (al dipendente si propone quello dell'anagrafica),
dà il consenso e conferma il numero con il codice ricevuto su WhatsApp (pochi minuti di validità, al massimo 5 tentativi,
un nuovo codice ogni minuto). Poi accende WhatsApp per le tipologie che vuole: senza scelta è spento, perché ogni messaggio
ha un costo. I messaggi arrivano dal numero Consulens +39 349 584 4020, con il titolo e il testo della notifica e il
pulsante "Apri nel portale". "Scollega" toglie numero e consenso e ferma subito gli invii.

"I consulenti dell'azienda" sono quelli a cui l'azienda è assegnata; se non è assegnata a nessuno, la notifica va ai
super amministratori. Le email partono in background; senza server SMTP configurato arrivano solo le notifiche in
piattaforma (il consulente lo vede scritto nelle impostazioni). L'email arriva solo a chi ha già attivato l'accesso.

| Sezione | Tipologia | Chi la riceve |
|---|---|---|
| Ferie e permessi | Nuova richiesta da approvare | Il responsabile (se ha un accesso attivo), altrimenti i referenti |
| | Richiesta approvata o rifiutata | La persona (con il motivo del rifiuto) |
| | Cancellazione da decidere | Il responsabile, altrimenti i referenti |
| | Cancellazione confermata o respinta | La persona |
| | Richiesta revocata (anche smart working e straordinari) | La persona |
| | Chiusura aziendale | Le persone a cui sono state registrate le ferie |
| Smart working e straordinari | Smart working / straordinario da approvare | I referenti |
| | Smart working / straordinario approvato o rifiutato | La persona |
| Turni di lavoro | Turni pubblicati | Ogni persona, con il periodo dei suoi turni |
| | Cambio turno da approvare | I referenti |
| | Cambio turno approvato o rifiutato | Il richiedente e, per uno scambio approvato, il collega |
| Presenze del mese | Presenze inviate | I consulenti dell'azienda |
| | Promemoria presenze, presenze da correggere, presenze elaborate | I referenti |
| Documenti | Nuova busta paga, nuova CU, contratto o lettera di variazione caricati | La persona |
| | Documento personale caricato | Caricato dalla persona: referenti e consulenti; caricato da loro: la persona |
| | Archivio storico | Caricato dallo studio: i referenti; caricato dal referente: i consulenti |
| Personale | Dati personali compilati o modificati, nuovo contratto o incarico, cessazione | Consulenti e referenti dell'azienda |
| Aziende | Profilo azienda completato | I consulenti dell'azienda |
| | Azienda assegnata | Il consulente a cui il super amministratore la assegna |
| Scadenze | Contratto a termine in scadenza (30 giorni, senza contratto successivo né cessazione) | Consulenti e referenti |
| | Documento personale in scadenza (30 giorni) | La persona, i consulenti e i referenti |

I promemoria delle scadenze si controllano poco dopo l'avvio e poi ogni 6 ore; ognuno arriva una volta sola (se la data
cambia, per esempio con una proroga, arriva un nuovo promemoria).

Invito, recupero password e cambio dell'email di accesso arrivano sempre per email e non si possono spegnere.

## Indirizzi e partita IVA

- I campi di indirizzo suggeriscono comuni dall'elenco ISTAT (circa 8.000) e vie dal servizio Photon di OpenStreetMap
  (solo Italia), compilando CAP e provincia.
- La partita IVA di una nuova azienda si verifica sul registro VIES della Commissione europea.

## Turni di lavoro

Il calendario mostra dipendenti, foto e badge del team sulle righe e i giorni sulle colonne. Sono disponibili viste giorno, settimana e mese e filtri per persona, team e sede abituale; il consulente filtra prima per azienda (anche "Pubblica i turni" vale solo per l'azienda scelta). La navigazione e i colori riprendono il calendario presenze. Le assenze approvate o in attesa compaiono nelle celle; le assenze approvate di giornata intera sono escluse dal conteggio delle ore pianificate. Non vengono calcolati cedolini, costi retributivi o maggiorazioni.

### Turni salvati e cicli giornalieri

La libreria dei turni salvati è del referente dell'azienda: il consulente non la vede (nel menù ha solo il calendario dei turni).

La libreria per azienda contiene turni con nome, giorni della settimana e orari, oppure cicli giornalieri ordinati (es. Mattina 06–14 → Pomeriggio 14–22 → Notte 22–06 → Smonto → Riposo). I notturni terminano il giorno successivo; smonto e riposo non conteggiano ore lavorate. Il ciclo parte dalla prima fase alla data iniziale e avanza ogni giorno di calendario, ripetendosi; nei giorni della settimana esclusi non genera assegnazioni. Si può limitare un modello a uno o più team con una multiselezione facoltativa; senza selezione è disponibile per tutti. La modifica del modello non modifica retroattivamente le assegnazioni.

Da **Nuovo turno** si selezionano uno o più dipendenti, un periodo e un modello salvato; in alternativa si indicano giorni e orari personalizzati. L'inserimento è unico e atomico: sovrapposizioni, team incompatibili, assenze approvate di giornata intera o giornate fuori dal rapporto di lavoro bloccano tutto l'invio. La durata massima di un turno lavorato è 24 ore, il periodo massimo è un anno. Lo smonto può seguire il notturno che termina al mattino.

### Pubblicazione

Le assegnazioni nascono in **bozza** e sono visibili solo al referente e al consulente nel rispettivo perimetro. **Pubblica i turni** rende visibili ai dipendenti i turni del periodo e dei filtri mostrati. Anche il calendario personale include solo turni pubblicati. Una modifica gestionale riporta il turno in bozza fino alla nuova pubblicazione. Prima della pubblicazione vengono ricontrollate le assenze approvate.

### Richiesta di modifica e scambio

Il dipendente sceglie **Modifica / scambio turno** dal modulo **Nuova richiesta**, oppure clicca un turno pubblicato nel proprio calendario turni. Può proporre un nuovo orario o selezionare un collega della stessa azienda e uno dei suoi turni pubblicati. Per lo scambio deve confermare l'accordo già raggiunto con il collega; questa dichiarazione non equivale a una conferma digitale del collega.

La richiesta compare nel normale elenco **Richieste**, con gli stessi filtri per anno e stato. Finché è in attesa, i turni restano invariati e il richiedente può ritirarla. Decide il referente azienda: l'approvazione verifica proprietà, versioni dei turni, pubblicazione, date future, contratto, vincoli di team, assenze approvate e sovrapposizioni. Lo scambio aggiorna entrambe le assegnazioni nello stesso salvataggio; una modifica approvata è subito visibile. Se i turni sono stati modificati nel frattempo, lo scambio non viene applicato e serve una nuova richiesta. Il consulente vede le richieste nel proprio perimetro ma non le approva.
