using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace eIDASign
{
    public class TsaPanelHelper
    {
        private CheckBox _chkTsa;
        private TextBox _txtUrl, _txtUser, _txtPass;
        private string _cfgPath;

        public GroupBox CreaRiquadroTsa(Point pos)
        {
            _cfgPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tsa_config.txt");
            GroupBox grp = new GroupBox { Text = " Marca Temporale (Opzionale) ", Location = pos, Size = new Size(455, 105), Font = new Font("Segoe UI", 9f, FontStyle.Bold) };

            _chkTsa = new CheckBox { Text = "Apponi Marca Temporale (TSA — RFC 3161)", Location = new Point(14, 20), AutoSize = true, Font = new Font("Segoe UI", 8.8f, FontStyle.Regular) };
            _chkTsa.CheckedChanged += (s, e) => { bool on = _chkTsa.Checked; _txtUrl.Enabled = on; _txtUser.Enabled = on; _txtPass.Enabled = on; };

            _txtUrl = new TextBox { Location = new Point(75, 45), Width = 365, Font = new Font("Segoe UI", 8.5f), Enabled = false };
            _txtUser = new TextBox { Location = new Point(75, 73), Width = 145, Font = new Font("Segoe UI", 8.5f), Enabled = false };
            _txtPass = new TextBox { Location = new Point(315, 73), Width = 125, Font = new Font("Segoe UI", 8.5f), UseSystemPasswordChar = true, Enabled = false };

            grp.Controls.AddRange(new Control[] {
                _chkTsa,
                new Label { Text = "URL TSA:", Location = new Point(14, 48), AutoSize = true, Font = new Font("Segoe UI", 8.5f) }, _txtUrl,
                new Label { Text = "Utente:", Location = new Point(14, 76), AutoSize = true, Font = new Font("Segoe UI", 8.5f) }, _txtUser,
                new Label { Text = "Password/PIN:", Location = new Point(230, 76), AutoSize = true, Font = new Font("Segoe UI", 8.5f) }, _txtPass
            });

            if (File.Exists(_cfgPath))
            {
                string[] l = File.ReadAllLines(_cfgPath);
                if (l.Length > 0) _txtUrl.Text = l.First();
                if (l.Length > 1) _txtUser.Text = l.Skip(1).First();
            }
            return grp;
        }

        public bool ValidaEImposta()
        {
            if (!_chkTsa.Checked)
            {
                Program.TSA_URL = null; Program.TSA_USER = null; Program.TSA_PASS = null;
                return true;
            }
            if (string.IsNullOrWhiteSpace(_txtUrl.Text))
            {
                MessageBox.Show("Inserisci l'URL del server TSA oppure deseleziona la Marca Temporale.", "eIDASign", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            Program.TSA_URL = _txtUrl.Text.Trim();
            Program.TSA_USER = _txtUser.Text.Trim();
            Program.TSA_PASS = _txtPass.Text;
            try { File.WriteAllLines(_cfgPath, new string[] { Program.TSA_URL, Program.TSA_USER }); } catch { }
            return true;
        }
    }
}
