using System;
using System.Collections.Generic;
using System.IO;
using iText.Barcodes;
using iText.IO.Font;
using iText.IO.Font.Constants;
using iText.Kernel.Colors;
using iText.Kernel.Font;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Annot;
using iText.Kernel.Pdf.Canvas;
using iText.Kernel.Pdf.Xobject;

namespace eIDASign
{
    public class PosizioneSigillo
    {
        public Rectangle Rettangolo;
        public bool Ruotato;
        public bool Invisibile;
    }

    public static class SigilloGrafico
    {
        const float CM = 28.3464567f;
        const float SPESSORE_CM = 0.8f;
        const float MIN_CM = 4.5f;
        const float MAX_CM = 9.0f;
        const float BORDO_CM = 0.3f;
        const float PASSO_CM = 0.2f;
        const float STACCO_CM = 0.3f;
        const float SUP_MIN_CM = 2.0f;
        const float ORIZZ_MARG_CM = 2.5f;
        const float FONT_PT = 8.0f;

        static PdfFont CaricaFont(string locale, string sistema)
        {
            string d1 = AppDomain.CurrentDomain.BaseDirectory;
            string d2 = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            string p1 = System.IO.Path.Combine(d1, locale);
            if (File.Exists(p1)) return PdfFontFactory.CreateFont(p1, PdfEncodings.WINANSI, PdfFontFactory.EmbeddingStrategy.FORCE_EMBEDDED);
            string p2 = System.IO.Path.Combine(d2, locale);
            if (File.Exists(p2)) return PdfFontFactory.CreateFont(p2, PdfEncodings.WINANSI, PdfFontFactory.EmbeddingStrategy.FORCE_EMBEDDED);
            string p3 = System.IO.Path.Combine(d2, sistema);
            if (File.Exists(p3)) return PdfFontFactory.CreateFont(p3, PdfEncodings.WINANSI, PdfFontFactory.EmbeddingStrategy.FORCE_EMBEDDED);
            return PdfFontFactory.CreateFont(StandardFonts.HELVETICA);
        }

        public static float CalcolaLunghezzaBoxPt(string nome, string ente, string dataOra)
        {
            PdfFont fReg = CaricaFont("ARIALN.TTF", "arial.ttf");
            PdfFont fBold = CaricaFont("ARIALNB.TTF", "arialbd.ttf");
            float startX = (SPESSORE_CM * CM) + 3.0f;
            float w1 = fReg.GetWidth("Firmato da   " + dataOra, FONT_PT) + fBold.GetWidth(nome, FONT_PT);
            float w2 = fReg.GetWidth("Certificatore: " + ente, FONT_PT);
            float len = startX + Math.Max(w1, w2) + 4.0f;
            return Math.Max(MIN_CM * CM, Math.Min(MAX_CM * CM, len));
        }

        public static PosizioneSigillo CalcolaPosizioneFirma(PdfPage page, float lenPt, float minDocW, float minDocH)
        {
            Rectangle ps = page.GetPageSize();
            float sp = SPESSORE_CM * CM, bd = BORDO_CM * CM, passo = PASSO_CM * CM, stacco = STACCO_CM * CM;
            float effW = Math.Min(ps.GetWidth(), minDocW);
            float effH = Math.Min(ps.GetHeight(), minDocH);
            float supMax = ps.GetBottom() + effH - (SUP_MIN_CM * CM);

            List<Rectangle> esistenti = new List<Rectangle>();
            foreach (PdfAnnotation a in page.GetAnnotations())
            {
                if (PdfName.Widget.Equals(a.GetSubtype()))
                {
                    Rectangle r = a.GetRectangle().ToRectangle();
                    if (r != null && r.GetWidth() > 1f && r.GetHeight() > 1f) esistenti.Add(r);
                }
            }

            // 1. Due colonne verticali a destra (+90°), ancorate all'angolo inferiore destro e vincolate all'altezza minima del fascicolo
            for (int col = 0; col < 2; col++)
            {
                float x = ps.GetRight() - bd - sp - (col * (sp + stacco));
                float y = ps.GetBottom() + bd;
                while (y + lenPt <= supMax)
                {
                    Rectangle cand = new Rectangle(x, y, sp, lenPt);
                    Rectangle hit = TrovaCollisione(cand, esistenti);
                    if (hit == null) return new PosizioneSigillo { Rettangolo = cand, Ruotato = true, Invisibile = false };
                    y = hit.GetTop() + passo;
                }
            }

            // 2. Due file orizzontali in basso (0°), partendo da 2.5 cm dal bordo destro verso sinistra e vincolate alla larghezza minima del fascicolo
            float xMax = ps.GetRight() - (ORIZZ_MARG_CM * CM);
            float xMin = ps.GetRight() - effW + (ORIZZ_MARG_CM * CM);
            for (int fila = 0; fila < 2; fila++)
            {
                float y = ps.GetBottom() + bd + (fila * (sp + stacco));
                float x = xMax - lenPt;
                while (x >= xMin)
                {
                    Rectangle cand = new Rectangle(x, y, lenPt, sp);
                    Rectangle hit = TrovaCollisione(cand, esistenti);
                    if (hit == null) return new PosizioneSigillo { Rettangolo = cand, Ruotato = false, Invisibile = false };
                    x = hit.GetLeft() - passo - lenPt;
                }
            }

            // 3. Oltre la 4a fila: firma invisibile
            return new PosizioneSigillo { Rettangolo = new Rectangle(0, 0, 0, 0), Ruotato = false, Invisibile = true };
        }

        static Rectangle TrovaCollisione(Rectangle c, List<Rectangle> list)
        {
            foreach (Rectangle b in list)
            {
                if (!(c.GetRight() <= b.GetLeft() + 1.5f || c.GetLeft() >= b.GetRight() - 1.5f ||
                      c.GetTop() <= b.GetBottom() + 1.5f || c.GetBottom() >= b.GetTop() - 1.5f))
                    return b;
            }
            return null;
        }

        public static void DisegnaSigillo(
            PdfDocument pdfDoc, PdfFormXObject xObj, float boxW, float boxH, bool ruotato,
            string nome, string ente, string seriale, string dataOra, string idFirma, string sha256)
        {
            PdfFont fReg = CaricaFont("ARIALN.TTF", "arial.ttf");
            PdfFont fBold = CaricaFont("ARIALNB.TTF", "arialbd.ttf");
            PdfCanvas canvas = new PdfCanvas(xObj, pdfDoc);
            canvas.SaveState();

            float len = ruotato ? boxH : boxW;
            float alt = ruotato ? boxW : boxH;

            // 1. Disegno dell'icona (DataMatrix o Ceralacca) sempre dritta a 0°
            if (Program.USA_DATAMATRIX)
            {
                string payload = "FIRMATARIO: " + nome + "\nDATA: " + dataOra + "\nENTE: " + ente + "\nSERIALE: " + seriale + "\nID: " + idFirma + "\nSHA256: " + sha256;
                BarcodeDataMatrix dm = new BarcodeDataMatrix();
                dm.SetCode(payload);
                PdfFormXObject dmX = dm.CreateFormXObject(ColorConstants.BLACK, pdfDoc);
                float sc = Math.Min((alt - 2f) / dmX.GetWidth(), (alt - 2f) / dmX.GetHeight());
                canvas.AddXObjectWithTransformationMatrix(dmX, sc, 0, 0, sc, 1f, 1f);
            }
            else
            {
                string logoPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Ceralacca_e.pdf");
                if (File.Exists(logoPath))
                {
                    using (PdfReader lr = new PdfReader(logoPath))
                    using (PdfDocument ld = new PdfDocument(lr))
                    {
                        PdfFormXObject lx = ld.GetFirstPage().CopyAsFormXObject(pdfDoc);
                        float sc = Math.Min(alt / lx.GetWidth(), alt / lx.GetHeight());
                        canvas.AddXObjectWithTransformationMatrix(lx, sc, 0, 0, sc, 0, 0);
                    }
                }
            }

            // 2. Rotazione di +90° applicata solo alle 2 righe di testo nei box verticali
            if (ruotato) canvas.ConcatMatrix(0, 1, -1, 0, boxW, 0);

            float startX = alt + 3.0f;
            float disp = len - startX - 1.5f;
            string r1A = "Firmato da ", r1B = nome, r1C = "  " + dataOra;
            string r2 = "Certificatore: " + ente;

            float fs = FONT_PT;
            while (fs > 4.5f)
            {
                if (fReg.GetWidth(r1A + r1C, fs) + fBold.GetWidth(r1B, fs) <= disp && fReg.GetWidth(r2, fs) <= disp) break;
                fs -= 0.2f;
            }

            // Centratura verticale simmetrica delle 2 righe rispetto all'altezza del sigillo (alt)
            float capH = fs * 0.72f;
            float gapRighe = fs * 0.45f;
            float bloccoH = (2f * capH) + gapRighe;
            float yRiga2 = (alt - bloccoH) / 2f;
            float yRiga1 = yRiga2 + capH + gapRighe;

            canvas.BeginText();
            canvas.SetFillColor(ColorConstants.BLACK);
            canvas.SetFontAndSize(fReg, fs);
            canvas.MoveText(startX, yRiga1);
            canvas.ShowText(r1A);
            canvas.SetFontAndSize(fBold, fs);
            canvas.ShowText(r1B);
            canvas.SetFontAndSize(fReg, fs);
            canvas.ShowText(r1C);
            canvas.EndText();

            canvas.BeginText();
            canvas.SetFillColor(ColorConstants.BLACK);
            canvas.SetFontAndSize(fReg, fs);
            canvas.MoveText(startX, yRiga2);
            canvas.ShowText(r2);
            canvas.EndText();

            canvas.RestoreState();
        }
    }
}
