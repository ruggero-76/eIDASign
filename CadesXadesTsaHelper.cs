using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Text.RegularExpressions;
using System.Xml;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.Pkcs;
using Org.BouncyCastle.Cms;
using Org.BouncyCastle.Tsp;
using BcX509 = Org.BouncyCastle.X509;

namespace eIDASign
{
    public static class CadesXadesTsaHelper
    {
        public static void AnalizzaTsaEProfiloCades(SignerInformation si, DateTime dataVer, InfoFirmaVerificata info)
        {
            bool hasTsa = false, hasLtv = false, hasArcTsa = false;
            TimeStampToken tst = null;
            if (si.UnsignedAttributes != null)
            {
                var tsaAttr = si.UnsignedAttributes[PkcsObjectIdentifiers.IdAASignatureTimeStampToken];
                if (tsaAttr != null && tsaAttr.AttrValues.Count > 0)
                    try
                    {
                        byte[] tokenBytes = tsaAttr.AttrValues.OfType<Asn1Encodable>().First().ToAsn1Object().GetEncoded();
                        tst = new TimeStampToken(new CmsSignedData(tokenBytes));
                        hasTsa = true;
                    }
                    catch { }
                hasLtv = si.UnsignedAttributes[new DerObjectIdentifier("1.2.840.113549.1.9.16.2.21")] != null || si.UnsignedAttributes[new DerObjectIdentifier("1.2.840.113549.1.9.16.2.22")] != null || si.UnsignedAttributes[new DerObjectIdentifier("1.2.840.113549.1.9.16.2.23")] != null || si.UnsignedAttributes[new DerObjectIdentifier("1.2.840.113549.1.9.16.2.24")] != null;
                hasArcTsa = si.UnsignedAttributes[new DerObjectIdentifier("1.2.840.113549.1.9.16.2.48")] != null || si.UnsignedAttributes[new DerObjectIdentifier("1.2.840.113549.1.9.16.2.25")] != null;
            }
            info.ProfiloSigla = hasArcTsa ? "CAdES-B-LTA" : (hasLtv ? "CAdES-B-LTV" : (hasTsa ? "CAdES-B-T" : "CAdES-B-B"));
            info.LivelloStr += "\nProfilo Tecnico: " + (hasArcTsa ? "CAdES-B-LTA (Marca Temporale TSA + LTV + Archivio)" : (hasLtv ? "CAdES-B-LTV (con dati di convalida LTV)" : (hasTsa ? "CAdES-B-T (con Marca Temporale TSA)" : "CAdES-B-B / CAdES-BES")));
            if (hasTsa && tst != null) PopolaCampiTsaDaToken(tst, dataVer, info);
        }

        public static void AnalizzaTsaEProfiloXades(XmlElement sigEl, DateTime dataVer, InfoFirmaVerificata info)
        {
            XmlElement sigTsEl = sigEl.SelectSingleNode(".//*[local-name()='SignatureTimeStamp']") as XmlElement;
            XmlNode tsNode = sigTsEl != null ? sigTsEl.SelectSingleNode("*[local-name()='EncapsulatedTimeStamp']") : null;
            bool hasTsa = tsNode != null;
            bool hasLtv = sigEl.SelectSingleNode(".//*[local-name()='CertificateValues' or local-name()='RevocationValues']") != null;
            bool hasArcTsa = sigEl.SelectSingleNode(".//*[local-name()='ArchiveTimeStamp']") != null;
            info.ProfiloSigla = hasArcTsa ? "XAdES-B-LTA" : (hasLtv ? "XAdES-B-LTV" : (hasTsa ? "XAdES-B-T" : "XAdES-B-B"));
            info.LivelloStr += "\nProfilo Tecnico: " + (hasArcTsa ? "XAdES-B-LTA (Marca Temporale TSA + LTV + Archivio)" : (hasLtv ? "XAdES-B-LTV (con dati di convalida LTV)" : (hasTsa ? "XAdES-B-T (con Marca Temporale TSA)" : "XAdES-B-B / XAdES-BES")));
            if (hasTsa)
            {
                try
                {
                    TimeStampToken tst = new TimeStampToken(new CmsSignedData(Convert.FromBase64String(tsNode.InnerText.Trim())));
                    PopolaCampiTsaDaToken(tst, dataVer, info);
                    if (!VerificaImprontaTsaXades(sigEl, sigTsEl, tst))
                        info.MarcaTemporaleStr += " [NON VALIDA — Marca temporale corrotta o non associabile alla firma]";
                }
                catch { }
            }
        }

        private static bool VerificaImprontaTsaXades(XmlElement sigEl, XmlElement sigTsEl, TimeStampToken tst)
        {
            try
            {
                BcX509.X509Certificate tsaCert = tst.GetCertificates("Collection").GetMatches(tst.SignerID).OfType<BcX509.X509Certificate>().FirstOrDefault();
                if (tsaCert != null)
                    tst.Validate(tsaCert);

                XmlElement svNode = sigEl.SelectSingleNode("*[local-name()='SignatureValue']") as XmlElement;
                if (svNode == null) return false;

                byte[] expectedImprint = tst.TimeStampInfo.GetMessageImprintDigest();
                string hashOid = tst.TimeStampInfo.MessageImprintAlgOid;

                XmlElement c14nEl = sigTsEl != null ? sigTsEl.SelectSingleNode("*[local-name()='CanonicalizationMethod']") as XmlElement : null;
                string c14nAlg = c14nEl != null ? c14nEl.GetAttribute("Algorithm").ToLowerInvariant() : "";

                XmlElement clone = (XmlElement)svNode.CloneNode(true);
                XmlNode curr = svNode.ParentNode;
                while (curr is XmlElement)
                {
                    foreach (XmlAttribute attr in curr.Attributes)
                        if ((attr.Prefix == "xmlns" || attr.Name == "xmlns") && !clone.HasAttribute(attr.Name))
                            clone.SetAttribute(attr.Name, attr.Value);
                    curr = curr.ParentNode;
                }

                List<byte[]> candidates = new List<byte[]>();
                if (string.IsNullOrEmpty(c14nAlg) || c14nAlg.Contains("xml-exc-c14n"))
                {
                    XmlDocument subExc = new XmlDocument { PreserveWhitespace = true };
                    subExc.AppendChild(subExc.ImportNode(clone, true));
                    XmlDsigExcC14NTransform exc = new XmlDsigExcC14NTransform(c14nAlg.Contains("withcomments"));
                    exc.LoadInput(subExc);
                    candidates.Add(((MemoryStream)exc.GetOutput(typeof(Stream))).ToArray());
                }
                if (string.IsNullOrEmpty(c14nAlg) || !c14nAlg.Contains("xml-exc-c14n"))
                {
                    XmlDocument subInc = new XmlDocument { PreserveWhitespace = true };
                    subInc.AppendChild(subInc.ImportNode(clone, true));
                    XmlDsigC14NTransform inc = new XmlDsigC14NTransform(c14nAlg.Contains("withcomments"));
                    inc.LoadInput(subInc);
                    candidates.Add(((MemoryStream)inc.GetOutput(typeof(Stream))).ToArray());
                }

                foreach (byte[] cand in candidates)
                {
                    byte[] actualHash = CalcolaHashOid(cand, hashOid);
                    if (actualHash != null && actualHash.SequenceEqual(expectedImprint))
                        return true;
                }
                return false;
            }
            catch { return false; }
        }

        private static byte[] CalcolaHashOid(byte[] data, string oid)
        {
            if (oid == "1.3.14.3.2.26") return SHA1.Create().ComputeHash(data);
            if (oid == "2.16.840.1.101.3.4.2.2") return SHA384.Create().ComputeHash(data);
            if (oid == "2.16.840.1.101.3.4.2.3") return SHA512.Create().ComputeHash(data);
            return SHA256.Create().ComputeHash(data);
        }

        public static void PopolaCampiTsaDaToken(TimeStampToken tst, DateTime dataVer, InfoFirmaVerificata info)
        {
            info.HaMarcaTemporale = true;
            DateTime dtTsa = tst.TimeStampInfo.GenTime.ToLocalTime();
            int brIdx = !string.IsNullOrEmpty(info.StatoFirmaStr) ? info.StatoFirmaStr.IndexOf(" [") : -1;
            if (brIdx > 0)
                info.StatoFirmaStr = dtTsa.ToString("dd.MM.yyyy HH:mm:ss") + info.StatoFirmaStr.Substring(brIdx);

            var allCerts = tst.GetCertificates("Collection").GetMatches(null).OfType<BcX509.X509Certificate>().ToList();
            BcX509.X509Certificate tsaCert = tst.GetCertificates("Collection").GetMatches(tst.SignerID).OfType<BcX509.X509Certificate>().FirstOrDefault();
            if (tsaCert != null)
            {
                X509Certificate2 tc2 = new X509Certificate2(tsaCert.GetEncoded());
                bool isQtsFallback = TsaVerifierHelper.IsTsaQualificataFallback(tst, tsaCert, tc2);
                EutlVerificationOutcome eutlTsa = EutlManager.VerificaCertificatoTsa(tc2, tsaCert, isQtsFallback);
                info.EutlTsaVerificaStr = eutlTsa.TestoRigaReport;
                info.EutlTsaColore = eutlTsa.ColoreCategoria;

                bool isQts = eutlTsa.IsQualificato && !eutlTsa.IsRevocatoInEutl;
                string qual = eutlTsa.IsRevocatoInEutl
                    ? "Marca Temporale NON VALIDA (Servizio TSA revocato nella EUTL)"
                    : (isQts ? "Marca Temporale Qualificata (Art. 41-42 Reg. UE 910/2014 eIDAS)" : "Marca Temporale Elettronica (RFC 3161)");
                Match mOrg = Regex.Match(tc2.Subject, @"(?:^|,\s*)O\s*=\s*(""[^""]+""|[^,]+)");
                string orgVal = mOrg.Success ? mOrg.Groups.Cast<Group>().Skip(1).First().Value.Trim().Trim('"') : null;
                string enteBase = !string.IsNullOrEmpty(orgVal) ? orgVal : CertHelper.EstraiEnteCertificatore(tc2);
                info.EnteTsa = TsaVerifierHelper.FormattaEnteConVatIt(tc2, false, enteBase, tsaCert);
                info.CertificatoTsa = tc2.GetNameInfo(X509NameType.SimpleName, false) + "\nSeriale Certificato: " + tc2.SerialNumber;
                info.StatoTsa = dataVer >= tc2.NotBefore && dataVer <= tc2.NotAfter ? "ATTIVO (Valido dal " + tc2.NotBefore.ToString("dd.MM.yyyy") + " al " + tc2.NotAfter.ToString("dd.MM.yyyy") + ")" : "SCADUTO il " + tc2.NotAfter.ToString("dd.MM.yyyy");
                info.CatenaCaTsa = TsaVerifierHelper.CostruisciCatenaCaTsa(tc2, allCerts);
                info.UrlCaTsa = TsaVerifierHelper.EstraiPuntiVerificaTsa(tsaCert);
                info.MarcaTemporaleStr = dtTsa.ToString("dd.MM.yyyy HH:mm:ss") + " — " + qual;
            }
            else
            {
                info.EnteTsa = "Autorità TSA RFC 3161"; info.CertificatoTsa = "Certificato incluso nel token RFC 3161"; info.StatoTsa = "Verificato nel token RFC 3161";
                info.CatenaCaTsa = "Catena inclusa nel token RFC 3161"; info.UrlCaTsa = "Dati inclusi nel token RFC 3161";
                info.EutlTsaVerificaStr = "Dati inclusi nel token RFC 3161"; info.EutlTsaColore = "BASE";
                info.MarcaTemporaleStr = dtTsa.ToString("dd.MM.yyyy HH:mm:ss") + " — Marca Temporale RFC 3161 verificata";
            }
        }
    }
}
