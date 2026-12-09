using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Text;
using System.Xml;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.Ocsp;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Ocsp;
using Org.BouncyCastle.Security;
using BcX509 = Org.BouncyCastle.X509;

namespace eIDASign
{
    public static class XadesSignerEngine
    {
        private static readonly string NS_DS = "http://www." + "w3.org/2000/09/xmldsig#";
        private static readonly string NS_XADES = "http://uri." + "etsi.org/01903/v1.3.2#";
        private static readonly string NS_XADES141 = "http://uri." + "etsi.org/01903/v1.4.1#";
        private static readonly string NS_FILTER2 = "http://www." + "w3.org/2002/06/xmldsig-filter2";
        private static readonly string ALG_RSA_SHA256 = "http://www." + "w3.org/2001/04/xmldsig-more#rsa-sha256";
        private static readonly string ALG_SHA256 = "http://www." + "w3.org/2001/04/xmlenc#sha256";
        private static readonly string ALG_C14N_EXC = "http://www." + "w3.org/2001/10/xml-exc-c14n#";
        private static readonly string TYPE_SIGNED_PROPS = "http://uri." + "etsi.org/01903#SignedProperties";

        private class XadesSignedXml : SignedXml
        {
            private readonly Dictionary<string, XmlElement> _extraIds = new Dictionary<string, XmlElement>(StringComparer.Ordinal);

            public XadesSignedXml(XmlDocument document) : base(document) { }

            public void RegistraElementoId(string id, XmlElement el)
            {
                if (!string.IsNullOrEmpty(id) && el != null)
                    _extraIds[id] = el;
            }

            public override XmlElement GetIdElement(XmlDocument document, string idValue)
            {
                XmlElement found;
                if (!string.IsNullOrEmpty(idValue) && _extraIds.TryGetValue(idValue, out found))
                    return found;

                XmlElement el = base.GetIdElement(document, idValue);
                if (el != null) return el;
                return document.SelectSingleNode("//*[@Id='" + idValue + "']") as XmlElement;
            }
        }

        public static void FirmaXAdES(
            string srcXml, string destXml, X509Certificate2 cert,
            DateTime signDate, out bool ltvOk, out bool tsaOk,
            string tsaUrl = null, string tsaUser = null, string tsaPass = null)
        {
            ltvOk = false;
            tsaOk = false;

            byte[] rawInputBytes = File.ReadAllBytes(srcXml);
            XmlDocument doc = new XmlDocument { PreserveWhitespace = true };
            using (MemoryStream msIn = new MemoryStream(rawInputBytes))
                doc.Load(msIn);

            if (doc.DocumentElement == null)
                throw new InvalidOperationException("Il file XML selezionato non contiene un elemento radice valido.");

            string rootTagName = doc.DocumentElement.Name;

            string uid = Guid.NewGuid().ToString("N").Substring(0, 12).ToUpperInvariant();
            string sigId = "Signer-T-" + uid;
            string docRefId = "r-doc-" + sigId;
            string signedPropsId = "SignedProperties-" + sigId;
            string keyInfoId = "KeyInfo-" + sigId;
            string kiRefId = "r-keyinfo-" + sigId;
            string sigValId = "SignatureValue-" + sigId;

            BcX509.X509Certificate bcCert = DotNetUtilities.FromX509Certificate(cert);
            byte[] certSha256 = SHA256.Create().ComputeHash(bcCert.GetEncoded());
            string certDigestB64 = Convert.ToBase64String(certSha256);
            string signingTimeUtc = signDate.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ");

            XmlElement qpEl = doc.CreateElement("xades", "QualifyingProperties", NS_XADES);
            qpEl.SetAttribute("xmlns:xades", NS_XADES);
            qpEl.SetAttribute("Target", "#" + sigId);

            XmlElement spEl = doc.CreateElement("xades", "SignedProperties", NS_XADES);
            spEl.SetAttribute("Id", signedPropsId);
            qpEl.AppendChild(spEl);

            XmlElement sspEl = doc.CreateElement("xades", "SignedSignatureProperties", NS_XADES);
            spEl.AppendChild(sspEl);

            XmlElement stEl = doc.CreateElement("xades", "SigningTime", NS_XADES);
            stEl.InnerText = signingTimeUtc;
            sspEl.AppendChild(stEl);

            XmlElement scEl = doc.CreateElement("xades", "SigningCertificate", NS_XADES);
            XmlElement certItemEl = doc.CreateElement("xades", "Cert", NS_XADES);
            XmlElement certDigestEl = doc.CreateElement("xades", "CertDigest", NS_XADES);
            XmlElement dmEl = doc.CreateElement("ds", "DigestMethod", NS_DS);
            dmEl.SetAttribute("Algorithm", ALG_SHA256);
            XmlElement dvEl = doc.CreateElement("ds", "DigestValue", NS_DS);
            dvEl.InnerText = certDigestB64;
            certDigestEl.AppendChild(dmEl);
            certDigestEl.AppendChild(dvEl);
            certItemEl.AppendChild(certDigestEl);

            XmlElement isEl = doc.CreateElement("xades", "IssuerSerial", NS_XADES);
            XmlElement isNameEl = doc.CreateElement("ds", "X509IssuerName", NS_DS);
            isNameEl.InnerText = FormattaDnRfc2253Aruba(bcCert.IssuerDN);
            XmlElement isNumEl = doc.CreateElement("ds", "X509SerialNumber", NS_DS);
            isNumEl.InnerText = bcCert.SerialNumber.ToString();
            isEl.AppendChild(isNameEl);
            isEl.AppendChild(isNumEl);
            certItemEl.AppendChild(isEl);

            scEl.AppendChild(certItemEl);
            sspEl.AppendChild(scEl);
            XmlElement sdopEl = doc.CreateElement("xades", "SignedDataObjectProperties", NS_XADES);
            XmlElement dofDocEl = doc.CreateElement("xades", "DataObjectFormat", NS_XADES);
            dofDocEl.SetAttribute("ObjectReference", "#" + docRefId);
            XmlElement mimeDocEl = doc.CreateElement("xades", "MimeType", NS_XADES);
            mimeDocEl.InnerText = "text/xml";
            dofDocEl.AppendChild(mimeDocEl);
            sdopEl.AppendChild(dofDocEl);

            XmlElement dofKiEl = doc.CreateElement("xades", "DataObjectFormat", NS_XADES);
            dofKiEl.SetAttribute("ObjectReference", "#" + kiRefId);
            XmlElement mimeKiEl = doc.CreateElement("xades", "MimeType", NS_XADES);
            mimeKiEl.InnerText = "text/xml";
            dofKiEl.AppendChild(mimeKiEl);
            sdopEl.AppendChild(dofKiEl);
            spEl.AppendChild(sdopEl);

            XadesSignedXml signedXml = new XadesSignedXml(doc);
            signedXml.RegistraElementoId(signedPropsId, spEl);
            signedXml.Signature.Id = sigId;
            signedXml.SignedInfo.CanonicalizationMethod = SignedXml.XmlDsigExcC14NTransformUrl;
            signedXml.SignedInfo.SignatureMethod = ALG_RSA_SHA256;

            RSA rsaKey = cert.GetRSAPrivateKey();
            if (rsaKey == null)
                throw new InvalidOperationException("Impossibile accedere alla chiave privata sulla Smart Card.");
            signedXml.SigningKey = rsaKey;

            Reference docRef = new Reference("");
            docRef.Id = docRefId;
            docRef.DigestMethod = ALG_SHA256;
            docRef.AddTransform(new XmlDsigEnvelopedSignatureTransform());
            docRef.AddTransform(new XmlDsigC14NTransform());
            signedXml.AddReference(docRef);

            Reference spRef = new Reference("#" + signedPropsId);
            spRef.Type = TYPE_SIGNED_PROPS;
            spRef.DigestMethod = ALG_SHA256;
            spRef.AddTransform(new XmlDsigExcC14NTransform());
            signedXml.AddReference(spRef);

            KeyInfo keyInfo = new KeyInfo();
            keyInfo.Id = keyInfoId;
            keyInfo.AddClause(new KeyInfoX509Data(cert));
            signedXml.KeyInfo = keyInfo;
            signedXml.RegistraElementoId(keyInfoId, keyInfo.GetXml());

            Reference kiRef = new Reference("#" + keyInfoId);
            kiRef.Id = kiRefId;
            kiRef.DigestMethod = ALG_SHA256;
            kiRef.AddTransform(new XmlDsigExcC14NTransform());
            signedXml.AddReference(kiRef);

            DataObject dataObj = new DataObject();
            dataObj.Data = qpEl.SelectNodes(".");
            signedXml.AddObject(dataObj);

            signedXml.ComputeSignature();

            XmlElement xmlSigEl = signedXml.GetXml();
            XmlNode importedRawSig = doc.ImportNode(xmlSigEl, true);
            XmlElement importedSig = ApplicaPrefissoDsEsplicito(doc, (XmlElement)importedRawSig);
            NormalizzaTransformFilter2(doc, importedSig);
            doc.DocumentElement.AppendChild(importedSig);

            byte[] docCleanC14nBytes = RicalcolaDigestEFirmaSuNodoDs(doc, importedSig, rsaKey);

            XmlElement svNode = importedSig.SelectSingleNode("*[local-name()='SignatureValue']") as XmlElement;
            if (svNode != null) svNode.SetAttribute("Id", sigValId);

            XmlElement qpInDoc = importedSig.SelectSingleNode(".//*[local-name()='QualifyingProperties']") as XmlElement;
            XmlElement uspEl = doc.CreateElement("xades", "UnsignedSignatureProperties", NS_XADES);

            if (!string.IsNullOrWhiteSpace(tsaUrl) && svNode != null)
            {
                try
                {
                    byte[] svCanon = CanonizzaNodoEsclusivoInDoc(svNode);
                    byte[] tsToken = CadesSignerEngine.RichiediTimestampRfc3161(svCanon, tsaUrl.Trim(), tsaUser, tsaPass);
                    if (tsToken != null && tsToken.Length > 0)
                    {
                        XmlElement sigTsEl = doc.CreateElement("xades", "SignatureTimeStamp", NS_XADES);
                        XmlElement c14nTsEl = doc.CreateElement("ds", "CanonicalizationMethod", NS_DS);
                        c14nTsEl.SetAttribute("Algorithm", ALG_C14N_EXC);
                        sigTsEl.AppendChild(c14nTsEl);
                        XmlElement encTsEl = doc.CreateElement("xades", "EncapsulatedTimeStamp", NS_XADES);
                        encTsEl.InnerText = Convert.ToBase64String(tsToken);
                        sigTsEl.AppendChild(encTsEl);
                        uspEl.AppendChild(sigTsEl);
                        tsaOk = true;
                    }
                }
                catch { tsaOk = false; }
            }
            try
            {
                List<BcX509.X509Certificate> chainList = new List<BcX509.X509Certificate> { bcCert };
                X509Chain winChain = new X509Chain();
                winChain.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
                winChain.Build(cert);
                if (winChain.ChainElements.Count > 1)
                {
                    chainList.Clear();
                    foreach (X509ChainElement el in winChain.ChainElements)
                        chainList.Add(DotNetUtilities.FromX509Certificate(el.Certificate));
                }

                if (chainList.Count > 1)
                {
                    byte[] ocspBytes = ScaricaOcspRaw(bcCert, chainList.Skip(1).First());
                    byte[] crlBytes = ocspBytes == null ? ScaricaCrlRaw(bcCert) : null;

                    if (ocspBytes != null || crlBytes != null)
                    {
                        XmlElement certValsEl = doc.CreateElement("xades", "CertificateValues", NS_XADES);
                        foreach (BcX509.X509Certificate c in chainList)
                        {
                            XmlElement ecEl = doc.CreateElement("xades", "EncapsulatedX509Certificate", NS_XADES);
                            ecEl.InnerText = Convert.ToBase64String(c.GetEncoded());
                            certValsEl.AppendChild(ecEl);
                        }
                        uspEl.AppendChild(certValsEl);

                        XmlElement revValsEl = doc.CreateElement("xades", "RevocationValues", NS_XADES);
                        if (ocspBytes != null)
                        {
                            XmlElement ocspValsEl = doc.CreateElement("xades", "OCSPValues", NS_XADES);
                            XmlElement encOcspEl = doc.CreateElement("xades", "EncapsulatedOCSPValue", NS_XADES);
                            encOcspEl.InnerText = Convert.ToBase64String(ocspBytes);
                            ocspValsEl.AppendChild(encOcspEl);
                            revValsEl.AppendChild(ocspValsEl);
                        }
                        else if (crlBytes != null)
                        {
                            XmlElement crlValsEl = doc.CreateElement("xades", "CRLValues", NS_XADES);
                            XmlElement encCrlEl = doc.CreateElement("xades", "EncapsulatedCRLValue", NS_XADES);
                            encCrlEl.InnerText = Convert.ToBase64String(crlBytes);
                            crlValsEl.AppendChild(encCrlEl);
                            revValsEl.AppendChild(crlValsEl);
                        }
                        uspEl.AppendChild(revValsEl);
                        ltvOk = true;
                    }
                }
            }
            catch { ltvOk = false; }

            if (uspEl.ChildNodes.Count > 0 && qpInDoc != null)
            {
                XmlElement upEl = doc.CreateElement("xades", "UnsignedProperties", NS_XADES);
                upEl.AppendChild(uspEl);
                qpInDoc.AppendChild(upEl);
            }

            if (tsaOk && ltvOk && !string.IsNullOrWhiteSpace(tsaUrl))
            {
                try
                {
                    byte[] arcInput = CostruisciInputArchiveTimeStampEtsiExc(importedSig, docCleanC14nBytes);
                    byte[] arcTsToken = CadesSignerEngine.RichiediTimestampRfc3161(arcInput, tsaUrl.Trim(), tsaUser, tsaPass);
                    if (arcTsToken != null && arcTsToken.Length > 0)
                    {
                        XmlElement arcTsEl = doc.CreateElement("xades141", "ArchiveTimeStamp", NS_XADES141);
                        arcTsEl.SetAttribute("xmlns:xades141", NS_XADES141);
                        XmlElement c14nArcEl = doc.CreateElement("ds", "CanonicalizationMethod", NS_DS);
                        c14nArcEl.SetAttribute("Algorithm", ALG_C14N_EXC);
                        arcTsEl.AppendChild(c14nArcEl);
                        XmlElement encArcEl = doc.CreateElement("xades", "EncapsulatedTimeStamp", NS_XADES);
                        encArcEl.InnerText = Convert.ToBase64String(arcTsToken);
                        arcTsEl.AppendChild(encArcEl);
                        uspEl.AppendChild(arcTsEl);
                    }
                }
                catch { }
            }

            SalvaConInserimentoBytePreserving(rawInputBytes, rootTagName, importedSig, destXml);
        }

        private static byte[] CostruisciInputArchiveTimeStampEtsiExc(XmlElement sigEl, byte[] docCleanC14nBytes)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                if (docCleanC14nBytes != null && docCleanC14nBytes.Length > 0)
                    ms.Write(docCleanC14nBytes, 0, docCleanC14nBytes.Length);

                XmlElement spNode = sigEl.SelectSingleNode(".//*[local-name()='SignedProperties']") as XmlElement;
                if (spNode != null)
                {
                    byte[] spBytes = CanonizzaNodoEsclusivoInDoc(spNode);
                    ms.Write(spBytes, 0, spBytes.Length);
                }

                XmlElement kiNode = sigEl.SelectSingleNode("*[local-name()='KeyInfo']") as XmlElement;
                if (kiNode != null)
                {
                    byte[] kiExcBytes = CanonizzaNodoEsclusivoInDoc(kiNode);
                    ms.Write(kiExcBytes, 0, kiExcBytes.Length);
                }

                XmlElement siNode = sigEl.SelectSingleNode("*[local-name()='SignedInfo']") as XmlElement;
                if (siNode != null)
                {
                    byte[] siBytes = CanonizzaNodoEsclusivoInDoc(siNode);
                    ms.Write(siBytes, 0, siBytes.Length);
                }

                XmlElement svNode = sigEl.SelectSingleNode("*[local-name()='SignatureValue']") as XmlElement;
                if (svNode != null)
                {
                    byte[] svBytes = CanonizzaNodoEsclusivoInDoc(svNode);
                    ms.Write(svBytes, 0, svBytes.Length);
                }

                if (kiNode != null)
                {
                    byte[] kiExcBytes2 = CanonizzaNodoEsclusivoInDoc(kiNode);
                    ms.Write(kiExcBytes2, 0, kiExcBytes2.Length);
                }

                XmlElement uspNode = sigEl.SelectSingleNode(".//*[local-name()='UnsignedSignatureProperties']") as XmlElement;
                if (uspNode != null)
                {
                    foreach (XmlNode child in uspNode.ChildNodes)
                    {
                        XmlElement childEl = child as XmlElement;
                        if (childEl == null) continue;
                        byte[] childBytes = CanonizzaNodoEsclusivoInDoc(childEl);
                        ms.Write(childBytes, 0, childBytes.Length);
                    }
                }

                return ms.ToArray();
            }
        }
        private static void SalvaConInserimentoBytePreserving(byte[] rawInputBytes, string rootTagName, XmlElement newSigEl, string destXml)
        {
            string sigXmlText;
            using (StringWriter sw = new StringWriter())
            {
                XmlWriterSettings xws = new XmlWriterSettings { OmitXmlDeclaration = true, Indent = false };
                using (XmlWriter xw = XmlWriter.Create(sw, xws))
                    newSigEl.WriteTo(xw);
                sigXmlText = sw.ToString();
            }

            string closingTagPrefix = "</" + rootTagName;
            byte[] closingTagBytes = Encoding.UTF8.GetBytes(closingTagPrefix);
            int insertPos = TrovaUltimoTagChiusuraRadice(rawInputBytes, closingTagBytes);

            string tmpDest = destXml + ".tmp_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            if (insertPos >= 0)
            {
                byte[] sigBytes = Encoding.UTF8.GetBytes(sigXmlText);
                using (FileStream fs = new FileStream(tmpDest, FileMode.Create, FileAccess.Write))
                {
                    fs.Write(rawInputBytes, 0, insertPos);
                    fs.Write(sigBytes, 0, sigBytes.Length);
                    fs.Write(rawInputBytes, insertPos, rawInputBytes.Length - insertPos);
                }
            }
            else
            {
                XmlDocument fallbackDoc = new XmlDocument { PreserveWhitespace = true };
                using (MemoryStream ms = new MemoryStream(rawInputBytes))
                    fallbackDoc.Load(ms);
                fallbackDoc.DocumentElement.AppendChild(fallbackDoc.ImportNode(newSigEl, true));
                XmlWriterSettings xws = new XmlWriterSettings { Indent = false, Encoding = new UTF8Encoding(false) };
                using (XmlWriter xw = XmlWriter.Create(tmpDest, xws))
                    fallbackDoc.Save(xw);
            }

            if (File.Exists(destXml)) File.Delete(destXml);
            File.Move(tmpDest, destXml);
        }

        private static int TrovaUltimoTagChiusuraRadice(byte[] haystack, byte[] needlePrefix)
        {
            if (haystack == null || needlePrefix == null || needlePrefix.Length == 0 || haystack.Length <= needlePrefix.Length)
                return -1;

            for (int i = haystack.Length - needlePrefix.Length - 1; i >= 0; i--)
            {
                bool match = true;
                for (int j = 0; j < needlePrefix.Length; j++)
                {
                    if (haystack[i + j] != needlePrefix[j])
                    {
                        match = false;
                        break;
                    }
                }
                if (match)
                {
                    int k = i + needlePrefix.Length;
                    while (k < haystack.Length && (haystack[k] == (byte)' ' || haystack[k] == (byte)'\t' || haystack[k] == (byte)'\r' || haystack[k] == (byte)'\n'))
                        k++;
                    if (k < haystack.Length && haystack[k] == (byte)'>')
                        return i;
                }
            }
            return -1;
        }

        private static void NormalizzaTransformFilter2(XmlDocument doc, XmlElement sigEl)
        {
            XmlNodeList trNodes = sigEl.SelectNodes(".//*[local-name()='Reference' and @URI='']//*[local-name()='Transform']");
            if (trNodes != null && trNodes.Count > 0)
            {
                XmlElement firstTr = trNodes[0] as XmlElement;
                if (firstTr != null)
                {
                    firstTr.RemoveAll();
                    firstTr.SetAttribute("Algorithm", NS_FILTER2);
                    XmlElement xp = doc.CreateElement("XPath", NS_FILTER2);
                    xp.SetAttribute("Filter", "subtract");
                    xp.InnerText = "/descendant::ds:Signature";
                    firstTr.AppendChild(xp);
                }
            }
        }

        private static byte[] RicalcolaDigestEFirmaSuNodoDs(XmlDocument doc, XmlElement sigEl, RSA rsaKey)
        {
            byte[] docCleanC14nBytes = null;
            XmlElement siEl = sigEl.SelectSingleNode("*[local-name()='SignedInfo']") as XmlElement;
            XmlElement svEl = sigEl.SelectSingleNode("*[local-name()='SignatureValue']") as XmlElement;
            if (siEl == null || svEl == null) return null;

            XmlNodeList refs = siEl.SelectNodes("*[local-name()='Reference']");
            if (refs != null)
            {
                foreach (XmlNode rNode in refs)
                {
                    XmlElement refEl = rNode as XmlElement;
                    if (refEl == null) continue;
                    string uri = refEl.GetAttribute("URI");
                    XmlElement dvEl = refEl.SelectSingleNode("*[local-name()='DigestValue']") as XmlElement;
                    if (dvEl == null) continue;

                    byte[] canonBytes;
                    if (string.IsNullOrEmpty(uri))
                    {
                        XmlDocument docClone = (XmlDocument)doc.CloneNode(true);
                        XmlNodeList allSigs = docClone.SelectNodes("//*[local-name()='Signature']");
                        if (allSigs != null)
                            foreach (XmlNode s in allSigs.Cast<XmlNode>().ToList())
                                if (s.ParentNode != null) s.ParentNode.RemoveChild(s);

                        using (MemoryStream msClean = new MemoryStream())
                        {
                            XmlWriterSettings ws = new XmlWriterSettings { Indent = false, Encoding = new UTF8Encoding(false) };
                            using (XmlWriter xw = XmlWriter.Create(msClean, ws))
                                docClone.Save(xw);
                            msClean.Position = 0;

                            XmlDsigC14NTransform c14n = new XmlDsigC14NTransform();
                            c14n.LoadInput(msClean);
                            canonBytes = ((MemoryStream)c14n.GetOutput(typeof(Stream))).ToArray();
                            docCleanC14nBytes = canonBytes;
                        }
                    }
                    else
                    {
                        string targetId = uri.Substring(1);
                        XmlElement targetEl = sigEl.SelectSingleNode(".//*[@Id='" + targetId + "']") as XmlElement;
                        if (targetEl == null) continue;
                        canonBytes = CanonizzaNodoEsclusivoInDoc(targetEl);
                    }

                    byte[] digest = SHA256.Create().ComputeHash(canonBytes);
                    dvEl.InnerText = Convert.ToBase64String(digest);
                }
            }

            byte[] siCanon = CanonizzaNodoEsclusivoInDoc(siEl);
            byte[] sigBytes = rsaKey.SignData(siCanon, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            svEl.InnerText = Convert.ToBase64String(sigBytes);
            return docCleanC14nBytes;
        }
        private static XmlElement ApplicaPrefissoDsEsplicito(XmlDocument doc, XmlElement el)
        {
            XmlElement nuovo = el.NamespaceURI == NS_DS
                ? doc.CreateElement("ds", el.LocalName, NS_DS)
                : (string.IsNullOrEmpty(el.Prefix)
                    ? doc.CreateElement(el.LocalName, el.NamespaceURI)
                    : doc.CreateElement(el.Prefix, el.LocalName, el.NamespaceURI));

            foreach (XmlAttribute attr in el.Attributes)
            {
                if (attr.Name == "xmlns" && attr.Value == NS_DS) continue;
                nuovo.SetAttribute(attr.Name, attr.Value);
            }

            if (el.LocalName == "Signature" && el.NamespaceURI == NS_DS)
                nuovo.SetAttribute("xmlns:ds", NS_DS);

            foreach (XmlNode child in el.ChildNodes)
            {
                if (child is XmlElement)
                    nuovo.AppendChild(ApplicaPrefissoDsEsplicito(doc, (XmlElement)child));
                else
                    nuovo.AppendChild(child.CloneNode(true));
            }
            return nuovo;
        }

        private static byte[] CanonizzaNodoEsclusivoInDoc(XmlElement el)
        {
            XmlElement clone = ClonaConNamespaceAntenati(el);
            XmlDocument sub = new XmlDocument { PreserveWhitespace = true };
            sub.AppendChild(sub.ImportNode(clone, true));
            XmlDsigExcC14NTransform exc = new XmlDsigExcC14NTransform();
            exc.LoadInput(sub);
            return ((MemoryStream)exc.GetOutput(typeof(Stream))).ToArray();
        }

        private static XmlElement ClonaConNamespaceAntenati(XmlElement el)
        {
            XmlElement clone = (XmlElement)el.CloneNode(true);
            XmlNode curr = el.ParentNode;
            while (curr is XmlElement)
            {
                foreach (XmlAttribute attr in curr.Attributes)
                    if ((attr.Prefix == "xmlns" || attr.Name == "xmlns") && !clone.HasAttribute(attr.Name))
                        clone.SetAttribute(attr.Name, attr.Value);
                curr = curr.ParentNode;
            }
            return clone;
        }

        private static string FormattaDnRfc2253Aruba(X509Name dn)
        {
            IList oids = dn.GetOidList();
            IList vals = dn.GetValueList();
            List<string> parts = new List<string>();
            for (int i = oids.Count - 1; i >= 0; i--)
            {
                DerObjectIdentifier oid = (DerObjectIdentifier)oids[i];
                string val = vals[i].ToString();
                string sym = GetRfc2253Symbol(oid);
                if (sym != null)
                {
                    parts.Add(sym + "=" + val);
                }
                else
                {
                    byte[] der = new DerUtf8String(val).GetEncoded();
                    StringBuilder hex = new StringBuilder("#");
                    foreach (byte b in der) hex.Append(b.ToString("x2"));
                    parts.Add(oid.Id + "=" + hex.ToString());
                }
            }
            return string.Join(",", parts);
        }

        private static string GetRfc2253Symbol(DerObjectIdentifier oid)
        {
            if (oid.Equals(X509Name.CN)) return "CN";
            if (oid.Equals(X509Name.L)) return "L";
            if (oid.Equals(X509Name.ST)) return "ST";
            if (oid.Equals(X509Name.O)) return "O";
            if (oid.Equals(X509Name.OU)) return "OU";
            if (oid.Equals(X509Name.C)) return "C";
            if (oid.Equals(X509Name.Street)) return "STREET";
            if (oid.Equals(X509Name.DC)) return "DC";
            if (oid.Equals(X509Name.UID)) return "UID";
            return null;
        }

        private static byte[] ScaricaOcspRaw(BcX509.X509Certificate cert, BcX509.X509Certificate issuer)
        {
            try
            {
                Asn1OctetString aiaExt = cert.GetExtensionValue(X509Extensions.AuthorityInfoAccess);
                if (aiaExt == null) return null;
                AuthorityInformationAccess aia = AuthorityInformationAccess.GetInstance(Asn1Object.FromByteArray(aiaExt.GetOctets()));
                string ocspUrl = null;
                foreach (AccessDescription ad in aia.GetAccessDescriptions())
                    if (ad.AccessMethod.Id == "1.3.6.1.5.5.7.48.1") { ocspUrl = ad.AccessLocation.Name.ToString(); break; }
                if (string.IsNullOrEmpty(ocspUrl)) return null;

                OcspReqGenerator gen = new OcspReqGenerator();
                gen.AddRequest(new CertificateID(CertificateID.HashSha1, issuer, cert.SerialNumber));
                byte[] reqBytes = gen.Generate().GetEncoded();

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(ocspUrl);
                req.Method = "POST"; req.ContentType = "application/ocsp-request"; req.ContentLength = reqBytes.Length; req.Timeout = 8000;
                using (Stream s = req.GetRequestStream()) s.Write(reqBytes, 0, reqBytes.Length);
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (MemoryStream ms = new MemoryStream()) { resp.GetResponseStream().CopyTo(ms); return ms.ToArray(); }
            }
            catch { return null; }
        }

        private static byte[] ScaricaCrlRaw(BcX509.X509Certificate cert)
        {
            try
            {
                Asn1OctetString crlExt = cert.GetExtensionValue(X509Extensions.CrlDistributionPoints);
                if (crlExt == null) return null;
                foreach (DistributionPoint dp in CrlDistPoint.GetInstance(Asn1Object.FromByteArray(crlExt.GetOctets())).GetDistributionPoints())
                    if (dp.DistributionPointName != null && dp.DistributionPointName.PointType == DistributionPointName.FullName)
                        foreach (GeneralName gn in GeneralNames.GetInstance(dp.DistributionPointName.Name).GetNames())
                            if (gn.TagNo == GeneralName.UniformResourceIdentifier && gn.Name.ToString().StartsWith("http", StringComparison.OrdinalIgnoreCase))
                            {
                                using (WebClient wc = new WebClient()) return wc.DownloadData(gn.Name.ToString());
                            }
            }
            catch { }
            return null;
        }
    }
}
