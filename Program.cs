/*
 * eIDASign - Software Open Source di Firma Digitale PAdES / CAdES / XAdES e Verifica eIDAS
 * Progettato e sviluppato da Ruggero Del Vecchio con la collaborazione di Google Gemini
 * Copyright (C) 2026 Ruggero Del Vecchio
 * Rilasciato sotto licenza GNU General Public License v3.0 (GPLv3)
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Windows.Forms;
using iText.Kernel.Pdf;

namespace eIDASign
{
    class Program
    {
        public static bool USA_DATAMATRIX = true;
        public static string TSA_URL = null;
        public static string TSA_USER = null;
        public static string TSA_PASS = null;

        public static string NomeEVersioneApp
        {
            get
            {
                try
                {
                    Version v = Assembly.GetExecutingAssembly().GetName().Version;
                    if (v != null && (v.Major > 0 || v.Minor > 0))
                        return "eIDASign " + v.Major + "." + v.Minor;
                }
                catch { }
                return "eIDASign 1.3";
            }
        }

        private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hInstance, int threadId);

        [DllImport("user32.dll")]
        private static extern bool UnhookWindowsHookEx(IntPtr idHook);

        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr idHook, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint);

        [DllImport("kernel32.dll")]
        private static extern int GetCurrentThreadId();

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        private const int WH_CBT = 5;
        private const int HCBT_ACTIVATE = 5;

        private static DialogResult MostraMessageBoxCentrata(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            IntPtr hHook = IntPtr.Zero;
            IntPtr hOwner = IntPtr.Zero;

            if (Form.ActiveForm != null)
                hOwner = Form.ActiveForm.Handle;
            else if (Application.OpenForms.Count > 0)
                hOwner = Application.OpenForms[0].Handle;

            HookProc callback = delegate(int nCode, IntPtr wParam, IntPtr lParam)
            {
                if (nCode == HCBT_ACTIVATE && hOwner != IntPtr.Zero)
                {
                    RECT rOwner, rDlg;
                    if (GetWindowRect(hOwner, out rOwner) && GetWindowRect(wParam, out rDlg))
                    {
                        int dlgW = rDlg.Right - rDlg.Left;
                        int dlgH = rDlg.Bottom - rDlg.Top;
                        int x = rOwner.Left + ((rOwner.Right - rOwner.Left) - dlgW) / 2;
                        int y = rOwner.Top + ((rOwner.Bottom - rOwner.Top) - dlgH) / 2;
                        MoveWindow(wParam, x, y, dlgW, dlgH, false);
                    }
                    UnhookWindowsHookEx(hHook);
                    hHook = IntPtr.Zero;
                }
                return CallNextHookEx(hHook, nCode, wParam, lParam);
            };

            hHook = SetWindowsHookEx(WH_CBT, callback, IntPtr.Zero, GetCurrentThreadId());
            try
            {
                return MessageBox.Show(text, caption, buttons, icon);
            }
            finally
            {
                if (hHook != IntPtr.Zero)
                    UnhookWindowsHookEx(hHook);
            }
        }

        [STAThread]
        static void Main(string[] args)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;

            string fileIniziale = (args != null && args.Length > 0 && File.Exists(args.First())) ? args.First() : null;
            Application.Run(new MainForm(fileIniziale));
        }

        public static int ContaPaginePdf(string pdfPath)
        {
            using (PdfReader reader = new PdfReader(pdfPath))
            using (PdfDocument doc = new PdfDocument(reader))
            {
                return doc.GetNumberOfPages();
            }
        }

        public static bool ProvaAnalizzaIntervalloPagine(string inputTesto, out List<int> pagine, out string erroreSintassi)
        {
            pagine = new List<int>();
            erroreSintassi = "";

            if (string.IsNullOrWhiteSpace(inputTesto))
            {
                erroreSintassi = "Inserisci almeno una pagina o un intervallo di pagine (es. 3, 5-8, 10, 12-16, 19).";
                return false;
            }

            SortedSet<int> setPagine = new SortedSet<int>();
            string[] parti = inputTesto.Split(new char[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            if (parti.Length == 0)
            {
                erroreSintassi = "Inserisci almeno una pagina o un intervallo valido (es. 3, 5-8, 10).";
                return false;
            }

            foreach (string rawPart in parti)
            {
                string part = rawPart.Trim();
                if (part.Contains("-"))
                {
                    string[] estremi = part.Split('-');
                    if (estremi.Length != 2)
                    {
                        erroreSintassi = "Intervallo non valido: '" + part + "'. Usa il formato inizio-fine (es. 5-8).";
                        return false;
                    }
                    int inizio, fine;
                    if (!int.TryParse(estremi[0].Trim(), out inizio) || !int.TryParse(estremi[1].Trim(), out fine) || inizio < 1 || fine < inizio)
                    {
                        erroreSintassi = "Intervallo di pagine non valido: '" + part + "'. Verifica che i numeri siano positivi e ordinati (es. 5-8).";
                        return false;
                    }
                    for (int p = inizio; p <= fine; p++)
                        setPagine.Add(p);
                }
                else
                {
                    int paginaSingola;
                    if (!int.TryParse(part, out paginaSingola) || paginaSingola < 1)
                    {
                        erroreSintassi = "Numero di pagina non valido: '" + part + "'. Inserisci numeri interi positivi.";
                        return false;
                    }
                    setPagine.Add(paginaSingola);
                }
            }

            pagine.AddRange(setPagine);
            return true;
        }

        public static void EseguiProcessoFirma(string inputFile, FormatoFirmaScelto formato, List<int> pagineSelezionate = null)
        {
            try
            {
                X509Certificate2 cert = CertHelper.SelezionaCertificato();
                if (cert == null) return;

                string nomeFirmatario, enteCertificatore, dataOraStr, statoProfilo, outputFile;
                EseguiFirmaInterna(inputFile, formato, cert, false, null, pagineSelezionate,
                    out nomeFirmatario, out enteCertificatore, out dataOraStr, out statoProfilo, out outputFile);

                MostraMessageBoxCentrata(
                    "Documento firmato con successo!\n\n" +
                    "Firmatario: " + nomeFirmatario + "\n" +
                    "Ente: " + enteCertificatore + "\n" +
                    "Data e ora: " + dataOraStr + "\n" +
                    statoProfilo + "\n\n" +
                    "File salvato in:\n" + outputFile,
                    "eIDASign - Firma completata",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
            }
            catch (Exception ex)
            {
                string dettaglioInterno = ex.InnerException != null ? "\n\nCausa reale: " + ex.InnerException.Message : "";
                MostraMessageBoxCentrata(
                    "Si è verificato un errore durante la firma:\n\n" + ex.Message + dettaglioInterno + "\n\nDettagli:\n" + ex.StackTrace,
                    "eIDASign - Errore",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }

        public static string EseguiFirmaSingolaBatch(
            string inputFile,
            FormatoFirmaScelto formato,
            X509Certificate2 cert,
            bool usaCartellaDiversa,
            string cartellaDestinazione)
        {
            string nomeFirmatario, enteCertificatore, dataOraStr, statoProfilo, outputFile;
            EseguiFirmaInterna(inputFile, formato, cert, usaCartellaDiversa, cartellaDestinazione, null,
                out nomeFirmatario, out enteCertificatore, out dataOraStr, out statoProfilo, out outputFile);

            return Path.GetFileName(outputFile);
        }

        private static void EseguiFirmaInterna(
            string inputFile,
            FormatoFirmaScelto formato,
            X509Certificate2 cert,
            bool usaCartellaDiversa,
            string cartellaDestinazione,
            List<int> pagineSelezionate,
            out string nomeFirmatario,
            out string enteCertificatore,
            out string dataOraStr,
            out string statoProfilo,
            out string outputFile)
        {
            nomeFirmatario = CertHelper.EstraiNomeFirmatario(cert);
            enteCertificatore = CertHelper.EstraiEnteCertificatore(cert);
            string serialeCert = cert.SerialNumber;
            string sha256PreFirma = CertHelper.CalcolaSha256(inputFile);
            string idFirma = Guid.NewGuid().ToString("N").Substring(0, 16).ToUpper();
            DateTime adesso = DateTime.Now;
            dataOraStr = adesso.ToString("dd.MM.yyyy HH:mm:ss");

            string dir = (usaCartellaDiversa && !string.IsNullOrWhiteSpace(cartellaDestinazione))
                ? cartellaDestinazione
                : Path.GetDirectoryName(inputFile);

            if (!Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            string nomeSenzaEst = Path.GetFileNameWithoutExtension(inputFile);
            bool conTsa = !string.IsNullOrWhiteSpace(TSA_URL);

            if (formato == FormatoFirmaScelto.PAdES)
            {
                outputFile = (!usaCartellaDiversa && nomeSenzaEst.EndsWith("_signed", StringComparison.OrdinalIgnoreCase))
                    ? inputFile
                    : Path.Combine(dir, nomeSenzaEst + "_signed.pdf");

                string tempSignedPdf = Path.Combine(dir, "_tmp_pades_" + Guid.NewGuid().ToString("N") + ".pdf");
                string tempLtvPdf = Path.Combine(dir, "_tmp_ltv_" + Guid.NewGuid().ToString("N") + ".pdf");

                try
                {
                    PdfSignerEngine.FirmaPAdES(
                        inputFile, tempSignedPdf, cert,
                        nomeFirmatario, enteCertificatore, serialeCert,
                        dataOraStr, idFirma, sha256PreFirma, adesso,
                        TSA_URL, TSA_USER, TSA_PASS, pagineSelezionate
                    );

                    bool ltvOk = PdfSignerEngine.ApplicaLTV(tempSignedPdf, tempLtvPdf);
                    string fileFinalePronto = ltvOk ? tempLtvPdf : tempSignedPdf;

                    if (File.Exists(outputFile)) File.Delete(outputFile);
                    File.Move(fileFinalePronto, outputFile);

                    statoProfilo = ltvOk
                        ? (conTsa ? "Profilo: PAdES-B-LTA (Marca Temporale TSA + validazione a lungo termine OCSP/CRL)" : "Profilo: PAdES-B-LTV (validazione a lungo termine incorporata via OCSP/CRL)")
                        : (conTsa ? "Profilo: PAdES-B-T (Marca Temporale TSA incorporata)" : "Profilo: PAdES-B-B (offline o OCSP non raggiungibile)");
                }
                finally
                {
                    if (File.Exists(tempSignedPdf)) try { File.Delete(tempSignedPdf); } catch { }
                    if (File.Exists(tempLtvPdf)) try { File.Delete(tempLtvPdf); } catch { }
                }
            }
            else if (formato == FormatoFirmaScelto.CAdES)
            {
                outputFile = inputFile.EndsWith(".p7m", StringComparison.OrdinalIgnoreCase)
                    ? Path.Combine(dir, Path.GetFileName(inputFile))
                    : Path.Combine(dir, Path.GetFileName(inputFile) + ".p7m");

                string tempP7m = Path.Combine(dir, "_tmp_cades_" + Guid.NewGuid().ToString("N") + ".p7m");
                try
                {
                    bool ltvOk, tsaOk;
                    CadesSignerEngine.FirmaCAdES(inputFile, tempP7m, cert, adesso, out ltvOk, out tsaOk, TSA_URL, TSA_USER, TSA_PASS);

                    if (File.Exists(outputFile)) File.Delete(outputFile);
                    File.Move(tempP7m, outputFile);

                    statoProfilo = (tsaOk && ltvOk) ? "Profilo: CAdES-B-LTA (Marca Temporale TSA + validazione a lungo termine OCSP/CRL)"
                        : (ltvOk ? "Profilo: CAdES-B-LTV (validazione a lungo termine incorporata via OCSP/CRL)"
                        : (tsaOk ? "Profilo: CAdES-B-T (Marca Temporale TSA incorporata)" : "Profilo: CAdES-B-B (offline o OCSP non raggiungibile)"));
                }
                finally
                {
                    if (File.Exists(tempP7m)) try { File.Delete(tempP7m); } catch { }
                }
            }
            else
            {
                outputFile = (!usaCartellaDiversa && nomeSenzaEst.EndsWith("_signed", StringComparison.OrdinalIgnoreCase))
                    ? inputFile
                    : Path.Combine(dir, nomeSenzaEst + "_signed.xml");

                string tempXml = Path.Combine(dir, "_tmp_xades_" + Guid.NewGuid().ToString("N") + ".xml");
                try
                {
                    bool ltvOk, tsaOk;
                    XadesSignerEngine.FirmaXAdES(inputFile, tempXml, cert, adesso, out ltvOk, out tsaOk, TSA_URL, TSA_USER, TSA_PASS);

                    if (File.Exists(outputFile)) File.Delete(outputFile);
                    File.Move(tempXml, outputFile);

                    statoProfilo = (tsaOk && ltvOk) ? "Profilo: XAdES-B-LTA (Marca Temporale TSA + validazione a lungo termine OCSP/CRL)"
                        : (ltvOk ? "Profilo: XAdES-B-LTV (validazione a lungo termine incorporata via OCSP/CRL)"
                        : (tsaOk ? "Profilo: XAdES-B-T (Marca Temporale TSA incorporata)" : "Profilo: XAdES-B-B (offline o OCSP non raggiungibile)"));
                }
                finally
                {
                    if (File.Exists(tempXml)) try { File.Delete(tempXml); } catch { }
                }
            }
        }
    }
}
