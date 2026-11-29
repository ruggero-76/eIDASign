using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using iText.Signatures;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Tsp;
using BcX509 = Org.BouncyCastle.X509;

namespace eIDASign
{
    public static class TsaVerifierHelper
    {
        public static string EstraiInfoMarcaTemporale(PdfPKCS7 pk, DateTime dataVer, out bool hasTsa, out string enteTsa, out string certTsa, out string statoTsa, out string catenaCaTsa, out string urlCaTsa)
        {
            hasTsa = false; enteTsa = ""; certTsa = ""; statoTsa = ""; catenaCaTsa = ""; urlCaTsa = "";
            try
            {
                TimeStampToken tst = pk.GetTimeStampToken();
                if (tst == null) return "Non presente";
                hasTsa = true;
                DateTime dtTsa = pk.GetTimeStampDate().ToLocalTime();
                var allCerts = tst.GetCertificates("Collection").GetMatches(null).OfType<BcX509.X509Certificate>().ToList();
                BcX509.X509Certificate tsaCert = tst.GetCertificates("Collection").GetMatches(tst.SignerID).OfType<BcX509.X509Certificate>().FirstOrDefault();
                if (tsaCert != null)
                {
                    X509Certificate2 tc2 = new X509Certificate2(tsaCert.GetEncoded());
                    string qual = VerificaEngine.IsFeq(tsaCert) ? "Marca Temporale Qualificata (Art. 41-42 Reg. UE 910/2014 eIDAS)" : "Marca Temporale Elettronica (RFC 3161)";
                    string certCn = tc2.GetNameInfo(X509NameType.SimpleName, false);
                    string enteBase = EstraiOrganizzazione(tc2.Subject) ?? CertHelper.EstraiEnteCertificatore(tc2);
                    enteTsa = FormattaEnteConVatIt(tc2, false, enteBase);
                    certTsa = certCn + "\nSeriale Certificato: " + tc2.SerialNumber;
                    statoTsa = dataVer >= tc2.NotBefore && dataVer <= tc2.NotAfter ? "ATTIVO (Valido dal " + tc2.NotBefore.ToString("dd.MM.yyyy") + " al " + tc2.NotAfter.ToString("dd.MM.yyyy") + ")" : "SCADUTO il " + tc2.NotAfter.ToString("dd.MM.yyyy");
                    catenaCaTsa = CostruisciCatenaCaTsa(tc2, allCerts);
                    urlCaTsa = EstraiPuntiVerificaTsa(tsaCert);
                    return dtTsa.ToString("dd.MM.yyyy HH:mm:ss") + " — " + qual;
                }
                enteTsa = "Autorità TSA RFC 3161"; certTsa = "Certificato incluso nel token RFC 3161"; statoTsa = "Verificato nel token RFC 3161"; catenaCaTsa = "Catena inclusa nel token RFC 3161"; urlCaTsa = "Dati inclusi nel token RFC 3161";
                return dtTsa.ToString("dd.MM.yyyy HH:mm:ss") + " — Marca Temporale RFC 3161 verificata";
            }
            catch { return "Non presente"; }
        }

        public static string CostruisciCatenaCaTsa(X509Certificate2 tc2, List<BcX509.X509Certificate> extraBc)
        {
            X509Chain ch = new X509Chain(); ch.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck; ch.ChainPolicy.UrlRetrievalTimeout = TimeSpan.FromSeconds(5);
            foreach (var bc in extraBc) ch.ChainPolicy.ExtraStore.Add(new X509Certificate2(bc.GetEncoded()));
            ch.Build(tc2);
            List<string> r = new List<string>();
            for (int i = 1; i < ch.ChainElements.Count; i++)
            {
                X509Certificate2 ca = ch.ChainElements[i].Certificate; string cn = ca.GetNameInfo(X509NameType.SimpleName, false);
                bool root = ca.Subject.Equals(ca.Issuer, StringComparison.OrdinalIgnoreCase);
                r.Add((root ? "Root CA: " : "CA Intermedia: ") + cn + " [Scad. " + ca.NotAfter.ToString("dd.MM.yyyy") + "]");
                if (!root && i == ch.ChainElements.Count - 1) { string ri = ca.GetNameInfo(X509NameType.SimpleName, true); if (!string.IsNullOrEmpty(ri) && ri != cn) r.Add("Root CA: " + ri); }
            }
            return r.Count > 0 ? string.Join("\n", r) : "Ente Emittente: " + CertHelper.EstraiEnteCertificatore(tc2);
        }

        private static string EstraiPuntiVerificaTsa(BcX509.X509Certificate c)
        {
            List<string> r = new List<string>();
            try { Asn1OctetString a = c.GetExtensionValue(X509Extensions.AuthorityInfoAccess); if (a != null) foreach (AccessDescription ad in AuthorityInformationAccess.GetInstance(Asn1Object.FromByteArray(a.GetOctets())).GetAccessDescriptions()) r.Add((ad.AccessMethod.Id == "1.3.6.1.5.5.7.48.1" ? "OCSP: " : "CA Issuers: ") + ad.AccessLocation.Name.ToString()); } catch { }
            try { Asn1OctetString crlExt = c.GetExtensionValue(X509Extensions.CrlDistributionPoints); if (crlExt != null) foreach (DistributionPoint dp in CrlDistPoint.GetInstance(Asn1Object.FromByteArray(crlExt.GetOctets())).GetDistributionPoints()) if (dp.DistributionPointName != null && dp.DistributionPointName.PointType == DistributionPointName.FullName) foreach (GeneralName gn in GeneralNames.GetInstance(dp.DistributionPointName.Name).GetNames()) if (gn.TagNo == GeneralName.UniformResourceIdentifier) r.Add("CRL: " + gn.Name.ToString()); } catch { }
            return r.Count > 0 ? string.Join("\n", r.Distinct()) : "Dati inclusi nel token RFC 3161";
        }

        public static string CalcolaProfiloSingolaFirma(bool hasDss, bool hasTsa, out string siglaBreve)
        {
            if (hasDss && hasTsa) { siglaBreve = "PAdES-B-LTA"; return "PAdES-B-LTA (Marca Temporale TSA + DSS/LTV)"; }
            if (hasTsa) { siglaBreve = "PAdES-B-T"; return "PAdES-B-T (con Marca Temporale TSA)"; }
            if (hasDss) { siglaBreve = "PAdES-B-LTV"; return "PAdES-B-LTV (con DSS/LTV)"; }
            siglaBreve = "PAdES-B-B"; return "PAdES-B-B / PAdES-BES";
        }

        public static string CostruisciDescrizioneProfilo(string srcFile, bool hasDss, List<InfoFirmaVerificata> firme)
        {
            List<string> parti = new List<string>();
            for (int i = 0; i < firme.Count; i++) parti.Add("Firma #" + (i + 1) + ": " + firme[i].ProfiloSigla);
            return string.Join(" | ", parti);
        }

        public static string FormattaFirmatarioConCodice(X509Certificate2 c2, string nomeBase)
        {
            Match m = Regex.Match(c2.Subject, @"(?:SERIALNUMBER|2\.5\.4\.5)\s*=\s*([^,]+)", RegexOptions.IgnoreCase);
            if (!m.Success) return nomeBase;
            string raw = m.Groups.Cast<Group>().Skip(1).First().Value.Trim();
            int dash = raw.IndexOf('-');
            return nomeBase + " (" + ((dash > 0) ? (raw.Substring(0, dash) + ": " + raw.Substring(dash + 1)) : raw) + ")";
        }

        public static string FormattaEnteConVatIt(X509Certificate2 c2, bool daIssuer, string nomeBase)
        {
            string dn = daIssuer ? c2.Issuer : c2.Subject;
            Match m = Regex.Match(dn, @"(?:OID\.2\.5\.4\.97|2\.5\.4\.97|organizationIdentifier)\s*=\s*([^,]+)", RegexOptions.IgnoreCase);
            if (!m.Success && daIssuer)
                m = Regex.Match(c2.Subject, @"(?:OID\.2\.5\.4\.97|2\.5\.4\.97|organizationIdentifier)\s*=\s*([^,]+)", RegexOptions.IgnoreCase);
            if (!m.Success) return nomeBase;
            string raw = m.Groups.Cast<Group>().Skip(1).First().Value.Trim().Trim('"');
            int dash = raw.IndexOf('-');
            string fmt = (dash > 0) ? (raw.Substring(0, dash) + ": " + raw.Substring(dash + 1)) : raw;
            return nomeBase + " (" + fmt + ")";
        }

        private static string EstraiOrganizzazione(string subject) { Match m = Regex.Match(subject, @"(?:^|,\s*)O\s*=\s*(""[^""]+""|[^,]+)"); return m.Success ? m.Groups.Cast<Group>().Skip(1).First().Value.Trim().Trim('"') : null; }
    }
}
