using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace eIDASign
{
    public class RisultatoVerificaSingoloFile
    {
        public string FilePath { get; set; }
        public DateTime DataVerifica { get; set; }
        public bool HasDss { get; set; }
        public List<InfoFirmaVerificata> Firme { get; set; }
        public string ErroreLettura { get; set; }

        public bool IsValido
        {
            get
            {
                if (!string.IsNullOrEmpty(ErroreLettura)) return false;
                if (Firme == null || Firme.Count == 0) return false;
                for (int i = 0; i < Firme.Count; i++)
                {
                    if (string.IsNullOrEmpty(Firme[i].EsitoStr) || !Firme[i].EsitoStr.StartsWith("VALIDA"))
                        return false;
                }
                return true;
            }
        }
    }

    public class AnteprimaVerificaForm : Form
    {
        public bool SalvaRichiesto { get; private set; }

        private List<RisultatoVerificaSingoloFile> _risultati;
        private int _indiceCorrente = 0;
        private ComboBox _cmbFile;
        private RichTextBox _rtb;

        private static readonly Color COL_VERDONE = Color.FromArgb(21, 101, 52);
        private static readonly Color COL_BLU_SCURO = Color.FromArgb(30, 58, 138);
        private static readonly Color COL_GRANATA = Color.FromArgb(153, 27, 27);
        private static readonly Color COL_TESTO_BASE = Color.FromArgb(51, 65, 85);

        public AnteprimaVerificaForm(string srcFile, DateTime dataVer, bool hasDss, List<InfoFirmaVerificata> firme)
            : this(new List<RisultatoVerificaSingoloFile>
            {
                new RisultatoVerificaSingoloFile
                {
                    FilePath = srcFile,
                    DataVerifica = dataVer,
                    HasDss = hasDss,
                    Firme = firme
                }
            })
        {
        }

        public AnteprimaVerificaForm(List<RisultatoVerificaSingoloFile> risultati)
        {
            _risultati = risultati ?? new List<RisultatoVerificaSingoloFile>();
            bool isMulti = _risultati.Count > 1;

            this.Text = isMulti
                ? "eIDASign - Esito Verifica Multi-File (" + _risultati.Count + " documenti)"
                : "eIDASign - Esito Verifica Firme Digitali";
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Ceralacca_e.ico");
            if (File.Exists(icoPath)) this.Icon = new Icon(icoPath);

            int margine = 14;
            int larghezzaInterna = 664;
            int larghezzaContenuto = larghezzaInterna - (margine * 2);
            int y = 12;

            this.Controls.Add(new Label
            {
                Text = "Riepilogo Verifica Firme Digitali (eIDAS / CAD)",
                Font = new Font("Segoe UI", 11.2f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Location = new Point(margine, y),
                AutoSize = true
            });
            y += 28;

            if (isMulti)
            {
                int validi = 0;
                for (int i = 0; i < _risultati.Count; i++)
                    if (_risultati[i].IsValido) validi++;
                int nonValidi = _risultati.Count - validi;

                Panel pnlRiepilogo = new Panel
                {
                    Location = new Point(margine, y),
                    Size = new Size(larghezzaContenuto, 28),
                    BackColor = (nonValidi == 0) ? Color.FromArgb(240, 253, 244) : Color.FromArgb(254, 242, 242)
                };
                Label lblRiep = new Label
                {
                    Text = "Verifica Multi-File: " + _risultati.Count + " documenti verificati — " + validi + " validi, " + nonValidi + " non validi",
                    Location = new Point(10, 5),
                    AutoSize = true,
                    Font = new Font("Segoe UI", 9.1f, FontStyle.Bold),
                    ForeColor = (nonValidi == 0) ? Color.FromArgb(22, 101, 52) : Color.FromArgb(185, 28, 28)
                };
                pnlRiepilogo.Controls.Add(lblRiep);
                this.Controls.Add(pnlRiepilogo);
                y += 34;

                Label lblSel = new Label
                {
                    Text = "Documento visualizzato:",
                    Location = new Point(margine, y + 4),
                    AutoSize = true,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(30, 41, 59)
                };
                _cmbFile = new ComboBox
                {
                    Location = new Point(margine + 152, y),
                    Size = new Size(larghezzaContenuto - 152, 25),
                    DropDownStyle = ComboBoxStyle.DropDownList,
                    Font = new Font("Segoe UI", 9f)
                };
                for (int i = 0; i < _risultati.Count; i++)
                {
                    RisultatoVerificaSingoloFile item = _risultati[i];
                    _cmbFile.Items.Add((i + 1) + "/" + _risultati.Count + " — " + Path.GetFileName(item.FilePath));
                }
                _cmbFile.SelectedIndex = 0;
                _cmbFile.SelectedIndexChanged += (s, e) =>
                {
                    if (_cmbFile.SelectedIndex >= 0 && _cmbFile.SelectedIndex < _risultati.Count)
                    {
                        _indiceCorrente = _cmbFile.SelectedIndex;
                        MostraDocumento(_risultati[_indiceCorrente]);
                    }
                };
                this.Controls.AddRange(new Control[] { lblSel, _cmbFile });
                y += 32;
            }

            _rtb = new RichTextBox
            {
                Location = new Point(margine, y),
                Size = new Size(larghezzaContenuto, isMulti ? 346 : 384),
                ReadOnly = true,
                BackColor = Color.FromArgb(248, 250, 252),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.2f)
            };
            this.Controls.Add(_rtb);
            y += _rtb.Height + 12;

            if (_risultati.Count > 0)
                MostraDocumento(_risultati[0]);

            int hBtn = 36;
            if (!isMulti)
            {
                int wSingolo = (larghezzaContenuto - 12) / 2;
                Button btnSalva = new Button
                {
                    Text = "Salva Report PDF",
                    Location = new Point(margine, y),
                    Size = new Size(wSingolo, hBtn),
                    BackColor = Color.FromArgb(2, 132, 199),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnSalva.FlatAppearance.BorderSize = 0;
                btnSalva.Click += (s, e) =>
                {
                    SalvaRichiesto = true;
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                };

                Button btnChiudi = new Button
                {
                    Text = "Chiudi",
                    Location = new Point(margine + wSingolo + 12, y),
                    Size = new Size(larghezzaContenuto - wSingolo - 12, hBtn),
                    BackColor = Color.FromArgb(241, 245, 249),
                    ForeColor = Color.FromArgb(71, 85, 105),
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 9.5f),
                    Cursor = Cursors.Hand
                };
                btnChiudi.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
                btnChiudi.FlatAppearance.BorderSize = 1;
                btnChiudi.Click += (s, e) =>
                {
                    SalvaRichiesto = false;
                    this.DialogResult = DialogResult.Cancel;
                    this.Close();
                };
                this.CancelButton = btnChiudi;
                this.Controls.AddRange(new Control[] { btnSalva, btnChiudi });
            }
            else
            {
                int wReport = 248;
                int wChiudi = 116;
                int gap = 12;

                Button btnSalvaSel = new Button
                {
                    Text = "Salva Report PDF Selezionato",
                    Location = new Point(margine, y),
                    Size = new Size(wReport, hBtn),
                    BackColor = Color.FromArgb(2, 132, 199),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 9.1f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnSalvaSel.FlatAppearance.BorderSize = 0;
                btnSalvaSel.Click += (s, e) => SalvaReportSingoloSelezionato(_risultati[_indiceCorrente]);

                Button btnSalvaTutti = new Button
                {
                    Text = "Salva Tutti i Report PDF...",
                    Location = new Point(margine + wReport + gap, y),
                    Size = new Size(wReport, hBtn),
                    BackColor = Color.FromArgb(245, 184, 24),
                    ForeColor = Color.FromArgb(92, 48, 4),
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 9.1f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnSalvaTutti.FlatAppearance.BorderColor = Color.FromArgb(217, 155, 14);
                btnSalvaTutti.FlatAppearance.BorderSize = 1;
                btnSalvaTutti.Click += (s, e) => SalvaTuttiIReport();

                Button btnChiudi = new Button
                {
                    Text = "Chiudi",
                    Location = new Point(margine + wReport + gap + wReport + gap, y),
                    Size = new Size(wChiudi, hBtn),
                    BackColor = Color.FromArgb(241, 245, 249),
                    ForeColor = Color.FromArgb(71, 85, 105),
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 9.1f),
                    Cursor = Cursors.Hand
                };
                btnChiudi.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
                btnChiudi.FlatAppearance.BorderSize = 1;
                btnChiudi.Click += (s, e) =>
                {
                    SalvaRichiesto = false;
                    this.DialogResult = DialogResult.Cancel;
                    this.Close();
                };
                this.CancelButton = btnChiudi;
                this.Controls.AddRange(new Control[] { btnSalvaSel, btnSalvaTutti, btnChiudi });
            }

            this.ClientSize = new Size(larghezzaInterna, y + hBtn + 14);
        }

        private void MostraDocumento(RisultatoVerificaSingoloFile doc)
        {
            _rtb.Clear();
            if (!string.IsNullOrEmpty(doc.ErroreLettura))
            {
                AggiungiTitolo(_rtb, "ERRORE DURANTE L'ANALISI DEL FILE\n");
                AggiungiCoppia(_rtb, "Nome File: ", Path.GetFileName(doc.FilePath));
                AggiungiCoppia(_rtb, "Dettaglio Errore: ", doc.ErroreLettura, COL_GRANATA, true);
                _rtb.SelectionStart = 0;
                return;
            }
            if (doc.Firme == null || doc.Firme.Count == 0)
            {
                AggiungiTitolo(_rtb, "NESSUNA FIRMA RILEVATA\n");
                AggiungiCoppia(_rtb, "Nome File: ", Path.GetFileName(doc.FilePath));
                AggiungiCoppia(_rtb, "Esito: ", "Il documento non contiene firme digitali valide.", COL_GRANATA, true);
                _rtb.SelectionStart = 0;
                return;
            }
            PopolaRiepilogo(_rtb, doc.FilePath, doc.DataVerifica, doc.HasDss, doc.Firme);
        }

        private void SalvaReportSingoloSelezionato(RisultatoVerificaSingoloFile doc)
        {
            if (doc == null || !string.IsNullOrEmpty(doc.ErroreLettura) || doc.Firme == null || doc.Firme.Count == 0)
            {
                MessageBox.Show("Il documento selezionato non contiene firme verificabili per generare il Report PDF.",
                    "eIDASign - Report Non Disponibile", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            try
            {
                string dir = Path.GetDirectoryName(doc.FilePath);
                string repPath = Path.Combine(dir, Path.GetFileNameWithoutExtension(doc.FilePath) + "_report.pdf");
                ReportPdfBuilder.CreaReport(doc.FilePath, repPath, doc.DataVerifica, doc.HasDss, doc.Firme);
                if (MessageBox.Show("Report PDF salvato in:\n" + repPath + "\n\nVuoi aprire subito il Report PDF?",
                    "eIDASign", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", "\"" + repPath + "\"") { UseShellExecute = false });
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Errore durante il salvataggio del Report PDF:\n\n" + ex.Message,
                    "eIDASign", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SalvaTuttiIReport()
        {
            List<RisultatoVerificaSingoloFile> esportabili = new List<RisultatoVerificaSingoloFile>();
            for (int i = 0; i < _risultati.Count; i++)
            {
                if (string.IsNullOrEmpty(_risultati[i].ErroreLettura) && _risultati[i].Firme != null && _risultati[i].Firme.Count > 0)
                    esportabili.Add(_risultati[i]);
            }

            if (esportabili.Count == 0)
            {
                MessageBox.Show("Nessuno dei documenti verificati contiene firme leggibili per generare il Report PDF.",
                    "eIDASign - Nessun Report Esportabile", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using (BatchDestinationDialog destDlg = new BatchDestinationDialog(esportabili.Count, "Report PDF di Verifica", true))
            {
                if (destDlg.ShowDialog(this) != DialogResult.OK) return;

                bool usaCartellaDiversa = destDlg.UsaCartellaDiversa;
                string cartellaDest = destDlg.CartellaDestinazione;

                string[] elencoPercorsi = new string[esportabili.Count];
                for (int i = 0; i < esportabili.Count; i++)
                    elencoPercorsi[i] = esportabili[i].FilePath;

                using (BatchProgressForm batchForm = new BatchProgressForm(
                    "eIDASign - Generazione Massiva Report PDF",
                    elencoPercorsi,
                    (fileInput, numCorrente, tot) =>
                    {
                        RisultatoVerificaSingoloFile doc = esportabili[numCorrente - 1];
                        string dirOut = usaCartellaDiversa ? cartellaDest : Path.GetDirectoryName(doc.FilePath);
                        string repPath = Path.Combine(dirOut, Path.GetFileNameWithoutExtension(doc.FilePath) + "_report.pdf");
                        ReportPdfBuilder.CreaReport(doc.FilePath, repPath, doc.DataVerifica, doc.HasDss, doc.Firme);
                        return repPath;
                    },
                    true))
                {
                    batchForm.ShowDialog(this);
                }
            }
        }

        private void PopolaRiepilogo(RichTextBox rtb, string srcFile, DateTime dataVer, bool hasDss, List<InfoFirmaVerificata> firme)
        {
            string prof = TsaVerifierHelper.CostruisciDescrizioneProfilo(srcFile, hasDss, firme);

            AggiungiTitolo(rtb, "DATI DEL DOCUMENTO ANALIZZATO\n");
            AggiungiCoppia(rtb, "Nome File: ", Path.GetFileName(srcFile));
            AggiungiCoppia(rtb, "Impronta SHA-256: ", CertHelper.CalcolaSha256(srcFile));
            AggiungiCoppia(rtb, "Data / Ora Esecuzione Verifica: ", DateTime.Now.ToString("dd.MM.yyyy HH:mm:ss"));
            AggiungiCoppia(rtb, "Data di Riferimento Verifica: ", dataVer.ToString("dd.MM.yyyy HH:mm:ss"));
            AggiungiCoppia(rtb, "Firme Rilevate / Profilo: ", firme.Count + " (" + prof + ")\n");

            int idx = 1;
            foreach (InfoFirmaVerificata f in firme)
            {
                bool isFeq = !string.IsNullOrEmpty(f.LivelloStr) && f.LivelloStr.Contains("FEQ");
                bool valida = !string.IsNullOrEmpty(f.EsitoStr) && f.EsitoStr.StartsWith("VALIDA");
                Color colEsito = !valida ? COL_GRANATA : (isFeq ? COL_VERDONE : COL_BLU_SCURO);
                Color colLivello = isFeq ? COL_VERDONE : COL_BLU_SCURO;

                AggiungiTitolo(rtb, "DETTAGLIO FIRMA #" + idx + " (" + f.NomeCampo + ")\n");
                AggiungiCoppia(rtb, "Esito Integrità: ", f.EsitoStr, colEsito, true);
                AggiungiLivello(rtb, "Tipologia Firma eIDAS: ", f.LivelloStr, colLivello);
                AggiungiCoppia(rtb, "Firmatario: ", f.Firmatario, COL_TESTO_BASE, true);
                AggiungiCoppia(rtb, "Ente Certificatore (CA): ", f.Ente + "\nSeriale Certificato: " + f.Seriale);

                bool certScaduto = !string.IsNullOrEmpty(f.StatoVerificaStr) && f.StatoVerificaStr.StartsWith("SCADUTO");
                AggiungiCoppia(rtb, "Stato alla Data di Verifica: ", f.StatoVerificaStr, certScaduto ? COL_GRANATA : COL_TESTO_BASE, certScaduto);

                AggiungiCoppia(rtb, "Catena Certification Authority: ", f.CatenaCa);
                AggiungiCoppia(rtb, "Info / Punti Verifica CA: ", f.UrlCa);

                bool nonValAllaFirma = !string.IsNullOrEmpty(f.StatoFirmaStr) && f.StatoFirmaStr.Contains("NON valido");
                Color colQuadre = nonValAllaFirma ? COL_GRANATA : colLivello;
                AggiungiDataApposizione(rtb, "Data / Ora Apposizione: ", f.StatoFirmaStr, colQuadre);

                if (f.HaMarcaTemporale)
                {
                    bool tsaNonValida = !string.IsNullOrEmpty(f.MarcaTemporaleStr) && f.MarcaTemporaleStr.Contains("NON VALIDA");
                    bool tsaQual = !string.IsNullOrEmpty(f.MarcaTemporaleStr) && f.MarcaTemporaleStr.Contains("Qualificata");
                    Color colTsa = tsaNonValida ? COL_GRANATA : (tsaQual ? COL_VERDONE : COL_BLU_SCURO);
                    AggiungiCoppia(rtb, "Marca Temporale (TSA): ", f.MarcaTemporaleStr, colTsa, true);

                    AggiungiCoppia(rtb, "Autorità / Ente TSA: ", f.EnteTsa);
                    AggiungiCoppia(rtb, "Certificato TSA: ", f.CertificatoTsa);

                    bool tsaScaduta = !string.IsNullOrEmpty(f.StatoTsa) && f.StatoTsa.StartsWith("SCADUTO");
                    AggiungiCoppia(rtb, "Stato TSA alla Data di Verifica: ", f.StatoTsa, tsaScaduta ? COL_GRANATA : COL_TESTO_BASE, tsaScaduta);

                    AggiungiCoppia(rtb, "Catena Certification Authority TSA: ", f.CatenaCaTsa);
                    AggiungiCoppia(rtb, "Info / Punti Verifica CA TSA: ", f.UrlCaTsa);
                }
                rtb.AppendText("\n");
                idx++;
            }
            rtb.SelectionStart = 0;
        }

        private void AggiungiTitolo(RichTextBox rtb, string txt) { rtb.SelectionFont = new Font(rtb.Font, FontStyle.Bold); rtb.SelectionColor = Color.FromArgb(2, 132, 199); rtb.AppendText(txt); }

        private void AggiungiCoppia(RichTextBox rtb, string k, string v, Color? colVal = null, bool boldVal = false)
        {
            rtb.SelectionFont = new Font(rtb.Font, FontStyle.Bold);
            rtb.SelectionColor = Color.FromArgb(30, 41, 59);
            rtb.AppendText(k);
            rtb.SelectionFont = new Font(rtb.Font, boldVal ? FontStyle.Bold : FontStyle.Regular);
            rtb.SelectionColor = colVal ?? COL_TESTO_BASE;
            rtb.AppendText(v + "\n");
        }

        private void AggiungiDataApposizione(RichTextBox rtb, string k, string v, Color colQuadre)
        {
            rtb.SelectionFont = new Font(rtb.Font, FontStyle.Bold);
            rtb.SelectionColor = Color.FromArgb(30, 41, 59);
            rtb.AppendText(k);
            int brIdx = !string.IsNullOrEmpty(v) ? v.IndexOf('[') : -1;
            if (brIdx > 0)
            {
                rtb.SelectionFont = new Font(rtb.Font, FontStyle.Regular);
                rtb.SelectionColor = COL_TESTO_BASE;
                rtb.AppendText(v.Substring(0, brIdx));
                rtb.SelectionFont = new Font(rtb.Font, FontStyle.Bold);
                rtb.SelectionColor = colQuadre;
                rtb.AppendText(v.Substring(brIdx) + "\n");
            }
            else
            {
                rtb.SelectionFont = new Font(rtb.Font, FontStyle.Bold);
                rtb.SelectionColor = colQuadre;
                rtb.AppendText(v + "\n");
            }
        }

        private void AggiungiLivello(RichTextBox rtb, string k, string v, Color colPrimaRiga)
        {
            rtb.SelectionFont = new Font(rtb.Font, FontStyle.Bold);
            rtb.SelectionColor = Color.FromArgb(30, 41, 59);
            rtb.AppendText(k);
            int nl = v.IndexOf('\n');
            if (nl > 0)
            {
                rtb.SelectionFont = new Font(rtb.Font, FontStyle.Bold);
                rtb.SelectionColor = colPrimaRiga;
                rtb.AppendText(v.Substring(0, nl));
                rtb.SelectionFont = new Font(rtb.Font, FontStyle.Regular);
                rtb.SelectionColor = COL_TESTO_BASE;
                rtb.AppendText(v.Substring(nl) + "\n");
            }
            else
            {
                rtb.SelectionFont = new Font(rtb.Font, FontStyle.Bold);
                rtb.SelectionColor = colPrimaRiga;
                rtb.AppendText(v + "\n");
            }
        }
    }
}
