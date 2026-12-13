# eIDASign 1.1 — Software Open Source di Firma Digitale e Verifica eIDAS (Windows)

**eIDASign** è un software libero (Open Source) per **Windows 7, 8, 8.1, 10 e 11** progettato per apporre la **Firma Elettronica Qualificata (FEQ)** e la **Firma Elettronica Avanzata (FEA)** nei tre formati standard europei **PAdES-B-LTV / LTA (`.pdf`)**, **CAdES-B-LTV / LTA (`.p7m`)** e **XAdES-B-LTV / LTA (`.xml`)** con supporto opzionale per **Marca Temporale (TSA RFC 3161)**, e per effettuare la **verifica crittografica e normativa** secondo il **Regolamento (UE) n. 910/2014 (eIDAS)** e il **Codice dell'Amministrazione Digitale (D.Lgs. n. 82/2005 — CAD)**.

> **Scarica subito l'ultima versione pronta per Windows (Installer `eIDASign_Setup_1.1.exe` o versione Portabile `.zip`):**  
> 👉 **[Vai alla pagina ufficiale Download / Releases](https://github.com/ruggero-76/eIDASign/releases)**

> ⚠️ **Nota importante sull'installazione in Windows (SmartScreen / Antivirus)**  
> **eIDASign** è un progetto Open Source gratuito e senza scopo di lucro. Al momento gli eseguibili (`eIDASign_Setup_1.1.exe` e `eIDASign.exe`) non dispongono di una firma digitale commerciale (Code Signing), il cui costo elevato non è sostenibile per un progetto indipendente nelle fasi iniziali.  
> Di conseguenza, **Windows Defender SmartScreen** o alcuni antivirus potrebbero mostrare un avviso di *"autore sconosciuto"* al primo avvio:
> 1. Nella finestra blu di Windows, clicca su **Ulteriori informazioni**.
> 2. Clicca sul pulsante **Esegui comunque** per avviare regolarmente l'installazione.
>
> Puoi verificare in qualsiasi momento l'integrità dei file scaricati confrontando la loro impronta **SHA-256** con quella riportata nel file **`SHA256SUMS.txt`** allegato a ciascuna Release.

Progettato e sviluppato da **Ruggero Del Vecchio** con la collaborazione di **Google Gemini**.

---

## Perché scegliere eIDASign

* **Firma Digitale PAdES, CAdES e XAdES (LTV / LTA):**
  * **PAdES-B-LTV / LTA (`.pdf`):** firma grafica con sigillo DataMatrix (con impronta SHA-256) o Ceralacca su tutte le pagine, impilamento automatico multi-firma, piena conservazione dei documenti **PDF/A** e controfirme incrementali ad alta compatibilità anche su PDF firmati con altri software.
  * **CAdES-B-LTV / LTA (`.p7m`):** imbusta qualsiasi tipologia di file (`.pdf`, `.doc/.docx`, `.dwg/.dxf`, `.odt`, `.zip`, immagini, ecc.) e supporta co-firme parallele su buste `.p7m` già firmate.
  * **XAdES-B-LTV / LTA (`.xml`):** firma XML-DSig / XAdES *Enveloped* (anche multi-firma) per Fatture Elettroniche e atti amministrativi.
* **Compatibilità Hardware Completa:** Funziona con Smart Card, Token USB, Carta Nazionale dei Servizi (CNS / TS-CNS), Carta d'Identità Elettronica (CIE) e dispositivi di firma Aruba, InfoCert, Namirial, Poste, Intesi Group, ecc.
* **Validazione a Lungo Termine (LTV) e Marca Temporale RFC 3161:** Incorpora automaticamente le risposte OCSP / CRL e supporta qualsiasi server TSA RFC 3161 (con memorizzazione degli ultimi 3 server utilizzati e fallback intelligente ai profili `-B-LTV`, `-B-T` e `-B-B` in assenza di connessione).

* **Verifica eIDAS / CAD Selettiva e Report PDF:** Verifica l'integrità crittografica, la catena delle Certification Authority (CA), la qualifica FEQ / FEA, la scadenza e la marca temporale di file `.pdf`, buste `.p7m` (con estrazione del documento originale) e file `.xml`, generando un **Report di Verifica PDF a codice cromatico ad alto contrasto** (verdone scuro, blu scuro, rosso granata) leggibile sia a schermo sia su stampa in bianco e nero.
* **Leggero e Compatibile:** Funziona nativamente su **Windows 7 SP1, Windows 8/8.1, Windows 10 e Windows 11** (richiede solo .NET Framework 4.7.2+).

---

## Novità della versione 1.1

* **Nuovi formati di firma:** aggiunta la firma digitale **CAdES-B-LTV / LTA (`.p7m`)** per qualsiasi tipologia di file e la firma **XAdES-B-LTV / LTA (`.xml`)** (incluse co-firme parallele su documenti già firmati), con fallback automatico ai profili `-B-B` offline.
* **Interfaccia a schede dedicate (`PAdES`, `CAdES`, `XAdES`):** nuova finestra principale con guida rapida integrata, riquadri informativi contestuali e verifica selettiva per formato.
* **Interoperabilità europea e controfirme PAdES incrementali:** ottimizzata la conformità agli standard **ETSI / eIDAS / AgID** per garantire piena validazione e controfirme incrementali compatibili con i principali verificatori e software nazionali ed europei.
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
