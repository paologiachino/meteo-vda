# meteo-vda: servizio dati stazioni VdA, analisi neve e MCP

> Partly replaced by the [design of 2026-12-24](2026-12-24-weather-api-design.md): technology, architecture and first scope.

Stato: bozza da approvare (2026-11-22). Autore: Claude con Paolo.

## 1. Intento

Un servizio in container che raccoglie i dati osservati delle stazioni meteo-idrologiche del Centro Funzionale della Valle d'Aosta (OPAS, https://presidi2.regione.vda.it/str_dataview), li archivia e li rende interrogabili per stazione, parametro e periodo. Serve a tre usi:

1. una pagina di visualizzazione (stazione, intervallo, grafico, tabella);
2. un server MCP, così che Claude possa interrogarlo per capire come è cambiata la neve (caldo, vento, nuove nevicate) e dare consigli per sci di fondo e discesa;
3. un'API REST che Zonedose chiama dal proprio backend, per esempio per stimare le condizioni lungo un percorso pianificato.

## 2. Obiettivi, non-obiettivi, anti-obiettivi

Obiettivi:
- Archivio locale dei dati orari e giornalieri, con caricamento iniziale di 365 giorni e aggiornamento continuo.
- Stima per punto (lat, lon, quota) di temperatura, vento, neve al suolo e precipitazione.
- Report sulla qualità della neve, con motivazioni leggibili e livello di confidenza.
- Un solo nucleo di analisi usato da REST, MCP e pagina.
- Webcam delle località monitorate, mostrate accanto ai dati della stazione più vicina come solo controllo visivo (sezione 5 bis).

Non-obiettivi:
- Previsioni meteo.
- Dati personali o login utente nel servizio (li gestisce Zonedose).
- Rielaborazione o ridistribuzione pubblica massiva dei dati regionali.
- Scaricare, archiviare o analizzare le immagini delle webcam (nemmeno in memoria): niente valutazione automatica della neve dalle foto. Decisione di Paolo: solo controllo visivo.

Anti-obiettivi (il progetto fallisce anche se "funziona"):
- Presentare le stime come bollettino valanghe o come misura. La qualità della neve è una stima da regole; il rischio valanghe resta nel bollettino ufficiale e non va dedotto da questo servizio. Le risposte lo dicono sempre.
- Sovraccaricare il sito regionale con richieste.

## 3. Vincoli

- La fonte non ha API pubbliche documentate. Gli endpoint POST (`/str_dataview_get_allparams_data`, `..._tbl`, `/str_dataview_get_windrose_data`, `/str_dataview_get_near_stations`) richiedono l'header `X-CSRF-Token`, incorporato nell'HTML delle pagine, e il cookie di sessione. Parametri: `id`, `aggr` (`hh` o `dd`), `from`, `to` (UTC, `YYYY-MM-DD HH:mm:ss`). Il formato esatto della risposta e la lunghezza massima di un intervallo non sono ancora verificati: sono il primo passo (sezione 8).
- Dati sotto licenza CC BY 4.0, pubblicati non validati: citare la fonte, trattare i valori recenti come provvisori.
- Prima della messa in produzione, scrivere al Centro Funzionale per segnalare l'uso e chiedere se esiste un accesso previsto.
- Orari in UTC nella fonte; il servizio salva UTC e converte solo in uscita.
- Il servizio deve girare in un container Docker. L'accesso esterno (per Claude) richiede un endpoint raggiungibile con autenticazione.

## 4. Approcci considerati

| Approccio | Pro | Contro |
| --- | --- | --- |
| A. Servizio separato con archivio locale (scelto) | Isola la fonte fragile; analisi veloce; funziona se la fonte cade; un nucleo per tre client | Un container e un database in più |
| B. Proxy sottile senza archivio | Molto semplice | Ogni report fa decine di richieste al sito; dipende dalla fonte a ogni chiamata; niente dati corretti o storici oltre i 365 giorni |
| C. Modulo dentro Zonedose (Orchard) | Un solo deploy | Dati pubblici mescolati a quelli personali; processo continuo dentro un'app web; accoppia il rilascio della fonte fragile a Zonedose; il decision record 0003 pensa ai moduli per dati utente |

Scelta di Paolo: A, in Python. Il database è dedicato (ruolo proprio) in un Postgres/PostGIS; non serve RLS perché i dati sono pubblici.

## 5. Architettura

Container unico, quattro parti:

1. **Collector**: ottiene token e cookie dalle pagine, richiama gli endpoint, salva con upsert. Se riceve 403 rinnova la sessione e riprova una volta; poi si ferma e registra l'errore. Limita le richieste (pausa fra stazioni, una alla volta).
   - Anagrafica stazioni da `/str_dataview` e `/str_dataview_station/{id}` (nome, rete, comune, quota, coordinate WGS84), aggiornata una volta a settimana.
   - Caricamento iniziale: per ogni stazione, 365 giorni a blocchi (dimensione da verificare), riprendibile.
   - Aggiornamento: ogni 30-60 minuti, ultime 48 ore, con correzione dei valori già salvati.
2. **Archivio**: tabelle `stations`, `params`, `observations_hourly` (stazione, parametro, istante UTC, valore, flag di qualità se presente) e `observations_daily`. Chiave primaria composta; indici per intervallo di tempo. Parametri chiave: 1 temperatura, 8 altezza neve, 10 e 11 vento (velocità e direzione), 93 precipitazione, 2 umidità, 5 radiazione.
3. **Analisi**: funzioni pure, senza rete né database nei test.
   - Filtri: scarto dei picchi non plausibili dei sensori neve; gestione dei dati mancanti.
   - Interpolazione per punto: temperatura con gradiente verticale stimato dalle stazioni vicine nello stesso istante più correzione per distanza; vento dalle stazioni più vicine a quota simile, senza correzione verticale; neve al suolo solo da stazioni vicine a quota simile, con confidenza che cala con distanza e dislivello.
   - Indicatori neve sulla finestra scelta (default 72 ore): variazione altezza neve a 24 e 72 ore, ore con T > 0 °C, minima e massima, cicli gelo-disgelo, vento medio e massimo, precipitazioni con T al momento (neve o pioggia).
   - Classificazione con regole esplicite: neve fresca, assestata, crosta dopo gelo, bagnata/primaverile, trasportata dal vento, insufficiente. Ogni esito riporta le regole scattate e la confidenza. Le soglie sono configurabili e saranno tarate con te.
4. **Interfacce**, tutte sul nucleo:
   - REST: `GET /stations`, `GET /stations/{id}/series?param&from&to&agg`, `GET /estimate?lat&lon&elev&at`, `GET /snow-report?station=|lat,lon,elev&days`.
   - MCP (HTTP): `list_stations`, `get_series`, `estimate_point`, `snow_report`, `compare_periods`, `get_webcams`.
   - Pagina web: scelta stazione, intervallo date, grafico e tabella, incorporabile in un sito; chiama la REST.
   - Autenticazione: token Bearer per REST e MCP. L'accesso da fuori rete si decide con il rilascio.

## 5 bis. Webcam (solo controllo visivo)

Fonti lette il 2026-11-22 (le pagine sono state aperte nel browser):

- **LoveVda** (https://www.lovevda.it/it/prima-di-partire/webcam), sito turistico ufficiale a cura dell'Assessorato Turismo, Sport e Commercio della Regione: circa 28 webcam come immagini JPEG statiche con indirizzo del tipo `/Media/LovevdaResp/Cache/Webcam/big_<codice>.jpg`. Località fra cui Antagnod, Arpy, Bionaz, Breuil-Cervinia, Brusson, Chamois, Champoluc, Cogne, Courmayeur (tre punti), Gressoney La Trinité e Saint-Jean, Ollomont, Pila, Rhêmes-Notre-Dame, Torgnon, Valgrisenche, Valsavarenche, Valtournenche.
- **Panoramica** (https://live.panoramica.it/valledaosta/rhemes/): una webcam, Val di Rhêmes (cliente: Scuola Sci Val di Rhêmes), immagini `.webp` statiche, archivio di miniature orarie. Indica solo che le webcam appartengono ai rispettivi proprietari.
- **Rhêmes Turismo** (https://www.rhemesturismo.it/webcam/): una pagina vetrina. Mostra l'immagine di Panoramica e quella di LoveVda per Rhêmes-Notre-Dame, più due webcam descritte come "360° nella frazione Chanavey" e "sulle piste del Fun Park" (incorporamento non verificato).

Regole di progetto:
- Catalogo: tabella `webcams` (id, nome, località, quota se nota, fonte, URL pagina, URL immagine, credito, stazione meteo più vicina con distanza e dislivello). Compilato a mano e verificato, non con scraping periodico delle pagine.
- Nessuna immagine viene scaricata né salvata dal servizio. L'interfaccia mostra l'immagine dalla fonte (link o incorporamento previsto dal fornitore, per esempio l'iframe di condivisione di Panoramica) con credito e collegamento alla pagina originale.
- Lo strumento MCP `get_webcams` e l'endpoint `GET /webcams?station=|lat,lon&radius` restituiscono nome, credito, link alla pagina e all'immagine, per la stazione o il punto richiesto. L'immagine non passa dal servizio.
- Nella pagina web, accanto al grafico di ogni stazione compare la webcam più vicina (e le altre entro un raggio), con la data dell'ultimo aggiornamento solo se la fonte la dichiara.
- Prima della messa in produzione, chiedere conferma d'uso ai proprietari (Regione per LoveVda, Panoramica e Scuola Sci per la webcam di Rhêmes, Rhêmes Turismo). Le informazioni legali di LoveVda non sono state lette e vanno controllate.

## 6. Integrazione con Zonedose

Il backend di Zonedose chiama la REST del servizio, non il browser: nessun CORS né token esposto. Primo uso previsto: dato un percorso pianificato (traccia PostGIS), richiedere le condizioni stimate a quote e punti significativi. L'MCP di Zonedose (non iniziato, dati personali con login) resta separato da questo.

## 7. Test e qualità

- Risposte reali della fonte registrate come fixture per i test del collector.
- Analisi con test su serie sintetiche (nevicata, disgelo, vento) e su episodi reali con esito atteso concordato con Paolo.
- Controlli: dati mancanti, buchi, fusi, valori negativi di neve, stazioni senza parametro.
- Logging senza token né credenziali; limiti di richieste verso la fonte coperti da test.

## 8. Primo passo e punti aperti

Primo passo, prima di scrivere il resto: sonda di sola lettura che registra, per una stazione, la forma della risposta degli endpoint, la dimensione massima dell'intervallo, la granularità reale di `hh` (10 minuti o oraria) e se i 365 giorni sono ottenibili. Si esegue nel container o, se Paolo lo autorizza esplicitamente, da qui.

Lasciato al costruttore:
- Dimensione dei blocchi del caricamento, frequenza esatta dell'aggiornamento.
- Struttura finale delle tabelle e degli indici.
- Soglie iniziali delle regole di classificazione (da tarare con esempi reali).
- Libreria per il grafico nella pagina web.
- Meccanismo di esposizione esterna dell'MCP.
- Associazione webcam-stazione e quote delle webcam (le fonti non le indicano).
- Come incorporare in modo corretto le due webcam di Rhêmes Turismo (360° e Fun Park), non verificate.

Scelte mie, da confermare: archivio in Postgres dedicato (non SQLite) per riusare PostGIS; aggiornamento ogni 30-60 minuti invece che ogni 10; analisi con default di 72 ore.
