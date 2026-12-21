# eIDASign 1.2 — Software Open Source di Firma Digitale e Verifica eIDAS (Windows)

**eIDASign** è un software libero (Open Source) per **Windows 7, 8, 8.1, 10 e 11** progettato per apporre la **Firma Elettronica Qualificata (FEQ)** e la **Firma Elettronica Avanzata (FEA)** — in modalità **singola o massiva** — nei tre formati standard europei **PAdES-B-LTV / LTA (`.pdf`)**, **CAdES-B-LTV / LTA (`.p7m`)** e **XAdES-B-LTV / LTA (`.xml`)** con supporto opzionale per **Marca Temporale (TSA RFC 3161)**, e per effettuare la **verifica crittografica e normativa** (singola o multi-file) secondo il **Regolamento (UE) n. 910/2014 (eIDAS)** e il **Codice dell'Amministrazione Digitale (D.Lgs. n. 82/2005 — CAD)**.

> **Scarica subito l'ultima versione pronta per Windows (Installer `eIDASign_Setup_1.2.exe` o versione Portabile `.zip`):**  
> 👉 **[Vai alla pagina ufficiale Download / Releases](https://github.com/ruggero-76/eIDASign/releases)**

> ⚠️ **Nota importante sull'installazione in Windows (SmartScreen / Antivirus)**  
> **eIDASign** è un progetto Open Source gratuito e senza scopo di lucro. Al momento gli eseguibili (`eIDASign_Setup_1.2.exe` e `eIDASign.exe`) non dispongono di una firma digitale commerciale (Code Signing), il cui costo elevato non è sostenibile per un progetto indipendente nelle fasi iniziali.  
> Di conseguenza, **Windows Defender SmartScreen** o alcuni antivirus potrebbero mostrare un avviso di *"autore sconosciuto"* al primo avvio:
> 1. Nella finestra blu di Windows, clicca su **Ulteriori informazioni**.
> 2. Clicca sul pulsante **Esegui comunque** per avviare regolarmente l'installazione.
>
> Puoi verificare in qualsiasi momento l'integrità dei file scaricati confrontando la loro impronta **SHA-256** con quella riportata nel file **`SHA256SUMS.txt`** allegato a ciascuna Release.

Progettato e sviluppato da **Ruggero Del Vecchio** con la collaborazione di **Google Gemini**.

---

## Perché scegliere eIDASign

* **Firma Digitale Singola e Massiva PAdES, CAdES e XAdES (LTV / LTA):**
  * **PAdES-B-LTV / LTA (`.pdf`):** firma grafica singola o massiva con sigillo DataMatrix (con impronta SHA-256) o Ceralacca su tutte le pagine o su pagina/e e/o intervalli di pagine selezionati (opzionale), impilamento automatico multi-firma, piena conservazione dei documenti **PDF/A** (PDF/A-1, PDF/A-2, PDF/A-3) e controfirme incrementali ad alta compatibilità anche su PDF firmati con altri software.
  * **CAdES-B-LTV / LTA (`.p7m`):** firma e imbusta singolarmente o massivamente qualsiasi tipologia di file (`.pdf`, `.doc/.docx`, `.dwg/.dxf`, `.odt`, `.zip`, immagini, ecc.) e supporta co-firme parallele su buste `.p7m` già firmate.
  * **XAdES-B-LTV / LTA (`.xml`):** firma singola o massiva XML-DSig / XAdES *Enveloped* (anche multi-firma) per Fatture Elettroniche e atti amministrativi.
* **Compatibilità Hardware Completa:** Funziona con Smart Card, Token USB, Carta Nazionale dei Servizi (CNS / TS-CNS), Carta d'Identità Elettronica (CIE) e dispositivi di firma Aruba, InfoCert, Namirial, Poste, Intesi Group, ecc.
* **Validazione a Lungo Termine (LTV) e Marca Temporale RFC 3161:** Incorpora automaticamente le risposte OCSP / CRL e supporta qualsiasi server TSA RFC 3161 (con memorizzazione degli ultimi 3 server utilizzati e fallback intelligente ai profili `-B-LTV`, `-B-T` e `-B-B` in assenza di connessione).
* **Verifica eIDAS / CAD Selettiva Multi-File, Estrazione Buste `.p7m` e Report PDF Massivi:** Verifica l'integrità crittografica, la catena delle Certification Authority (CA), la qualifica FEQ / FEA, la scadenza e la marca temporale di uno o più file `.pdf`, buste `.p7m` (con decodifica ricorsiva ed estrazione singola o massiva del documento originale anche da buste plurifirmate annidate *"a matrioska"*) e file `.xml`, generando uno o più **Report di Verifica PDF a codice cromatico ad alto contrasto** (verdone scuro, blu scuro, rosso granata) leggibili sia a schermo sia su stampa in bianco e nero.
* **Leggero e Compatibile:** Funziona nativamente su **Windows 7 SP1, Windows 8/8.1, Windows 10 e Windows 11** (richiede solo .NET Framework 4.7.2+).

---

## Novità e Migliorie della versione 1.2

### Nuove funzionalità
* **Firma Massiva (PAdES, CAdES e XAdES):** nuovo pulsante dedicato per firmare interi lotti di documenti in un'unica operazione, con scelta della cartella di destinazione (stessa cartella di origine oppure cartella personalizzata tramite pulsante `"Sfoglia..."`) e finestra con barra di avanzamento.
* **Sigillo grafico PAdES su singola pagina o intervalli di pagine:** possibilità opzionale di indicare la pagina o gli intervalli di pagine su cui apporre il sigillo grafico (es. `1` oppure `3, 5-8, 10`), con controllo preventivo rispetto al numero complessivo di pagine del documento.
* **Verifica Multi-File e Anteprima Unificata:** verifica simultanea di più documenti firmati per formato (`.pdf`, `.p7m`, `.xml`) con menu a tendina per ispezionare singolarmente ciascun file verificato.
* **Esportazione massiva dei Report PDF:** salvataggio automatico in blocco dei Report di Verifica PDF per tutti i documenti elaborati, con selezione della cartella di destinazione.
* **Decodifica ed estrazione massiva di buste CAdES (`.p7m`):** estrazione singola o in blocco dei documenti originali incorporati nelle buste `.p7m`, incluse buste plurifirmate annidate *"a matrioska"* (`.p7m.p7m`), con scelta della cartella di salvataggio.

### Migliorie
* **Ottimizzazione struttura campo firma PAdES su singola pagina:** unificazione tra campo firma padre e widget grafico nelle firme su pagina singola per evitare falsi avvisi di annotazioni su Adobe Reader e verificatori.
* **Conservazione garantita della conformità PDF/A:** mantenimento della conformità **PDF/A-1, PDF/A-2 e PDF/A-3** durante la firma PAdES anche in presenza di documenti con allegati incorporati o risorse font di terze parti non incorporate.
* **Interfaccia e testi aggiornati:** rinnovati i testi informativi nelle schede `PAdES`, `CAdES` e `XAdES` e perfezionata la leggibilità dei riquadri elenco e delle finestre di riepilogo delle operazioni massive.

---

## Storico Versioni — Novità della versione 1.1

* **Nuovi formati di firma:** aggiunta la firma digitale **CAdES-B-LTV / LTA (`.p7m`)** per qualsiasi tipologia di file e la firma **XAdES-B-LTV / LTA (`.xml`)** (incluse co-firme parallele su documenti già firmati), con fallback automatico ai profili `-B-B` offline.
* **Interfaccia a schede dedicate (`PAdES`, `CAdES`, `XAdES`):** finestra principale con guida rapida integrata, riquadri informativi contestuali e verifica selettiva per formato.
* **Interoperabilità europea e controfirme PAdES incrementali:** conformità agli standard **ETSI / eIDAS / AgID** per piena validazione e controfirme incrementali compatibili con i principali verificatori nazionali ed europei.
* **Verifica avanzata, Report cromatico e cronologia TSA:** verifica dell'impronta delle marche temporali XAdES, codice cromatico ad alto contrasto nell'anteprima e nel Report PDF, e memorizzazione degli ultimi 3 server TSA in `%AppData%\eIDASign`.

---

## Sicurezza, Trasparenza e Privacy

* **Privacy totale (100% Locale):** `eIDASign` elabora tutti i documenti e i certificati esclusivamente in locale sul computer dell'utente. Nessun file, dato personale, PIN o impronta viene mai trasmesso a server esterni (fatta eccezione per le richieste standard OCSP/CRL delle Certification Authority e l'eventuale server TSA configurato volontariamente dall'utente).
* **Build Riproducibile e Verificabile:** Tutti gli eseguibili e gli installer rilasciati nella sezione *Releases* sono compilati automaticamente dai server cloud di **GitHub Actions** a partire dal codice sorgente pubblico presente in questo repository (`https://github.com/ruggero-76/eIDASign`), accompagnati dalle relative impronte crittografiche nel file `SHA256SUMS.txt`.
* **Autore e Maintainer:** Ruggero Del Vecchio (`@ruggero-76`).

---

## Licenza

Copyright (C) 2026 Ruggero Del Vecchio.  
Questo programma è software libero: puoi ridistribuirlo e/o modificarlo secondo i termini della **GNU General Public License v3.0** pubblicata dalla Free Software Foundation.
