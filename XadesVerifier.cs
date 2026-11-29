using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Xml;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Security;
using BcX509 = Org.BouncyCastle.X509;

namespace eIDASign
{
    public static class XadesVerifier
    {
        public static List<InfoFirmaVerificata> AnalizzaXml(string srcXml, DateTime dataVer)
        {
            List<InfoFirmaVerificata> lista = new List<InfoFirmaVerificata>();
            XmlDocument xmlDoc = new XmlDocument { PreserveWhitespace = true };
            xmlDoc.Load(srcXml);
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
                string diag;
                bool okInt = VerificaCrittograficaDirettaXades(xmlDoc, sigEl, bcCert, out diag);
                DateTime? dtSig = EstraiSigningTimeXades(sigEl);
                string statoFirma = dtSig.HasValue ? dtSig.Value.ToString("dd.MM.yyyy HH:mm:ss") + (dtSig.Value >= c2.NotBefore && dtSig.Value <= c2.NotAfter ? " [Valido alla firma]" : " [NON valido alla firma]") : "Data non incorporata nel nodo XAdES (Verifica riferita alla data selezionata)";

                InfoFirmaVerificata info = new InfoFirmaVerificata
                {
                    NomeCampo = "Firmatario_XAdES_" + idx,
                    Firmatario = TsaVerifierHelper.FormattaFirmatarioConCodice(c2, CertHelper.EstraiNomeFirmatario(c2)),
                    Ente = TsaVerifierHelper.FormattaEnteConVatIt(c2, true, CertHelper.EstraiEnteCertificatore(c2)),
                    Seriale = c2.SerialNumber,
                    EsitoStr = okInt ? "VALIDA — Integrità crittografica della firma XML/XAdES verificata" : "NON VALIDA — Documento XML alterato o firma corrotta" + diag,
                    LivelloStr = VerificaEngine.IsFeq(bcCert) ? "Firma Elettronica Qualificata (FEQ — Art. 25 Reg. UE 910/2014)" : "Firma Elettronica Avanzata (FEA — Art. 26 Reg. UE 910/2014 e Art. 21 CAD)",
                    StatoFirmaStr = statoFirma,
                    StatoVerificaStr = dataVer >= c2.NotBefore && dataVer <= c2.NotAfter ? "ATTIVO (Valido dal " + c2.NotBefore.ToString("dd.MM.yyyy") + " al " + c2.NotAfter.ToString("dd.MM.yyyy") + ")" : "SCADUTO il " + c2.NotAfter.ToString("dd.MM.yyyy"),
                    CatenaCa = VerificaEngine.CostruisciCatenaCaPulita(c2),
                    UrlCa = VerificaEngine.EstraiUrlCaPuliti(bcCert)
                };
                CadesXadesTsaHelper.AnalizzaTsaEProfiloXades(sigEl, dataVer, info);
                lista.Add(info);
                idx++;
            }
            return lista;
        }

        private static bool VerificaCrittograficaDirettaXades(XmlDocument xmlDoc, XmlElement sigEl, BcX509.X509Certificate bcCert, out string diag)
        {
            diag = "";
            try
            {
                XmlElement siEl = TrovaFiglio(sigEl, "SignedInfo"), svEl = TrovaFiglio(sigEl, "SignatureValue");
                if (siEl == null || svEl == null) { diag = " [No SignedInfo/SignatureValue]"; return false; }
                XmlElement cmEl = TrovaFiglio(siEl, "CanonicalizationMethod");
                byte[] siBytes = CanonizzaElementoNelContesto(siEl, cmEl != null ? cmEl.GetAttribute("Algorithm") : "");
                byte[] sigBytes = Convert.FromBase64String(svEl.InnerText.Trim());

                XmlElement smEl = TrovaFiglio(siEl, "SignatureMethod");
                string smAlg = smEl != null ? smEl.GetAttribute("Algorithm").ToLowerInvariant() : "";
                string bcAlg = smAlg.Contains("ecdsa") ? (smAlg.Contains("sha1") ? "SHA1withECDSA" : "SHA256withECDSA") : (smAlg.Contains("sha1") ? "SHA1withRSA" : "SHA256withRSA");
                ISigner signer = SignerUtilities.GetSigner(bcAlg);
                signer.Init(false, bcCert.GetPublicKey());
                signer.BlockUpdate(siBytes, 0, siBytes.Length);
                if (!signer.VerifySignature(sigBytes)) { diag = " [SigValue=KO]"; return false; }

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
                        XmlElement dvEl = TrovaFiglio(refEl, "DigestValue"), dmEl = TrovaFiglio(refEl, "DigestMethod");
                        if (dvEl == null) { diag = " [Ref" + refIdx + ": No DigestValue]"; return false; }
                        string dmAlg = dmEl != null ? dmEl.GetAttribute("Algorithm").ToLowerInvariant() : "", lastTransform = "";
                        XmlNodeList trNodes = refEl.SelectNodes(".//*[local-name()='Transform']");
                        if (trNodes != null) foreach (XmlNode tr in trNodes) lastTransform = ((XmlElement)tr).GetAttribute("Algorithm");

                        byte[] targetBytes;
                        if (string.IsNullOrEmpty(uri))
                        {
                            XmlDocument cleanDoc = (XmlDocument)xmlDoc.CloneNode(true);
                            XmlNodeList sigs = cleanDoc.SelectNodes("//*[local-name()='Signature']");
                            if (sigs != null) for (int k = sigs.Count - 1; k >= 0; k--) if (sigs[k].ParentNode != null) sigs[k].ParentNode.RemoveChild(sigs[k]);
                            Transform c14n = lastTransform.Contains("xml-exc-c14n") ? (Transform)new XmlDsigExcC14NTransform() : new XmlDsigC14NTransform();
                            c14n.LoadInput(cleanDoc);
                            targetBytes = ((MemoryStream)c14n.GetOutput(typeof(Stream))).ToArray();
                        }
                        else if (uri.StartsWith("#"))
                        {
                            string targetId = uri.Substring(1);
                            XmlElement targetEl = xmlDoc.SelectSingleNode("//*[@Id='" + targetId + "' or @ID='" + targetId + "' or @id='" + targetId + "']") as XmlElement;
                            if (targetEl == null) { diag = " [Ref" + refIdx + ": Id not found " + uri + "]"; return false; }
                            targetBytes = CanonizzaElementoNelContesto(targetEl, lastTransform);
                        }
                        else continue;

                        byte[] hash = dmAlg.Contains("sha1") ? SHA1.Create().ComputeHash(targetBytes) : SHA256.Create().ComputeHash(targetBytes);
                        if (Convert.ToBase64String(hash) != dvEl.InnerText.Trim()) { diag = " [Ref" + refIdx + " URI='" + uri + "' Digest=KO, Tr=" + lastTransform + "]"; return false; }
                    }
                }
                return true;
            }
            catch (Exception ex) { diag = " [Ex: " + ex.Message + "]"; return false; }
        }

        private static byte[] CanonizzaElementoNelContesto(XmlElement targetEl, string c14nAlg)
        {
            XmlElement clone = (XmlElement)targetEl.CloneNode(true);
            XmlNode curr = targetEl.ParentNode;
            while (curr is XmlElement)
            {
                foreach (XmlAttribute attr in curr.Attributes)
                    if ((attr.Prefix == "xmlns" || attr.Name == "xmlns") && !clone.HasAttribute(attr.Name)) clone.SetAttribute(attr.Name, attr.Value);
                curr = curr.ParentNode;
            }
            XmlDocument sub = new XmlDocument { PreserveWhitespace = true };
            sub.AppendChild(sub.ImportNode(clone, true));
            Transform c14n = c14nAlg.Contains("xml-exc-c14n") ? (Transform)new XmlDsigExcC14NTransform() : new XmlDsigC14NTransform();
            c14n.LoadInput(sub);
            return ((MemoryStream)c14n.GetOutput(typeof(Stream))).ToArray();
        }

        private static XmlElement TrovaFiglio(XmlElement parent, string localName) { foreach (XmlNode n in parent.ChildNodes) if (n is XmlElement && n.LocalName == localName) return (XmlElement)n; return null; }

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
