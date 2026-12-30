using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Windows.Forms;

namespace eIDASign
{
    public enum FormatoFirmaScelto { PAdES, CAdES, XAdES }

    public class MainForm : Form
    {
        private const int MARGINE_LATERALE = 18;
        private const int LARGHEZZA_CONTENUTO = 456;
        private const string PLACEHOLDER_PAGINE = "3, 5-8, 10, 12-16, 19";

        private bool _usaCeralacca = false;
        private FormatoFirmaScelto _formato = FormatoFirmaScelto.PAdES;
        private Button _tabPades, _tabCades, _tabXades, _btnFirma, _btnFirmaMassiva, _btnVer, _btnAggiornaEutl;
        private Panel _pnlSwitch, _pnlInfo;
        private Control _pnlTsa;
        private GroupBox _grpPades, _grpCades, _grpXades;
        private CheckBox _chkPagineSpecifiche;
        private TextBox _txtIntervalloPagine;
        private Label _lblInfo, _lblFilePronto;
        private string _filePrecaricato;
        private TsaPanelHelper _tsaHelper = new TsaPanelHelper();

        public MainForm(string filePrecaricato)
        {
            _filePrecaricato = filePrecaricato;
            this.Text = "eIDASign - Firma Digitale e Verifica eIDAS";
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.BackColor = Color.White;
            this.Font = new Font("Segoe UI", 9.5f);

            string icoPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Ceralacca_e.ico");
            if (File.Exists(icoPath)) this.Icon = new Icon(icoPath);

            int y = 12;

            Label lblTitolo = new Label
            {
                Text = "eIDASign — Firma Digitale e Verifica eIDAS",
                Font = new Font("Segoe UI", 11.2f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Location = new Point(MARGINE_LATERALE, y),
                AutoSize = true
            };
            this.Controls.Add(lblTitolo);
            y += 30;

            _tabPades = CreaPulsanteScheda("PAdES (.pdf)");
            _tabCades = CreaPulsanteScheda("CAdES (.p7m)");
            _tabXades = CreaPulsanteScheda("XAdES (.xml)");
            _tabPades.Click += (s, e) => SelezionaScheda(FormatoFirmaScelto.PAdES);
            _tabCades.Click += (s, e) => SelezionaScheda(FormatoFirmaScelto.CAdES);
            _tabXades.Click += (s, e) => SelezionaScheda(FormatoFirmaScelto.XAdES);
            PosizionaPulsantiSchede(new Button[] { _tabPades, _tabCades, _tabXades }, y);
            this.Controls.AddRange(new Control[] { _tabPades, _tabCades, _tabXades });
            y += 38;

            _pnlInfo = new Panel
            {
                Location = new Point(MARGINE_LATERALE, y),
                Size = new Size(LARGHEZZA_CONTENUTO, 60),
                BackColor = Color.FromArgb(240, 249, 255)
            };
            _pnlInfo.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush br = new SolidBrush(Color.FromArgb(2, 132, 199)))
                    e.Graphics.FillEllipse(br, 8, 19, 22, 22);
                e.Graphics.FillEllipse(Brushes.White, 17.5f, 23.5f, 3f, 3f);
                e.Graphics.FillRectangle(Brushes.White, 17.7f, 28f, 2.6f, 8.5f);
            };
            _lblInfo = new Label
            {
                Location = new Point(36, 4),
                Size = new Size(LARGHEZZA_CONTENUTO - 42, 52),
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(3, 105, 161),
                Font = new Font("Segoe UI", 8.1f)
            };
            _pnlInfo.Controls.Add(_lblInfo);
            this.Controls.Add(_pnlInfo);
            y += _pnlInfo.Height + 6;

            _lblFilePronto = new Label
            {
                Location = new Point(MARGINE_LATERALE, y),
                Size = new Size(LARGHEZZA_CONTENUTO, 19),
                ForeColor = Color.FromArgb(22, 101, 52),
                Font = new Font("Segoe UI", 8.6f, FontStyle.Italic)
            };
            this.Controls.Add(_lblFilePronto);
            y += _lblFilePronto.Height + 4;

            int altezzaGruppi = 188;
            CostruisciPannelloPades(icoPath, y, altezzaGruppi);
            CostruisciPannelloCades(y, altezzaGruppi);
            CostruisciPannelloXades(y, altezzaGruppi);
            y += altezzaGruppi + 8;

            _pnlTsa = _tsaHelper.CreaRiquadroTsa(new Point(MARGINE_LATERALE, y));
            _pnlTsa.Width = LARGHEZZA_CONTENUTO;
            this.Controls.Add(_pnlTsa);
            y += _pnlTsa.Height + 10;

            int altezzaPulsanti = 33;
            int gapPulsanti = 5;

            _btnFirma = new Button
            {
                Location = new Point(MARGINE_LATERALE, y),
                Size = new Size(LARGHEZZA_CONTENUTO, altezzaPulsanti),
                BackColor = Color.FromArgb(2, 132, 199),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.3f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnFirma.FlatAppearance.BorderSize = 0;
            _btnFirma.Click += BtnFirma_Click;
            y += altezzaPulsanti + gapPulsanti;

            _btnFirmaMassiva = new Button
            {
                Location = new Point(MARGINE_LATERALE, y),
                Size = new Size(LARGHEZZA_CONTENUTO, altezzaPulsanti),
                BackColor = Color.FromArgb(245, 184, 24),
                ForeColor = Color.FromArgb(92, 48, 4),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.3f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnFirmaMassiva.FlatAppearance.BorderColor = Color.FromArgb(217, 155, 14);
            _btnFirmaMassiva.FlatAppearance.BorderSize = 1;
            _btnFirmaMassiva.EnabledChanged += (s, e) => AggiornaAspettoPulsanteMassivo();
            _btnFirmaMassiva.Click += BtnFirmaMassiva_Click;
            y += altezzaPulsanti + gapPulsanti;

            _btnVer = new Button
            {
                Location = new Point(MARGINE_LATERALE, y),
                Size = new Size(LARGHEZZA_CONTENUTO, altezzaPulsanti),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnVer.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            _btnVer.FlatAppearance.BorderSize = 1;
            _btnVer.Click += (s, e) => VerificaEngine.AvviaVerificaConCalendario(_formato);
            y += altezzaPulsanti + gapPulsanti;

            int gapBottom = 5;
            int wAggiorna = 292;
            int wChiudi = LARGHEZZA_CONTENUTO - wAggiorna - gapBottom;

            _btnAggiornaEutl = new Button
            {
                Text = "Aggiorna lista CA (EUTL)",
                Location = new Point(MARGINE_LATERALE, y),
                Size = new Size(wAggiorna, altezzaPulsanti),
                BackColor = Color.FromArgb(240, 253, 244),
                ForeColor = Color.FromArgb(21, 101, 52),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.1f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnAggiornaEutl.FlatAppearance.BorderColor = Color.FromArgb(21, 101, 52);
            _btnAggiornaEutl.FlatAppearance.BorderSize = 1;
            _btnAggiornaEutl.Click += (s, e) =>
            {
                using (EutlUpdateForm frm = new EutlUpdateForm())
                {
                    frm.ShowDialog(this);
                }
            };

            Button btnChiudi = new Button
            {
                Text = "Chiudi",
                Location = new Point(MARGINE_LATERALE + wAggiorna + gapBottom, y),
                Size = new Size(wChiudi, altezzaPulsanti),
                BackColor = Color.FromArgb(254, 242, 242),
                ForeColor = Color.FromArgb(153, 27, 27),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.1f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnChiudi.FlatAppearance.BorderColor = Color.FromArgb(153, 27, 27);
            btnChiudi.FlatAppearance.BorderSize = 1;
            btnChiudi.Click += (s, e) => this.Close();
            this.CancelButton = btnChiudi;
            y += altezzaPulsanti;

            this.Controls.AddRange(new Control[] { _btnFirma, _btnFirmaMassiva, _btnVer, _btnAggiornaEutl, btnChiudi });

            this.ClientSize = new Size(MARGINE_LATERALE + LARGHEZZA_CONTENUTO + MARGINE_LATERALE, y + 12);

            FormatoFirmaScelto iniziale = FormatoFirmaScelto.PAdES;
            if (!string.IsNullOrEmpty(_filePrecaricato))
            {
                if (_filePrecaricato.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)) iniziale = FormatoFirmaScelto.XAdES;
                else if (!_filePrecaricato.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) iniziale = FormatoFirmaScelto.CAdES;
            }
            SelezionaScheda(iniziale);
        }

        private void PosizionaPulsantiSchede(Button[] schede, int y)
        {
            int gap = 6;
            int n = schede.Length;
            int larghezzaSingola = (LARGHEZZA_CONTENUTO - (gap * (n - 1))) / n;
            int resto = (LARGHEZZA_CONTENUTO - (gap * (n - 1))) % n;
            int xCorrente = MARGINE_LATERALE;

            for (int i = 0; i < n; i++)
            {
                int w = larghezzaSingola + (i == n - 1 ? resto : 0);
                schede[i].Location = new Point(xCorrente, y);
                schede[i].Size = new Size(w, 31);
                xCorrente += w + gap;
            }
        }

        private void AggiornaAspettoPulsanteMassivo()
        {
            if (_btnFirmaMassiva == null) return;
            if (_btnFirmaMassiva.Enabled)
            {
                _btnFirmaMassiva.BackColor = Color.FromArgb(245, 184, 24);
                _btnFirmaMassiva.ForeColor = Color.FromArgb(92, 48, 4);
                _btnFirmaMassiva.FlatAppearance.BorderColor = Color.FromArgb(217, 155, 14);
                _btnFirmaMassiva.Cursor = Cursors.Hand;
            }
            else
            {
                _btnFirmaMassiva.BackColor = Color.FromArgb(243, 242, 236);
                _btnFirmaMassiva.ForeColor = Color.FromArgb(160, 156, 145);
                _btnFirmaMassiva.FlatAppearance.BorderColor = Color.FromArgb(218, 215, 205);
                _btnFirmaMassiva.Cursor = Cursors.Default;
            }
        }

        private Button CreaPulsanteScheda(string testo)
        {
            Button b = new Button
            {
                Text = testo,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 1;
            return b;
        }

        private void CostruisciPannelloPades(string icoPath, int yPos, int altezza)
        {
            _grpPades = new GroupBox
            {
                Text = " Sigillo Grafico sul Documento PDF ",
                Location = new Point(MARGINE_LATERALE, yPos),
                Size = new Size(LARGHEZZA_CONTENUTO, altezza),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };

            PictureBox picDm = new PictureBox { Location = new Point(45, 25), Size = new Size(62, 62), BorderStyle = BorderStyle.FixedSingle, Image = CreaAnteprimaDm(62), Cursor = Cursors.Hand };
            picDm.Click += (s, e) => ImpostaScelta(false);
            Label lblDm = new Label { Text = "DataMatrix\n(Default)", TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 8.1f), Location = new Point(22, 90), Size = new Size(108, 29), Cursor = Cursors.Hand };
            lblDm.Click += (s, e) => ImpostaScelta(false);

            _pnlSwitch = new Panel { Location = new Point(188, 39), Size = new Size(80, 34), Cursor = Cursors.Hand };
            _pnlSwitch.Paint += DisegnaSwitch;
            _pnlSwitch.Click += (s, e) => ImpostaScelta(!_usaCeralacca);

            PictureBox picCera = new PictureBox { Location = new Point(343, 25), Size = new Size(62, 62), BorderStyle = BorderStyle.FixedSingle, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White, Cursor = Cursors.Hand };
            if (File.Exists(icoPath)) picCera.Image = new Icon(icoPath, 64, 64).ToBitmap();
            picCera.Click += (s, e) => ImpostaScelta(true);
            Label lblCera = new Label { Text = "Ceralacca\n(Logo)", TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 8.1f), Location = new Point(320, 90), Size = new Size(108, 29), Cursor = Cursors.Hand };
            lblCera.Click += (s, e) => ImpostaScelta(true);

            Panel sep = new Panel { Location = new Point(14, 123), Size = new Size(LARGHEZZA_CONTENUTO - 28, 1), BackColor = Color.FromArgb(226, 232, 240) };

            _chkPagineSpecifiche = new CheckBox
            {
                Text = "Sigillo grafico su singola/e pagina/e e/o intervallo/i di pagine (opzionale)",
                Location = new Point(14, 129),
                Size = new Size(LARGHEZZA_CONTENUTO - 28, 22),
                Font = new Font("Segoe UI", 8.7f, FontStyle.Regular),
                ForeColor = Color.FromArgb(30, 41, 59),
                Checked = false
            };
            _chkPagineSpecifiche.CheckedChanged += (s, e) =>
            {
                bool attivo = _chkPagineSpecifiche.Checked;
                _txtIntervalloPagine.Enabled = attivo;
                if (_formato == FormatoFirmaScelto.PAdES && _btnFirmaMassiva != null)
                    _btnFirmaMassiva.Enabled = !attivo;
                if (attivo)
                    _txtIntervalloPagine.Focus();
            };

            _txtIntervalloPagine = new TextBox
            {
                Location = new Point(14, 154),
                Size = new Size(LARGHEZZA_CONTENUTO - 28, 23),
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                Enabled = false
            };
            ImpostaPlaceholder(_txtIntervalloPagine, PLACEHOLDER_PAGINE);

            _grpPades.Controls.AddRange(new Control[] { picDm, lblDm, _pnlSwitch, picCera, lblCera, sep, _chkPagineSpecifiche, _txtIntervalloPagine });
            this.Controls.Add(_grpPades);
        }

        private void PopolaPuntiElenco(GroupBox grp, string[] punti)
        {
            Font fontPunti = new Font("Segoe UI", 8.6f, FontStyle.Regular);
            Color colorePunti = Color.FromArgb(51, 65, 85);
            int larghezzaTesto = LARGHEZZA_CONTENUTO - 28;
            int yCurr = 21;
            int distaccoPuntiPx = 4;

            for (int i = 0; i < punti.Length; i++)
            {
                Size misurato = TextRenderer.MeasureText(
                    punti[i],
                    fontPunti,
                    new Size(larghezzaTesto, 0),
                    TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl);

                Label lbl = new Label
                {
                    Text = punti[i],
                    Location = new Point(14, yCurr),
                    Size = new Size(larghezzaTesto, misurato.Height),
                    Font = fontPunti,
                    ForeColor = colorePunti
                };
                grp.Controls.Add(lbl);
                yCurr += misurato.Height + distaccoPuntiPx;
            }
        }

        private void CostruisciPannelloCades(int yPos, int altezza)
        {
            _grpCades = new GroupBox
            {
                Text = " Busta Crittografica CAdES (.p7m) — Qualsiasi Tipo di File ",
                Location = new Point(MARGINE_LATERALE, yPos),
                Size = new Size(LARGHEZZA_CONTENUTO, altezza),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Visible = false
            };

            PopolaPuntiElenco(_grpCades, new string[]
            {
                "• Imbusta qualsiasi file (.pdf, .docx, .dwg, .zip, immagini, ecc.) in formato .p7m.",
                "• Supporta la firma multipla (co-firma parallela) su file .p7m già firmati, mantenendo nome ed estensione.",
                "• Verifica buste .p7m con firme annidate (\"a matrioska\") ed estrazione automatica del documento originale.",
                "• Supporta anche firma, verifica e relativo report massivo dei documenti, con estrazione massiva di buste CAdES.",
                "• Profilo automatico: CAdES-B-LTV / LTA (con Marca Temporale TSA opzionale e dati di convalida LTV) oppure CAdES-B-B se offline."
            });

            this.Controls.Add(_grpCades);
        }

        private void CostruisciPannelloXades(int yPos, int altezza)
        {
            _grpXades = new GroupBox
            {
                Text = " Firma Digitale XAdES-B-LTV / LTA (.xml) ",
                Location = new Point(MARGINE_LATERALE, yPos),
                Size = new Size(LARGHEZZA_CONTENUTO, altezza),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Visible = false
            };

            PopolaPuntiElenco(_grpXades, new string[]
            {
                "• Ideale per Fatture Elettroniche, atti amministrativi e flussi documentali strutturati.",
                "• Appone una firma digitale XML-DSig / XAdES Enveloped integrata nel documento .xml.",
                "• Supporta anche la firma multipla (co-firma parallela) su file .xml già firmati, mantenendo nome ed estensione.",
                "• Supporta anche firma, verifica e relativo report massivo dei documenti.",
                "• Profilo automatico: XAdES-B-LTV / LTA (con Marca Temporale TSA opzionale e dati di convalida LTV) oppure XAdES-B-B se offline."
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
                _lblInfo.Text = "Ogni firma grafica viene apposta e posizionata automaticamente su tutte le pagine dei documenti PDF e PDF/A. Oltre le 3 firme sullo stesso file, impostare margini di almeno 2,5 cm per evitare sovrapposizioni col testo del documento. Supporta anche firma, verifica e relativo report massivo dei documenti.";
                _btnFirma.Text = "Firma Documento PDF (PAdES-B-LTV / LTA)";
                _btnFirmaMassiva.Text = "Firma Massiva Documenti PDF (PAdES-B-LTV / LTA)";
                _btnFirmaMassiva.Enabled = !_chkPagineSpecifiche.Checked;
                _btnVer.Text = "Verifica Firma PDF (PAdES) e Genera Report";
                AggiornaLabelFile("Scegli il sigillo grafico e clicca su 'Firma Documento PDF'.");
            }
            else if (fmt == FormatoFirmaScelto.CAdES)
            {
                _lblInfo.Text = "Il formato CAdES (CMS Advanced Electronic Signatures) crea una busta crittografica .p7m conforme al Regolamento eIDAS e al CAD italiano, idonea a firmare legalmente qualsiasi tipologia di file digitale (inclusi PDF, DWG/DXF, archivi e file già firmati).";
                _btnFirma.Text = "Firma Documento (CAdES-B-LTV / LTA)";
                _btnFirmaMassiva.Text = "Firma Massiva Documenti (CAdES-B-LTV / LTA)";
                _btnFirmaMassiva.Enabled = true;
                _btnVer.Text = "Verifica Busta CAdES (.p7m) e Genera Report";
                AggiornaLabelFile("Clicca su 'Firma Documento (CAdES-B-LTV / LTA)' per selezionare il file da firmare.");
            }
            else
            {
                _lblInfo.Text = "Il formato XAdES (XML Advanced Electronic Signatures) inserisce la firma digitale direttamente nel documento XML (anche già firmato), mantenendone la leggibilità strutturale, secondo le specifiche ETSI EN 319 132 e AgID.";
                _btnFirma.Text = "Firma Documento XML (XAdES-B-LTV / LTA)";
                _btnFirmaMassiva.Text = "Firma Massiva Documenti XML (XAdES-B-LTV / LTA)";
                _btnFirmaMassiva.Enabled = true;
                _btnVer.Text = "Verifica Firma XML (XAdES) e Genera Report";
                AggiornaLabelFile("Clicca su 'Firma Documento XML' per selezionare il file .xml da firmare.");
            }
            AggiornaAspettoPulsanteMassivo();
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

        private void ImpostaPlaceholder(TextBox tb, string placeholder)
        {
            tb.ForeColor = Color.Gray;
            tb.Text = placeholder;
            tb.GotFocus += (s, e) =>
            {
                if (tb.Text == placeholder && tb.ForeColor == Color.Gray)
                {
                    tb.Text = "";
                    tb.ForeColor = Color.Black;
                }
            };
            tb.LostFocus += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(tb.Text))
                {
                    tb.ForeColor = Color.Gray;
                    tb.Text = placeholder;
                }
            };
        }

        private void MostraAlertPagine(string messaggio)
        {
            using (Form dlg = new Form())
            {
                dlg.Text = "eIDASign - Attenzione Intervallo Pagine";
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.BackColor = Color.White;
                dlg.Font = new Font("Segoe UI", 9.2f);
                if (this.Icon != null) dlg.Icon = this.Icon;

                Panel pnlIcona = new Panel
                {
                    Location = new Point(16, 18),
                    Size = new Size(44, 44),
                    BackColor = Color.Transparent
                };
                pnlIcona.Paint += (s, e) =>
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    using (SolidBrush brGiallo = new SolidBrush(Color.FromArgb(250, 204, 21)))
                    using (Pen penBordo = new Pen(Color.FromArgb(202, 138, 4), 1.8f))
                    {
                        e.Graphics.FillEllipse(brGiallo, 2, 2, 38, 38);
                        e.Graphics.DrawEllipse(penBordo, 2, 2, 38, 38);
                    }
                    using (SolidBrush brNero = new SolidBrush(Color.FromArgb(24, 24, 27)))
                    {
                        e.Graphics.FillRectangle(brNero, 19.2f, 10f, 3.6f, 14.5f);
                        e.Graphics.FillEllipse(brNero, 19.0f, 27.5f, 4.0f, 4.0f);
                    }
                };

                Label lblMsg = new Label
                {
                    Text = messaggio,
                    Location = new Point(70, 16),
                    Size = new Size(340, 64),
                    ForeColor = Color.FromArgb(30, 41, 59),
                    Font = new Font("Segoe UI", 9.1f)
                };

                Button btnOk = new Button
                {
                    Text = "OK",
                    Location = new Point(315, 88),
                    Size = new Size(95, 30),
                    BackColor = Color.FromArgb(2, 132, 199),
                    ForeColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                btnOk.FlatAppearance.BorderSize = 0;
                btnOk.Click += (s, e) => dlg.Close();
                dlg.AcceptButton = btnOk;

                dlg.Controls.AddRange(new Control[] { pnlIcona, lblMsg, btnOk });
                dlg.ClientSize = new Size(428, 130);
                dlg.ShowDialog(this);
            }
        }

        private void BtnFirma_Click(object sender, EventArgs e)
        {
            if (!_tsaHelper.ValidaEImposta()) return;

            List<int> pagineSelezionate = null;
            string testoIntervallo = "";
            if (_formato == FormatoFirmaScelto.PAdES && _chkPagineSpecifiche.Checked)
            {
                testoIntervallo = (_txtIntervalloPagine.ForeColor == Color.Gray) ? "" : _txtIntervalloPagine.Text.Trim();
                string errSintassi;
                if (!Program.ProvaAnalizzaIntervalloPagine(testoIntervallo, out pagineSelezionate, out errSintassi))
                {
                    MostraAlertPagine(errSintassi);
                    _txtIntervalloPagine.Focus();
                    return;
                }
            }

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

            if (_formato == FormatoFirmaScelto.PAdES && pagineSelezionate != null && pagineSelezionate.Count > 0)
            {
                try
                {
                    int totalePagine = Program.ContaPaginePdf(target);
                    int maxPaginaRichiesta = pagineSelezionate.Max();
                    if (maxPaginaRichiesta > totalePagine)
                    {
                        MostraAlertPagine(
                            "L'intervallo di pagine indicato (" + testoIntervallo + ") supera il numero totale di pagine del documento selezionato (" + totalePagine + " pagine). Correggi l'intervallo e riprova.");
                        _txtIntervalloPagine.Focus();
                        return;
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Impossibile leggere il numero di pagine del PDF selezionato:\n\n" + ex.Message,
                        "eIDASign - Errore Lettura PDF", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }
            }

            Program.EseguiProcessoFirma(target, _formato, pagineSelezionate);
            _filePrecaricato = null;
            SelezionaScheda(_formato);
        }

        private void BtnFirmaMassiva_Click(object sender, EventArgs e)
        {
            if (!_tsaHelper.ValidaEImposta()) return;

            string title = _formato == FormatoFirmaScelto.PAdES
                ? "Seleziona i documenti PDF da firmare massivamente in PAdES"
                : (_formato == FormatoFirmaScelto.CAdES
                    ? "Seleziona i file da firmare massivamente in CAdES (.p7m)"
                    : "Seleziona i documenti XML da firmare massivamente in XAdES");

            string filter = _formato == FormatoFirmaScelto.PAdES
                ? "Documenti PDF (*.pdf)|*.pdf"
                : (_formato == FormatoFirmaScelto.CAdES
                    ? "Tutti i file (*.*)|*.*|Documenti PDF (*.pdf)|*.pdf|Buste CAdES (*.p7m)|*.p7m"
                    : "Documenti XML (*.xml)|*.xml|Tutti i file (*.*)|*.*");

            string labelFormato = _formato == FormatoFirmaScelto.PAdES
                ? "PAdES (.pdf)"
                : (_formato == FormatoFirmaScelto.CAdES ? "CAdES (.p7m)" : "XAdES (.xml)");

            using (OpenFileDialog ofd = new OpenFileDialog { Title = title, Filter = filter, Multiselect = true })
            {
                if (ofd.ShowDialog() != DialogResult.OK || ofd.FileNames.Length == 0) return;

                string[] files = ofd.FileNames;

                using (BatchDestinationDialog destDlg = new BatchDestinationDialog(files.Length, labelFormato))
                {
                    if (destDlg.ShowDialog(this) != DialogResult.OK) return;

                    X509Certificate2 cert = CertHelper.SelezionaCertificato();
                    if (cert == null) return;

                    bool usaCartellaDiversa = destDlg.UsaCartellaDiversa;
                    string cartellaDest = destDlg.CartellaDestinazione;
                    FormatoFirmaScelto fmtCorrente = _formato;

                    using (BatchProgressForm batchForm = new BatchProgressForm(
                        "eIDASign - Firma Massiva " + labelFormato,
                        files,
                        (fileInput, idx, tot) => Program.EseguiFirmaSingolaBatch(fileInput, fmtCorrente, cert, usaCartellaDiversa, cartellaDest)))
                    {
                        batchForm.ShowDialog(this);
                    }
                }
            }
        }
    }
}
