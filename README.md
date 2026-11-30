# eIDASign 1.0 — Software Open Source di Firma Digitale PAdES-LTV/LTA e Verifica eIDAS (Windows)

[![Download eIDASign 1.0](https://shields.io)](https://github.com)
[![License: GPL v3](https://shields.io)](https://gnu.org)

**eIDASign** è un software libero (Open Source) per **Windows 7, 8, 8.1, 10 e 11** progettato per apporre la **Firma Digitale qualificata e avanzata (PAdES-B-LTV e PAdES-B-LTA)** su documenti PDF e PDF/A, con supporto opzionale per **Marca Temporale (TSA RFC 3161)**, e per effettuare la **verifica crittografica e normativa** di firme **PAdES (.pdf)**, **CAdES (.p7m)** e **XAdES (.xml)** secondo il **Regolamento (UE) n. 910/2014 (eIDAS)** e il **Codice dell'Amministrazione Digitale (D.Lgs. 82/2005 — CAD)**.

> **Scarica subito l'ultima versione pronta per Windows (Installer `eIDASign_Setup_1.0.exe` o versione Portabile `.zip`):**  
> 👉 **[Vai alla pagina ufficiale Download / Releases](https://github.com)**

> ⚠️ **Nota importante sull'installazione in Windows (SmartScreen / Antivirus)**  
> **eIDASign** è un progetto Open Source gratuito e senza scopo di lucro. Al momento gli eseguibili (`eIDASign_Setup_1.0.exe` e `eIDASign.exe`) non dispongono di una firma digitale commerciale (Code Signing), il cui costo elevato non è sostenibile per un progetto indipendente nelle fasi iniziali.  
> Di conseguenza, **Windows Defender SmartScreen** o alcuni antivirus potrebbero mostrare un avviso di *"autore sconosciuto"* al primo avvio:
> 1. Nella finestra blu di Windows, clicca su **Ulteriori informazioni**.
> 2. Clicca sul pulsante **Esegui comunque** per avviare regolarmente l'installazione.
>
> Puoi verificare in qualsiasi momento l'integrità dei file scaricati confrontando la loro impronta **SHA-256** con quella riportata nel file **`SHA256SUMS.txt`** allegato a ciascuna Release.

Progettato e sviluppato da **Ruggero Del Vecchio** con la collaborazione di **Google Gemini**.

---

## Perché scegliere eIDASign

* **Firma Digitale PAdES-B-LTV e PAdES-B-LTA:** Compatibile con Smart Card, Token USB, Carta Nazionale dei Servizi (CNS / TS-CNS), Carta d'Identità Elettronica (CIE) e dispositivi di firma Aruba, InfoCert, Namirial, Poste, Intesi Group, ecc.
* **Validazione a Lungo Termine (LTV) e Marca Temporale RFC 3161:** Incorpora automaticamente le risposte OCSP/CRL nel dizionario DSS del PDF e supporta qualsiasi server TSA RFC 3161 (con fallback intelligente ai profili PAdES-B-LTV, PAdES-B-T e PAdES-B-B).
* **Impilamento Multi-Firma e Conservazione PDF/A:** Posiziona in automatico il sigillo grafico (DataMatrix con impronta SHA-256 o sigillo personalizzato) su tutte le pagine del documento senza sovrapporsi alle firme precedenti e preservando la conformità **PDF/A**.
* **Verifica eIDAS / CAD e Report PDF:** Verifica l'integrità crittografica, la catena delle Certification Authority (CA), la qualifica FEQ/FEA, la scadenza e la marca temporale di file `.pdf`, buste `.p7m` (con estrazione del documento originale) e file `.xml`, generando un **Report di Verifica in formato PDF**.
* **Leggero e Compatibile:** Funziona nativamente su **Windows 7 SP1, Windows 8/8.1, Windows 10 e Windows 11** (richiede solo .NET Framework 4.7.2+).

---

## Sicurezza, Trasparenza e Privacy

* **Privacy totale (100% Locale):** `eIDASign` elabora tutti i documenti e i certificati esclusivamente in locale sul computer dell'utente. Nessun file, dato personale, PIN o impronta viene mai trasmesso a server esterni (fatta eccezione per le richieste standard OCSP/CRL delle Certification Authority e l'eventuale server TSA configurato volontariamente dall'utente).
* **Build Riproducibile e Verificabile:** Tutti gli eseguibili e gli installer rilasciati nella sezione *Releases* sono compilati automaticamente dai server cloud di **GitHub Actions** a partire dal codice sorgente pubblico presente in questo repository (`https://github.com`), accompagnati dalle relative impronte crittografiche nel file `SHA256SUMS.txt`.
* **Autore e Maintainer:** Ruggero Del Vecchio (`@ruggero-76`).

---

## Licenza

Copyright (C) 2026 Ruggero Del Vecchio.  
Questo programma è software libero: puoi ridistribuirlo e/o modificarlo secondo i termini della **GNU General Public License v3.0** pubblicata dalla Free Software Foundation.
