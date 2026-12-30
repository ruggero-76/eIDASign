using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Security;
using BcX509 = Org.BouncyCastle.X509;

namespace eIDASign
{
    public static class XadesVerifier
    {
        private class UniversalXadesSignedXml : SignedXml
        {
            public UniversalXadesSignedXml(XmlDocument document) : base(document) { }

            public override XmlElement GetIdElement(XmlDocument document, string idValue)
            {
                XmlElement el = base.GetIdElement(document, idValue);
                if (el != null) return el;
                return document.SelectSingleNode("//*[@Id='" + idValue + "' or @ID='" + idValue + "' or @id='" + idValue + "']") as XmlElement;
            }
        }

        public static List<InfoFirmaVerificata> AnalizzaXml(string srcXml, DateTime dataVer)
        {
            List<InfoFirmaVerificata> lista = new List<InfoFirmaVerificata>();
            byte[] rawFileBytes = File.ReadAllBytes(srcXml);
            XmlDocument xmlDoc = new XmlDocument { PreserveWhitespace = true };
            using (MemoryStream ms = new MemoryStream(rawFileBytes))
                xmlDoc.Load(ms);

            XmlNodeList sigNodes = xmlDoc.SelectNodes("//*[local-name()='Signature']");
            if (sigNodes == null) return lista;

            int idx = 1;
            foreach (XmlNode sigNode in sigNodes)
            {
                XmlElement sigEl = sigNode as XmlElement;
                if (sigEl == null) continue;
                X509Certificate2 c2 = EstraiCertificatoXml(sigEl);
                if (c2 == null) continue;

                BcX509.X509Certificate bcCert = DotNetUtilities.FromX509Certificate(c2);
                EutlVerificationOutcome eutlRes = EutlManager.VerificaCertificatoFirma(c2, bcCert, dataVer);

                string diag;
                bool okInt = VerificaCrittograficaUniversaleXades(rawFileBytes, xmlDoc, sigEl, c2, bcCert, out diag);
                DateTime? dtSig = EstraiSigningTimeXades(sigEl);
                string statoFirma = dtSig.HasValue ? dtSig.Value.ToString("dd.MM.yyyy HH:mm:ss") + (dtSig.Value >= c2.NotBefore && dtSig.Value <= c2.NotAfter ? " [Valido alla firma]" : " [NON valido alla firma]") : "Data non incorporata nel nodo XAdES (Verifica riferita alla data selezionata)";

                bool isQualificata = eutlRes.IsQualificato && !eutlRes.IsRevocatoInEutl;
                string livelloBase = isQualificata
                    ? "Firma Elettronica Qualificata (FEQ — Art. 25 Reg. UE 910/2014)"
                    : "Firma Elettronica Avanzata (FEA — Art. 26 Reg. UE 910/2014 e Art. 21 CAD)";

                string esitoBase = !okInt
                    ? "NON VALIDA — Documento XML alterato o firma corrotta" + diag
                    : (eutlRes.IsRevocatoInEutl
                        ? "NON VALIDA — Prestatore/Certificato revocato o non più attivo nella EUTL"
                        : "VALIDA — Integrità crittografica della firma XML/XAdES verificata");

                InfoFirmaVerificata info = new InfoFirmaVerificata
                {
                    NomeCampo = "Firmatario_XAdES_" + idx,
                    Firmatario = TsaVerifierHelper.FormattaFirmatarioConCodice(c2, CertHelper.EstraiNomeFirmatario(c2)),
                    Ente = TsaVerifierHelper.FormattaEnteConVatIt(c2, true, CertHelper.EstraiEnteCertificatore(c2)),
                    Seriale = c2.SerialNumber,
                    EsitoStr = esitoBase,
                    LivelloStr = livelloBase,
                    StatoFirmaStr = statoFirma,
                    StatoVerificaStr = dataVer >= c2.NotBefore && dataVer <= c2.NotAfter ? "ATTIVO (Valido dal " + c2.NotBefore.ToString("dd.MM.yyyy") + " al " + c2.NotAfter.ToString("dd.MM.yyyy") + ")" : "SCADUTO il " + c2.NotAfter.ToString("dd.MM.yyyy"),
                    CatenaCa = VerificaEngine.CostruisciCatenaCaPulita(c2),
                    UrlCa = VerificaEngine.EstraiUrlCaPuliti(bcCert),
                    EutlVerificaStr = eutlRes.TestoRigaReport,
                    EutlColore = eutlRes.ColoreCategoria,
                    EutlRevocato = eutlRes.IsRevocatoInEutl,
                    EutlNonCensita = (eutlRes.ColoreCategoria == "AMBRA"),
                    EutlNomeLista = eutlRes.NomeListaNazionale
                };
                CadesXadesTsaHelper.AnalizzaTsaEProfiloXades(sigEl, dataVer, info);
                lista.Add(info);
                idx++;
            }
            return lista;
        }

        private static bool VerificaCrittograficaUniversaleXades(byte[] rawFileBytes, XmlDocument xmlDoc, XmlElement sigEl, X509Certificate2 c2, BcX509.X509Certificate bcCert, out string diag)
        {
            diag = "";
            if (!VerificaCertDigestXades(sigEl, bcCert, out diag))
                return false;

            XmlNodeList allSigs = xmlDoc.SelectNodes("//*[local-name()='Signature']");
            bool isSingleSig = (allSigs != null && allSigs.Count == 1);

            if (isSingleSig)
            {
                try
                {
                    UniversalXadesSignedXml signedXml = new UniversalXadesSignedXml(xmlDoc);
                    signedXml.LoadXml(sigEl);
                    if (signedXml.CheckSignature(c2, true))
                        return true;
                }
                catch { }
            }

            return VerificaFallbackUniversale(rawFileBytes, xmlDoc, sigEl, c2, bcCert, out diag);
        }

        private static bool VerificaCertDigestXades(XmlElement sigEl, BcX509.X509Certificate bcCert, out string diag)
        {
            diag = "";
            try
            {
                XmlElement certNode = sigEl.SelectSingleNode(".//*[local-name()='SigningCertificate']/*[local-name()='Cert'][1]") as XmlElement;
                if (certNode == null) return true;

                XmlElement cdEl = certNode.SelectSingleNode("*[local-name()='CertDigest']") as XmlElement;
                if (cdEl == null) return true;

                XmlElement dmEl = TrovaFiglio(cdEl, "DigestMethod");
                XmlElement dvEl = TrovaFiglio(cdEl, "DigestValue");
                if (dvEl == null) return true;

                string dmAlg = dmEl != null ? dmEl.GetAttribute("Algorithm").ToLowerInvariant() : "";
                string expectedB64 = dvEl.InnerText.Trim();
                byte[] certEncoded = bcCert.GetEncoded();
                byte[] actualHash = dmAlg.Contains("sha1")
                    ? SHA1.Create().ComputeHash(certEncoded)
                    : SHA256.Create().ComputeHash(certEncoded);

                if (Convert.ToBase64String(actualHash) != expectedB64)
                {
                    diag = " [SigningCertificate CertDigest=KO]";
                    return false;
                }
            }
            catch { }
            return true;
        }

        private static bool VerificaFallbackUniversale(byte[] rawFileBytes, XmlDocument xmlDoc, XmlElement sigEl, X509Certificate2 c2, BcX509.X509Certificate bcCert, out string diag)
        {
            diag = "";
            try
            {
                XmlElement siEl = TrovaFiglio(sigEl, "SignedInfo");
                XmlElement svEl = TrovaFiglio(sigEl, "SignatureValue");
                if (siEl == null || svEl == null) { diag = " [No SignedInfo/SignatureValue]"; return false; }

                byte[] sigBytes = Convert.FromBase64String(svEl.InnerText.Trim());
                XmlElement cmEl = TrovaFiglio(siEl, "CanonicalizationMethod");
                string cmAlg = cmEl != null ? cmEl.GetAttribute("Algorithm").ToLowerInvariant() : "";
                XmlElement smEl = TrovaFiglio(siEl, "SignatureMethod");
                string smAlg = smEl != null ? smEl.GetAttribute("Algorithm").ToLowerInvariant() : "";
                string bcAlg = smAlg.Contains("ecdsa")
                    ? (smAlg.Contains("sha1") ? "SHA1withECDSA" : "SHA256withECDSA")
                    : (smAlg.Contains("sha1") ? "SHA1withRSA" : "SHA256withRSA");

                string rawText = Encoding.UTF8.GetString(rawFileBytes);
                bool sigOk = false;
                foreach (byte[] candidateSi in GeneraVariantiCanonicheNodoRigide(siEl, cmAlg, c2))
                {
                    ISigner signer = SignerUtilities.GetSigner(bcAlg);
                    signer.Init(false, bcCert.GetPublicKey());
                    signer.BlockUpdate(candidateSi, 0, candidateSi.Length);
                    if (signer.VerifySignature(sigBytes)) { sigOk = true; break; }
                }
                if (!sigOk) { diag = " [SigValue=KO]"; return false; }

                XmlNodeList refNodes = siEl.SelectNodes(".//*[local-name()='Reference']");
                int refIdx = 0;
                if (refNodes != null)
                {
                    foreach (XmlNode n in refNodes)
                    {
                        XmlElement refEl = n as XmlElement;
                        if (refEl == null) continue;
                        refIdx++;
                        string uri = refEl.GetAttribute("URI");
                        XmlElement dvEl = TrovaFiglio(refEl, "DigestValue");
                        XmlElement dmEl = TrovaFiglio(refEl, "DigestMethod");
                        if (dvEl == null) { diag = " [Ref" + refIdx + ": No DigestValue]"; return false; }

                        string dmAlg = dmEl != null ? dmEl.GetAttribute("Algorithm").ToLowerInvariant() : "";
                        string expectedB64 = dvEl.InnerText.Trim();
                        string lastTransform = "";
                        XmlNodeList trNodes = refEl.SelectNodes(".//*[local-name()='Transform']");
                        if (trNodes != null)
                            foreach (XmlNode tr in trNodes)
                                lastTransform = ((XmlElement)tr).GetAttribute("Algorithm").ToLowerInvariant();

                        if (string.IsNullOrEmpty(uri))
                        {
                            bool matched = false;
                            string strippedText = Regex.Replace(
                                rawText,
                                @"<([a-zA-Z0-9_]+:)?Signature\b[\s\S]*?</([a-zA-Z0-9_]+:)?Signature>",
                                "",
                                RegexOptions.CultureInvariant);
                            byte[] strippedBytes = Encoding.UTF8.GetBytes(strippedText);
                            bool withComments = lastTransform.Contains("withcomments");
                            using (MemoryStream ms = new MemoryStream(strippedBytes))
                            {
                                Transform c14n = lastTransform.Contains("xml-exc-c14n")
                                    ? (Transform)new XmlDsigExcC14NTransform(withComments)
                                    : new XmlDsigC14NTransform(withComments);
                                c14n.LoadInput(ms);
                                byte[] canonBytes = ((MemoryStream)c14n.GetOutput(typeof(Stream))).ToArray();
                                byte[] h = dmAlg.Contains("sha1") ? SHA1.Create().ComputeHash(canonBytes) : SHA256.Create().ComputeHash(canonBytes);
                                if (Convert.ToBase64String(h) == expectedB64) matched = true;
                            }

                            if (!matched) { diag = " [Ref" + refIdx + " URI='' Digest=KO]"; return false; }
                        }
                        else if (uri.StartsWith("#"))
                        {
                            string targetId = uri.Substring(1);
                            XmlElement targetEl = xmlDoc.SelectSingleNode("//*[@Id='" + targetId + "' or @ID='" + targetId + "' or @id='" + targetId + "']") as XmlElement;
                            if (targetEl == null) { diag = " [Ref" + refIdx + ": Id not found " + uri + "]"; return false; }

                            bool matched = false;
                            foreach (byte[] candidateBytes in GeneraVariantiCanonicheNodoRigide(targetEl, lastTransform, c2))
                            {
                                byte[] hash = dmAlg.Contains("sha1") ? SHA1.Create().ComputeHash(candidateBytes) : SHA256.Create().ComputeHash(candidateBytes);
                                if (Convert.ToBase64String(hash) == expectedB64) { matched = true; break; }
                            }
                            if (!matched) { diag = " [Ref" + refIdx + " URI='" + uri + "' Digest=KO]"; return false; }
                        }
                    }
                }
                return true;
            }
            catch (Exception ex) { diag = " [FallbackEx: " + ex.Message + "]"; return false; }
        }

        private static IEnumerable<byte[]> GeneraVariantiCanonicheNodoRigide(XmlElement targetEl, string algUri, X509Certificate2 c2)
        {
            bool withComments = !string.IsNullOrEmpty(algUri) && algUri.Contains("withcomments");
            bool isExclusive = !string.IsNullOrEmpty(algUri) && algUri.Contains("xml-exc-c14n");

            if (targetEl.LocalName == "KeyInfo" && c2 != null)
            {
                string idVal = targetEl.GetAttribute("Id");
                string prefix = string.IsNullOrEmpty(targetEl.Prefix) ? "" : targetEl.Prefix + ":";
                string idAttr = string.IsNullOrEmpty(idVal) ? "" : " Id=\"" + idVal + "\"";

                SortedDictionary<string, string> allNs = new SortedDictionary<string, string>(StringComparer.Ordinal);
                SortedDictionary<string, string> dedupNs = new SortedDictionary<string, string>(StringComparer.Ordinal);
                HashSet<string> seenUris = new HashSet<string>(StringComparer.Ordinal);
                XmlNode cNs = targetEl;
                while (cNs is XmlElement)
                {
                    foreach (XmlAttribute attr in cNs.Attributes)
                    {
                        if (attr.Prefix == "xmlns")
                        {
                            if (!allNs.ContainsKey(attr.LocalName)) allNs[attr.LocalName] = attr.Value;
                            if (!dedupNs.ContainsKey(attr.LocalName) && !seenUris.Contains(attr.Value))
                            {
                                dedupNs[attr.LocalName] = attr.Value;
                                seenUris.Add(attr.Value);
                            }
                        }
                    }
                    cNs = cNs.ParentNode;
                }

                string[] nsLists = new string[]
                {
                    string.Join(" ", allNs.Select(kv => "xmlns:" + kv.Key + "=\"" + kv.Value + "\"")),
                    string.Join(" ", dedupNs.Select(kv => "xmlns:" + kv.Key + "=\"" + kv.Value + "\""))
                };

                string b64_76_crlf = Convert.ToBase64String(c2.RawData, Base64FormattingOptions.InsertLineBreaks);
                string b64_76_xd = b64_76_crlf.Replace("\r\n", "&#xD;\n");
                string b64_76_lf = b64_76_crlf.Replace("\r\n", "\n");
                string b64_flat = Convert.ToBase64String(c2.RawData);

                foreach (string nsHdr in nsLists)
                {
                    foreach (string body in new string[] { b64_76_xd, b64_76_lf, b64_flat })
                    {
                        string ki = "<" + prefix + "KeyInfo " + nsHdr + idAttr + "><" + prefix + "X509Data><" + prefix + "X509Certificate>" +
                                    body + "</" + prefix + "X509Certificate></" + prefix + "X509Data></" + prefix + "KeyInfo>";
                        yield return Encoding.UTF8.GetBytes(ki);
                    }
                }
            }

            XmlElement cloneWithCtx = (XmlElement)targetEl.CloneNode(true);
            XmlNode curr = targetEl.ParentNode;
            while (curr is XmlElement)
            {
                foreach (XmlAttribute attr in curr.Attributes)
                    if ((attr.Prefix == "xmlns" || attr.Name == "xmlns") && !cloneWithCtx.HasAttribute(attr.Name))
                        cloneWithCtx.SetAttribute(attr.Name, attr.Value);
                curr = curr.ParentNode;
            }

            XmlDocument subCtx = new XmlDocument { PreserveWhitespace = true };
            subCtx.AppendChild(subCtx.ImportNode(cloneWithCtx, true));

            XmlDocument subNoCtx = new XmlDocument { PreserveWhitespace = true };
            subNoCtx.AppendChild(subNoCtx.ImportNode(targetEl.CloneNode(true), true));

            if (isExclusive)
            {
                Transform exc1 = new XmlDsigExcC14NTransform(withComments);
                exc1.LoadInput(subNoCtx);
                yield return ((MemoryStream)exc1.GetOutput(typeof(Stream))).ToArray();

                Transform exc2 = new XmlDsigExcC14NTransform(withComments);
                exc2.LoadInput(subCtx);
                yield return ((MemoryStream)exc2.GetOutput(typeof(Stream))).ToArray();
            }
            else
            {
                yield return SerializzaW3CC14NStandard(targetEl, withComments);

                Transform inc1 = new XmlDsigC14NTransform(withComments);
                inc1.LoadInput(subCtx);
                yield return ((MemoryStream)inc1.GetOutput(typeof(Stream))).ToArray();

                Transform inc2 = new XmlDsigC14NTransform(withComments);
                inc2.LoadInput(subNoCtx);
                yield return ((MemoryStream)inc2.GetOutput(typeof(Stream))).ToArray();
            }
        }

        private static byte[] SerializzaW3CC14NStandard(XmlElement targetEl, bool withComments)
        {
            SortedDictionary<string, string> nsMap = new SortedDictionary<string, string>(StringComparer.Ordinal);
            XmlNode curr = targetEl;
            while (curr is XmlElement)
            {
                foreach (XmlAttribute attr in curr.Attributes)
                {
                    if (attr.Prefix == "xmlns" && !nsMap.ContainsKey(attr.LocalName))
                        nsMap[attr.LocalName] = attr.Value;
                    else if (attr.Name == "xmlns" && !nsMap.ContainsKey(""))
                        nsMap[""] = attr.Value;
                }
                curr = curr.ParentNode;
            }

            StringBuilder sb = new StringBuilder();
            ScriviElementoC14N(targetEl, nsMap, sb, true, withComments);
            return Encoding.UTF8.GetBytes(sb.ToString());
        }

        private static void ScriviElementoC14N(XmlElement el, SortedDictionary<string, string> inheritedNs, StringBuilder sb, bool isRoot, bool withComments)
        {
            sb.Append('<').Append(el.Name);

            SortedDictionary<string, string> currentNs = new SortedDictionary<string, string>(inheritedNs, StringComparer.Ordinal);
            foreach (XmlAttribute attr in el.Attributes)
            {
                if (attr.Prefix == "xmlns") currentNs[attr.LocalName] = attr.Value;
                else if (attr.Name == "xmlns") currentNs[""] = attr.Value;
            }

            if (isRoot)
            {
                foreach (var kv in currentNs)
                {
                    if (string.IsNullOrEmpty(kv.Key))
                    {
                        if (!string.IsNullOrEmpty(kv.Value))
                            sb.Append(" xmlns=\"").Append(EscapeAttrC14N(kv.Value)).Append('"');
                    }
                    else
                    {
                        sb.Append(" xmlns:").Append(kv.Key).Append("=\"").Append(EscapeAttrC14N(kv.Value)).Append('"');
                    }
                }
            }
            else
            {
                foreach (XmlAttribute attr in el.Attributes)
                {
                    if (attr.Prefix == "xmlns" && (!inheritedNs.ContainsKey(attr.LocalName) || inheritedNs[attr.LocalName] != attr.Value))
                        sb.Append(" xmlns:").Append(attr.LocalName).Append("=\"").Append(EscapeAttrC14N(attr.Value)).Append('"');
                    else if (attr.Name == "xmlns" && (!inheritedNs.ContainsKey("") || inheritedNs[""] != attr.Value))
                        sb.Append(" xmlns=\"").Append(EscapeAttrC14N(attr.Value)).Append('"');
                }
            }

            var normalAttrs = el.Attributes.Cast<XmlAttribute>()
                .Where(a => a.Prefix != "xmlns" && a.Name != "xmlns")
                .OrderBy(a => a.NamespaceURI ?? "", StringComparer.Ordinal)
                .ThenBy(a => a.LocalName, StringComparer.Ordinal);

            foreach (XmlAttribute attr in normalAttrs)
                sb.Append(' ').Append(attr.Name).Append("=\"").Append(EscapeAttrC14N(attr.Value)).Append('"');

            sb.Append('>');

            foreach (XmlNode child in el.ChildNodes)
            {
                if (child is XmlElement)
                    ScriviElementoC14N((XmlElement)child, currentNs, sb, false, withComments);
                else if (child is XmlText || child is XmlWhitespace || child is XmlSignificantWhitespace)
                    sb.Append(EscapeTextC14N(child.Value));
                else if (withComments && child is XmlComment)
                    sb.Append("<!--").Append(child.Value).Append("-->");
            }

            sb.Append("</").Append(el.Name).Append('>');
        }

        private static string EscapeAttrC14N(string s)
        {
            string norm = (s ?? "").Replace("\r\n", "\n").Replace("\r", "\n");
            return norm.Replace("&", "&amp;").Replace("<", "&lt;").Replace("\"", "&quot;").Replace("\t", "&#x9;").Replace("\n", "&#xA;");
        }

        private static string EscapeTextC14N(string s)
        {
            string norm = (s ?? "").Replace("\r\n", "\n").Replace("\r", "\n");
            return norm.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }

        private static XmlElement TrovaFiglio(XmlElement parent, string localName)
        {
            foreach (XmlNode n in parent.ChildNodes)
                if (n is XmlElement && n.LocalName == localName) return (XmlElement)n;
            return null;
        }

        private static X509Certificate2 EstraiCertificatoXml(XmlElement sigEl)
        {
            XmlNode certNode = sigEl.SelectSingleNode(".//*[local-name()='X509Certificate']");
            if (certNode == null) return null;
            try { return new X509Certificate2(Convert.FromBase64String(certNode.InnerText.Trim())); } catch { return null; }
        }

        private static DateTime? EstraiSigningTimeXades(XmlElement sigEl)
        {
            try
            {
                XmlNode stNode = sigEl.SelectSingleNode(".//*[local-name()='SigningTime']");
                if (stNode != null) return DateTime.Parse(stNode.InnerText.Trim(), null, System.Globalization.DateTimeStyles.RoundtripKind).ToLocalTime();
            }
            catch { }
            return null;
        }
    }
}
