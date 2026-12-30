using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace eIDASign
{
    public class EutlUpdateForm : Form
    {
        private Label _lblCacheInfo;
        private Label _lblStato;
        private ProgressBar _progressBar;
        private Label _lblContatore;
        private TextBox _txtLog;
        private Button _btnAvvia;
        private Button _btnChiudi;
        private bool _inCorso = false;

        public EutlUpdateForm()
        {
            this.Text = "eIDASign - Aggiornamento Lista CA Europea (EUTL)";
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

            EutlCacheData esistente = EutlManager.CaricaCache(true);
            string testoCache = esistente != null
                ? string.Format("Cache locale attuale: aggiornata il {0} ({1} Paesi, {2} servizi CA/TSA censiti).",
                    esistente.LastUpdatedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm"),
                    esistente.CountriesCount,
                    esistente.Services.Count)
                : "Cache locale attuale: nessuna lista EUTL ancora scaricata (attivo fallback crittografico interno).";

            _lblCacheInfo = new Label
            {
                Location = new Point(18, 12),
                Size = new Size(540, 20),
                Text = testoCache,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Italic),
                ForeColor = Color.FromArgb(71, 85, 105)
            };
            this.Controls.Add(_lblCacheInfo);

            _lblStato = new Label
            {
                Location = new Point(18, 36),
                Size = new Size(540, 22),
                Text = "Pronto per scaricare la EU List of Trusted Lists (LOTL) e le Trusted List nazionali...",
                Font = new Font("Segoe UI", 9.3f, FontStyle.Bold),
                ForeColor = Color.FromArgb(21, 101, 52)
            };
            this.Controls.Add(_lblStato);

            _progressBar = new ProgressBar
            {
                Location = new Point(18, 64),
                Size = new Size(540, 24),
                Minimum = 0,
                Maximum = 100,
                Value = 0
            };
            this.Controls.Add(_progressBar);

            _lblContatore = new Label
            {
                Location = new Point(18, 94),
                Size = new Size(540, 20),
                Text = "Paesi elaborati: 0 | Servizi CA/TSA estratti: 0 | Avvisi: 0",
                ForeColor = Color.FromArgb(51, 65, 85)
            };
            this.Controls.Add(_lblContatore);

            _txtLog = new TextBox
            {
                Location = new Point(18, 120),
                Size = new Size(540, 185),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(248, 250, 252),
                Font = new Font("Consolas", 8.5f, FontStyle.Regular)
            };
            this.Controls.Add(_txtLog);

            _btnAvvia = new Button
            {
                Location = new Point(253, 316),
                Size = new Size(196, 34),
                Text = "Avvia Aggiornamento EUTL",
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(21, 101, 52),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnAvvia.FlatAppearance.BorderColor = Color.FromArgb(21, 101, 52);
            _btnAvvia.FlatAppearance.BorderSize = 1;
            _btnAvvia.Paint += (s, pe) =>
            {
                if (!_btnAvvia.Enabled)
                {
                    pe.Graphics.Clear(_btnAvvia.BackColor);
                    using (Pen p = new Pen(_btnAvvia.FlatAppearance.BorderColor, 1))
                    {
                        pe.Graphics.DrawRectangle(p, 0, 0, _btnAvvia.Width - 1, _btnAvvia.Height - 1);
                    }
                    TextRenderer.DrawText(
                        pe.Graphics,
                        _btnAvvia.Text,
                        _btnAvvia.Font,
                        new Rectangle(0, 0, _btnAvvia.Width, _btnAvvia.Height),
                        _btnAvvia.ForeColor,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                }
            };
            _btnAvvia.Click += (s, e) => AvviaScaricamento();
            this.Controls.Add(_btnAvvia);

            _btnChiudi = new Button
            {
                Location = new Point(454, 316),
                Size = new Size(104, 34),
                Text = "Chiudi",
                BackColor = Color.FromArgb(254, 242, 242),
                ForeColor = Color.FromArgb(153, 27, 27),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _btnChiudi.FlatAppearance.BorderColor = Color.FromArgb(153, 27, 27);
            _btnChiudi.FlatAppearance.BorderSize = 1;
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

            this.ClientSize = new Size(576, 364);
            this.Shown += (s, e) => AvviaScaricamento();
        }

        private void ImpostaStatoColore(Color col)
        {
            _lblStato.ForeColor = col;
            _btnAvvia.ForeColor = col;
            _btnAvvia.FlatAppearance.BorderColor = col;
            _btnAvvia.Invalidate();
        }

        private void AvviaScaricamento()
        {
            if (_inCorso) return;
            _inCorso = true;
            this.TopMost = true;
            this.BringToFront();
            _btnAvvia.Enabled = false;
            _btnChiudi.Enabled = false;
            _txtLog.Clear();

            Color colBlu = Color.FromArgb(30, 58, 138);
            Color colVerdone = Color.FromArgb(21, 101, 52);
            Color colGranata = Color.FromArgb(153, 27, 27);

            ImpostaStatoColore(colBlu);

            int paesiOk = 0;
            int avvisi = 0;
            List<EutlServiceEntry> tuttiServizi = new List<EutlServiceEntry>();
            List<string> paesiScaricati = new List<string>();

            try
            {
                _lblStato.Text = "Scaricamento indice europeo EU LOTL (Commissione Europea)...";
                _txtLog.AppendText("[INFO] Connessione a " + EutlManager.URL_EU_LOTL + "...\r\n");
                this.BringToFront();
                Application.DoEvents();

                List<KeyValuePair<string, string>> puntatori;
                try
                {
                    puntatori = EutlManager.ScaricaElencoPuntatoriTsl();
                    _txtLog.AppendText("[OK] Indice EU LOTL acquisito: trovate " + puntatori.Count + " Trusted List nazionali.\r\n");
                }
                catch (Exception exLotl)
                {
                    avvisi++;
                    _txtLog.AppendText("[AVVISO] Impossibile scaricare EU LOTL (" + exLotl.Message + "). Procedo con Italia (AgID)...\r\n");
                    puntatori = new List<KeyValuePair<string, string>>
                    {
                        new KeyValuePair<string, string>("IT", EutlManager.URL_TSL_IT)
                    };
                }

                _progressBar.Minimum = 0;
                _progressBar.Maximum = Math.Max(1, puntatori.Count);
                _progressBar.Value = 0;

                for (int i = 0; i < puntatori.Count; i++)
                {
                    string paese = puntatori[i].Key;
                    string url = puntatori[i].Value;
                    string descPaese = (paese == "IT") ? "IT (Italia - AgID)" : paese;

                    _lblStato.Text = string.Format("Scaricamento Trusted List ({0} di {1}): {2}...", i + 1, puntatori.Count, descPaese);
                    this.BringToFront();
                    Application.DoEvents();

                    try
                    {
                        List<EutlServiceEntry> estratti = EutlManager.ScaricaEEstraiServiziTsl(paese, url);
                        tuttiServizi.AddRange(estratti);
                        paesiOk++;
                        string normPaese = (paese ?? "").Trim().ToUpperInvariant();
                        if (!string.IsNullOrEmpty(normPaese) && !paesiScaricati.Contains(normPaese))
                            paesiScaricati.Add(normPaese);

                        _txtLog.AppendText(string.Format("[OK] {0}: estratti {1} certificati/servizi CA-TSA.\r\n", descPaese, estratti.Count));
                    }
                    catch (Exception exTsl)
                    {
                        avvisi++;
                        _txtLog.AppendText(string.Format("[AVVISO] {0} non raggiungibile ({1}).\r\n", descPaese, exTsl.Message));
                    }

                    _progressBar.Value = i + 1;
                    _lblContatore.Text = string.Format("Paesi elaborati: {0}/{1} | Servizi CA/TSA estratti: {2} | Avvisi: {3}",
                        paesiOk, puntatori.Count, tuttiServizi.Count, avvisi);
                    this.BringToFront();
                    Application.DoEvents();
                }

                if (tuttiServizi.Count > 0)
                {
                    EutlCacheData nuovaCache = new EutlCacheData
                    {
                        LastUpdatedUtc = DateTime.UtcNow,
                        CountriesCount = paesiOk,
                        DownloadedCountries = paesiScaricati,
                        Services = tuttiServizi
                    };
                    EutlManager.SalvaCache(nuovaCache);

                    ImpostaStatoColore(colVerdone);
                    _lblStato.Text = "Aggiornamento lista CA europea (EUTL) completato con successo!";
                    _lblCacheInfo.Text = string.Format("Cache locale aggiornata: {0} ({1} Paesi, {2} servizi CA/TSA salvati).",
                        nuovaCache.LastUpdatedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm"),
                        nuovaCache.CountriesCount,
                        nuovaCache.Services.Count);
                    _txtLog.AppendText("\r\n[COMPLETATO] Cache salvata in: " + EutlManager.GetCacheFilePath() + "\r\n");
                }
                else
                {
                    ImpostaStatoColore(colGranata);
                    _lblStato.Text = "Nessun dato scaricato (verifica la connessione Internet).";
                    _txtLog.AppendText("\r\n[ERRORE] Nessun servizio scaricato. Verrà mantenuta l'eventuale cache precedente.\r\n");
                }
            }
            catch (Exception ex)
            {
                ImpostaStatoColore(colGranata);
                _lblStato.Text = "Errore imprevisto durante l'aggiornamento EUTL.";
                _txtLog.AppendText("\r\n[ERRORE] " + ex.Message + "\r\n");
            }
            finally
            {
                this.TopMost = false;
                this.BringToFront();
                _inCorso = false;
                _btnAvvia.Enabled = true;
                _btnChiudi.Enabled = true;
                _btnAvvia.Invalidate();
                _btnChiudi.Invalidate();
            }
        }
    }
}
