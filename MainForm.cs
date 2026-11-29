using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace eIDASign
{
    public class MainForm : Form
    {
        private bool _usaCeralacca = false;
        private Panel _pnlSwitch;
        private Label _lblFilePronto;
        private string _filePrecaricato;
        private TsaPanelHelper _tsaHelper = new TsaPanelHelper();

        public MainForm(string filePrecaricato)
        {
            _filePrecaricato = filePrecaricato;
            this.Text = "eIDASign - Firma Digitale & Verifica eIDAS";
            this.Size = new Size(510, 590);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Ceralacca_e.ico");
            if (File.Exists(icoPath)) this.Icon = new Icon(icoPath);

            this.Controls.Add(new Label { Text = "eIDASign — Firma Digitale PAdES-LTV/LTA e Verifica eIDAS", Font = new Font("Segoe UI", 11f, FontStyle.Bold), ForeColor = Color.FromArgb(30, 41, 59), Location = new Point(20, 14), AutoSize = true });

            Panel pnlInfo = new Panel { Location = new Point(20, 42), Size = new Size(455, 62), BackColor = Color.FromArgb(240, 249, 255) };
            pnlInfo.Paint += (s, e) => { e.Graphics.SmoothingMode = SmoothingMode.AntiAlias; using (SolidBrush br = new SolidBrush(Color.FromArgb(2, 132, 199))) e.Graphics.FillEllipse(br, 8, 20, 22, 22); e.Graphics.FillEllipse(Brushes.White, 17.5f, 24.5f, 3f, 3f); e.Graphics.FillRectangle(Brushes.White, 17.7f, 29f, 2.6f, 8.5f); };
            pnlInfo.Controls.Add(new Label { Text = "Ogni firma grafica viene apposta e posizionata automaticamente su tutte le pagine dei documenti PDF e PDF/A. Oltre le 3 firme sullo stesso file, impostare margini di almeno 2,5 cm per evitare sovrapposizioni con il testo del documento. La Verifica supporta anche i formati CAdES (p7m) e XAdES (xml).", Location = new Point(36, 4), Size = new Size(412, 54), BackColor = Color.Transparent, ForeColor = Color.FromArgb(3, 105, 161), Font = new Font("Segoe UI", 8.1f) });
            this.Controls.Add(pnlInfo);

            _lblFilePronto = new Label { Location = new Point(20, 110), Size = new Size(455, 20), ForeColor = Color.FromArgb(22, 101, 52), Font = new Font("Segoe UI", 8.6f, FontStyle.Italic), Text = !string.IsNullOrEmpty(_filePrecaricato) ? "File pronto: " + Path.GetFileName(_filePrecaricato) : "Scegli il sigillo grafico e clicca su 'Firma Documento PDF'." };
            this.Controls.Add(_lblFilePronto);

            GroupBox grp = new GroupBox { Text = " Sigillo Grafico sul Documento ", Location = new Point(20, 134), Size = new Size(455, 150), Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            this.Controls.Add(grp);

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
            grp.Controls.AddRange(new Control[] { picDm, lblDm, _pnlSwitch, picCera, lblCera });

            this.Controls.Add(_tsaHelper.CreaRiquadroTsa(new Point(20, 290)));

            Button btnFirma = new Button { Text = "Firma Documento PDF (PAdES-LTV / LTA)", Location = new Point(20, 406), Size = new Size(455, 42), BackColor = Color.FromArgb(2, 132, 199), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 10f, FontStyle.Bold), Cursor = Cursors.Hand };
            btnFirma.Click += BtnFirma_Click;
            Button btnVer = new Button { Text = "Verifica Firme e Genera Report PDF (FEA / FEQ)", Location = new Point(20, 456), Size = new Size(455, 36), BackColor = Color.FromArgb(241, 245, 249), ForeColor = Color.FromArgb(30, 41, 59), FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9.2f, FontStyle.Bold), Cursor = Cursors.Hand };
            btnVer.Click += (s, e) => VerificaEngine.AvviaVerificaConCalendario();
            Button btnChiudi = new Button { Text = "Chiudi", Location = new Point(20, 500), Size = new Size(455, 32), BackColor = Color.FromArgb(248, 250, 252), ForeColor = Color.FromArgb(100, 116, 139), FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f), Cursor = Cursors.Hand };
            btnChiudi.Click += (s, e) => this.Close();
            this.CancelButton = btnChiudi;
            this.Controls.AddRange(new Control[] { btnFirma, btnVer, btnChiudi });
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
                using (OpenFileDialog ofd = new OpenFileDialog { Title = "Seleziona il PDF da firmare", Filter = "Documenti PDF (*.pdf)|*.pdf" })
                {
                    if (ofd.ShowDialog() != DialogResult.OK) return;
                    target = ofd.FileName;
                }
            }
            Program.EseguiProcessoFirma(target);
            _filePrecaricato = null;
            _lblFilePronto.Text = "Scegli il sigillo grafico e clicca su 'Firma Documento PDF'.";
        }
    }
}
