using System;
using System.Collections.Generic;
using System.IO;
using iText.IO.Font;
using iText.IO.Font.Constants;
using iText.Kernel.Colors;
using iText.Kernel.Font;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas;
using iText.Kernel.Pdf.Xobject;
using iText.Layout;
using iText.Layout.Borders;
using iText.Layout.Element;
using iText.Layout.Properties;

namespace eIDASign
{
    public static class ReportPdfBuilder
    {
        const float CM = 28.3464567f;
        const float PAD_LR = 2.8346f;
        const float PAD_TOP = 1.5f;
        const float PAD_BOT = 3.1f;

        public static void CreaReport(string srcFile, string destRep, DateTime dataVer, bool hasDss, List<InfoFirmaVerificata> firme)
        {
            string sha256 = CertHelper.CalcolaSha256(srcFile);
            DateTime oraGen = DateTime.Now;
            string tmpRep = destRep + ".tmp";

            using (PdfWriter writer = new PdfWriter(tmpRep))
            using (PdfDocument repDoc = new PdfDocument(writer))
            {
                repDoc.SetDefaultPageSize(PageSize.A4);
                Document doc = new Document(repDoc);
                doc.SetMargins(3.2f * CM, 2.0f * CM, 2.6f * CM, 2.0f * CM);
                PdfFont fReg = CaricaFont("ARIALN.TTF", "arial.ttf", StandardFonts.HELVETICA);
                PdfFont fBold = CaricaFont("ARIALNB.TTF", "arialbd.ttf", StandardFonts.HELVETICA_BOLD);

                doc.Add(new Paragraph("Dati del Documento Analizzato").SetFont(fBold).SetFontSize(11f).SetMarginBottom(4));
                Table tDoc = new Table(UnitValue.CreatePercentArray(new float[] { 27f, 73f })).UseAllAvailableWidth().SetMarginBottom(12);
                Riga(tDoc, "Nome File:", System.IO.Path.GetFileName(srcFile), fBold, fReg);
                Riga(tDoc, "Impronta SHA-256:", sha256, fBold, fReg);
                Riga(tDoc, "Data / Ora Esecuzione Verifica:", oraGen.ToString("dd.MM.yyyy HH:mm:ss"), fBold, fReg);
                Riga(tDoc, "Data di Riferimento Verifica:", dataVer.ToString("dd.MM.yyyy HH:mm:ss"), fBold, fReg);
                Riga(tDoc, "Firme Rilevate / Profilo:", firme.Count + " (" + TsaVerifierHelper.CostruisciDescrizioneProfilo(srcFile, hasDss, firme) + ")", fBold, fReg);
                doc.Add(tDoc);

                int i = 1;
                foreach (InfoFirmaVerificata f in firme)
                {
                    doc.Add(new Paragraph("Dettaglio Firma #" + i + " (" + f.NomeCampo + ")").SetFont(fBold).SetFontSize(11f).SetMarginTop(6).SetMarginBottom(4));
                    Table tS = new Table(UnitValue.CreatePercentArray(new float[] { 27f, 73f })).UseAllAvailableWidth().SetMarginBottom(10);
                    RigaEsito(tS, "Esito Integrità:", f.EsitoStr, fBold, fReg);
                    Riga(tS, "Tipologia Firma eIDAS:", f.LivelloStr, fBold, fReg);
                    Riga(tS, "Firmatario:", f.Firmatario, fBold, fBold);
                    Riga(tS, "Ente Certificatore (CA):", f.Ente + "\nSeriale Certificato: " + f.Seriale, fBold, fReg);
                    Riga(tS, "Stato alla Data di Verifica:", f.StatoVerificaStr, fBold, fReg);
                    Riga(tS, "Catena Certification Authority:", f.CatenaCa, fBold, fReg);
                    Riga(tS, "Info / Punti Verifica CA:", f.UrlCa, fBold, fReg);
                    Riga(tS, "Data / Ora Apposizione:", f.StatoFirmaStr, fBold, fReg);
                    if (f.HaMarcaTemporale)
                    {
                        Riga(tS, "Marca Temporale (TSA):", f.MarcaTemporaleStr, fBold, fReg);
                        Riga(tS, "Autorità / Ente TSA:", f.EnteTsa, fBold, fReg);
                        Riga(tS, "Certificato TSA:", f.CertificatoTsa, fBold, fReg);
                        Riga(tS, "Stato TSA alla Data di Verifica:", f.StatoTsa, fBold, fReg);
                        Riga(tS, "Catena Certification Authority TSA:", f.CatenaCaTsa, fBold, fReg);
                        Riga(tS, "Info / Punti Verifica CA TSA:", f.UrlCaTsa, fBold, fReg);
                    }
                    doc.Add(tS);
                    i++;
                }
                doc.Close();
            }

            using (PdfReader rTmp = new PdfReader(tmpRep))
            using (PdfWriter wFin = new PdfWriter(destRep))
            using (PdfDocument fin = new PdfDocument(rTmp, wFin))
            {
                PdfFont fReg = CaricaFont("ARIALN.TTF", "arial.ttf", StandardFonts.HELVETICA);
                PdfFont fBold = CaricaFont("ARIALNB.TTF", "arialbd.ttf", StandardFonts.HELVETICA_BOLD);
                int totP = fin.GetNumberOfPages();
                string logoP = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Ceralacca_e.pdf");
                PdfFormXObject logoX = null;
                if (File.Exists(logoP)) { using (PdfReader lr = new PdfReader(logoP)) using (PdfDocument ld = new PdfDocument(lr)) logoX = ld.GetFirstPage().CopyAsFormXObject(fin); }

                for (int p = 1; p <= totP; p++)
                {
                    PdfPage pg = fin.GetPage(p); Rectangle ps = pg.GetPageSize();
                    float xL = 2.0f * CM, xR = ps.GetRight() - (2.0f * CM);
                    PdfCanvas cv = new PdfCanvas(pg);
                    float yLogo = ps.GetTop() - (2.3f * CM), txX = xL;
                    if (logoX != null) { float sc = (0.9f * CM) / logoX.GetHeight(); cv.AddXObjectWithTransformationMatrix(logoX, sc, 0, 0, sc, xL, yLogo); txX = xL + (logoX.GetWidth() * sc) + 8f; }
                    cv.BeginText().SetFontAndSize(fBold, 11f).MoveText(txX, yLogo + 15f).ShowText("eIDASign — Report di Verifica Firme Digitali").EndText();
                    cv.BeginText().SetFontAndSize(fReg, 8.5f).MoveText(txX, yLogo + 2f).ShowText("Conformità Regolamento (UE) n. 910/2014 (eIDAS) e D.Lgs. 82/2005 (CAD)").EndText();
                    cv.SetLineWidth(0.5f).SetStrokeColor(ColorConstants.GRAY).MoveTo(xL, yLogo - 4f).LineTo(xR, yLogo - 4f).Stroke();
                    cv.SetLineWidth(0.5f).SetStrokeColor(ColorConstants.GRAY).MoveTo(xL, 2.1f * CM).LineTo(xR, 2.1f * CM).Stroke();
                    cv.BeginText().SetFontAndSize(fReg, 8.5f).MoveText(xL, 1.65f * CM).ShowText("Report generato da eIDASign il " + oraGen.ToString("dd.MM.yyyy HH:mm:ss")).EndText();
                    string pgStr = "Pag. " + p + " di " + totP;
                    cv.BeginText().SetFontAndSize(fReg, 8.5f).MoveText(xR - fReg.GetWidth(pgStr, 8.5f), 1.65f * CM).ShowText(pgStr).EndText();
                }
            }
            if (File.Exists(tmpRep)) File.Delete(tmpRep);
        }

        private static Cell CreaCella(Paragraph p, bool isHeader)
        {
            Cell c = new Cell().Add(p)
                .SetBorder(new SolidBorder(ColorConstants.LIGHT_GRAY, 0.5f))
                .SetVerticalAlignment(VerticalAlignment.TOP)
                .SetPaddingLeft(PAD_LR).SetPaddingRight(PAD_LR)
                .SetPaddingTop(PAD_TOP).SetPaddingBottom(PAD_BOT);
            if (isHeader) c.SetBackgroundColor(new DeviceRgb(248, 250, 252));
            return c;
        }

        private static void Riga(Table t, string k, string v, PdfFont fk, PdfFont fv)
        {
            t.AddCell(CreaCella(new Paragraph(k).SetFont(fk).SetFontSize(9f).SetMargin(0).SetMultipliedLeading(1.22f), true));
            t.AddCell(CreaCella(new Paragraph(v).SetFont(fv).SetFontSize(9f).SetMargin(0).SetMultipliedLeading(1.22f), false));
        }

        private static void RigaEsito(Table t, string k, string v, PdfFont fBold, PdfFont fReg)
        {
            t.AddCell(CreaCella(new Paragraph(k).SetFont(fBold).SetFontSize(9f).SetMargin(0).SetMultipliedLeading(1.22f), true));
            Paragraph p = new Paragraph().SetFontSize(9f).SetMargin(0).SetMultipliedLeading(1.22f);
            int idx = v.IndexOf('—');
            if (idx > 0) { p.Add(new Text(v.Substring(0, idx + 1)).SetFont(fBold)); p.Add(new Text(v.Substring(idx + 1)).SetFont(fReg)); }
            else { p.Add(new Text(v).SetFont(fBold)); }
            t.AddCell(CreaCella(p, false));
        }

        private static PdfFont CaricaFont(string locale, string sysFont, string fallback)
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory, winFonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            string p1 = System.IO.Path.Combine(baseDir, locale); if (File.Exists(p1)) return PdfFontFactory.CreateFont(p1, PdfEncodings.WINANSI, PdfFontFactory.EmbeddingStrategy.FORCE_EMBEDDED);
            string p2 = System.IO.Path.Combine(winFonts, locale); if (File.Exists(p2)) return PdfFontFactory.CreateFont(p2, PdfEncodings.WINANSI, PdfFontFactory.EmbeddingStrategy.FORCE_EMBEDDED);
            string p3 = System.IO.Path.Combine(winFonts, sysFont); if (File.Exists(p3)) return PdfFontFactory.CreateFont(p3, PdfEncodings.WINANSI, PdfFontFactory.EmbeddingStrategy.FORCE_EMBEDDED);
            return PdfFontFactory.CreateFont(fallback);
        }
    }
}
