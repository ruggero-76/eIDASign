using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.Pkcs;
using System.Security.Cryptography.X509Certificates;
using iText.Signatures;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.Cms;
using Org.BouncyCastle.Asn1.Ess;
using Org.BouncyCastle.Asn1.Ocsp;
using Org.BouncyCastle.Asn1.Pkcs;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Cms;
using Org.BouncyCastle.Ocsp;
using Org.BouncyCastle.Security;
using BcX509 = Org.BouncyCastle.X509;

namespace eIDASign
{
    public static class CadesSignerEngine
    {
        public static void FirmaCAdES(
            string srcFile, string destP7m, X509Certificate2 cert,
            DateTime signDate, out bool ltvOk, out bool tsaOk,
            string tsaUrl = null, string tsaUser = null, string tsaPass = null)
        {
            ltvOk = false;
            tsaOk = false;

            byte[] contentBytes = File.ReadAllBytes(srcFile);
            SignedCms signedCms;
            Dictionary<string, Org.BouncyCastle.Asn1.Cms.AttributeTable> prevUnsignedBySig = new Dictionary<string, Org.BouncyCastle.Asn1.Cms.AttributeTable>();
            List<string> prevSigOrder = new List<string>();

            if (srcFile.EndsWith(".p7m", StringComparison.OrdinalIgnoreCase))
            {
                byte[] rawP7m = contentBytes;
                if (rawP7m.Length > 0 && rawP7m.First() != 0x30)
                {
                    string txt = System.Text.Encoding.ASCII.GetString(rawP7m).Replace("-----BEGIN PKCS7-----", "").Replace("-----END PKCS7-----", "").Trim();
                    rawP7m = Convert.FromBase64String(txt);
                }
                try
                {
                    CmsSignedData prevCms = new CmsSignedData(rawP7m);
                    foreach (SignerInformation oldSi in prevCms.GetSignerInfos().GetSigners())
                    {
                        string sigKey = Convert.ToBase64String(oldSi.GetSignature());
                        prevSigOrder.Add(sigKey);
                        if (oldSi.UnsignedAttributes != null)
                            prevUnsignedBySig[sigKey] = oldSi.UnsignedAttributes;
                    }
                }
                catch { }
                signedCms = new SignedCms();
                signedCms.Decode(rawP7m);
            }
            else
            {
                System.Security.Cryptography.Pkcs.ContentInfo contentInfo = new System.Security.Cryptography.Pkcs.ContentInfo(contentBytes);
                signedCms = new SignedCms(contentInfo, false);
            }

            BcX509.X509Certificate bcCert = DotNetUtilities.FromX509Certificate(cert);
            byte[] certHash = SHA256.Create().ComputeHash(bcCert.GetEncoded());
            EssCertIDv2 essCert = new EssCertIDv2(new Org.BouncyCastle.Asn1.X509.AlgorithmIdentifier(Org.BouncyCastle.Asn1.Nist.NistObjectIdentifiers.IdSha256), certHash);
            SigningCertificateV2 sigCertV2 = new SigningCertificateV2(new EssCertIDv2[] { essCert });

            CmsSigner cmsSigner = new CmsSigner(SubjectIdentifierType.IssuerAndSerialNumber, cert);
            cmsSigner.DigestAlgorithm = new Oid("2.16.840.1.101.3.4.2.1");
            cmsSigner.IncludeOption = X509IncludeOption.WholeChain;
            cmsSigner.SignedAttributes.Add(new Pkcs9SigningTime(signDate.ToUniversalTime()));
            cmsSigner.SignedAttributes.Add(new AsnEncodedData("1.2.840.113549.1.9.16.2.47", sigCertV2.GetEncoded()));

            signedCms.ComputeSignature(cmsSigner, false);
            byte[] cmsBytes = signedCms.Encode();

            CmsSignedData signedData = new CmsSignedData(cmsBytes);
            List<SignerInformation> currentSigners = signedData.GetSignerInfos().GetSigners().Cast<SignerInformation>().ToList();
            SignerInformation signerInfo = currentSigners.FirstOrDefault(s => !prevSigOrder.Contains(Convert.ToBase64String(s.GetSignature()))) ?? currentSigners.Last();
            IDictionary unsignedAttrs = new Hashtable();

            if (!string.IsNullOrWhiteSpace(tsaUrl))
            {
                try
                {
                    byte[] tsTokenBytes = RichiediTimestampRfc3161(signerInfo.GetSignature(), tsaUrl.Trim(), tsaUser, tsaPass);
                    if (tsTokenBytes != null && tsTokenBytes.Length > 0)
                    {
                        Asn1Object tsObj = Asn1Object.FromByteArray(tsTokenBytes);
                        unsignedAttrs[PkcsObjectIdentifiers.IdAASignatureTimeStampToken] = new Org.BouncyCastle.Asn1.Cms.Attribute(
                            PkcsObjectIdentifiers.IdAASignatureTimeStampToken, new DerSet(tsObj));
                        tsaOk = true;
                    }
                }
                catch { tsaOk = false; }
            }

            try
            {
                List<BcX509.X509Certificate> chainList = new List<BcX509.X509Certificate> { bcCert };
                X509Chain winChain = new X509Chain();
                winChain.Build(cert);
                if (winChain.ChainElements.Count > 1)
                {
                    chainList.Clear();
                    foreach (X509ChainElement el in winChain.ChainElements)
                        chainList.Add(DotNetUtilities.FromX509Certificate(el.Certificate));
                }

                Asn1EncodableVector certVals = new Asn1EncodableVector();
                foreach (BcX509.X509Certificate c in chainList)
                    certVals.Add(X509CertificateStructure.GetInstance(Asn1Object.FromByteArray(c.GetEncoded())));

                Asn1EncodableVector ocspVals = new Asn1EncodableVector();
                Asn1EncodableVector crlVals = new Asn1EncodableVector();

                if (chainList.Count > 1)
                {
                    byte[] ocspBytes = ScaricaOcspResponse(bcCert, chainList.Skip(1).First());
                    if (ocspBytes != null)
                    {
                        OcspResponse ocspResp = OcspResponse.GetInstance(Asn1Object.FromByteArray(ocspBytes));
                        if (ocspResp.ResponseBytes != null)
                            ocspVals.Add(BasicOcspResponse.GetInstance(Asn1Object.FromByteArray(ocspResp.ResponseBytes.Response.GetOctets())));
                    }
                    else
                    {
                        byte[] crlBytes = ScaricaCrlBytes(bcCert);
                        if (crlBytes != null)
                            crlVals.Add(CertificateList.GetInstance(Asn1Object.FromByteArray(crlBytes)));
                    }
                }

                if (ocspVals.Count > 0 || crlVals.Count > 0)
                {
                    unsignedAttrs[new DerObjectIdentifier("1.2.840.113549.1.9.16.2.21")] = new Org.BouncyCastle.Asn1.Cms.Attribute(
                        new DerObjectIdentifier("1.2.840.113549.1.9.16.2.21"), new DerSet(new DerSequence(certVals)));

                    Asn1EncodableVector revSeq = new Asn1EncodableVector();
                    if (crlVals.Count > 0) revSeq.Add(new DerTaggedObject(true, 0, new DerSequence(crlVals)));
                    if (ocspVals.Count > 0) revSeq.Add(new DerTaggedObject(true, 1, new DerSequence(ocspVals)));

                    unsignedAttrs[new DerObjectIdentifier("1.2.840.113549.1.9.16.2.22")] = new Org.BouncyCastle.Asn1.Cms.Attribute(
                        new DerObjectIdentifier("1.2.840.113549.1.9.16.2.22"), new DerSet(new DerSequence(revSeq)));
                    ltvOk = true;
                }
            }
            catch { ltvOk = false; }

            if (tsaOk && ltvOk && !string.IsNullOrWhiteSpace(tsaUrl))
            {
                try
                {
                    byte[] arcTokenBytes = RichiediTimestampRfc3161(contentBytes, tsaUrl.Trim(), tsaUser, tsaPass);
                    if (arcTokenBytes != null && arcTokenBytes.Length > 0)
                    {
                        Asn1Object arcObj = Asn1Object.FromByteArray(arcTokenBytes);
                        unsignedAttrs[new DerObjectIdentifier("1.2.840.113549.1.9.16.2.48")] = new Org.BouncyCastle.Asn1.Cms.Attribute(
                            new DerObjectIdentifier("1.2.840.113549.1.9.16.2.48"), new DerSet(arcObj));
                    }
                }
                catch { }
            }

            SignerInformation updatedNewSigner = unsignedAttrs.Count > 0
                ? SignerInformation.ReplaceUnsignedAttributes(signerInfo, new Org.BouncyCastle.Asn1.Cms.AttributeTable(unsignedAttrs))
                : signerInfo;

            List<SignerInformation> orderedSigners = new List<SignerInformation>();
            foreach (string oldKey in prevSigOrder)
            {
                SignerInformation match = currentSigners.FirstOrDefault(s => Convert.ToBase64String(s.GetSignature()) == oldKey);
                if (match != null)
                {
                    if (prevUnsignedBySig.ContainsKey(oldKey))
                        match = SignerInformation.ReplaceUnsignedAttributes(match, prevUnsignedBySig[oldKey]);
                    orderedSigners.Add(match);
                }
            }
            orderedSigners.Add(updatedNewSigner);
            signedData = CmsSignedData.ReplaceSigners(signedData, new SignerInformationStore(orderedSigners));

            File.WriteAllBytes(destP7m, signedData.GetEncoded());
        }

        public static byte[] RichiediTimestampRfc3161(byte[] dataToStamp, string tsaUrl, string user, string pass)
        {
            byte[] digest = SHA256.Create().ComputeHash(dataToStamp);
            string u = string.IsNullOrWhiteSpace(user) ? null : user.Trim();
            string p = string.IsNullOrWhiteSpace(pass) ? null : pass;
            TSAClientBouncyCastle client = new TSAClientBouncyCastle(tsaUrl.Trim(), u, p);
            return client.GetTimeStampToken(digest);
        }

        private static byte[] ScaricaOcspResponse(BcX509.X509Certificate cert, BcX509.X509Certificate issuer)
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

        private static byte[] ScaricaCrlBytes(BcX509.X509Certificate cert)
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
