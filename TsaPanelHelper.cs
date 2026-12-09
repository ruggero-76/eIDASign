using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace eIDASign
{
    public class TsaPanelHelper
    {
        private CheckBox _chkTsa;
        private ComboBox _cmbUrl;
        private TextBox _txtUser, _txtPass;
        private string _cfgPath;

        private static string RisolviPercorsoConfigTsa()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string localCfg = Path.Combine(baseDir, "tsa_config.txt");
            try
            {
                string testFile = Path.Combine(baseDir, ".write_test_" + Guid.NewGuid().ToString("N") + ".tmp");
                File.WriteAllText(testFile, "ok");
                File.Delete(testFile);
                return localCfg;
            }
            catch
            {
                string appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "eIDASign");
                try
                {
                    if (!Directory.Exists(appDataDir)) Directory.CreateDirectory(appDataDir);
                    string appDataCfg = Path.Combine(appDataDir, "tsa_config.txt");
                    if (!File.Exists(appDataCfg) && File.Exists(localCfg))
                        File.Copy(localCfg, appDataCfg, true);
                    return appDataCfg;
                }
                catch { return localCfg; }
            }
        }

        public GroupBox CreaRiquadroTsa(Point pos)
        {
            _cfgPath = RisolviPercorsoConfigTsa();
            GroupBox grp = new GroupBox { Text = " Marca Temporale (Opzionale) ", Location = pos, Size = new Size(455, 105), Font = new Font("Segoe UI", 9f, FontStyle.Bold) };

            _chkTsa = new CheckBox { Text = "Apponi Marca Temporale (TSA — RFC 3161)", Location = new Point(14, 20), AutoSize = true, Font = new Font("Segoe UI", 8.8f, FontStyle.Regular) };
            _chkTsa.CheckedChanged += (s, e) => { bool on = _chkTsa.Checked; _cmbUrl.Enabled = on; _txtUser.Enabled = on; _txtPass.Enabled = on; };

            _cmbUrl = new ComboBox
            {
                Location = new Point(75, 44),
                Width = 365,
                Font = new Font("Segoe UI", 8.5f),
                DropDownStyle = ComboBoxStyle.DropDown,
                MaxDropDownItems = 3,
                IntegralHeight = false,
                DropDownHeight = 62,
                Enabled = false
            };
            _txtUser = new TextBox { Location = new Point(75, 73), Width = 145, Font = new Font("Segoe UI", 8.5f), Enabled = false };
            _txtPass = new TextBox { Location = new Point(315, 73), Width = 125, Font = new Font("Segoe UI", 8.5f), UseSystemPasswordChar = true, Enabled = false };

            grp.Controls.AddRange(new Control[] {
                _chkTsa,
                new Label { Text = "URL TSA:", Location = new Point(14, 48), AutoSize = true, Font = new Font("Segoe UI", 8.5f) }, _cmbUrl,
                new Label { Text = "Utente:", Location = new Point(14, 76), AutoSize = true, Font = new Font("Segoe UI", 8.5f) }, _txtUser,
                new Label { Text = "Password/PIN:", Location = new Point(230, 76), AutoSize = true, Font = new Font("Segoe UI", 8.5f) }, _txtPass
            });

            CaricaConfigurazione();
            return grp;
        }
        private void CaricaConfigurazione()
        {
            if (!File.Exists(_cfgPath)) return;
            try
            {
                List<string> urls = new List<string>();
                string savedUser = "";
                foreach (string rawLine in File.ReadAllLines(_cfgPath))
                {
                    string line = rawLine.Trim();
                    if (string.IsNullOrEmpty(line)) continue;
                    if (line.StartsWith("USER=", StringComparison.OrdinalIgnoreCase))
                    {
                        savedUser = line.Substring(5).Trim();
                    }
                    else if (line.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || line.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!urls.Any(u => u.Equals(line, StringComparison.OrdinalIgnoreCase)))
                            urls.Add(line);
                    }
                    else if (string.IsNullOrEmpty(savedUser))
                    {
                        savedUser = line;
                    }
                }

                foreach (string u in urls.Take(3))
                    _cmbUrl.Items.Add(u);

                if (_cmbUrl.Items.Count > 0)
                    _cmbUrl.SelectedIndex = 0;

                if (!string.IsNullOrEmpty(savedUser))
                    _txtUser.Text = savedUser;
            }
            catch { }
        }

        public bool ValidaEImposta()
        {
            if (!_chkTsa.Checked)
            {
                Program.TSA_URL = null; Program.TSA_USER = null; Program.TSA_PASS = null;
                return true;
            }
            if (string.IsNullOrWhiteSpace(_cmbUrl.Text))
            {
                MessageBox.Show("Inserisci l'URL del server TSA oppure deseleziona la Marca Temporale.", "eIDASign", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            Program.TSA_URL = _cmbUrl.Text.Trim();
            Program.TSA_USER = _txtUser.Text.Trim();
            Program.TSA_PASS = _txtPass.Text;

            List<string> aggiornati = new List<string> { Program.TSA_URL };
            foreach (object item in _cmbUrl.Items)
            {
                string s = item != null ? item.ToString().Trim() : "";
                if (!string.IsNullOrEmpty(s) && !aggiornati.Any(u => u.Equals(s, StringComparison.OrdinalIgnoreCase)))
                    aggiornati.Add(s);
            }
            aggiornati = aggiornati.Take(3).ToList();

            _cmbUrl.Items.Clear();
            foreach (string u in aggiornati)
                _cmbUrl.Items.Add(u);
            _cmbUrl.SelectedIndex = 0;

            try
            {
                List<string> righeSalvate = new List<string>(aggiornati);
                if (!string.IsNullOrEmpty(Program.TSA_USER))
                    righeSalvate.Add("USER=" + Program.TSA_USER);
                File.WriteAllLines(_cfgPath, righeSalvate.ToArray());
            }
            catch { }

            return true;
        }
    }
}
