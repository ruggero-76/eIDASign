# eIDASign 1.3 — Software Open Source di Firma Digitale e Verifica eIDAS (Windows)

**eIDASign** è un software libero (Open Source) per **Windows 7, 8, 8.1, 10 e 11** progettato per apporre la **Firma Elettronica Qualificata (FEQ)** e la **Firma Elettronica Avanzata (FEA)** — in modalità **singola o massiva** — nei tre formati standard europei **PAdES-B-LTV / LTA (`.pdf`)**, **CAdES-B-LTV / LTA (`.p7m`)** e **XAdES-B-LTV / LTA (`.xml`)** con supporto opzionale per **Marca Temporale (TSA RFC 3161)**, e per effettuare la **verifica crittografica e normativa** (singola o multi-file, anche retroattiva alla data/ora selezionata) con **controllo incrociato nell'Elenco di Fiducia Europeo (EUTL / TL-IT e 31 Paesi UE/SEE)** secondo il **Regolamento (UE) n. 910/2014 (eIDAS)**, lo standard tecnico **ETSI EN 319 102-1** e il **Codice dell'Amministrazione Digitale (D.Lgs. n. 82/2005 — CAD)**.

> **Scarica subito l'ultima versione pronta per Windows 7, 8, 8.1, 10 e 11 (Installer `eIDASign_Setup_1.3.exe` e versione Portabile `.zip`):**  
> 👉 **[Vai alla pagina ufficiale Download / Releases](https://github.com/ruggero-76/eIDASign/releases)**

### Installazione rapida su Windows 10 e Windows 11 tramite Microsoft WinGet

Per gli utenti **Windows 10** e **Windows 11**, **eIDASign** è disponibile anche nel repository ufficiale dei pacchetti software Microsoft (**WinGet**) ed è rintracciabile, installabile e aggiornabile direttamente dal **Prompt dei comandi** (`cmd`) o da **Windows PowerShell** con i seguenti comandi:

* **Cercare il pacchetto nel repository Microsoft:**
  ```powershell
  winget search RuggeroDelVecchio.eIDASign
  ```
* **Installare eIDASign:**
  ```powershell
  winget install RuggeroDelVecchio.eIDASign
  ```
* **Aggiornare eIDASign alle versioni successive:**
  ```powershell
  winget upgrade RuggeroDelVecchio.eIDASign
  ```

> ⚠️ **Nota importante sull'installazione in Windows (SmartScreen / Antivirus)**  
> **eIDASign** è un progetto Open Source gratuito e senza scopo di lucro. Al momento gli eseguibili (`eIDASign_Setup_1.3.exe` e `eIDASign.exe`) non dispongono di una firma digitale commerciale (Code Signing), il cui costo elevato non è sostenibile per un progetto indipendente nelle fasi iniziali.  
> Di conseguenza, **Windows Defender SmartScreen** o alcuni antivirus potrebbero mostrare un avviso di *"autore sconosciuto"* al primo avvio:
> 1. Nella finestra blu di Windows, clicca su **Ulteriori informazioni**.
> 2. Clicca sul pulsante **Esegui comunque** per avviare regolarmente l'installazione.
>
> Puoi verificare in qualsiasi momento l'integrità dei file scaricati confrontando la loro impronta **SHA-256** con quella riportata nel file **`SHA256SUMS.txt`** allegato a ciascuna Release.

Progettato e sviluppato da **Ruggero Del Vecchio** con la collaborazione di **Google Gemini**.

---

## Perché scegliere eIDASign

* **Firma Digitale Singola e Massiva PAdES, CAdES e XAdES (LTV / LTA):**
  * **PAdES-B-LTV / LTA (`.pdf`):** firma grafica singola o massiva con sigillo DataMatrix (con impronta SHA-256) o Ceralacca su tutte le pagine o su pagina/e e/o intervallo/i di pagine selezionati (opzionale), impilamento automatico multi-firma, piena conservazione dei documenti **PDF/A** (PDF/A-1, PDF/A-2, PDF/A-3) e controfirme incrementali ad alta compatibilità anche su PDF firmati con altri software.
  * **CAdES-B-LTV / LTA (`.p7m`):** firma e imbusta singolarmente o massivamente qualsiasi tipologia di file (`.pdf`, `.doc/.docx`, `.dwg/.dxf`, `.odt`, `.zip`, immagini, ecc.) e supporta co-firme parallele su buste `.p7m` già firmate.
  * **XAdES-B-LTV / LTA (`.xml`):** firma singola o massiva XML-DSig / XAdES *Enveloped* (anche multi-firma) per Fatture Elettroniche e atti amministrativi.
* **Verifica eIDAS / CAD con Controllo Incrociato EUTL (31 Paesi UE/SEE) e Verifica Retroattiva:**
  * Scarica e mantiene aggiornata in locale la cache delle Trusted List nazionali di tutti i **31 Paesi UE/SEE** (inclusa la **TL-IT di AgID** per l'Italia), verificando stato di attività, eventuale revoca e profilo ETSI di **CA** (`CA/QC`, `CA/PKC`, `NationalRootCA-QC`) e **TSA** (`TSA/QTST`, `TSA`).
  * Consente di verificare la validità storica di firme e marche temporali sia alla data/ora corrente sia **alla data/ora di apposizione della firma** oppure a una **data/ora personalizzata** tramite calendario dedicato.
* **Compatibilità Hardware Completa:** Funziona con Smart Card, Token USB, Carta Nazionale dei Servizi (CNS / TS-CNS), Carta d'Identità Elettronica (CIE) e dispositivi di firma Aruba, InfoCert, Namirial, Poste, Intesi Group, ecc.
* **Validazione a Lungo Termine (LTV) e Marca Temporale RFC 3161:** Incorpora automaticamente le risposte OCSP / CRL e supporta qualsiasi server TSA RFC 3161 (con memorizzazione degli ultimi 3 server utilizzati e fallback intelligente al profilo `-B-B` in assenza di connessione).
* **Report PDF a 4 Livelli (ETSI EN 319 102-1) ed Estrazione Buste `.p7m`:** Decodifica ricorsivamente ed estrae singolarmente o massivamente i documenti originali incorporati nelle buste `.p7m` (anche annidate *"a matrioska"*) e genera **Report di Verifica PDF** (singoli o massivi) con **icone vettoriali a lucchetto** (chiuso pieno con spunta, chiuso contorno con spunta, sganciato contorno con spunta, aperto contorno con `"X"`) e codice cromatico ad alto contrasto (**verdone scuro**, **blu scuro**, **ambra scuro**, **rosso granata**), immediatamente distinguibili sia a schermo sia su stampe in bianco e nero.
* **Leggero e Compatibile:** Funziona nativamente su **Windows 7 SP1, Windows 8/8.1, Windows 10 e Windows 11** (richiede solo .NET Framework 4.7.2+).

---

## Novità e Migliorie della versione 1.3

### Nuove funzionalità
* **Integrazione completa con l'Elenco di Fiducia Europeo (EUTL / TL-IT e 31 Paesi UE/SEE):** aggiunto il pulsante **`Aggiorna lista CA (EUTL)`** con finestra dedicata per scaricare in locale le Trusted List ufficiali di tutti i **31 Paesi UE/SEE** (con fallback TLS/SNI compatibile anche con Windows 7) e controllo incrociato automatico su CA e TSA sia qualificate (`CA/QC`, `TSA/QTST`) che non qualificate e nazionali (`CA/PKC`, `NationalRootCA-QC`, `TSA`).
* **Verifica Retroattiva alla Data di Firma o a Data Personalizzata:** finestra di selezione della data/ora di riferimento prima della verifica (data/ora corrente, data/ora di apposizione della firma incorporata oppure data e ora scelte da calendario) per accertare la validità storica dei certificati anche dopo la loro scadenza naturale.

### Migliorie
* **Classificazione a 4 livelli conforme allo standard europeo ETSI EN 319 102-1:** distinzione rigorosa nell'anteprima e nel Report PDF tra **FEQ censita in EUTL** (verdone scuro), **FEA censita in EUTL / TL-IT** (blu scuro, incluse TS-CNS e CIE), **Firma Integra FEA con CA non censita in TSL** (ambra scuro, es. ricevute SdI Agenzia delle Entrate) e **Firma Non Valida / Revocata** (rosso granata).
* **Icone vettoriali a lucchetto nei Report PDF (ottimizzate anche per stampa B/N):** inserimento nel titolo di ogni firma verificata di icone vettoriali: **lucchetto chiuso pieno con spunta bianca** in verdone scuro (FEQ), **lucchetto chiuso contorno con spunta** in blu scuro (FEA censita), **lucchetto sganciato contorno con spunta** in ambra scuro (Firma integra con CA non censita in TSL) e **lucchetto aperto contorno con `"X"`** in rosso granata (Firma non valida o revocata).
* **Rilevamento automatico della versione applicativa nei metadati PDF:** scrittura dinamica della versione compilata (`eIDASign 1.3`) sia nel campo `/Producer` del documento sia nel dizionario `/Prop_Build` della firma digitale (visibile nei dettagli firma di Adobe Reader).
* **Uniformità grafica e centratura delle finestre di dialogo:** uniformato lo stile rosso granata del pulsante `"Chiudi"` in tutte le finestre di elaborazione massiva e centrati automaticamente tutti i messaggi di conferma e avviso rispetto alla finestra principale.

---

## Storico Versioni

### Novità e Migliorie della versione 1.2
* **Firma Massiva (PAdES, CAdES e XAdES):** pulsante dedicato per firmare interi lotti di documenti con scelta della cartella di destinazione (stessa cartella di origine o cartella personalizzata) e barra di avanzamento.
* **Sigillo grafico PAdES su singola pagina o intervalli di pagine:** selezione opzionale delle pagine su cui apporre il sigillo grafico (es. `1` oppure `3, 5-8, 10`) con controllo preventivo sul numero totale di pagine del documento.
* **Verifica Multi-File, Report PDF Massivi ed Estrazione Massiva `.p7m`:** verifica simultanea per formato con menu a tendina, salvataggio in blocco dei Report PDF e decodifica/estrazione ricorsiva singola o massiva di buste CAdES anche annidate *"a matrioska"*.
* **Ottimizzazione campo firma PAdES e piena conservazione PDF/A:** unificazione campo firma/widget su singola pagina per eliminare falsi avvisi di annotazioni su Adobe Reader e conservazione garantita della conformità **PDF/A-1, PDF/A-2 e PDF/A-3**.

### Novità della versione 1.1
* **Nuovi formati di firma:** aggiunta la firma digitale **CAdES-B-LTV / LTA (`.p7m`)** per qualsiasi tipologia di file e la firma **XAdES-B-LTV / LTA (`.xml`)** (incluse co-firme parallele su documenti già firmati), con fallback automatico al profilo `-B-B` offline.
* **Interfaccia a schede dedicate (`PAdES`, `CAdES`, `XAdES`):** finestra principale con guida rapida integrata, riquadri informativi contestuali e verifica selettiva per formato.
* **Interoperabilità europea, controfirme PAdES incrementali e cronologia TSA:** conformità agli standard **ETSI / eIDAS / AgID**, controfirme incrementali compatibili con i principali verificatori europei, verifica avanzata delle marche temporali e memorizzazione degli ultimi 3 server TSA in `%AppData%\eIDASign`.

---

## Sicurezza, Trasparenza e Privacy

* **Privacy totale (100% Locale):** `eIDASign` elabora tutti i documenti e i certificati esclusivamente in locale sul computer dell'utente. Nessun file, dato personale, PIN o impronta viene mai trasmesso a server esterni (fatta eccezione per le richieste standard OCSP/CRL delle Certification Authority, il download volontario delle Trusted List pubbliche EUTL/AgID e l'eventuale server TSA configurato dall'utente).
* **Build Riproducibile e Verificabile:** Tutti gli eseguibili e gli installer rilasciati nella sezione *Releases* sono compilati automaticamente dai server cloud di **GitHub Actions** a partire dal codice sorgente pubblico presente in questo repository (`https://github.com/ruggero-76/eIDASign`), accompagnati dalle relative impronte crittografiche nel file `SHA256SUMS.txt`.
* **Autore e Maintainer:** Ruggero Del Vecchio (`@ruggero-76`).

---

## Licenza

Copyright (C) 2026 Ruggero Del Vecchio.  
Questo programma è software libero: puoi ridistribuirlo e/o modificarlo secondo i termini della **GNU General Public License v3.0** pubblicata dalla Free Software Foundation.
