/*
 * eIDASign - Software Open Source di Firma Digitale PAdES-LTV/LTA e Verifica eIDAS
 * Progettato e sviluppato da Ruggero Del Vecchio con la collaborazione di Google Gemini
 * Copyright (C) 2026 Ruggero Del Vecchio
 * Rilasciato sotto licenza GNU General Public License v3.0 (GPLv3)
 */

using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Windows.Forms;

namespace eIDASign
{
    class Program
    {
        public static bool USA_DATAMATRIX = true;
        public static string TSA_URL = null;
        public static string TSA_USER = null;
        public static string TSA_PASS = null;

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

        public static void EseguiProcessoFirma(string inputPdf)
        {
            try
            {
                X509Certificate2 cert = CertHelper.SelezionaCertificato();
                if (cert == null) return;

                string nomeFirmatario = CertHelper.EstraiNomeFirmatario(cert);
                string enteCertificatore = CertHelper.EstraiEnteCertificatore(cert);
                string serialeCert = cert.SerialNumber;
                string sha256PreFirma = CertHelper.CalcolaSha256(inputPdf);
                string idFirma = Guid.NewGuid().ToString("N").Substring(0, 16).ToUpper();
                DateTime adesso = DateTime.Now;
                string dataOraStr = adesso.ToString("dd.MM.yyyy HH:mm:ss");

                string dir = Path.GetDirectoryName(inputPdf);
                string nomeSenzaEst = Path.GetFileNameWithoutExtension(inputPdf);
                string outputPdf = nomeSenzaEst.EndsWith("_signed", StringComparison.OrdinalIgnoreCase)
                    ? inputPdf
                    : Path.Combine(dir, nomeSenzaEst + "_signed.pdf");

                string tempSignedPdf = Path.Combine(dir, "_tmp_pades_" + Guid.NewGuid().ToString("N") + ".pdf");
                string tempLtvPdf = Path.Combine(dir, "_tmp_ltv_" + Guid.NewGuid().ToString("N") + ".pdf");

                bool conTsa = !string.IsNullOrWhiteSpace(TSA_URL);
                PdfSignerEngine.FirmaPAdES(
                    inputPdf, tempSignedPdf, cert,
                    nomeFirmatario, enteCertificatore, serialeCert,
                    dataOraStr, idFirma, sha256PreFirma, adesso,
                    TSA_URL, TSA_USER, TSA_PASS
                );

                bool ltvOk = PdfSignerEngine.ApplicaLTV(tempSignedPdf, tempLtvPdf);
                string fileFinalePronto = ltvOk ? tempLtvPdf : tempSignedPdf;

                if (File.Exists(outputPdf)) File.Delete(outputPdf);
                File.Move(fileFinalePronto, outputPdf);

                if (File.Exists(tempSignedPdf)) File.Delete(tempSignedPdf);
                if (File.Exists(tempLtvPdf)) File.Delete(tempLtvPdf);

                string statoLtv = ltvOk
                    ? (conTsa ? "Profilo: PAdES-B-LTA (Marca Temporale TSA + validazione a lungo termine OCSP/CRL)" : "Profilo: PAdES-LTV (validazione a lungo termine incorporata via OCSP/CRL)")
                    : (conTsa ? "Profilo: PAdES-B-T (Marca Temporale TSA incorporata)" : "Profilo: PAdES-BES (offline o OCSP non raggiungibile)");

                MessageBox.Show(
                    "Documento firmato con successo!\n\n" +
                    "Firmatario: " + nomeFirmatario + "\n" +
                    "Ente: " + enteCertificatore + "\n" +
                    "Data e ora: " + dataOraStr + "\n" +
                    statoLtv + "\n\n" +
                    "File salvato in:\n" + outputPdf,
                    "eIDASign - Firma completata",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );
            }
            catch (Exception ex)
            {
                string dettaglioInterno = ex.InnerException != null ? "\n\nCausa reale: " + ex.InnerException.Message : "";
                MessageBox.Show(
                    "Si è verificato un errore durante la firma:\n\n" + ex.Message + dettaglioInterno + "\n\nDettagli:\n" + ex.StackTrace,
                    "eIDASign - Errore",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            }
        }
    }
}
