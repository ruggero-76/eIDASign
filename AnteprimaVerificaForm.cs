using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace eIDASign
{
    public class AnteprimaVerificaForm : Form
    {
        public bool SalvaRichiesto { get; private set; }

        public AnteprimaVerificaForm(string srcFile, DateTime dataVer, bool hasDss, List<InfoFirmaVerificata> firme)
        {
            this.Text = "eIDASign - Esito Verifica Firme Digitali";
            this.Size = new Size(640, 520);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Ceralacca_e.ico");
            if (File.Exists(icoPath)) this.Icon = new Icon(icoPath);

            this.Controls.Add(new Label { Text = "Riepilogo Verifica Firme Digitali (eIDAS / CAD)", Font = new Font("Segoe UI", 11.5f, FontStyle.Bold), ForeColor = Color.FromArgb(30, 41, 59), Location = new Point(20, 14), AutoSize = true });

            RichTextBox rtb = new RichTextBox { Location = new Point(20, 44), Size = new Size(584, 376), ReadOnly = true, BackColor = Color.FromArgb(248, 250, 252), BorderStyle = BorderStyle.FixedSingle, Font = new Font("Segoe UI", 9.2f) };
            this.Controls.Add(rtb);
            PopolaRiepilogo(rtb, srcFile, dataVer, hasDss, firme);

            Button btnSalva = new Button { Text = "Salva Report PDF", Location = new Point(20, 432), Size = new Size(286, 38), BackColor = Color.FromArgb(2, 132, 199), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), Cursor = Cursors.Hand };
            btnSalva.Click += (s, e) => { SalvaRichiesto = true; this.DialogResult = DialogResult.OK; this.Close(); };

            Button btnChiudi = new Button { Text = "Chiudi", Location = new Point(318, 432), Size = new Size(286, 38), BackColor = Color.FromArgb(241, 245, 249), ForeColor = Color.FromArgb(71, 85, 105), FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9.5f), Cursor = Cursors.Hand };
            btnChiudi.Click += (s, e) => { SalvaRichiesto = false; this.DialogResult = DialogResult.Cancel; this.Close(); };
            this.CancelButton = btnChiudi;
            this.Controls.AddRange(new Control[] { btnSalva, btnChiudi });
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
                AggiungiTitolo(rtb, "DETTAGLIO FIRMA #" + idx + " (" + f.NomeCampo + ")\n");
                bool valida = f.EsitoStr.StartsWith("VALIDA");
                rtb.SelectionFont = new Font(rtb.Font, FontStyle.Bold);
                rtb.SelectionColor = Color.FromArgb(30, 41, 59);
                rtb.AppendText("Esito Integrità: ");
                rtb.SelectionColor = valida ? Color.FromArgb(22, 101, 52) : Color.FromArgb(185, 28, 28);
                rtb.AppendText(f.EsitoStr + "\n");

                AggiungiCoppia(rtb, "Tipologia Firma eIDAS: ", f.LivelloStr);
                AggiungiCoppia(rtb, "Firmatario: ", f.Firmatario);
                AggiungiCoppia(rtb, "Ente Certificatore (CA): ", f.Ente + "\nSeriale Certificato: " + f.Seriale);
                AggiungiCoppia(rtb, "Stato alla Data di Verifica: ", f.StatoVerificaStr);
                AggiungiCoppia(rtb, "Catena Certification Authority: ", f.CatenaCa);
                AggiungiCoppia(rtb, "Info / Punti Verifica CA: ", f.UrlCa);
                AggiungiCoppia(rtb, "Data / Ora Apposizione: ", f.StatoFirmaStr);
                if (f.HaMarcaTemporale)
                {
                    AggiungiCoppia(rtb, "Marca Temporale (TSA): ", f.MarcaTemporaleStr);
                    AggiungiCoppia(rtb, "Autorità / Ente TSA: ", f.EnteTsa);
                    AggiungiCoppia(rtb, "Certificato TSA: ", f.CertificatoTsa);
                    AggiungiCoppia(rtb, "Stato TSA alla Data di Verifica: ", f.StatoTsa);
                    AggiungiCoppia(rtb, "Catena Certification Authority TSA: ", f.CatenaCaTsa);
                    AggiungiCoppia(rtb, "Info / Punti Verifica CA TSA: ", f.UrlCaTsa);
                }
                rtb.AppendText("\n");
                idx++;
            }
            rtb.SelectionStart = 0;
        }

        private void AggiungiTitolo(RichTextBox rtb, string txt) { rtb.SelectionFont = new Font(rtb.Font, FontStyle.Bold); rtb.SelectionColor = Color.FromArgb(2, 132, 199); rtb.AppendText(txt); }
        private void AggiungiCoppia(RichTextBox rtb, string k, string v) { rtb.SelectionFont = new Font(rtb.Font, FontStyle.Bold); rtb.SelectionColor = Color.FromArgb(30, 41, 59); rtb.AppendText(k); rtb.SelectionFont = new Font(rtb.Font, FontStyle.Regular); rtb.SelectionColor = Color.FromArgb(51, 65, 85); rtb.AppendText(v + "\n"); }
    }
}
