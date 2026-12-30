using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;
using System.Windows.Forms;
using iText.Kernel.Pdf;
using iText.Signatures;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.X509;
using BcX509 = Org.BouncyCastle.X509;

namespace eIDASign
{
    public class InfoFirmaVerificata
    {
        public string NomeCampo, Firmatario, Ente, Seriale, CatenaCa, UrlCa, EsitoStr, LivelloStr, StatoFirmaStr, StatoVerificaStr;
        public string MarcaTemporaleStr = "Non presente", EnteTsa = "", CertificatoTsa = "", StatoTsa = "", CatenaCaTsa = "", UrlCaTsa = "", ProfiloSigla = "CAdES / XAdES";
        public bool HaMarcaTemporale = false;
        public string EutlVerificaStr = "Verifica crittografica interna (Lista EUTL non ancora scaricata in locale)";
        public string EutlColore = "BASE";
        public bool EutlRevocato = false;
        public bool EutlNonCensita = false;
        public string EutlNomeLista = "TL-IT (AgID)";
        public string CodicePaeseCa = "IT";
        public string EutlTsaVerificaStr = "";
        public string EutlTsaColore = "BASE";
    }

    internal static class NativeMessageBoxCentering
    {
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

        public static DialogResult ShowCentered(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            IntPtr hHook = IntPtr.Zero;
            IntPtr hOwner = IntPtr.Zero;

            if (owner != null)
                hOwner = owner.Handle;
            else if (Form.ActiveForm != null)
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
                return owner != null
                    ? MessageBox.Show(owner, text, caption, buttons, icon)
                    : MessageBox.Show(text, caption, buttons, icon);
            }
            finally
            {
                if (hHook != IntPtr.Zero)
                    UnhookWindowsHookEx(hHook);
            }
        }
    }

    public static class VerificaEngine
    {
        public static bool MostraConfermaAperturaReport(IWin32Window owner, string repPath)
        {
            string msg = "Report PDF salvato in:\n" + repPath + "\n\nVuoi aprire subito il Report PDF?";
            return NativeMessageBoxCentering.ShowCentered(owner, msg, "eIDASign", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes;
        }

        public static void AvviaVerificaConCalendario(FormatoFirmaScelto? formatoFiltro = null)
        {
            DateTime dataRif = DateTime.Now;
            using (Form dlg = new Form { Text = "eIDASign - Data di Verifica", Size = new Size(360, 175), StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, BackColor = Color.White, Font = new Font("Segoe UI", 9.5f) })
            {
                DateTimePicker dtp = new DateTimePicker { Location = new Point(20, 46), Width = 305, Format = DateTimePickerFormat.Custom, CustomFormat = "dd/MM/yyyy HH:mm:ss", Value = DateTime.Now };
                Button btnOk = new Button { Text = "Avvia Verifica", DialogResult = DialogResult.OK, Location = new Point(115, 90), Size = new Size(100, 32), BackColor = Color.FromArgb(2, 132, 199), ForeColor = Color.White, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
                Button btnAnn = new Button { Text = "Annulla", DialogResult = DialogResult.Cancel, Location = new Point(225, 90), Size = new Size(100, 32), FlatStyle = FlatStyle.Flat };
                dlg.Controls.AddRange(new Control[] { new Label { Text = "Seleziona la data di riferimento per la verifica:", Location = new Point(20, 18), AutoSize = true }, dtp, btnOk, btnAnn });
                dlg.AcceptButton = btnOk; dlg.CancelButton = btnAnn;
                if (dlg.ShowDialog() != DialogResult.OK) return;
                dataRif = dtp.Value;
            }

            string[] filesSelezionati;
            string dlgTitle = "Seleziona uno o più file firmati da verificare (PDF, P7M o XML)";
            string dlgFilter = "Documenti Firmati (*.pdf;*.p7m;*.xml)|*.pdf;*.p7m;*.xml|PDF PAdES (*.pdf)|*.pdf|Buste CAdES (*.p7m)|*.p7m|Firme XAdES (*.xml)|*.xml";
            if (formatoFiltro == FormatoFirmaScelto.PAdES)
            {
                dlgTitle = "Seleziona uno o più documenti PDF firmati da verificare";
                dlgFilter = "Documenti PDF firmati (*.pdf)|*.pdf";
            }
            else if (formatoFiltro == FormatoFirmaScelto.CAdES)
            {
                dlgTitle = "Seleziona una o più buste CAdES (.p7m) da verificare";
                dlgFilter = "Buste crittografiche CAdES (*.p7m)|*.p7m";
            }
            else if (formatoFiltro == FormatoFirmaScelto.XAdES)
            {
                dlgTitle = "Seleziona uno o più documenti XML firmati da verificare";
                dlgFilter = "Documenti XML firmati (*.xml)|*.xml";
            }

            using (OpenFileDialog ofd = new OpenFileDialog { Title = dlgTitle, Filter = dlgFilter, Multiselect = true })
            {
                if (ofd.ShowDialog() != DialogResult.OK || ofd.FileNames.Length == 0) return;
                filesSelezionati = ofd.FileNames;
            }

            if (filesSelezionati.Length == 1)
            {
                EseguiVerificaSingola(filesSelezionati[0], dataRif);
            }
            else
            {
                EseguiVerificaMultipla(filesSelezionati, dataRif);
            }
        }

        private static void EseguiVerificaSingola(string filePath, DateTime dataRif)
        {
            try
            {
                bool hasDss = false; byte[] contP7m = null; string profCades = null;
                bool isP7m = filePath.EndsWith(".p7m", StringComparison.OrdinalIgnoreCase), isXml = filePath.EndsWith(".xml", StringComparison.OrdinalIgnoreCase);
                List<InfoFirmaVerificata> firme = isP7m ? CadesVerifier.AnalizzaP7m(filePath, dataRif, out contP7m, out profCades) : (isXml ? XadesVerifier.AnalizzaXml(filePath, dataRif) : AnalizzaPdf(filePath, dataRif, out hasDss));
                if (firme.Count == 0) { MessageBox.Show("Il file selezionato non contiene alcuna firma digitale valida.", "eIDASign", MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                string dir = Path.GetDirectoryName(filePath);
                if (isP7m && contP7m != null && contP7m.Length > 0)
                {
                    string nomeEst = Path.GetFileName(filePath);
                    while (nomeEst.EndsWith(".p7m", StringComparison.OrdinalIgnoreCase))
                        nomeEst = nomeEst.Substring(0, nomeEst.Length - 4);
                    if (string.IsNullOrEmpty(nomeEst) || !Path.HasExtension(nomeEst)) nomeEst += ".bin";
                    string destEst = Path.Combine(dir, nomeEst);
                    if (MessageBox.Show("La busta CAdES contiene il documento originale (" + nomeEst + ").\nVuoi estrarlo nella stessa cartella?", "eIDASign", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                    {
                        try
                        {
                            if (File.Exists(destEst)) File.SetAttributes(destEst, FileAttributes.Normal);
                            File.WriteAllBytes(destEst, contP7m);
                        }
                        catch
                        {
                            string altEst = Path.Combine(dir, Path.GetFileNameWithoutExtension(nomeEst) + "_estratto" + Path.GetExtension(nomeEst));
                            File.WriteAllBytes(altEst, contP7m);
                        }
                    }
                }
                bool salvaPdf = false;
                using (AnteprimaVerificaForm ant = new AnteprimaVerificaForm(filePath, dataRif, hasDss, firme)) { ant.ShowDialog(); salvaPdf = ant.SalvaRichiesto; }
                if (salvaPdf)
                {
                    string repPath = Path.Combine(dir, Path.GetFileNameWithoutExtension(filePath) + "_report.pdf");
                    ReportPdfBuilder.CreaReport(filePath, repPath, dataRif, hasDss, firme);
                    if (MostraConfermaAperturaReport(null, repPath))
                        Process.Start(new ProcessStartInfo("explorer.exe", "\"" + repPath + "\"") { UseShellExecute = false });
                }
            }
            catch (Exception ex) { MessageBox.Show("Errore verifica:\n" + ex.Message, "eIDASign", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private static void EseguiVerificaMultipla(string[] files, DateTime dataRif)
        {
            List<RisultatoVerificaSingoloFile> risultati = new List<RisultatoVerificaSingoloFile>();
            Dictionary<string, byte[]> estrattiCades = new Dictionary<string, byte[]>();

            using (BatchProgressForm prog = new BatchProgressForm(
                files,
                (fileInput, idx, tot) =>
                {
                    RisultatoVerificaSingoloFile res = new RisultatoVerificaSingoloFile
                    {
                        FilePath = fileInput,
                        DataVerifica = dataRif
                    };
                    try
                    {
                        bool hasDss = false;
                        byte[] contP7m = null;
                        string profCades = null;
                        bool isP7m = fileInput.EndsWith(".p7m", StringComparison.OrdinalIgnoreCase);
                        bool isXml = fileInput.EndsWith(".xml", StringComparison.OrdinalIgnoreCase);

                        res.Firme = isP7m
                            ? CadesVerifier.AnalizzaP7m(fileInput, dataRif, out contP7m, out profCades)
                            : (isXml ? XadesVerifier.AnalizzaXml(fileInput, dataRif) : AnalizzaPdf(fileInput, dataRif, out hasDss));
                        res.HasDss = hasDss;

                        if (isP7m && contP7m != null && contP7m.Length > 0)
                            estrattiCades[fileInput] = contP7m;
                    }
                    catch (Exception ex)
                    {
                        res.ErroreLettura = ex.Message;
                    }
                    risultati.Add(res);
                    int numFirme = res.Firme != null ? res.Firme.Count : 0;
                    if (!string.IsNullOrEmpty(res.ErroreLettura))
                        return "ERRORE LETTURA";
                    return numFirme == 1 ? "(1 firma)" : "(" + numFirme + " firme)";
                },
                ModalitaBatch.VerificaMultiFile))
            {
                prog.ShowDialog();
            }

            if (risultati.Count == 0) return;

            if (estrattiCades.Count > 0)
            {
                if (MessageBox.Show("Trovate " + estrattiCades.Count + " buste CAdES (.p7m) con documento originale incorporato.\n\nVuoi procedere con l'estrazione massiva dei documenti originali?",
                    "eIDASign - Estrazione Massiva Documenti CAdES", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    using (BatchDestinationDialog dlgDest = new BatchDestinationDialog(estrattiCades.Count, ModalitaBatch.EstrazioneCadesMassiva))
                    {
                        if (dlgDest.ShowDialog() == DialogResult.OK)
                        {
                            bool usaCartellaDiversa = dlgDest.UsaCartellaDiversa;
                            string cartellaScelta = dlgDest.CartellaDestinazione;
                            string[] chiaviP7m = estrattiCades.Keys.ToArray();

                            using (BatchProgressForm progEst = new BatchProgressForm(
                                chiaviP7m,
                                (fileP7m, idx, tot) =>
                                {
                                    byte[] dati = estrattiCades[fileP7m];
                                    string dirOut = usaCartellaDiversa ? cartellaScelta : Path.GetDirectoryName(fileP7m);
                                    if (!Directory.Exists(dirOut))
                                        Directory.CreateDirectory(dirOut);

                                    string nomeEst = Path.GetFileName(fileP7m);
                                    while (nomeEst.EndsWith(".p7m", StringComparison.OrdinalIgnoreCase))
                                        nomeEst = nomeEst.Substring(0, nomeEst.Length - 4);
                                    if (string.IsNullOrEmpty(nomeEst) || !Path.HasExtension(nomeEst))
                                        nomeEst += ".bin";

                                    string destEst = Path.Combine(dirOut, nomeEst);
                                    try
                                    {
                                        if (File.Exists(destEst))
                                            File.SetAttributes(destEst, FileAttributes.Normal);
                                        File.WriteAllBytes(destEst, dati);
                                    }
                                    catch
                                    {
                                        string altEst = Path.Combine(dirOut, Path.GetFileNameWithoutExtension(nomeEst) + "_estratto" + Path.GetExtension(nomeEst));
                                        File.WriteAllBytes(altEst, dati);
                                    }
                                    return "ESTRATTO -> " + nomeEst;
                                },
                                ModalitaBatch.EstrazioneCadesMassiva))
                            {
                                progEst.ShowDialog();
                            }
                        }
                    }
                }
            }

            using (AnteprimaVerificaForm ant = new AnteprimaVerificaForm(risultati))
            {
                ant.ShowDialog();
            }
        }

        private static List<InfoFirmaVerificata> AnalizzaPdf(string srcPdf, DateTime dataVer, out bool hasDss)
        {
            List<InfoFirmaVerificata> lista = new List<InfoFirmaVerificata>();
            using (PdfReader r = new PdfReader(srcPdf)) using (PdfDocument d = new PdfDocument(r))
            {
                hasDss = d.GetCatalog().GetPdfObject().ContainsKey(new PdfName("DSS"));
                SignatureUtil su = new SignatureUtil(d);
                foreach (string n in su.GetSignatureNames())
                {
                    PdfPKCS7 pk = su.ReadSignatureData(n);
                    bool okInt = pk.VerifySignatureIntegrityAndAuthenticity(), copre = su.SignatureCoversWholeDocument(n), hasTsa;
                    DateTime dtSig = pk.GetSignDate().ToLocalTime();
                    BcX509.X509Certificate bc = pk.GetSigningCertificate();
                    X509Certificate2 c2 = new X509Certificate2(bc.GetEncoded());
                    string enteTsa, certTsa, statoTsa, catenaCaTsa, urlCaTsa, sigla, eutlTsaStr, eutlTsaCol;
                    string tsaInfo = TsaVerifierHelper.EstraiInfoMarcaTemporale(pk, dataVer, out hasTsa, out enteTsa, out certTsa, out statoTsa, out catenaCaTsa, out urlCaTsa, out eutlTsaStr, out eutlTsaCol);
                    string profEsteso = TsaVerifierHelper.CalcolaProfiloSingolaFirma(hasDss, hasTsa, out sigla);

                    EutlVerificationOutcome eutlEsito = EutlManager.VerificaCertificatoFirma(c2, bc, dataVer);
                    bool isFeqValida = eutlEsito.IsQualificato && !eutlEsito.IsRevocatoInEutl;
                    string qualBase = isFeqValida
                        ? "Firma Elettronica Qualificata (FEQ — Art. 25 Reg. UE 910/2014)"
                        : "Firma Elettronica Avanzata (FEA — Art. 26 Reg. UE 910/2014 e Art. 21 CAD)";

                    string esitoFinal = !okInt
                        ? "NON VALIDA — Documento alterato o firma corrotta"
                        : (eutlEsito.IsRevocatoInEutl
                            ? "NON VALIDA — Prestatore/Servizio revocato nella lista di fiducia"
                            : (copre ? "VALIDA — Integrità crittografica verificata (copre l'intero documento)" : "VALIDA — Integrità crittografica verificata (con revisioni incrementali DSS/LTV o controfirme)"));

                    lista.Add(new InfoFirmaVerificata
                    {
                        NomeCampo = n, Firmatario = TsaVerifierHelper.FormattaFirmatarioConCodice(c2, CertHelper.EstraiNomeFirmatario(c2)),
                        Ente = TsaVerifierHelper.FormattaEnteConVatIt(c2, true, CertHelper.EstraiEnteCertificatore(c2)), Seriale = c2.SerialNumber,
                        EsitoStr = esitoFinal,
                        LivelloStr = qualBase + "\nProfilo Tecnico: " + profEsteso, ProfiloSigla = sigla,
                        StatoFirmaStr = dtSig.ToString("dd.MM.yyyy HH:mm:ss") + (dtSig >= c2.NotBefore && dtSig <= c2.NotAfter ? " [Valido alla firma]" : " [NON valido alla firma]"),
                        StatoVerificaStr = dataVer >= c2.NotBefore && dataVer <= c2.NotAfter ? "ATTIVO (Valido dal " + c2.NotBefore.ToString("dd.MM.yyyy") + " al " + c2.NotAfter.ToString("dd.MM.yyyy") + ")" : "SCADUTO il " + c2.NotAfter.ToString("dd.MM.yyyy"),
                        MarcaTemporaleStr = tsaInfo, EnteTsa = enteTsa, CertificatoTsa = certTsa, StatoTsa = statoTsa, CatenaCaTsa = catenaCaTsa, UrlCaTsa = urlCaTsa, HaMarcaTemporale = hasTsa,
                        EutlVerificaStr = eutlEsito.TestoRigaReport, EutlColore = eutlEsito.ColoreCategoria, EutlRevocato = eutlEsito.IsRevocatoInEutl,
                        EutlNonCensita = (eutlEsito.ColoreCategoria == "AMBRA"),
                        EutlNomeLista = eutlEsito.NomeListaNazionale,
                        CodicePaeseCa = eutlEsito.CodicePaese,
                        EutlTsaVerificaStr = eutlTsaStr, EutlTsaColore = eutlTsaCol,
                        CatenaCa = CostruisciCatenaCaPulita(c2), UrlCa = EstraiUrlCaPuliti(bc)
                    });
                }
            }
            return lista;
        }

        public static string CostruisciCatenaCaPulita(X509Certificate2 c2) { return TsaVerifierHelper.CostruisciCatenaCaTsa(c2, new List<BcX509.X509Certificate>()); }
        public static bool IsFeq(BcX509.X509Certificate c) { return EutlManager.HasQcStatementQualifier(c); }
        public static string EstraiUrlCaPuliti(BcX509.X509Certificate c) { List<string> r = new List<string>(); try { Asn1OctetString a = c.GetExtensionValue(X509Extensions.AuthorityInfoAccess); if (a != null) foreach (AccessDescription ad in AuthorityInformationAccess.GetInstance(Asn1Object.FromByteArray(a.GetOctets())).GetAccessDescriptions()) { string u = ad.AccessLocation.Name.ToString(); if (u.StartsWith("http", StringComparison.OrdinalIgnoreCase)) r.Add((ad.AccessMethod.Id == "1.3.6.1.5.5.7.48.1" ? "OCSP: " : "CA Issuers: ") + u); } } catch { } return r.Count > 0 ? string.Join("\n", r.Distinct()) : "Informazioni incluse nella catena di certificazione"; }
    }
}
