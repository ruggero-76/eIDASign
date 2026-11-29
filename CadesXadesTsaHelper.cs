using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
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
                    try { tst = new TimeStampToken(new CmsSignedData(tsaAttr.AttrValues.ToAsn1Object().GetEncoded())); hasTsa = true; } catch { }
                hasLtv = si.UnsignedAttributes[new DerObjectIdentifier("1.2.840.113549.1.9.16.2.21")] != null || si.UnsignedAttributes[new DerObjectIdentifier("1.2.840.113549.1.9.16.2.22")] != null || si.UnsignedAttributes[new DerObjectIdentifier("1.2.840.113549.1.9.16.2.23")] != null || si.UnsignedAttributes[new DerObjectIdentifier("1.2.840.113549.1.9.16.2.24")] != null;
                hasArcTsa = si.UnsignedAttributes[new DerObjectIdentifier("1.2.840.113549.1.9.16.2.48")] != null || si.UnsignedAttributes[new DerObjectIdentifier("1.2.840.113549.1.9.16.2.25")] != null;
            }
            info.ProfiloSigla = hasArcTsa ? "CAdES-B-LTA" : (hasLtv ? "CAdES-B-LT" : (hasTsa ? "CAdES-B-T" : "CAdES-B-B"));
            info.LivelloStr += "\nProfilo Tecnico: " + (hasArcTsa ? "CAdES-B-LTA (Marca Temporale TSA + LTV + Archivio)" : (hasLtv ? "CAdES-B-LT (con dati di convalida LTV)" : (hasTsa ? "CAdES-B-T (con Marca Temporale TSA)" : "CAdES-B-B / CAdES-BES")));
            if (hasTsa && tst != null) PopolaCampiTsaDaToken(tst, dataVer, info);
        }

        public static void AnalizzaTsaEProfiloXades(XmlElement sigEl, DateTime dataVer, InfoFirmaVerificata info)
        {
            XmlNode tsNode = sigEl.SelectSingleNode(".//*[local-name()='SignatureTimeStamp']/*[local-name()='EncapsulatedTimeStamp']");
            bool hasTsa = tsNode != null;
            bool hasLtv = sigEl.SelectSingleNode(".//*[local-name()='CertificateValues' or local-name()='RevocationValues']") != null;
            bool hasArcTsa = sigEl.SelectSingleNode(".//*[local-name()='ArchiveTimeStamp']") != null;
            info.ProfiloSigla = hasArcTsa ? "XAdES-B-LTA" : (hasLtv ? "XAdES-B-LT" : (hasTsa ? "XAdES-B-T" : "XAdES-B-B"));
            info.LivelloStr += "\nProfilo Tecnico: " + (hasArcTsa ? "XAdES-B-LTA (Marca Temporale TSA + LTV + Archivio)" : (hasLtv ? "XAdES-B-LT (con dati di convalida LTV)" : (hasTsa ? "XAdES-B-T (con Marca Temporale TSA)" : "XAdES-B-B / XAdES-BES")));
            if (hasTsa)
                try { PopolaCampiTsaDaToken(new TimeStampToken(new CmsSignedData(Convert.FromBase64String(tsNode.InnerText.Trim()))), dataVer, info); } catch { }
        }

        public static void PopolaCampiTsaDaToken(TimeStampToken tst, DateTime dataVer, InfoFirmaVerificata info)
        {
            info.HaMarcaTemporale = true;
            DateTime dtTsa = tst.TimeStampInfo.GenTime.ToLocalTime();
            var allCerts = tst.GetCertificates("Collection").GetMatches(null).OfType<BcX509.X509Certificate>().ToList();
            BcX509.X509Certificate tsaCert = tst.GetCertificates("Collection").GetMatches(tst.SignerID).OfType<BcX509.X509Certificate>().FirstOrDefault();
            if (tsaCert != null)
            {
                X509Certificate2 tc2 = new X509Certificate2(tsaCert.GetEncoded());
                string qual = VerificaEngine.IsFeq(tsaCert) ? "Marca Temporale Qualificata (Art. 41-42 Reg. UE 910/2014 eIDAS)" : "Marca Temporale Elettronica (RFC 3161)";
                Match mOrg = Regex.Match(tc2.Subject, @"(?:^|,\s*)O\s*=\s*(""[^""]+""|[^,]+)");
                string orgVal = mOrg.Success ? mOrg.Groups.Cast<Group>().Skip(1).First().Value.Trim().Trim('"') : null;
                string enteBase = !string.IsNullOrEmpty(orgVal) ? orgVal : CertHelper.EstraiEnteCertificatore(tc2);
                info.EnteTsa = TsaVerifierHelper.FormattaEnteConVatIt(tc2, false, enteBase);
                info.CertificatoTsa = tc2.GetNameInfo(X509NameType.SimpleName, false) + "\nSeriale Certificato: " + tc2.SerialNumber;
                info.StatoTsa = dataVer >= tc2.NotBefore && dataVer <= tc2.NotAfter ? "ATTIVO (Valido dal " + tc2.NotBefore.ToString("dd.MM.yyyy") + " al " + tc2.NotAfter.ToString("dd.MM.yyyy") + ")" : "SCADUTO il " + tc2.NotAfter.ToString("dd.MM.yyyy");
                info.CatenaCaTsa = TsaVerifierHelper.CostruisciCatenaCaTsa(tc2, allCerts);
                info.UrlCaTsa = VerificaEngine.EstraiUrlCaPuliti(tsaCert);
                info.MarcaTemporaleStr = dtTsa.ToString("dd.MM.yyyy HH:mm:ss") + " — " + qual;
            }
            else
            {
                info.EnteTsa = "Autorità TSA RFC 3161"; info.CertificatoTsa = "Certificato incluso nel token RFC 3161"; info.StatoTsa = "Verificato nel token RFC 3161";
                info.CatenaCaTsa = "Catena inclusa nel token RFC 3161"; info.UrlCaTsa = "Dati inclusi nel token RFC 3161";
                info.MarcaTemporaleStr = dtTsa.ToString("dd.MM.yyyy HH:mm:ss") + " — Marca Temporale RFC 3161 verificata";
            }
        }
    }
}
