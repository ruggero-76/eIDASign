using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using iText.Forms;
using iText.Forms.Fields;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Annot;
using iText.Kernel.Pdf.Xobject;
using iText.Signatures;
using Org.BouncyCastle.Security;
using BcX509 = Org.BouncyCastle.X509;

namespace eIDASign
{
    public static class PdfSignerEngine
    {
        public static void FirmaPAdES(
            string srcPdf, string destPdf, X509Certificate2 cert,
            string nomeFirmatario, string enteCertificatore, string serialeCert,
            string dataOraStr, string idFirma, string sha256PreFirma, DateTime signDate,
            string tsaUrl = null, string tsaUser = null, string tsaPass = null)
        {
            BcX509.X509Certificate bcCert = DotNetUtilities.FromX509Certificate(cert);
            BcX509.X509Certificate[] chain = new BcX509.X509Certificate[] { bcCert };

            X509Chain winChain = new X509Chain();
            winChain.Build(cert);
            if (winChain.ChainElements.Count > 1)
            {
                List<BcX509.X509Certificate> fullChain = new List<BcX509.X509Certificate>();
                foreach (X509ChainElement el in winChain.ChainElements)
                    fullChain.Add(DotNetUtilities.FromX509Certificate(el.Certificate));
                chain = fullChain.ToArray();
            }

            PdfReader reader = new PdfReader(srcPdf);
            StampingProperties stampProps = new StampingProperties();
            stampProps.UseAppendMode();

            using (FileStream os = new FileStream(destPdf, FileMode.Create, FileAccess.Write))
            {
                PdfSigner signer = new PdfSigner(reader, os, stampProps);
                signer.SetSignDate(signDate);

                PdfDocument pdfDoc = signer.GetDocument();
                int numPages = pdfDoc.GetNumberOfPages();

                float minDocW = float.MaxValue, minDocH = float.MaxValue;
                for (int p = 1; p <= numPages; p++)
                {
                    Rectangle ps = pdfDoc.GetPage(p).GetPageSize();
                    if (ps.GetWidth() < minDocW) minDocW = ps.GetWidth();
                    if (ps.GetHeight() < minDocH) minDocH = ps.GetHeight();
                }

                SignatureUtil su = new SignatureUtil(pdfDoc);
                int progFirma = su.GetSignatureNames().Count + 1;
                string fieldName = "Signature" + progFirma;

                float lunghezzaDinamicaPt = SigilloGrafico.CalcolaLunghezzaBoxPt(nomeFirmatario, enteCertificatore, dataOraStr);
                PosizioneSigillo[] posPagine = new PosizioneSigillo[numPages + 1];
                bool forzaInvisibile = false;
                for (int p = 1; p <= numPages; p++)
                {
                    posPagine[p] = SigilloGrafico.CalcolaPosizioneFirma(pdfDoc.GetPage(p), lunghezzaDinamicaPt, minDocW, minDocH);
                    if (posPagine[p].Invisibile) forzaInvisibile = true;
                }
                PosizioneSigillo posPagina1 = posPagine[1];

                if (forzaInvisibile)
                {
                    signer.SetFieldName(fieldName);
                    PdfSignatureAppearance appearance = signer.GetSignatureAppearance();
                    appearance.SetReason("Firma Digitale eIDAS");
                    appearance.SetLocation("");
                    appearance.SetContact(nomeFirmatario);
                    appearance.SetPageRect(new Rectangle(0, 0, 0, 0));
                    appearance.SetPageNumber(1);
                }
                else
                {
                    PdfAcroForm acroForm = PdfAcroForm.GetAcroForm(pdfDoc, true);
                    PdfSignatureFormField sigField = PdfFormField.CreateSignature(pdfDoc);
                    sigField.SetFieldName(fieldName);
                    sigField.MakeIndirect(pdfDoc);

                    for (int p = 1; p <= numPages; p++)
                    {
                        PdfPage page = pdfDoc.GetPage(p);
                        PdfWidgetAnnotation widget = new PdfWidgetAnnotation(posPagine[p].Rettangolo);
                        widget.SetFlags(PdfAnnotation.PRINT);
                        widget.MakeIndirect(pdfDoc);
                        sigField.AddKid(widget);
                        page.AddAnnotation(widget);
                    }
                    acroForm.AddField(sigField);

                    signer.SetFieldName(fieldName);
                    PdfSignatureAppearance appearance = signer.GetSignatureAppearance();
                    appearance.SetReason("Firma Digitale eIDAS");
                    appearance.SetLocation("");
                    appearance.SetContact(nomeFirmatario);

                    PdfFormXObject layer2 = appearance.GetLayer2();
                    SigilloGrafico.DisegnaSigillo(
                        pdfDoc, layer2, posPagina1.Rettangolo.GetWidth(), posPagina1.Rettangolo.GetHeight(),
                        posPagina1.Ruotato,
                        nomeFirmatario, enteCertificatore, serialeCert, dataOraStr, idFirma, sha256PreFirma
                    );

                    PdfDictionary apDict = new PdfDictionary();
                    apDict.Put(PdfName.N, layer2.GetPdfObject());
                    foreach (PdfWidgetAnnotation w in sigField.GetWidgets())
                        w.Put(PdfName.AP, apDict);
                }

                ITSAClient tsaClient = null;
                if (!string.IsNullOrWhiteSpace(tsaUrl))
                {
                    string u = string.IsNullOrWhiteSpace(tsaUser) ? null : tsaUser.Trim();
                    string p = string.IsNullOrWhiteSpace(tsaPass) ? null : tsaPass;
                    tsaClient = new TSAClientBouncyCastle(tsaUrl.Trim(), u, p);
                }

                IExternalSignature pks = new X509Certificate2Signature(cert, "SHA-256");
                signer.SignDetached(pks, chain, null, null, tsaClient, 0, PdfSigner.CryptoStandard.CADES);
            }
        }

        public static bool ApplicaLTV(string signedPdf, string ltvPdf)
        {
            if (EseguiVerificaLtv(signedPdf, ltvPdf, LtvVerification.Level.OCSP, false))
                return true;

            return EseguiVerificaLtv(signedPdf, ltvPdf, LtvVerification.Level.OCSP_OPTIONAL_CRL, true);
        }

        private static bool EseguiVerificaLtv(string signedPdf, string ltvPdf, LtvVerification.Level level, bool usaCrl)
        {
            try
            {
                using (PdfReader reader = new PdfReader(signedPdf))
                using (FileStream os = new FileStream(ltvPdf, FileMode.Create, FileAccess.Write))
                using (PdfDocument pdfDoc = new PdfDocument(reader, new PdfWriter(os), new StampingProperties().UseAppendMode()))
                {
                    LtvVerification v = new LtvVerification(pdfDoc);
                    SignatureUtil sigUtil = new SignatureUtil(pdfDoc);
                    string lastSig = sigUtil.GetSignatureNames().Last();

                    IOcspClient ocsp = new OcspClientBouncyCastle(null);
                    ICrlClient crl = usaCrl ? new CrlClientOnline() : null;

                    bool ok = v.AddVerification(
                        lastSig, ocsp, crl,
                        LtvVerification.CertificateOption.WHOLE_CHAIN,
                        level,
                        LtvVerification.CertificateInclusion.YES
                    );
                    if (ok)
                    {
                        v.Merge();
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }
    }
}
