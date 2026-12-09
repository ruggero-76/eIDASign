using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace eIDASign
{
    public enum FormatoFirmaScelto { PAdES, CAdES, XAdES }

    public class MainForm : Form
    {
        private bool _usaCeralacca = false;
        private FormatoFirmaScelto _formato = FormatoFirmaScelto.PAdES;
        private Button _tabPades, _tabCades, _tabXades, _btnFirma, _btnVer;
        private Panel _pnlSwitch, _pnlInfo;
        private GroupBox _grpPades, _grpCades, _grpXades;
        private Label _lblInfo, _lblFilePronto;
        private string _filePrecaricato;
        private TsaPanelHelper _tsaHelper = new TsaPanelHelper();

        public MainForm(string filePrecaricato)
        {
            _filePrecaricato = filePrecaricato;
            this.Text = "eIDASign - Firma Digitale e Verifica eIDAS";
            this.Size = new Size(510, 625);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Ceralacca_e.ico");
            if (File.Exists(icoPath)) this.Icon = new Icon(icoPath);

            this.Controls.Add(new Label { Text = "eIDASign — Firma Digitale e Verifica eIDAS", Font = new Font("Segoe UI", 11.2f, FontStyle.Bold), ForeColor = Color.FromArgb(30, 41, 59), Location = new Point(20, 12), AutoSize = true });

            _tabPades = CreaPulsanteScheda("PAdES (.pdf)", new Point(20, 42));
            _tabCades = CreaPulsanteScheda("CAdES (.p7m)", new Point(173, 42));
            _tabXades = CreaPulsanteScheda("XAdES (.xml)", new Point(326, 42));
            _tabPades.Click += (s, e) => SelezionaScheda(FormatoFirmaScelto.PAdES);
            _tabCades.Click += (s, e) => SelezionaScheda(FormatoFirmaScelto.CAdES);
            _tabXades.Click += (s, e) => SelezionaScheda(FormatoFirmaScelto.XAdES);
            this.Controls.AddRange(new Control[] { _tabPades, _tabCades, _tabXades });

            _pnlInfo = new Panel { Location = new Point(20, 82), Size = new Size(455, 62), BackColor = Color.FromArgb(240, 249, 255) };
            _pnlInfo.Paint += (s, e) => { e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; using (SolidBrush br = new SolidBrush(Color.FromArgb(2, 132, 199))) e.Graphics.FillEllipse(br, 8, 20, 22, 22); e.Graphics.FillEllipse(Brushes.White, 17.5f, 24.5f, 3f, 3f); e.Graphics.FillRectangle(Brushes.White, 17.7f, 29f, 2.6f, 8.5f); };
            _lblInfo = new Label { Location = new Point(36, 4), Size = new Size(412, 54), BackColor = Color.Transparent, ForeColor = Color.FromArgb(3, 105, 161), Font = new Font("Segoe UI", 8.1f) };
            _pnlInfo.Controls.Add(_lblInfo);
            this.Controls.Add(_pnlInfo);

            _lblFilePronto = new Label { Location = new Point(20, 150), Size = new Size(455, 20), ForeColor = Color.FromArgb(22, 101, 52), Font = new Font("Segoe UI", 8.6f, FontStyle.Italic) };
            this.Controls.Add(_lblFilePronto);

            CostruisciPannelloPades(icoPath);
            CostruisciPannelloCades();
            CostruisciPannelloXades();

            this.Controls.Add(_tsaHelper.CreaRiquadroTsa(new Point(20, 330)));

            _btnFirma = new Button { Location = new Point(20, 444), Size = new Size(455, 42), BackColor = Color.FromArgb(2, 132, 199), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 10f, FontStyle.Bold), Cursor = Cursors.Hand };
            _btnFirma.Click += BtnFirma_Click;
            _btnVer = new Button { Location = new Point(20, 494), Size = new Size(455, 36), BackColor = Color.FromArgb(241, 245, 249), ForeColor = Color.FromArgb(30, 41, 59), FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9.2f, FontStyle.Bold), Cursor = Cursors.Hand };
            _btnVer.Click += (s, e) => VerificaEngine.AvviaVerificaConCalendario(_formato);
            Button btnChiudi = new Button { Text = "Chiudi", Location = new Point(20, 538), Size = new Size(455, 32), BackColor = Color.FromArgb(248, 250, 252), ForeColor = Color.FromArgb(100, 116, 139), FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f), Cursor = Cursors.Hand };
            btnChiudi.Click += (s, e) => this.Close();
            this.CancelButton = btnChiudi;
            this.Controls.AddRange(new Control[] { _btnFirma, _btnVer, btnChiudi });

            FormatoFirmaScelto iniziale = FormatoFirmaScelto.PAdES;
            if (!string.IsNullOrEmpty(_filePrecaricato))
            {
                if (_filePrecaricato.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)) iniziale = FormatoFirmaScelto.XAdES;
                else if (!_filePrecaricato.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) iniziale = FormatoFirmaScelto.CAdES;
            }
            SelezionaScheda(iniziale);
        }
        private Button CreaPulsanteScheda(string testo, Point pos)
        {
            Button b = new Button { Text = testo, Location = pos, Size = new Size(149, 32), FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9.2f, FontStyle.Bold), Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 1;
            return b;
        }

        private void CostruisciPannelloPades(string icoPath)
        {
            _grpPades = new GroupBox { Text = " Sigillo Grafico sul Documento PDF ", Location = new Point(20, 174), Size = new Size(455, 150), Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            PictureBox picDm = new PictureBox { Location = new Point(45, 24), Size = new Size(72, 72), BorderStyle = BorderStyle.FixedSingle, Image = CreaAnteprimaDm(72), Cursor = Cursors.Hand };
            picDm.Click += (s, e) => ImpostaScelta(false);
            Label lblDm = new Label { Text = "DataMatrix\n(Default)", TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 8.5f), Location = new Point(25, 102), Size = new Size(114, 36), Cursor = Cursors.Hand };
            lblDm.Click += (s, e) => ImpostaScelta(false);

            _pnlSwitch = new Panel { Location = new Point(187, 46), Size = new Size(80, 36), Cursor = Cursors.Hand };
            _pnlSwitch.Paint += DisegnaSwitch;
            _pnlSwitch.Click += (s, e) => ImpostaScelta(!_usaCeralacca);

            PictureBox picCera = new PictureBox { Location = new Point(336, 24), Size = new Size(72, 72), BorderStyle = BorderStyle.FixedSingle, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White, Cursor = Cursors.Hand };
            if (File.Exists(icoPath)) picCera.Image = new Icon(icoPath, 64, 64).ToBitmap();
            picCera.Click += (s, e) => ImpostaScelta(true);
            Label lblCera = new Label { Text = "Ceralacca\n(Logo)", TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 8.5f), Location = new Point(316, 102), Size = new Size(114, 36), Cursor = Cursors.Hand };
            lblCera.Click += (s, e) => ImpostaScelta(true);
            _grpPades.Controls.AddRange(new Control[] { picDm, lblDm, _pnlSwitch, picCera, lblCera });
            this.Controls.Add(_grpPades);
        }

        private void CostruisciPannelloCades()
        {
            _grpCades = new GroupBox { Text = " Busta Crittografica CAdES (.p7m) — Qualsiasi Tipo di File ", Location = new Point(20, 174), Size = new Size(455, 150), Font = new Font("Segoe UI", 9f, FontStyle.Bold), Visible = false };
            _grpCades.Controls.Add(new Label
            {
                Text = "• Imbusta qualsiasi file (.pdf, .docx, .dwg, .zip, immagini, ecc.) in un file firmato .p7m.\n" +
                       "• Supporta anche la firma multipla (co-firma parallela) su file .p7m già firmati, mantenendo nome ed estensione.\n" +
                       "• Profilo automatico: CAdES-B-LTV / LTA (con Marca Temporale TSA opzionale e dati di convalida LTV) oppure CAdES-B-B se offline.",
                Location = new Point(14, 21), Size = new Size(432, 122), Font = new Font("Segoe UI", 8.6f, FontStyle.Regular), ForeColor = Color.FromArgb(51, 65, 85)
            });
            this.Controls.Add(_grpCades);
        }

        private void CostruisciPannelloXades()
        {
            _grpXades = new GroupBox { Text = " Firma Digitale XAdES-B-LTV / LTA (.xml) ", Location = new Point(20, 174), Size = new Size(455, 150), Font = new Font("Segoe UI", 9f, FontStyle.Bold), Visible = false };
            _grpXades.Controls.Add(new Label
            {
                Text = "• Ideale per Fatture Elettroniche, atti amministrativi e flussi documentali strutturati.\n" +
                       "• Appone una firma digitale XML-DSig / XAdES Enveloped integrata nel documento .xml.\n" +
                       "• Supporta anche la firma multipla (co-firma parallela) su file .xml già firmati, mantenendo nome ed estensione.\n" +
                       "• Profilo automatico: XAdES-B-LTV / LTA (con Marca Temporale TSA opzionale e dati di convalida LTV) oppure XAdES-B-B se offline.",
                Location = new Point(14, 21), Size = new Size(432, 122), Font = new Font("Segoe UI", 8.6f, FontStyle.Regular), ForeColor = Color.FromArgb(51, 65, 85)
            });
            this.Controls.Add(_grpXades);
        }

        private void SelezionaScheda(FormatoFirmaScelto fmt)
        {
            _formato = fmt;
            StileScheda(_tabPades, fmt == FormatoFirmaScelto.PAdES);
            StileScheda(_tabCades, fmt == FormatoFirmaScelto.CAdES);
            StileScheda(_tabXades, fmt == FormatoFirmaScelto.XAdES);
            _grpPades.Visible = (fmt == FormatoFirmaScelto.PAdES);
            _grpCades.Visible = (fmt == FormatoFirmaScelto.CAdES);
            _grpXades.Visible = (fmt == FormatoFirmaScelto.XAdES);

            if (fmt == FormatoFirmaScelto.PAdES)
            {
                _lblInfo.Text = "Ogni firma grafica viene apposta e posizionata automaticamente su tutte le pagine dei documenti PDF e PDF/A. Oltre le 3 firme sullo stesso file, impostare margini di almeno 2,5 cm per evitare sovrapposizioni. La Verifica supporta PAdES, CAdES e XAdES.";
                _btnFirma.Text = "Firma Documento PDF (PAdES-B-LTV / LTA)";
                _btnVer.Text = "Verifica Firma PDF (PAdES) e Genera Report";
                AggiornaLabelFile("Scegli il sigillo grafico e clicca su 'Firma Documento PDF'.");
            }
            else if (fmt == FormatoFirmaScelto.CAdES)
            {
                _lblInfo.Text = "Il formato CAdES (CMS Advanced Electronic Signatures) crea una busta crittografica .p7m conforme al Regolamento eIDAS e al CAD italiano, idonea a firmare legalmente qualsiasi tipologia di file digitale (inclusi PDF, DWG/DXF, archivi e file già firmati).";
                _btnFirma.Text = "Firma Documento (CAdES-B-LTV / LTA)";
                _btnVer.Text = "Verifica Busta CAdES (.p7m) e Genera Report";
                AggiornaLabelFile("Clicca su 'Firma Documento (CAdES-B-LTV / LTA)' per selezionare il file da firmare.");
            }
            else
            {
                _lblInfo.Text = "Il formato XAdES (XML Advanced Electronic Signatures) inserisce la firma digitale direttamente nel documento XML (anche già firmato), mantenendone la leggibilità strutturale, secondo le specifiche ETSI EN 319 132 e AgID.";
                _btnFirma.Text = "Firma Documento XML (XAdES-B-LTV / LTA)";
                _btnVer.Text = "Verifica Firma XML (XAdES) e Genera Report";
                AggiornaLabelFile("Clicca su 'Firma Documento XML' per selezionare il file .xml da firmare.");
            }
        }
        private void StileScheda(Button b, bool attiva)
        {
            b.BackColor = attiva ? Color.FromArgb(2, 132, 199) : Color.FromArgb(241, 245, 249);
            b.ForeColor = attiva ? Color.White : Color.FromArgb(51, 65, 85);
            b.FlatAppearance.BorderColor = attiva ? Color.FromArgb(2, 132, 199) : Color.FromArgb(203, 213, 225);
        }

        private void AggiornaLabelFile(string defaultMsg)
        {
            _lblFilePronto.Text = !string.IsNullOrEmpty(_filePrecaricato) ? "File pronto: " + Path.GetFileName(_filePrecaricato) : defaultMsg;
        }

        private void ImpostaScelta(bool usaCera) { _usaCeralacca = usaCera; Program.USA_DATAMATRIX = !usaCera; _pnlSwitch.Invalidate(); }

        private void DisegnaSwitch(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Color.White);
            Rectangle r = new Rectangle(2, 2, _pnlSwitch.Width - 5, _pnlSwitch.Height - 5);
            using (GraphicsPath p = new GraphicsPath())
            {
                p.AddArc(r.X, r.Y, r.Height, r.Height, 180, 90); p.AddArc(r.Right - r.Height, r.Y, r.Height, r.Height, 270, 90);
                p.AddArc(r.Right - r.Height, r.Bottom - r.Height, r.Height, r.Height, 0, 90); p.AddArc(r.X, r.Bottom - r.Height, r.Height, r.Height, 90, 90);
                p.CloseFigure(); using (SolidBrush br = new SolidBrush(_usaCeralacca ? Color.FromArgb(217, 119, 6) : Color.FromArgb(2, 132, 199))) g.FillPath(br, p);
            }
            int k = r.Height - 6; g.FillEllipse(Brushes.White, _usaCeralacca ? (r.Right - k - 3) : (r.Left + 3), r.Top + 3, k, k);
        }

        private Bitmap CreaAnteprimaDm(int s)
        {
            Bitmap b = new Bitmap(s, s);
            using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.White); Random rnd = new Random(42); for (int y = 8; y < s - 8; y += 4) for (int x = 8; x < s - 8; x += 4) if (x == 8 || y >= s - 12 || rnd.Next(2) == 0) g.FillRectangle(Brushes.Black, x, y, 4, 4); }
            return b;
        }

        private void BtnFirma_Click(object sender, EventArgs e)
        {
            if (!_tsaHelper.ValidaEImposta()) return;
            string target = _filePrecaricato;
            if (string.IsNullOrEmpty(target) || !File.Exists(target))
            {
                string title = _formato == FormatoFirmaScelto.PAdES ? "Seleziona il PDF da firmare" : (_formato == FormatoFirmaScelto.CAdES ? "Seleziona il file da firmare in CAdES (.p7m)" : "Seleziona il documento XML da firmare");
                string filter = _formato == FormatoFirmaScelto.PAdES ? "Documenti PDF (*.pdf)|*.pdf" : (_formato == FormatoFirmaScelto.CAdES ? "Tutti i file (*.*)|*.*|Documenti PDF (*.pdf)|*.pdf|Buste CAdES (*.p7m)|*.p7m" : "Documenti XML (*.xml)|*.xml");
                using (OpenFileDialog ofd = new OpenFileDialog { Title = title, Filter = filter })
                {
                    if (ofd.ShowDialog() != DialogResult.OK) return;
                    target = ofd.FileName;
                }
            }
            Program.EseguiProcessoFirma(target, _formato);
            _filePrecaricato = null;
            SelezionaScheda(_formato);
        }
    }
}
