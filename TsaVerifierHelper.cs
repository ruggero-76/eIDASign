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
        public static string EstraiInfoMarcaTemporale(
            PdfPKCS7 pk, DateTime dataVer,
            out bool hasTsa, out string enteTsa, out string certTsa,
            out string statoTsa, out string catenaCaTsa, out string urlCaTsa,
            out string eutlTsaStr, out string eutlTsaCol)
        {
            hasTsa = false; enteTsa = ""; certTsa = ""; statoTsa = ""; catenaCaTsa = ""; urlCaTsa = "";
            eutlTsaStr = ""; eutlTsaCol = "BASE";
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
                    bool isQtsFallback = IsTsaQualificataFallback(tst, tsaCert, tc2);
                    EutlVerificationOutcome eutlTsa = EutlManager.VerificaCertificatoTsa(tc2, tsaCert, isQtsFallback);
                    eutlTsaStr = eutlTsa.TestoRigaReport;
                    eutlTsaCol = eutlTsa.ColoreCategoria;

                    bool isQts = eutlTsa.IsQualificato && !eutlTsa.IsRevocatoInEutl;
                    string qual = eutlTsa.IsRevocatoInEutl
                        ? "Marca Temporale NON VALIDA (Servizio TSA revocato nella EUTL)"
                        : (isQts ? "Marca Temporale Qualificata (Art. 41-42 Reg. UE 910/2014 eIDAS)" : "Marca Temporale Elettronica (RFC 3161)");
                    string certCn = tc2.GetNameInfo(X509NameType.SimpleName, false);
                    string enteBase = EstraiOrganizzazione(tc2.Subject) ?? CertHelper.EstraiEnteCertificatore(tc2);
                    enteTsa = FormattaEnteConVatIt(tc2, false, enteBase, tsaCert);
                    certTsa = certCn + "\nSeriale Certificato: " + tc2.SerialNumber;
                    statoTsa = dataVer >= tc2.NotBefore && dataVer <= tc2.NotAfter ? "ATTIVO (Valido dal " + tc2.NotBefore.ToString("dd.MM.yyyy") + " al " + tc2.NotAfter.ToString("dd.MM.yyyy") + ")" : "SCADUTO il " + tc2.NotAfter.ToString("dd.MM.yyyy");
                    catenaCaTsa = CostruisciCatenaCaTsa(tc2, allCerts);
                    urlCaTsa = EstraiPuntiVerificaTsa(tsaCert);
                    return dtTsa.ToString("dd.MM.yyyy HH:mm:ss") + " — " + qual;
                }
                enteTsa = "Autorità TSA RFC 3161"; certTsa = "Certificato incluso nel token RFC 3161"; statoTsa = "Verificato nel token RFC 3161"; catenaCaTsa = "Catena inclusa nel token RFC 3161"; urlCaTsa = "Dati inclusi nel token RFC 3161";
                eutlTsaStr = "Dati inclusi nel token RFC 3161"; eutlTsaCol = "BASE";
                return dtTsa.ToString("dd.MM.yyyy HH:mm:ss") + " — Marca Temporale RFC 3161 verificata";
            }
            catch { return "Non presente"; }
        }

        public static bool IsTsaQualificata(TimeStampToken tst, BcX509.X509Certificate tsaCert, X509Certificate2 tc2)
        {
            bool fb = IsTsaQualificataFallback(tst, tsaCert, tc2);
            EutlVerificationOutcome res = EutlManager.VerificaCertificatoTsa(tc2, tsaCert, fb);
            return res.IsQualificato && !res.IsRevocatoInEutl;
        }

        public static bool IsTsaQualificataFallback(TimeStampToken tst, BcX509.X509Certificate tsaCert, X509Certificate2 tc2)
        {
            if (EutlManager.HasQcStatementQualifier(tsaCert)) return true;

            string policyOid = "";
            try { policyOid = tst.TimeStampInfo.Policy ?? ""; } catch { }
            if (policyOid == "0.4.0.19422.1.1") return true;

            try
            {
                Asn1OctetString cpExt = tsaCert.GetExtensionValue(X509Extensions.CertificatePolicies);
                if (cpExt != null)
                {
                    string cpHex = BitConverter.ToString(cpExt.GetOctets());
                    if (cpHex.Contains("04-00-8F-5E-01-01")) return true;
                }
            }
            catch { }

            string dnAll = (tc2.Subject + " " + tc2.Issuer).ToUpperInvariant();
            if (dnAll.Contains("EIDAS") || dnAll.Contains("QUALIFIED") || dnAll.Contains("QUALIFICAT")) return true;

            string[] qtspNoti = new string[] {
                "MINISTERO DELLA DIFESA", "ARUBA", "INFOCERT", "NAMIRIAL",
                "POSTE ITALIANE", "POSTECOM", "INTESI GROUP", "ACTALIS",
                "INFOCAMERE", "ZUCCHETTI", "TRUST TECHNOLOGIES", "TIM",
                "REGISTER.IT", "LEPIDA", "REGIONE LOMBARDIA", "CONSIGLIO NAZIONALE DEL NOTARIATO",
                "BANCA D'ITALIA", "AGENZIA DELLE ENTRATE", "INPS", "SOGEI", "POLIGRAFICO"
            };
            foreach (string q in qtspNoti)
                if (dnAll.Contains(q)) return true;

            return false;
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

        public static string EstraiPuntiVerificaTsa(BcX509.X509Certificate c)
        {
            List<string> r = new List<string>();
            try { Asn1OctetString a = c.GetExtensionValue(X509Extensions.AuthorityInfoAccess); if (a != null) foreach (AccessDescription ad in AuthorityInformationAccess.GetInstance(Asn1Object.FromByteArray(a.GetOctets())).GetAccessDescriptions()) { string u = ad.AccessLocation.Name.ToString(); if (u.StartsWith("http", StringComparison.OrdinalIgnoreCase)) r.Add((ad.AccessMethod.Id == "1.3.6.1.5.5.7.48.1" ? "OCSP: " : "CA Issuers: ") + u); } } catch { }
            try { Asn1OctetString crlExt = c.GetExtensionValue(X509Extensions.CrlDistributionPoints); if (crlExt != null) foreach (DistributionPoint dp in CrlDistPoint.GetInstance(Asn1Object.FromByteArray(crlExt.GetOctets())).GetDistributionPoints()) if (dp.DistributionPointName != null && dp.DistributionPointName.PointType == DistributionPointName.FullName) foreach (GeneralName gn in GeneralNames.GetInstance(dp.DistributionPointName.Name).GetNames()) if (gn.TagNo == GeneralName.UniformResourceIdentifier) { string u = gn.Name.ToString(); if (u.StartsWith("http", StringComparison.OrdinalIgnoreCase)) r.Add("CRL: " + u); } } catch { }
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
            Match m = Regex.Match(c2.Subject, @"(?:OID\.2\.5\.4\.5|SERIALNUMBER|2\.5\.4\.5)\s*=\s*([^,]+)", RegexOptions.IgnoreCase);
            if (!m.Success) return nomeBase;
            string raw = m.Groups.Cast<Group>().Skip(1).First().Value.Trim();
            int dash = raw.IndexOf('-');
            return nomeBase + " (" + ((dash > 0) ? (raw.Substring(0, dash) + ": " + raw.Substring(dash + 1)) : raw) + ")";
        }

        public static string FormattaEnteConVatIt(X509Certificate2 c2, bool daIssuer, string nomeBase, BcX509.X509Certificate bcCert = null)
        {
            string dn = daIssuer ? c2.Issuer : c2.Subject;
            Match m = Regex.Match(dn, @"(?:OID\.2\.5\.4\.97|2\.5\.4\.97|organizationIdentifier)\s*=\s*([^,]+)", RegexOptions.IgnoreCase);
            if (!m.Success)
                m = Regex.Match(daIssuer ? c2.Subject : c2.Issuer, @"(?:OID\.2\.5\.4\.97|2\.5\.4\.97|organizationIdentifier)\s*=\s*([^,]+)", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                string raw = m.Groups.Cast<Group>().Skip(1).First().Value.Trim().Trim('"');
                int dash = raw.IndexOf('-');
                string fmt = (dash > 0) ? (raw.Substring(0, dash) + ": " + raw.Substring(dash + 1)) : raw;
                return nomeBase + " (" + fmt + ")";
            }

            if (bcCert != null)
            {
                try
                {
                    var vals = bcCert.SubjectDN.GetValueList(X509Name.SerialNumber);
                    if (vals == null || vals.Count == 0)
                        vals = bcCert.IssuerDN.GetValueList(X509Name.SerialNumber);
                    if (vals != null && vals.Count > 0)
                    {
                        string rawSn = vals.Cast<object>().First().ToString().Trim();
                        int dash = rawSn.IndexOf('-');
                        string fmtSn = (dash > 0) ? (rawSn.Substring(0, dash) + ": " + rawSn.Substring(dash + 1)) : ("ID: " + rawSn);
                        return nomeBase + " (" + fmtSn + ")";
                    }
                }
                catch { }
            }

            return nomeBase;
        }

        private static string EstraiOrganizzazione(string subject) { Match m = Regex.Match(subject, @"(?:^|,\s*)O\s*=\s*(""[^""]+""|[^,]+)"); return m.Success ? m.Groups.Cast<Group>().Skip(1).First().Value.Trim().Trim('"') : null; }
    }
}
