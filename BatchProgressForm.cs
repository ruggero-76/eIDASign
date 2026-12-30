using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace eIDASign
{
    public enum ModalitaBatch
    {
        FirmaMassiva,
        VerificaMultiFile,
        ReportVerificaMassivo,
        EstrazioneCadesMassiva
    }

    public class BatchDestinationDialog : Form
    {
        private RadioButton _rbStessaCartella;
        private RadioButton _rbCartellaScelta;
        private TextBox _txtCartella;
        private Button _btnSfoglia;
        private Button _btnAvvia;
        private Button _btnAnnulla;

        public bool UsaCartellaDiversa
        {
            get { return _rbCartellaScelta.Checked; }
        }

        public string CartellaDestinazione
        {
            get { return _txtCartella.Text.Trim(); }
        }

        public BatchDestinationDialog(int numeroFile)
            : this(numeroFile, ModalitaBatch.FirmaMassiva)
        {
        }

        public BatchDestinationDialog(int numeroFile, bool isReportMode)
            : this(numeroFile, isReportMode ? ModalitaBatch.ReportVerificaMassivo : ModalitaBatch.FirmaMassiva)
        {
        }

        public BatchDestinationDialog(int numeroFile, string etichettaFormato, bool isReportMode = false)
            : this(numeroFile, isReportMode ? ModalitaBatch.ReportVerificaMassivo : ModalitaBatch.FirmaMassiva)
        {
        }

        public BatchDestinationDialog(int numeroFile, ModalitaBatch modalita)
        {
            InizializzaUI(numeroFile, modalita);
        }

        private void InizializzaUI(int numeroFile, ModalitaBatch modalita)
        {
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            try
            {
                string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Ceralacca_e.ico");
                if (File.Exists(icoPath))
                    this.Icon = new Icon(icoPath);
            }
            catch { }

            string titoloFinestra = "eIDASign - Destinazione Firma Massiva";
            string testoIntro = string.Format(
                "Hai selezionato {0} file per la firma digitale massiva.\nDove desideri salvare i file firmati?",
                numeroFile);
            string testoOpz1 = "Salva i file firmati nella stessa cartella di origine";
            string testoOpz2 = "Salva i file firmati in una cartella di destinazione a scelta:";
            string testoBtnAvvia = "Avvia Firma Massiva";

            if (modalita == ModalitaBatch.ReportVerificaMassivo)
            {
                titoloFinestra = "eIDASign - Destinazione Report PDF Massivi";
                testoIntro = string.Format(
                    "Hai selezionato {0} file per la generazione massiva Report PDF di Verifica.\nDove desideri salvare i report generati?",
                    numeroFile);
                testoOpz1 = "Salva tutti i report nella stessa cartella dei rispettivi file";
                testoOpz2 = "Salva tutti i report in una cartella di destinazione a scelta:";
                testoBtnAvvia = "Genera Report Massivo";
            }
            else if (modalita == ModalitaBatch.EstrazioneCadesMassiva)
            {
                titoloFinestra = "eIDASign - Destinazione Estrazione Buste CAdES (.p7m)";
                testoIntro = string.Format(
                    "Trovate {0} buste CAdES (.p7m) con documento originale incorporato.\nDove desideri salvare i file originali estratti?",
                    numeroFile);
                testoOpz1 = "Salva i documenti estratti nella stessa cartella";
                testoOpz2 = "Salva i documenti estratti in una cartella di destinazione a scelta:";
                testoBtnAvvia = "Avvia Estrazione Massiva";
            }

            this.Text = titoloFinestra;

            Label lblIntro = new Label();
            lblIntro.Location = new Point(18, 16);
            lblIntro.Size = new Size(460, 44);
            lblIntro.Text = testoIntro;
            lblIntro.ForeColor = Color.FromArgb(30, 41, 59);
            this.Controls.Add(lblIntro);

            _rbStessaCartella = new RadioButton();
            _rbStessaCartella.Location = new Point(22, 68);
            _rbStessaCartella.Size = new Size(450, 24);
            _rbStessaCartella.Text = testoOpz1;
            _rbStessaCartella.Checked = true;
            _rbStessaCartella.ForeColor = Color.FromArgb(30, 41, 59);
            this.Controls.Add(_rbStessaCartella);

            _rbCartellaScelta = new RadioButton();
            _rbCartellaScelta.Location = new Point(22, 98);
            _rbCartellaScelta.Size = new Size(450, 24);
            _rbCartellaScelta.Text = testoOpz2;
            _rbCartellaScelta.ForeColor = Color.FromArgb(30, 41, 59);
            this.Controls.Add(_rbCartellaScelta);

            _txtCartella = new TextBox();
            _txtCartella.Location = new Point(40, 128);
            _txtCartella.Size = new Size(340, 24);
            _txtCartella.ReadOnly = true;
            _txtCartella.Enabled = false;
            _txtCartella.BackColor = Color.FromArgb(248, 250, 252);
            this.Controls.Add(_txtCartella);

            _btnSfoglia = new Button();
            _btnSfoglia.Location = new Point(388, 126);
            _btnSfoglia.Size = new Size(90, 27);
            _btnSfoglia.Text = "Sfoglia...";
            _btnSfoglia.Enabled = false;
            _btnSfoglia.BackColor = Color.FromArgb(241, 245, 249);
            _btnSfoglia.ForeColor = Color.FromArgb(30, 41, 59);
            _btnSfoglia.FlatStyle = FlatStyle.Flat;
            _btnSfoglia.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            _btnSfoglia.Cursor = Cursors.Hand;
            _btnSfoglia.Click += BtnSfoglia_Click;
            this.Controls.Add(_btnSfoglia);

            _rbCartellaScelta.CheckedChanged += (s, e) =>
            {
                bool attiva = _rbCartellaScelta.Checked;
                _txtCartella.Enabled = attiva;
                _btnSfoglia.Enabled = attiva;
            };

            _btnAvvia = new Button();
            _btnAvvia.Location = new Point(198, 172);
            _btnAvvia.Size = new Size(182, 34);
            _btnAvvia.Text = testoBtnAvvia;
            _btnAvvia.BackColor = Color.FromArgb(245, 184, 24);
            _btnAvvia.ForeColor = Color.FromArgb(92, 48, 4);
            _btnAvvia.FlatStyle = FlatStyle.Flat;
            _btnAvvia.FlatAppearance.BorderColor = Color.FromArgb(217, 155, 12);
            _btnAvvia.FlatAppearance.BorderSize = 1;
            _btnAvvia.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _btnAvvia.Cursor = Cursors.Hand;
            _btnAvvia.Click += BtnAvvia_Click;
            this.Controls.Add(_btnAvvia);

            _btnAnnulla = new Button();
            _btnAnnulla.Location = new Point(388, 172);
            _btnAnnulla.Size = new Size(90, 34);
            _btnAnnulla.Text = "Annulla";
            _btnAnnulla.BackColor = Color.FromArgb(241, 245, 249);
            _btnAnnulla.ForeColor = Color.FromArgb(51, 65, 85);
            _btnAnnulla.FlatStyle = FlatStyle.Flat;
            _btnAnnulla.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            _btnAnnulla.Cursor = Cursors.Hand;
            _btnAnnulla.Click += (s, e) =>
            {
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            };
            this.Controls.Add(_btnAnnulla);

            this.AcceptButton = _btnAvvia;
            this.CancelButton = _btnAnnulla;
            this.ClientSize = new Size(496, 222);
        }

        private void BtnSfoglia_Click(object sender, EventArgs e)
        {
            using (FolderBrowserDialog fbd = new FolderBrowserDialog())
            {
                fbd.Description = "Seleziona la cartella di destinazione (puoi anche creare una nuova cartella):";
                fbd.ShowNewFolderButton = true;
                if (!string.IsNullOrEmpty(_txtCartella.Text) && Directory.Exists(_txtCartella.Text))
                    fbd.SelectedPath = _txtCartella.Text;

                if (fbd.ShowDialog(this) == DialogResult.OK)
                {
                    _txtCartella.Text = fbd.SelectedPath;
                }
            }
        }

        private void BtnAvvia_Click(object sender, EventArgs e)
        {
            if (_rbCartellaScelta.Checked && string.IsNullOrWhiteSpace(_txtCartella.Text))
            {
                MessageBox.Show(
                    this,
                    "Clicca sul pulsante 'Sfoglia...' per selezionare una cartella di destinazione prima di proseguire.",
                    "Cartella non selezionata",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }

    public class BatchProgressForm : Form
    {
        private string[] _files;
        private Func<string, int, int, string> _azioneSingola;
        private ModalitaBatch _modalita;

        private Label _lblStato;
        private ProgressBar _progressBar;
        private Label _lblContatore;
        private TextBox _txtLog;
        private Button _btnChiudi;

        private int _successi = 0;
        private int _errori = 0;
        private bool _inCorso = false;

        public BatchProgressForm(string[] files, Func<string, int, int, string> azioneSingola)
            : this(files, azioneSingola, ModalitaBatch.FirmaMassiva)
        {
        }

        public BatchProgressForm(string[] files, Func<string, int, int, string> azioneSingola, bool isReportMode)
            : this(files, azioneSingola, isReportMode ? ModalitaBatch.ReportVerificaMassivo : ModalitaBatch.FirmaMassiva)
        {
        }

        public BatchProgressForm(string titoloPersonalizzato, string[] files, Func<string, int, int, string> azioneSingola, bool isReportMode = false)
            : this(files, azioneSingola, isReportMode ? ModalitaBatch.ReportVerificaMassivo : ModalitaBatch.FirmaMassiva)
        {
            if (!string.IsNullOrEmpty(titoloPersonalizzato))
                this.Text = titoloPersonalizzato;
        }

        public BatchProgressForm(string[] files, Func<string, int, int, string> azioneSingola, ModalitaBatch modalita)
        {
            _files = files ?? new string[0];
            _azioneSingola = azioneSingola;
            _modalita = modalita;
            InizializzaUI();
        }

        private void InizializzaUI()
        {
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            try
            {
                string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Ceralacca_e.ico");
                if (File.Exists(icoPath))
                    this.Icon = new Icon(icoPath);
            }
            catch { }

            string titolo = "eIDASign - Elaborazione Massiva in Corso";
            string statoInit = "Preparazione elaborazione massiva...";
            if (_modalita == ModalitaBatch.VerificaMultiFile)
            {
                titolo = "eIDASign - Verifica Multi-File in corso";
                statoInit = "Preparazione verifica multi-file...";
            }
            else if (_modalita == ModalitaBatch.ReportVerificaMassivo)
            {
                titolo = "eIDASign - Generazione Massiva Report PDF";
                statoInit = "Preparazione generazione massiva Report PDF...";
            }
            else if (_modalita == ModalitaBatch.EstrazioneCadesMassiva)
            {
                titolo = "eIDASign - Estrazione Massiva Documenti CAdES";
                statoInit = "Preparazione estrazione massiva documenti originali...";
            }

            this.Text = titolo;

            _lblStato = new Label();
            _lblStato.Location = new Point(18, 16);
            _lblStato.Size = new Size(520, 22);
            _lblStato.Text = statoInit;
            _lblStato.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _lblStato.ForeColor = Color.FromArgb(30, 58, 138);
            this.Controls.Add(_lblStato);

            _progressBar = new ProgressBar();
            _progressBar.Location = new Point(18, 44);
            _progressBar.Size = new Size(520, 24);
            _progressBar.Minimum = 0;
            _progressBar.Maximum = Math.Max(1, _files.Length);
            _progressBar.Value = 0;
            this.Controls.Add(_progressBar);

            _lblContatore = new Label();
            _lblContatore.Location = new Point(18, 74);
            _lblContatore.Size = new Size(520, 20);
            _lblContatore.ForeColor = Color.FromArgb(51, 65, 85);
            AggiornaContatore();
            this.Controls.Add(_lblContatore);

            _txtLog = new TextBox();
            _txtLog.Location = new Point(18, 100);
            _txtLog.Size = new Size(520, 175);
            _txtLog.Multiline = true;
            _txtLog.ReadOnly = true;
            _txtLog.ScrollBars = ScrollBars.Vertical;
            _txtLog.BackColor = Color.FromArgb(248, 250, 252);
            _txtLog.Font = new Font("Consolas", 8.5f, FontStyle.Regular);
            this.Controls.Add(_txtLog);

            _btnChiudi = new Button();
            _btnChiudi.Location = new Point(438, 286);
            _btnChiudi.Size = new Size(100, 34);
            _btnChiudi.Text = "Chiudi";
            _btnChiudi.Enabled = false;
            _btnChiudi.BackColor = Color.FromArgb(254, 242, 242);
            _btnChiudi.ForeColor = Color.FromArgb(153, 27, 27);
            _btnChiudi.FlatStyle = FlatStyle.Flat;
            _btnChiudi.FlatAppearance.BorderColor = Color.FromArgb(153, 27, 27);
            _btnChiudi.FlatAppearance.BorderSize = 1;
            _btnChiudi.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            _btnChiudi.Cursor = Cursors.Hand;
            _btnChiudi.Paint += (s, pe) =>
            {
                if (!_btnChiudi.Enabled)
                {
                    pe.Graphics.Clear(_btnChiudi.BackColor);
                    using (Pen p = new Pen(_btnChiudi.FlatAppearance.BorderColor, 1))
                    {
                        pe.Graphics.DrawRectangle(p, 0, 0, _btnChiudi.Width - 1, _btnChiudi.Height - 1);
                    }
                    TextRenderer.DrawText(
                        pe.Graphics,
                        _btnChiudi.Text,
                        _btnChiudi.Font,
                        new Rectangle(0, 0, _btnChiudi.Width, _btnChiudi.Height),
                        _btnChiudi.ForeColor,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            };
            _btnChiudi.Click += (s, e) => this.Close();
            this.Controls.Add(_btnChiudi);

            this.FormClosing += (s, e) =>
            {
                if (_inCorso)
                    e.Cancel = true;
            };

            this.ClientSize = new Size(556, 334);
            this.Shown += (s, e) => AvviaElaborazione();
        }

        private void AggiornaContatore()
        {
            if (_modalita == ModalitaBatch.VerificaMultiFile)
            {
                _lblContatore.Text = string.Format("Elaborati: {0} | Errori: {1}", _successi, _errori);
            }
            else if (_modalita == ModalitaBatch.ReportVerificaMassivo)
            {
                _lblContatore.Text = string.Format("Contatore: Report Generati con successo: {0} | Errori: {1}", _successi, _errori);
            }
            else if (_modalita == ModalitaBatch.EstrazioneCadesMassiva)
            {
                _lblContatore.Text = string.Format("Contatore: File Estratti con successo: {0} | Errori: {1}", _successi, _errori);
            }
            else
            {
                _lblContatore.Text = string.Format("Contatore: Firmati con successo: {0} | Errori: {1}", _successi, _errori);
            }
        }

        private void AvviaElaborazione()
        {
            _inCorso = true;
            int tot = _files.Length;

            for (int i = 0; i < tot; i++)
            {
                string fileIn = _files[i];
                string nomeFile = Path.GetFileName(fileIn);

                if (_modalita == ModalitaBatch.VerificaMultiFile)
                    _lblStato.Text = string.Format("Verifica documento ({0} di {1}): {2}", i + 1, tot, nomeFile);
                else if (_modalita == ModalitaBatch.ReportVerificaMassivo)
                    _lblStato.Text = string.Format("Generazione Report PDF ({0} di {1}): {2}", i + 1, tot, nomeFile);
                else if (_modalita == ModalitaBatch.EstrazioneCadesMassiva)
                    _lblStato.Text = string.Format("Estrazione documento originale ({0} di {1}): {2}", i + 1, tot, nomeFile);
                else
                    _lblStato.Text = string.Format("Elaborazione ({0} di {1}): {2}", i + 1, tot, nomeFile);

                Application.DoEvents();

                try
                {
                    string esito = _azioneSingola(fileIn, i + 1, tot);
                    _successi++;
                    _txtLog.AppendText(string.Format("[OK] {0} -> {1}\r\n", nomeFile, esito));
                }
                catch (Exception ex)
                {
                    _errori++;
                    _txtLog.AppendText(string.Format("[ERRORE] {0}: {1}\r\n", nomeFile, ex.Message));
                }

                _progressBar.Value = i + 1;
                AggiornaContatore();
                Application.DoEvents();
            }

            if (_modalita == ModalitaBatch.VerificaMultiFile)
                _lblStato.Text = "Verifica multi-file completata!";
            else if (_modalita == ModalitaBatch.ReportVerificaMassivo)
                _lblStato.Text = "Generazione massiva Report PDF completata!";
            else if (_modalita == ModalitaBatch.EstrazioneCadesMassiva)
                _lblStato.Text = "Estrazione massiva documenti CAdES completata!";
            else
                _lblStato.Text = "Elaborazione massiva completata!";

            _lblStato.ForeColor = Color.FromArgb(22, 101, 52);
            _inCorso = false;
            _btnChiudi.Enabled = true;
            _btnChiudi.Invalidate();
        }
    }
}
