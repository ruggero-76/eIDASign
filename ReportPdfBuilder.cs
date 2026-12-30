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

        private static readonly DeviceRgb COL_VERDONE = new DeviceRgb(21, 101, 52);
        private static readonly DeviceRgb COL_BLU_SCURO = new DeviceRgb(30, 58, 138);
        private static readonly DeviceRgb COL_AMBRA = new DeviceRgb(180, 83, 9);
        private static readonly DeviceRgb COL_GRANATA = new DeviceRgb(153, 27, 27);
        private static readonly DeviceRgb COL_TESTO_BASE = new DeviceRgb(51, 65, 85);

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
                    bool isFeq = !string.IsNullOrEmpty(f.LivelloStr) && f.LivelloStr.Contains("FEQ");
                    bool isValida = !string.IsNullOrEmpty(f.EsitoStr) && f.EsitoStr.StartsWith("VALIDA") && !f.EutlRevocato;
                    bool caNonCensita = !isFeq && (f.EutlNonCensita || f.EutlColore == "AMBRA");
                    bool isNonCensita = isValida && caNonCensita;

                    DeviceRgb colEsito = !isValida ? COL_GRANATA : (isFeq ? COL_VERDONE : (isNonCensita ? COL_AMBRA : COL_BLU_SCURO));
                    DeviceRgb colLivello = isFeq ? COL_VERDONE : (caNonCensita ? COL_AMBRA : COL_BLU_SCURO);

                    string listaAcronimo = !string.IsNullOrEmpty(f.CodicePaeseCa) && f.CodicePaeseCa.Equals("IT", StringComparison.OrdinalIgnoreCase)
                        ? "TL-IT"
                        : (!string.IsNullOrEmpty(f.CodicePaeseCa) ? "TL-" + f.CodicePaeseCa.ToUpperInvariant() : "EUTL");

                    string sintesiTesto = !isValida
                        ? "FIRMA NON VALIDA"
                        : (isFeq
                            ? "FIRMA VALIDA (FEQ)"
                            : (isNonCensita
                                ? "FIRMA INTEGRA (FEA — CA non in " + listaAcronimo + ")"
                                : "FIRMA VALIDA (FEA)"));

                    string prefissoTitolo = "Dettaglio Firma #" + i + " (" + f.NomeCampo + ") — ";
                    float wPrefisso = fBold.GetWidth(prefissoTitolo, 11f);
                    float wIcona = isValida ? 15.5f : 19.0f;
                    float wSintesi = fBold.GetWidth(sintesiTesto, 11f) + 6f;

                    Table tHeaderFirma = new Table(new float[] { wPrefisso, wIcona, wSintesi })
                        .SetMarginTop(6)
                        .SetMarginBottom(4);

                    Cell cPref = new Cell()
                        .Add(new Paragraph(prefissoTitolo).SetFont(fBold).SetFontSize(11f).SetFontColor(ColorConstants.BLACK).SetMargin(0))
                        .SetBorder(Border.NO_BORDER)
                        .SetPadding(0)
                        .SetVerticalAlignment(VerticalAlignment.BOTTOM);

                    PdfFormXObject lockIcon = CreaBadgeLucchetto(repDoc, isValida, isFeq, isNonCensita, colEsito);
                    Image imgLock = new Image(lockIcon);
                    Cell cIcon = new Cell()
                        .Add(imgLock)
                        .SetBorder(Border.NO_BORDER)
                        .SetPadding(0)
                        .SetPaddingBottom(3.8f)
                        .SetVerticalAlignment(VerticalAlignment.BOTTOM);

                    Cell cSint = new Cell()
                        .Add(new Paragraph(sintesiTesto).SetFont(fBold).SetFontSize(11f).SetFontColor(colEsito).SetMargin(0))
                        .SetBorder(Border.NO_BORDER)
                        .SetPadding(0)
                        .SetVerticalAlignment(VerticalAlignment.BOTTOM);

                    tHeaderFirma.AddCell(cPref);
                    tHeaderFirma.AddCell(cIcon);
                    tHeaderFirma.AddCell(cSint);
                    doc.Add(tHeaderFirma);

                    Table tS = new Table(UnitValue.CreatePercentArray(new float[] { 27f, 73f })).UseAllAvailableWidth().SetMarginBottom(10);
                    RigaEsito(tS, "Esito Integrità:", f.EsitoStr, fBold, fReg, colEsito);
                    RigaLivello(tS, "Tipologia Firma eIDAS:", f.LivelloStr, fBold, fReg, colLivello);
                    Riga(tS, "Firmatario:", f.Firmatario, fBold, fBold);
                    Riga(tS, "Ente Certificatore (CA):", f.Ente + "\nSeriale Certificato: " + f.Seriale, fBold, fReg);

                    bool certScaduto = !string.IsNullOrEmpty(f.StatoVerificaStr) && f.StatoVerificaStr.StartsWith("SCADUTO");
                    RigaColorata(tS, "Stato alla Data di Verifica:", f.StatoVerificaStr, fBold, certScaduto ? fBold : fReg, certScaduto ? COL_GRANATA : null);

                    Riga(tS, "Catena Certification Authority:", f.CatenaCa, fBold, fReg);
                    Riga(tS, "Info / Punti Verifica CA:", f.UrlCa, fBold, fReg);

                    DeviceRgb colEutl = MappaColoreEutl(f.EutlColore);
                    RigaEutl(tS, "Verifica Lista Fiducia (EUTL):", f.EutlVerificaStr, fBold, fReg, colEutl);

                    bool nonValAllaFirma = !string.IsNullOrEmpty(f.StatoFirmaStr) && f.StatoFirmaStr.Contains("NON valido");
                    DeviceRgb colQuadre = nonValAllaFirma ? COL_GRANATA : colLivello;
                    RigaDataApposizione(tS, "Data / Ora Apposizione:", f.StatoFirmaStr, fBold, fReg, colQuadre);

                    if (f.HaMarcaTemporale)
                    {
                        bool tsaNonValida = !string.IsNullOrEmpty(f.MarcaTemporaleStr) && f.MarcaTemporaleStr.Contains("NON VALIDA");
                        bool tsaQual = !string.IsNullOrEmpty(f.MarcaTemporaleStr) && f.MarcaTemporaleStr.Contains("Qualificata");
                        DeviceRgb colTsa = tsaNonValida ? COL_GRANATA : (tsaQual ? COL_VERDONE : COL_BLU_SCURO);
                        RigaColorata(tS, "Marca Temporale (TSA):", f.MarcaTemporaleStr, fBold, fBold, colTsa);

                        Riga(tS, "Autorità / Ente TSA:", f.EnteTsa, fBold, fReg);
                        Riga(tS, "Certificato TSA:", f.CertificatoTsa, fBold, fReg);

                        bool tsaScaduta = !string.IsNullOrEmpty(f.StatoTsa) && f.StatoTsa.StartsWith("SCADUTO");
                        RigaColorata(tS, "Stato TSA alla Data di Verifica:", f.StatoTsa, fBold, tsaScaduta ? fBold : fReg, tsaScaduta ? COL_GRANATA : null);

                        Riga(tS, "Catena Certification Authority TSA:", f.CatenaCaTsa, fBold, fReg);
                        Riga(tS, "Info / Punti Verifica CA TSA:", f.UrlCaTsa, fBold, fReg);

                        DeviceRgb colEutlTsa = MappaColoreEutl(f.EutlTsaColore);
                        RigaEutl(tS, "Verifica TSA in EUTL:", f.EutlTsaVerificaStr, fBold, fReg, colEutlTsa);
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

        private static PdfFormXObject CreaBadgeLucchetto(PdfDocument pdfDoc, bool isValida, bool isFeq, bool isNonCensita, DeviceRgb col)
        {
            float w = isValida ? 13.0f : 16.5f;
            float h = 16.8f;
            PdfFormXObject xObj = new PdfFormXObject(new Rectangle(0, 0, w, h));
            PdfCanvas cv = new PdfCanvas(xObj, pdfDoc);
            cv.SaveState();

            float bodyX = 1.0f;
            float bodyY = 0.6f;
            float bodyW = 10.6f;
            float bodyH = 8.4f;
            float radius = 1.6f;

            if (isValida && isFeq)
            {
                cv.SetLineWidth(1.45f).SetStrokeColor(col);
                cv.MoveTo(3.4f, bodyY + bodyH);
                cv.LineTo(3.4f, 11.4f);
                cv.CurveTo(3.4f, 14.3f, 9.2f, 14.3f, 9.2f, 11.4f);
                cv.LineTo(9.2f, bodyY + bodyH);
                cv.Stroke();

                cv.SetFillColor(col);
                cv.RoundRectangle(bodyX, bodyY, bodyW, bodyH, radius);
                cv.Fill();

                cv.SetLineWidth(1.6f).SetStrokeColor(ColorConstants.WHITE);
                cv.MoveTo(3.6f, bodyY + 4.3f);
                cv.LineTo(5.6f, bodyY + 2.3f);
                cv.LineTo(9.1f, bodyY + 6.3f);
                cv.Stroke();
            }
            else if (isValida && !isFeq && !isNonCensita)
            {
                cv.SetLineWidth(1.35f).SetStrokeColor(col);
                cv.MoveTo(3.4f, bodyY + bodyH);
                cv.LineTo(3.4f, 11.4f);
                cv.CurveTo(3.4f, 14.3f, 9.2f, 14.3f, 9.2f, 11.4f);
                cv.LineTo(9.2f, bodyY + bodyH);
                cv.Stroke();

                cv.SetLineWidth(1.3f).SetStrokeColor(col);
                cv.RoundRectangle(bodyX, bodyY, bodyW, bodyH, radius);
                cv.Stroke();

                cv.SetLineWidth(1.55f).SetStrokeColor(col);
                cv.MoveTo(3.6f, bodyY + 4.3f);
                cv.LineTo(5.6f, bodyY + 2.3f);
                cv.LineTo(9.1f, bodyY + 6.3f);
                cv.Stroke();
            }
            else if (isValida && isNonCensita)
            {
                cv.SetLineWidth(1.35f).SetStrokeColor(col);
                cv.MoveTo(9.2f, bodyY + bodyH);
                cv.LineTo(9.2f, 13.0f);
                cv.CurveTo(9.2f, 15.9f, 3.4f, 15.9f, 3.4f, 13.0f);
                cv.LineTo(3.4f, bodyY + bodyH + 1.8f);
                cv.Stroke();

                cv.SetLineWidth(1.3f).SetStrokeColor(col);
                cv.RoundRectangle(bodyX, bodyY, bodyW, bodyH, radius);
                cv.Stroke();

                cv.SetLineWidth(1.55f).SetStrokeColor(col);
                cv.MoveTo(3.6f, bodyY + 4.3f);
                cv.LineTo(5.6f, bodyY + 2.3f);
                cv.LineTo(9.1f, bodyY + 6.3f);
                cv.Stroke();
            }
            else
            {
                cv.SetLineWidth(1.35f).SetStrokeColor(col);
                cv.MoveTo(9.2f, bodyY + bodyH);
                cv.LineTo(9.2f, 13.0f);
                cv.CurveTo(9.2f, 15.9f, 15.0f, 15.9f, 15.0f, 13.0f);
                cv.LineTo(15.0f, bodyY + bodyH + 1.8f);
                cv.Stroke();

                cv.SetLineWidth(1.3f).SetStrokeColor(col);
                cv.RoundRectangle(bodyX, bodyY, bodyW, bodyH, radius);
                cv.Stroke();

                cv.SetLineWidth(1.5f).SetStrokeColor(col);
                cv.MoveTo(3.8f, bodyY + 2.1f);
                cv.LineTo(8.8f, bodyY + 6.3f);
                cv.MoveTo(8.8f, bodyY + 2.1f);
                cv.LineTo(3.8f, bodyY + 6.3f);
                cv.Stroke();
            }

            cv.RestoreState();
            return xObj;
        }

        private static DeviceRgb MappaColoreEutl(string categoria)
        {
            if (categoria == "VERDONE") return COL_VERDONE;
            if (categoria == "BLU") return COL_BLU_SCURO;
            if (categoria == "AMBRA") return COL_AMBRA;
            if (categoria == "GRANATA") return COL_GRANATA;
            return COL_TESTO_BASE;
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
            RigaColorata(t, k, v, fk, fv, null);
        }

        private static void RigaColorata(Table t, string k, string v, PdfFont fk, PdfFont fv, Color colVal)
        {
            t.AddCell(CreaCella(new Paragraph(k).SetFont(fk).SetFontSize(9f).SetMargin(0).SetMultipliedLeading(1.22f), true));
            Paragraph pv = new Paragraph(v).SetFont(fv).SetFontSize(9f).SetMargin(0).SetMultipliedLeading(1.22f);
            if (colVal != null) pv.SetFontColor(colVal);
            t.AddCell(CreaCella(pv, false));
        }

        private static void RigaEutl(Table t, string k, string v, PdfFont fBold, PdfFont fReg, DeviceRgb colPrimaRiga)
        {
            t.AddCell(CreaCella(new Paragraph(k).SetFont(fBold).SetFontSize(9f).SetMargin(0).SetMultipliedLeading(1.22f), true));
            Paragraph p = new Paragraph().SetFontSize(9f).SetMargin(0).SetMultipliedLeading(1.22f);
            string testo = v ?? "";
            int nl = testo.IndexOf('\n');
            if (nl > 0)
            {
                p.Add(new Text(testo.Substring(0, nl)).SetFont(fBold).SetFontColor(colPrimaRiga));
                p.Add(new Text(testo.Substring(nl)).SetFont(fReg).SetFontColor(ColorConstants.BLACK));
            }
            else
            {
                p.Add(new Text(testo).SetFont(fBold).SetFontColor(colPrimaRiga));
            }
            t.AddCell(CreaCella(p, false));
        }

        private static void RigaDataApposizione(Table t, string k, string v, PdfFont fBold, PdfFont fReg, Color colQuadre)
        {
            t.AddCell(CreaCella(new Paragraph(k).SetFont(fBold).SetFontSize(9f).SetMargin(0).SetMultipliedLeading(1.22f), true));
            Paragraph p = new Paragraph().SetFontSize(9f).SetMargin(0).SetMultipliedLeading(1.22f);
            int brIdx = !string.IsNullOrEmpty(v) ? v.IndexOf('[') : -1;
            if (brIdx > 0)
            {
                p.Add(new Text(v.Substring(0, brIdx)).SetFont(fReg));
                p.Add(new Text(v.Substring(brIdx)).SetFont(fBold).SetFontColor(colQuadre));
            }
            else
            {
                p.Add(new Text(v).SetFont(fBold).SetFontColor(colQuadre));
            }
            t.AddCell(CreaCella(p, false));
        }

        private static void RigaLivello(Table t, string k, string v, PdfFont fBold, PdfFont fReg, Color colPrimaRiga)
        {
            t.AddCell(CreaCella(new Paragraph(k).SetFont(fBold).SetFontSize(9f).SetMargin(0).SetMultipliedLeading(1.22f), true));
            Paragraph p = new Paragraph().SetFontSize(9f).SetMargin(0).SetMultipliedLeading(1.22f);
            int nl = v.IndexOf('\n');
            if (nl > 0)
            {
                p.Add(new Text(v.Substring(0, nl)).SetFont(fBold).SetFontColor(colPrimaRiga));
                p.Add(new Text(v.Substring(nl)).SetFont(fReg));
            }
            else
            {
                p.Add(new Text(v).SetFont(fBold).SetFontColor(colPrimaRiga));
            }
            t.AddCell(CreaCella(p, false));
        }

        private static void RigaEsito(Table t, string k, string v, PdfFont fBold, PdfFont fReg, Color colEsito)
        {
            t.AddCell(CreaCella(new Paragraph(k).SetFont(fBold).SetFontSize(9f).SetMargin(0).SetMultipliedLeading(1.22f), true));
            Paragraph p = new Paragraph().SetFontSize(9f).SetMargin(0).SetMultipliedLeading(1.22f);
            int idx = v.IndexOf('—');
            if (idx > 0)
            {
                p.Add(new Text(v.Substring(0, idx + 1)).SetFont(fBold).SetFontColor(colEsito));
                p.Add(new Text(v.Substring(idx + 1)).SetFont(fReg).SetFontColor(colEsito));
            }
            else
            {
                p.Add(new Text(v).SetFont(fBold).SetFontColor(colEsito));
            }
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
