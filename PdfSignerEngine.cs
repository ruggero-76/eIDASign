using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using iText.Forms;
using iText.Forms.Fields;
using iText.Kernel.Geom;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Annot;
using iText.Kernel.Pdf.Xobject;
using iText.Signatures;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.Cms;
using Org.BouncyCastle.Asn1.Ess;
using Org.BouncyCastle.Asn1.Nist;
using Org.BouncyCastle.Asn1.Pkcs;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Cms;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509.Store;
using BcX509 = Org.BouncyCastle.X509;

namespace eIDASign
{
    public static class PdfSignerEngine
    {
        private class NonPdfASigner : PdfSigner
        {
            public NonPdfASigner(PdfReader reader, Stream outputStream, StampingProperties properties)
                : base(reader, outputStream, properties)
            {
            }

            protected override PdfDocument InitDocument(PdfReader reader, PdfWriter writer, StampingProperties properties)
            {
                return new PdfDocument(reader, writer, properties);
            }
        }

        private static PdfDictionary CreaPropBuildApp()
        {
            PdfDictionary appDict = new PdfDictionary();
            appDict.Put(PdfName.Name, new PdfName(Program.NomeEVersioneApp));
            PdfDictionary propBuild = new PdfDictionary();
            propBuild.Put(PdfName.App, appDict);
            return propBuild;
        }

        private static void ImpostaPropBuildSuFirma(PdfDocument pdfDoc, string fieldName)
        {
            try
            {
                SignatureUtil su = new SignatureUtil(pdfDoc);
                PdfSignature sig = su.GetSignature(fieldName);
                if (sig != null)
                {
                    sig.GetPdfObject().Put(PdfName.Prop_Build, CreaPropBuildApp());
                }
            }
            catch { }
        }

        public static void FirmaPAdES(
            string srcPdf, string destPdf, X509Certificate2 cert,
            string nomeFirmatario, string enteCertificatore, string serialeCert,
            string dataOraStr, string idFirma, string sha256PreFirma, DateTime signDate,
            string tsaUrl = null, string tsaUser = null, string tsaPass = null,
            List<int> pagineSelezionate = null)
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

            byte[] pdfBytes = File.ReadAllBytes(srcPdf);
            bool hasExistingSignatures = false;
            bool needsXrefFix = false;

            using (PdfReader probeReader = new PdfReader(new MemoryStream(pdfBytes)))
            using (PdfDocument probeDoc = new PdfDocument(probeReader))
            {
                SignatureUtil probeSu = new SignatureUtil(probeDoc);
                hasExistingSignatures = probeSu.GetSignatureNames().Count > 0;
                needsXrefFix = probeReader.HasRebuiltXref();
            }

            if (needsXrefFix && hasExistingSignatures)
            {
                byte[] repaired = TryFixLastStartXref(pdfBytes);
                if (repaired != null)
                {
                    using (PdfReader testReader = new PdfReader(new MemoryStream(repaired)))
                    using (PdfDocument testDoc = new PdfDocument(testReader))
                    {
                        if (!testReader.HasRebuiltXref())
                        {
                            pdfBytes = repaired;
                            needsXrefFix = false;
                        }
                    }
                }
            }

            try
            {
                if (needsXrefFix && hasExistingSignatures)
                {
                    FirmaPAdESIncrementalBridge(
                        pdfBytes, destPdf, cert, bcCert, chain,
                        nomeFirmatario, enteCertificatore, serialeCert,
                        dataOraStr, idFirma, sha256PreFirma, signDate,
                        tsaUrl, tsaUser, tsaPass, pagineSelezionate);
                    return;
                }

                using (PdfReader reader = new PdfReader(new MemoryStream(pdfBytes)))
                using (FileStream os = new FileStream(destPdf, FileMode.Create, FileAccess.Write))
                {
                    StampingProperties stampProps = new StampingProperties();
                    if (!needsXrefFix)
                        stampProps.UseAppendMode();

                    PdfSigner signer = new NonPdfASigner(reader, os, stampProps);
                    signer.SetSignDate(signDate);
                    signer.GetSignatureAppearance().SetSignatureCreator(Program.NomeEVersioneApp);

                    PdfDocument pdfDoc = signer.GetDocument();
                    int numPages = pdfDoc.GetNumberOfPages();

                    List<int> pagineTarget = CostruisciPagineTarget(pagineSelezionate, numPages);
                    int paginaPadre = pagineTarget[0];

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

                    pdfDoc.GetDocumentInfo().SetMoreInfo("Producer", Program.NomeEVersioneApp);

                    float lunghezzaDinamicaPt = SigilloGrafico.CalcolaLunghezzaBoxPt(nomeFirmatario, enteCertificatore, dataOraStr);
                    Dictionary<int, PosizioneSigillo> posPagine = new Dictionary<int, PosizioneSigillo>();
                    bool forzaInvisibile = false;
                    foreach (int p in pagineTarget)
                    {
                        PosizioneSigillo pos = SigilloGrafico.CalcolaPosizioneFirma(pdfDoc.GetPage(p), lunghezzaDinamicaPt, minDocW, minDocH);
                        posPagine[p] = pos;
                        if (pos.Invisibile) forzaInvisibile = true;
                    }
                    PosizioneSigillo posPaginaPadre = posPagine[paginaPadre];

                    if (forzaInvisibile)
                    {
                        signer.SetFieldName(fieldName);
                        PdfSignatureAppearance appearance = signer.GetSignatureAppearance();
                        appearance.SetReason("Firma Digitale eIDAS");
                        appearance.SetLocation("");
                        appearance.SetContact(nomeFirmatario);
                        appearance.SetPageRect(new Rectangle(0, 0, 0, 0));
                        appearance.SetPageNumber(paginaPadre);
                    }
                    else if (pagineTarget.Count == 1)
                    {
                        signer.SetFieldName(fieldName);
                        PdfSignatureAppearance appearance = signer.GetSignatureAppearance();
                        appearance.SetReason("Firma Digitale eIDAS");
                        appearance.SetLocation("");
                        appearance.SetContact(nomeFirmatario);
                        appearance.SetPageRect(posPaginaPadre.Rettangolo);
                        appearance.SetPageNumber(paginaPadre);

                        PdfFormXObject layer2 = appearance.GetLayer2();
                        SigilloGrafico.DisegnaSigillo(
                            pdfDoc, layer2, posPaginaPadre.Rettangolo.GetWidth(), posPaginaPadre.Rettangolo.GetHeight(),
                            posPaginaPadre.Ruotato,
                            nomeFirmatario, enteCertificatore, serialeCert, dataOraStr, idFirma, sha256PreFirma
                        );
                    }
                    else
                    {
                        PdfAcroForm acroForm = PdfAcroForm.GetAcroForm(pdfDoc, true);
                        PdfSignatureFormField sigField = PdfFormField.CreateSignature(pdfDoc);
                        sigField.SetFieldName(fieldName);
                        sigField.MakeIndirect(pdfDoc);

                        foreach (int p in pagineTarget)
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
                        appearance.SetPageRect(posPaginaPadre.Rettangolo);
                        appearance.SetPageNumber(paginaPadre);

                        PdfFormXObject layer2 = appearance.GetLayer2();
                        SigilloGrafico.DisegnaSigillo(
                            pdfDoc, layer2, posPaginaPadre.Rettangolo.GetWidth(), posPaginaPadre.Rettangolo.GetHeight(),
                            posPaginaPadre.Ruotato,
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
            catch
            {
                try { if (File.Exists(destPdf)) File.Delete(destPdf); } catch { }
                throw;
            }
        }

        private static List<int> CostruisciPagineTarget(List<int> pagineSelezionate, int numPages)
        {
            List<int> pagineTarget = new List<int>();
            if (pagineSelezionate != null && pagineSelezionate.Count > 0)
            {
                SortedSet<int> uniche = new SortedSet<int>();
                foreach (int p in pagineSelezionate)
                {
                    if (p >= 1 && p <= numPages)
                        uniche.Add(p);
                }
                pagineTarget.AddRange(uniche);
            }
            if (pagineTarget.Count == 0)
            {
                for (int p = 1; p <= numPages; p++)
                    pagineTarget.Add(p);
            }
            return pagineTarget;
        }

        private static void FirmaPAdESIncrementalBridge(
            byte[] origBytes, string destPdf, X509Certificate2 cert,
            BcX509.X509Certificate bcCert, BcX509.X509Certificate[] chain,
            string nomeFirmatario, string enteCertificatore, string serialeCert,
            string dataOraStr, string idFirma, string sha256PreFirma, DateTime signDate,
            string tsaUrl, string tsaUser, string tsaPass,
            List<int> pagineSelezionate = null)
        {
            int origMaxObj = 0;
            long prevStartXref = 0;
            using (PdfReader r0 = new PdfReader(new MemoryStream(origBytes)))
            using (PdfDocument d0 = new PdfDocument(r0))
            {
                origMaxObj = d0.GetNumberOfPdfObjects();
                prevStartXref = r0.GetLastXref();
            }

            byte[] rebuiltSigned;
            HashSet<int> updatedObjNums = new HashSet<int>();
            int rootObjNum = 1;
            int sigValueObjNum = 0;

            using (PdfReader r1 = new PdfReader(new MemoryStream(origBytes)))
            using (MemoryStream ms = new MemoryStream())
            {
                PdfSigner signer = new NonPdfASigner(r1, ms, new StampingProperties());
                signer.SetSignDate(signDate);
                signer.GetSignatureAppearance().SetSignatureCreator(Program.NomeEVersioneApp);

                PdfDocument pdfDoc = signer.GetDocument();
                int numPages = pdfDoc.GetNumberOfPages();
                List<int> pagineTarget = CostruisciPagineTarget(pagineSelezionate, numPages);
                int paginaPadre = pagineTarget[0];

                rootObjNum = pdfDoc.GetCatalog().GetPdfObject().GetIndirectReference().GetObjNumber();
                updatedObjNums.Add(rootObjNum);

                foreach (int p in pagineTarget)
                    updatedObjNums.Add(pdfDoc.GetPage(p).GetPdfObject().GetIndirectReference().GetObjNumber());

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

                pdfDoc.GetDocumentInfo().SetMoreInfo("Producer", Program.NomeEVersioneApp);

                float lunghezzaDinamicaPt = SigilloGrafico.CalcolaLunghezzaBoxPt(nomeFirmatario, enteCertificatore, dataOraStr);
                Dictionary<int, PosizioneSigillo> posPagine = new Dictionary<int, PosizioneSigillo>();
                bool forzaInvisibile = false;
                foreach (int p in pagineTarget)
                {
                    PosizioneSigillo pos = SigilloGrafico.CalcolaPosizioneFirma(pdfDoc.GetPage(p), lunghezzaDinamicaPt, minDocW, minDocH);
                    posPagine[p] = pos;
                    if (pos.Invisibile) forzaInvisibile = true;
                }
                PosizioneSigillo posPaginaPadre = posPagine[paginaPadre];

                PdfAcroForm acroForm = PdfAcroForm.GetAcroForm(pdfDoc, true);
                if (acroForm.GetPdfObject().GetIndirectReference() != null)
                    updatedObjNums.Add(acroForm.GetPdfObject().GetIndirectReference().GetObjNumber());

                if (forzaInvisibile)
                {
                    signer.SetFieldName(fieldName);
                    PdfSignatureAppearance appearance = signer.GetSignatureAppearance();
                    appearance.SetReason("Firma Digitale eIDAS");
                    appearance.SetLocation("");
                    appearance.SetContact(nomeFirmatario);
                    appearance.SetPageRect(new Rectangle(0, 0, 0, 0));
                    appearance.SetPageNumber(paginaPadre);
                }
                else if (pagineTarget.Count == 1)
                {
                    signer.SetFieldName(fieldName);
                    PdfSignatureAppearance appearance = signer.GetSignatureAppearance();
                    appearance.SetReason("Firma Digitale eIDAS");
                    appearance.SetLocation("");
                    appearance.SetContact(nomeFirmatario);
                    appearance.SetPageRect(posPaginaPadre.Rettangolo);
                    appearance.SetPageNumber(paginaPadre);

                    PdfFormXObject layer2 = appearance.GetLayer2();
                    SigilloGrafico.DisegnaSigillo(
                        pdfDoc, layer2, posPaginaPadre.Rettangolo.GetWidth(), posPaginaPadre.Rettangolo.GetHeight(),
                        posPaginaPadre.Ruotato,
                        nomeFirmatario, enteCertificatore, serialeCert, dataOraStr, idFirma, sha256PreFirma
                    );
                }
                else
                {
                    PdfSignatureFormField sigField = PdfFormField.CreateSignature(pdfDoc);
                    sigField.SetFieldName(fieldName);
                    sigField.MakeIndirect(pdfDoc);

                    foreach (int p in pagineTarget)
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
                    appearance.SetPageRect(posPaginaPadre.Rettangolo);
                    appearance.SetPageNumber(paginaPadre);

                    PdfFormXObject layer2 = appearance.GetLayer2();
                    SigilloGrafico.DisegnaSigillo(
                        pdfDoc, layer2, posPaginaPadre.Rettangolo.GetWidth(), posPaginaPadre.Rettangolo.GetHeight(),
                        posPaginaPadre.Ruotato,
                        nomeFirmatario, enteCertificatore, serialeCert, dataOraStr, idFirma, sha256PreFirma
                    );

                    PdfDictionary apDict = new PdfDictionary();
                    apDict.Put(PdfName.N, layer2.GetPdfObject());
                    foreach (PdfWidgetAnnotation w in sigField.GetWidgets())
                        w.Put(PdfName.AP, apDict);
                }

                IExternalSignature pksDummy = new X509Certificate2Signature(cert, "SHA-256");
                signer.SignDetached(pksDummy, chain, null, null, null, 0, PdfSigner.CryptoStandard.CADES);
                rebuiltSigned = ms.ToArray();
            }

            int maxFinalObj = 0;
            Dictionary<int, byte[]> rawObjects = new Dictionary<int, byte[]>();
            using (PdfReader r2 = new PdfReader(new MemoryStream(rebuiltSigned)))
            using (PdfDocument d2 = new PdfDocument(r2))
            {
                maxFinalObj = d2.GetNumberOfPdfObjects();
                for (int objNum = origMaxObj; objNum < maxFinalObj; objNum++)
                    updatedObjNums.Add(objNum);

                PdfDictionary catDict = d2.GetCatalog().GetPdfObject();
                PdfObject afObj = catDict.Get(PdfName.AcroForm);
                if (afObj != null && afObj.GetIndirectReference() != null)
                {
                    int afNum = afObj.GetIndirectReference().GetObjNumber();
                    updatedObjNums.Add(afNum);
                    PdfDictionary afDict = d2.GetPdfObject(afNum) as PdfDictionary;
                    if (afDict != null)
                    {
                        PdfArray fields = afDict.GetAsArray(PdfName.Fields);
                        if (fields != null)
                        {
                            for (int i = 0; i < fields.Size(); i++)
                            {
                                PdfObject fItem = fields.Get(i, false);
                                if (fItem != null && fItem.GetIndirectReference() != null)
                                    updatedObjNums.Add(fItem.GetIndirectReference().GetObjNumber());
                            }
                        }
                    }
                }

                SignatureUtil su2 = new SignatureUtil(d2);
                string lastSigName = su2.GetSignatureNames().Last();
                PdfDictionary sigV = su2.GetSignature(lastSigName).GetPdfObject();
                if (sigV.GetIndirectReference() != null)
                    sigValueObjNum = sigV.GetIndirectReference().GetObjNumber();

                foreach (int num in updatedObjNums.OrderBy(x => x))
                {
                    if (num <= 0 || num >= maxFinalObj) continue;
                    PdfObject pdfObj = d2.GetPdfObject(num);
                    if (pdfObj == null || pdfObj.IsNull()) continue;

                    byte[] objBytes = ExtractRawObjectFromBuffer(rebuiltSigned, num);
                    if (objBytes != null && objBytes.Length > 0)
                        rawObjects[num] = objBytes;
                }
            }

            const int sigHexCapacity = 32768;
            using (MemoryStream outMs = new MemoryStream())
            {
                outMs.Write(origBytes, 0, origBytes.Length);
                if (origBytes[origBytes.Length - 1] != (byte)'\n')
                    outMs.WriteByte((byte)'\n');

                Dictionary<int, long> newOffsets = new Dictionary<int, long>();
                long byteRangePos = -1;
                long contentsLessPos = -1;
                long contentsGreaterPos = -1;

                foreach (var kv in rawObjects.OrderBy(x => x.Key))
                {
                    int objNum = kv.Key;
                    byte[] body = kv.Value;
                    newOffsets[objNum] = outMs.Position;

                    if (objNum == sigValueObjNum)
                    {
                        string objStr = Encoding.GetEncoding("ISO-8859-1").GetString(body);
                        int brIdx = objStr.IndexOf("/ByteRange", StringComparison.Ordinal);
                        int brOpen = objStr.IndexOf('[', brIdx);
                        int brClose = objStr.IndexOf(']', brOpen);

                        int cIdx = objStr.IndexOf("/Contents", StringComparison.Ordinal);
                        int cOpen = objStr.IndexOf('<', cIdx);
                        int cClose = objStr.IndexOf('>', cOpen);

                        string brPlaceholder = "[0000000000 0000000000 0000000000 0000000000]";
                        string cPlaceholder = "<" + new string('0', sigHexCapacity) + ">";

                        string beforeBr = objStr.Substring(0, brOpen);
                        string betweenBrAndC = objStr.Substring(brClose + 1, cOpen - (brClose + 1));
                        string afterC = objStr.Substring(cClose + 1);

                        byte[] b1 = Encoding.GetEncoding("ISO-8859-1").GetBytes(beforeBr);
                        byteRangePos = outMs.Position + b1.Length;
                        outMs.Write(b1, 0, b1.Length);

                        byte[] bBr = Encoding.GetEncoding("ISO-8859-1").GetBytes(brPlaceholder);
                        outMs.Write(bBr, 0, bBr.Length);

                        byte[] b2 = Encoding.GetEncoding("ISO-8859-1").GetBytes(betweenBrAndC);
                        contentsLessPos = outMs.Position + b2.Length;
                        outMs.Write(b2, 0, b2.Length);

                        byte[] bC = Encoding.GetEncoding("ISO-8859-1").GetBytes(cPlaceholder);
                        outMs.Write(bC, 0, bC.Length);
                        contentsGreaterPos = outMs.Position;

                        byte[] b3 = Encoding.GetEncoding("ISO-8859-1").GetBytes(afterC);
                        outMs.Write(b3, 0, b3.Length);
                    }
                    else
                    {
                        outMs.Write(body, 0, body.Length);
                    }
                    outMs.WriteByte((byte)'\n');
                }

                long xrefStart = outMs.Position;
                StringBuilder sbXref = new StringBuilder();
                sbXref.Append("xref\n");

                List<int> sortedNums = newOffsets.Keys.OrderBy(x => x).ToList();
                int idx = 0;
                while (idx < sortedNums.Count)
                {
                    int startObj = sortedNums[idx];
                    int count = 1;
                    while (idx + count < sortedNums.Count && sortedNums[idx + count] == startObj + count)
                        count++;

                    sbXref.AppendFormat(CultureInfo.InvariantCulture, "{0} {1}\n", startObj, count);
                    for (int k = 0; k < count; k++)
                    {
                        long off = newOffsets[startObj + k];
                        sbXref.AppendFormat(CultureInfo.InvariantCulture, "{0:D10} 00000 n \n", off);
                    }
                    idx += count;
                }

                int totalSize = Math.Max(maxFinalObj, sortedNums.Last() + 1);
                sbXref.Append("trailer\n<<\n");
                sbXref.AppendFormat(CultureInfo.InvariantCulture, "/Size {0}\n", totalSize);
                sbXref.AppendFormat(CultureInfo.InvariantCulture, "/Root {0} 0 R\n", rootObjNum);
                if (prevStartXref > 0)
                    sbXref.AppendFormat(CultureInfo.InvariantCulture, "/Prev {0}\n", prevStartXref);
                sbXref.Append(">>\nstartxref\n");
                sbXref.AppendFormat(CultureInfo.InvariantCulture, "{0}\n%%EOF\n", xrefStart);

                byte[] xrefBytes = Encoding.ASCII.GetBytes(sbXref.ToString());
                outMs.Write(xrefBytes, 0, xrefBytes.Length);

                byte[] finalBuf = outMs.ToArray();
                long part1Len = contentsLessPos;
                long part2Start = contentsGreaterPos;
                long part2Len = finalBuf.Length - part2Start;

                string realBr = string.Format(
                    CultureInfo.InvariantCulture,
                    "[0 {0} {1} {2}]",
                    part1Len, part2Start, part2Len
                ).PadRight(46, ' ');

                byte[] realBrBytes = Encoding.ASCII.GetBytes(realBr);
                Buffer.BlockCopy(realBrBytes, 0, finalBuf, (int)byteRangePos, realBrBytes.Length);

                byte[] signedDataDigest;
                using (SHA256 sha = SHA256.Create())
                {
                    sha.TransformBlock(finalBuf, 0, (int)part1Len, null, 0);
                    sha.TransformFinalBlock(finalBuf, (int)part2Start, (int)part2Len);
                    signedDataDigest = sha.Hash;
                }

                byte[] pkcs7Sig = CreaFirmaCadesDetachedPerPdf(signedDataDigest, cert, bcCert, chain, signDate, tsaUrl, tsaUser, tsaPass);
                string hexSig = BitConverter.ToString(pkcs7Sig).Replace("-", "");
                if (hexSig.Length > sigHexCapacity)
                    throw new InvalidOperationException("Firma crittografica troppo grande per il contenitore PAdES.");

                byte[] hexBytes = Encoding.ASCII.GetBytes(hexSig);
                Buffer.BlockCopy(hexBytes, 0, finalBuf, (int)contentsLessPos + 1, hexBytes.Length);

                File.WriteAllBytes(destPdf, finalBuf);
            }
        }

        private static byte[] ExtractRawObjectFromBuffer(byte[] buf, int objNum)
        {
            string latin = Encoding.GetEncoding("ISO-8859-1").GetString(buf);
            string marker = "\n" + objNum.ToString(CultureInfo.InvariantCulture) + " 0 obj";
            int pos = latin.LastIndexOf(marker, StringComparison.Ordinal);
            if (pos >= 0) pos += 1;
            else if (latin.StartsWith(objNum.ToString(CultureInfo.InvariantCulture) + " 0 obj", StringComparison.Ordinal))
                pos = 0;
            else return null;

            int endObj = latin.IndexOf("endobj", pos, StringComparison.Ordinal);
            if (endObj < 0) return null;
            int len = (endObj + 6) - pos;
            byte[] res = new byte[len];
            Buffer.BlockCopy(buf, pos, res, 0, len);
            return res;
        }

        private static byte[] CreaFirmaCadesDetachedPerPdf(
            byte[] contentDigestSha256, X509Certificate2 winCert,
            BcX509.X509Certificate bcCert, BcX509.X509Certificate[] chain,
            DateTime signDate, string tsaUrl, string tsaUser, string tsaPass)
        {
            CmsSignedDataGenerator gen = new CmsSignedDataGenerator();

            Asn1EncodableVector signedAttrs = new Asn1EncodableVector();
            signedAttrs.Add(new Org.BouncyCastle.Asn1.Cms.Attribute(
                CmsAttributes.ContentType, new DerSet(PkcsObjectIdentifiers.Data)));
            signedAttrs.Add(new Org.BouncyCastle.Asn1.Cms.Attribute(
                CmsAttributes.MessageDigest, new DerSet(new DerOctetString(contentDigestSha256))));
            signedAttrs.Add(new Org.BouncyCastle.Asn1.Cms.Attribute(
                CmsAttributes.SigningTime, new DerSet(new Org.BouncyCastle.Asn1.Cms.Time(signDate.ToUniversalTime()))));

            byte[] certHash;
            using (SHA256 sha = SHA256.Create())
                certHash = sha.ComputeHash(bcCert.GetEncoded());

            EssCertIDv2 essCert = new EssCertIDv2(
                new AlgorithmIdentifier(NistObjectIdentifiers.IdSha256), certHash);
            SigningCertificateV2 scv2 = new SigningCertificateV2(new EssCertIDv2[] { essCert });
            signedAttrs.Add(new Org.BouncyCastle.Asn1.Cms.Attribute(
                PkcsObjectIdentifiers.IdAASigningCertificateV2, new DerSet(scv2)));

            Org.BouncyCastle.Asn1.Cms.AttributeTable signedAttrTable = new Org.BouncyCastle.Asn1.Cms.AttributeTable(signedAttrs);
            DefaultSignedAttributeTableGenerator signedAttrGen = new DefaultSignedAttributeTableGenerator(signedAttrTable);

            IExternalSignature extSig = new X509Certificate2Signature(winCert, "SHA-256");
            ISignatureFactory sigFactory = new ExternalSignatureFactory(extSig);

            gen.AddSignerInfoGenerator(
                new SignerInfoGeneratorBuilder()
                    .WithSignedAttributeGenerator(signedAttrGen)
                    .Build(sigFactory, bcCert));

            IX509Store certStore = X509StoreFactory.Create("Certificate/Collection", new X509CollectionStoreParameters(chain));
            gen.AddCertificates(certStore);

            CmsSignedData signedData = gen.Generate((CmsProcessable)null, false);

            if (!string.IsNullOrWhiteSpace(tsaUrl))
            {
                string u = string.IsNullOrWhiteSpace(tsaUser) ? null : tsaUser.Trim();
                string p = string.IsNullOrWhiteSpace(tsaPass) ? null : tsaPass;
                TSAClientBouncyCastle tsaClient = new TSAClientBouncyCastle(tsaUrl.Trim(), u, p);

                SignerInformationStore signers = signedData.GetSignerInfos();
                List<SignerInformation> updatedSigners = new List<SignerInformation>();
                foreach (SignerInformation si in signers.GetSigners())
                {
                    byte[] sigBytes = si.GetSignature();
                    byte[] tsDigest;
                    using (SHA256 sha = SHA256.Create())
                        tsDigest = sha.ComputeHash(sigBytes);

                    byte[] tsToken = tsaClient.GetTimeStampToken(tsDigest);
                    Asn1EncodableVector unsignedAttrs = new Asn1EncodableVector();
                    unsignedAttrs.Add(new Org.BouncyCastle.Asn1.Cms.Attribute(
                        PkcsObjectIdentifiers.IdAASignatureTimeStampToken,
                        new DerSet(Asn1Object.FromByteArray(tsToken))));

                    updatedSigners.Add(SignerInformation.ReplaceUnsignedAttributes(
                        si, new Org.BouncyCastle.Asn1.Cms.AttributeTable(unsignedAttrs)));
                }
                signedData = CmsSignedData.ReplaceSigners(signedData, new SignerInformationStore(updatedSigners));
            }

            return signedData.GetEncoded();
        }

        private class ExternalSignatureFactory : ISignatureFactory
        {
            private readonly IExternalSignature _ext;
            public ExternalSignatureFactory(IExternalSignature ext) { _ext = ext; }
            public object AlgorithmDetails
            {
                get { return new AlgorithmIdentifier(PkcsObjectIdentifiers.Sha256WithRsaEncryption, DerNull.Instance); }
            }
            public IStreamCalculator CreateCalculator()
            {
                return new ExternalStreamCalculator(_ext);
            }
        }

        private class ExternalStreamCalculator : IStreamCalculator
        {
            private readonly IExternalSignature _ext;
            private readonly MemoryStream _ms = new MemoryStream();
            public ExternalStreamCalculator(IExternalSignature ext) { _ext = ext; }
            public Stream Stream
            {
                get { return _ms; }
            }
            public object GetResult()
            {
                return new SimpleBlockResult(_ext.Sign(_ms.ToArray()));
            }
        }

        private class SimpleBlockResult : IBlockResult
        {
            private readonly byte[] _sig;
            public SimpleBlockResult(byte[] sig) { _sig = sig; }
            public byte[] Collect()
            {
                return _sig;
            }
            public int Collect(byte[] destination, int offset)
            {
                Array.Copy(_sig, 0, destination, offset, _sig.Length);
                return _sig.Length;
            }
        }

        private static byte[] TryFixLastStartXref(byte[] pdfBytes)
        {
            try
            {
                string tailText = Encoding.ASCII.GetString(pdfBytes);
                int lastStartXref = tailText.LastIndexOf("startxref", StringComparison.Ordinal);
                if (lastStartXref < 0) return null;

                List<int> candidates = new List<int>();
                int searchPos = lastStartXref;
                while (searchPos > 0)
                {
                    int idxN = tailText.LastIndexOf("\nxref", searchPos, StringComparison.Ordinal);
                    int idxR = tailText.LastIndexOf("\rxref", searchPos, StringComparison.Ordinal);
                    int idx = Math.Max(idxN, idxR);
                    if (idx < 0) break;
                    candidates.Add(idx + 1);
                    searchPos = idx - 1;
                }

                foreach (int cand in candidates)
                {
                    string newTail = "startxref\n" + cand.ToString() + "\n%%EOF\n";
                    byte[] newTailBytes = Encoding.ASCII.GetBytes(newTail);
                    byte[] result = new byte[lastStartXref + newTailBytes.Length];
                    Buffer.BlockCopy(pdfBytes, 0, result, 0, lastStartXref);
                    Buffer.BlockCopy(newTailBytes, 0, result, lastStartXref, newTailBytes.Length);
                    try
                    {
                        using (PdfReader tr = new PdfReader(new MemoryStream(result)))
                        using (PdfDocument td = new PdfDocument(tr))
                        {
                            if (!tr.HasRebuiltXref())
                                return result;
                        }
                    }
                    catch { }
                }
                return null;
            }
            catch { return null; }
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
                byte[] origBytes = File.ReadAllBytes(signedPdf);
                bool needsBridge = false;
                int origMaxObj = 0;
                long prevStartXref = 0;

                using (PdfReader probeR = new PdfReader(new MemoryStream(origBytes)))
                using (PdfDocument probeD = new PdfDocument(probeR))
                {
                    needsBridge = probeR.HasRebuiltXref();
                    origMaxObj = probeD.GetNumberOfPdfObjects();
                    prevStartXref = probeR.GetLastXref();
                }

                if (!needsBridge)
                {
                    using (PdfReader reader = new PdfReader(new MemoryStream(origBytes)))
                    using (FileStream os = new FileStream(ltvPdf, FileMode.Create, FileAccess.Write))
                    using (PdfDocument pdfDoc = new PdfDocument(reader, new PdfWriter(os), new StampingProperties().UseAppendMode()))
                    {
                        pdfDoc.GetDocumentInfo().SetMoreInfo("Producer", Program.NomeEVersioneApp);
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
                    return false;
                }

                byte[] rebuiltLtv = null;
                int rootObjNum = 1;
                using (PdfReader r1 = new PdfReader(new MemoryStream(origBytes)))
                using (MemoryStream ms = new MemoryStream())
                using (PdfDocument pdfDoc = new PdfDocument(r1, new PdfWriter(ms)))
                {
                    rootObjNum = pdfDoc.GetCatalog().GetPdfObject().GetIndirectReference().GetObjNumber();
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
                    if (!ok) return false;
                    v.Merge();
                    pdfDoc.Close();
                    rebuiltLtv = ms.ToArray();
                }

                int maxFinalObj = 0;
                Dictionary<int, byte[]> rawObjects = new Dictionary<int, byte[]>();
                HashSet<int> targetObjs = new HashSet<int> { rootObjNum };

                using (PdfReader r2 = new PdfReader(new MemoryStream(rebuiltLtv)))
                using (PdfDocument d2 = new PdfDocument(r2))
                {
                    maxFinalObj = d2.GetNumberOfPdfObjects();
                    for (int objNum = origMaxObj; objNum < maxFinalObj; objNum++)
                        targetObjs.Add(objNum);

                    PdfDictionary catDict = d2.GetCatalog().GetPdfObject();
                    PdfObject dssObj = catDict.Get(PdfName.DSS);
                    if (dssObj != null && dssObj.GetIndirectReference() != null)
                        targetObjs.Add(dssObj.GetIndirectReference().GetObjNumber());

                    foreach (int num in targetObjs.OrderBy(x => x))
                    {
                        if (num <= 0 || num >= maxFinalObj) continue;
                        PdfObject pdfObj = d2.GetPdfObject(num);
                        if (pdfObj == null || pdfObj.IsNull()) continue;
                        byte[] objBytes = ExtractRawObjectFromBuffer(rebuiltLtv, num);
                        if (objBytes != null && objBytes.Length > 0)
                            rawObjects[num] = objBytes;
                    }
                }

                if (rawObjects.Count == 0) return false;

                using (MemoryStream outMs = new MemoryStream())
                {
                    outMs.Write(origBytes, 0, origBytes.Length);
                    if (origBytes[origBytes.Length - 1] != (byte)'\n')
                        outMs.WriteByte((byte)'\n');

                    Dictionary<int, long> newOffsets = new Dictionary<int, long>();
                    foreach (var kv in rawObjects.OrderBy(x => x.Key))
                    {
                        newOffsets[kv.Key] = outMs.Position;
                        outMs.Write(kv.Value, 0, kv.Value.Length);
                        outMs.WriteByte((byte)'\n');
                    }

                    long xrefStart = outMs.Position;
                    StringBuilder sbXref = new StringBuilder();
                    sbXref.Append("xref\n");
                    List<int> sortedNums = newOffsets.Keys.OrderBy(x => x).ToList();
                    int idx = 0;
                    while (idx < sortedNums.Count)
                    {
                        int startObj = sortedNums[idx];
                        int count = 1;
                        while (idx + count < sortedNums.Count && sortedNums[idx + count] == startObj + count)
                            count++;
                        sbXref.AppendFormat(CultureInfo.InvariantCulture, "{0} {1}\n", startObj, count);
                        for (int k = 0; k < count; k++)
                            sbXref.AppendFormat(CultureInfo.InvariantCulture, "{0:D10} 00000 n \n", newOffsets[startObj + k]);
                        idx += count;
                    }

                    int totalSize = Math.Max(maxFinalObj, sortedNums.Last() + 1);
                    sbXref.Append("trailer\n<<\n");
                    sbXref.AppendFormat(CultureInfo.InvariantCulture, "/Size {0}\n", totalSize);
                    sbXref.AppendFormat(CultureInfo.InvariantCulture, "/Root {0} 0 R\n", rootObjNum);
                    if (prevStartXref > 0)
                        sbXref.AppendFormat(CultureInfo.InvariantCulture, "/Prev {0}\n", prevStartXref);
                    sbXref.Append(">>\nstartxref\n");
                    sbXref.AppendFormat(CultureInfo.InvariantCulture, "{0}\n%%EOF\n", xrefStart);

                    byte[] xrefBytes = Encoding.ASCII.GetBytes(sbXref.ToString());
                    outMs.Write(xrefBytes, 0, xrefBytes.Length);
                    File.WriteAllBytes(ltvPdf, outMs.ToArray());
                    return true;
                }
            }
            catch { }
            return false;
        }
    }
}
