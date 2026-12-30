using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto.Tls;
using Org.BouncyCastle.Security;
using BcX509 = Org.BouncyCastle.X509;

namespace eIDASign
{
    public class EutlServiceEntry
    {
        public string Country { get; set; }
        public string TspName { get; set; }
        public string ServiceName { get; set; }
        public string ServiceType { get; set; }
        public string Status { get; set; }
        public string StatusStartingTime { get; set; }
        public string CertSha256 { get; set; }
        public string SubjectDn { get; set; }
    }

    public class EutlCacheData
    {
        public DateTime LastUpdatedUtc { get; set; }
        public int CountriesCount { get; set; }
        public List<string> DownloadedCountries { get; set; }
        public List<EutlServiceEntry> Services { get; set; }

        public EutlCacheData()
        {
            DownloadedCountries = new List<string>();
            Services = new List<EutlServiceEntry>();
        }
    }

    public class EutlVerificationOutcome
    {
        public bool CachePresente { get; set; }
        public bool ListaPaesePresente { get; set; }
        public string CodicePaese { get; set; }
        public string NomeListaNazionale { get; set; }
        public bool TrovatoInEutl { get; set; }
        public bool IsQualificato { get; set; }
        public bool IsRevocatoInEutl { get; set; }
        public bool IsFeaIstituzionale { get; set; }
        public string TestoRigaReport { get; set; }
        public string ColoreCategoria { get; set; } // "VERDONE", "BLU", "AMBRA", "GRANATA", "BASE"
    }

    public static class EutlManager
    {
        public const string URL_EU_LOTL = "https://ec.europa.eu/tools/lotl/eu-lotl.xml";
        public const string URL_TSL_IT = "https://eidas.agid.gov.it/TL/TSL-IT.xml";
        public const string URL_TSL_IT_HTTP = "http://eidas.agid.gov.it/TL/TSL-IT.xml";

        [DllImport("urlmon.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int URLDownloadToFileW(
            IntPtr pCaller,
            string szURL,
            string szFileName,
            uint dwReserved,
            IntPtr lpfnCB);

        private static EutlCacheData _cachedMemory = null;
        private static bool _cacheLoadedFromDisk = false;

        private static void ConfiguraSicurezzaTls()
        {
            try
            {
                ServicePointManager.Expect100Continue = false;
                ServicePointManager.SecurityProtocol =
                    SecurityProtocolType.Tls12 |
                    (SecurityProtocolType)12288 |
                    SecurityProtocolType.Tls11 |
                    SecurityProtocolType.Tls;
                ServicePointManager.ServerCertificateValidationCallback =
                    delegate(object sender, X509Certificate cert, X509Chain chain, SslPolicyErrors errors)
                    {
                        return true;
                    };
            }
            catch { }
        }

        public static string GetCacheFilePath()
        {
            string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "eIDASign");
            if (!Directory.Exists(appData))
            {
                try { Directory.CreateDirectory(appData); } catch { }
            }
            return Path.Combine(appData, "eutl_cache.xml");
        }

        public static EutlCacheData CaricaCache(bool forzaRilettura = false)
        {
            if (_cacheLoadedFromDisk && !forzaRilettura)
                return _cachedMemory;

            _cacheLoadedFromDisk = true;
            string path = GetCacheFilePath();
            if (!File.Exists(path))
            {
                _cachedMemory = null;
                return null;
            }

            try
            {
                XmlDocument doc = new XmlDocument();
                doc.Load(path);
                XmlElement root = doc.DocumentElement;
                if (root == null) return null;

                EutlCacheData data = new EutlCacheData();
                string dtStr = root.GetAttribute("updatedUtc");
                DateTime dtParsed;
                if (DateTime.TryParse(dtStr, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out dtParsed))
                    data.LastUpdatedUtc = dtParsed;
                else
                    data.LastUpdatedUtc = File.GetLastWriteTimeUtc(path);

                int cCount = 0;
                int.TryParse(root.GetAttribute("countries"), out cCount);
                data.CountriesCount = cCount;

                string dlList = root.GetAttribute("downloadedList");
                if (!string.IsNullOrWhiteSpace(dlList))
                {
                    foreach (string c in dlList.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        string norm = c.Trim().ToUpperInvariant();
                        if (!string.IsNullOrEmpty(norm) && !data.DownloadedCountries.Contains(norm))
                            data.DownloadedCountries.Add(norm);
                    }
                }

                XmlNodeList nodes = root.SelectNodes("Service");
                if (nodes != null)
                {
                    foreach (XmlNode n in nodes)
                    {
                        XmlElement el = n as XmlElement;
                        if (el == null) continue;
                        string cCode = (el.GetAttribute("country") ?? "").Trim().ToUpperInvariant();
                        if (!string.IsNullOrEmpty(cCode) && !data.DownloadedCountries.Contains(cCode))
                            data.DownloadedCountries.Add(cCode);

                        data.Services.Add(new EutlServiceEntry
                        {
                            Country = cCode,
                            TspName = el.GetAttribute("tsp"),
                            ServiceName = el.GetAttribute("name"),
                            ServiceType = el.GetAttribute("type"),
                            Status = el.GetAttribute("status"),
                            StatusStartingTime = el.GetAttribute("since"),
                            CertSha256 = el.GetAttribute("sha256"),
                            SubjectDn = el.GetAttribute("subject")
                        });
                    }
                }

                _cachedMemory = data.Services.Count > 0 ? data : null;
                return _cachedMemory;
            }
            catch
            {
                _cachedMemory = null;
                return null;
            }
        }

        public static void SalvaCache(EutlCacheData data)
        {
            string path = GetCacheFilePath();
            string tmpPath = path + ".tmp";

            XmlDocument doc = new XmlDocument();
            XmlDeclaration decl = doc.CreateXmlDeclaration("1.0", "UTF-8", null);
            doc.AppendChild(decl);

            XmlElement root = doc.CreateElement("EutlCache");
            root.SetAttribute("updatedUtc", data.LastUpdatedUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            root.SetAttribute("countries", data.CountriesCount.ToString(CultureInfo.InvariantCulture));
            root.SetAttribute("downloadedList", string.Join(",", data.DownloadedCountries ?? new List<string>()));
            doc.AppendChild(root);

            foreach (EutlServiceEntry s in data.Services)
            {
                XmlElement el = doc.CreateElement("Service");
                el.SetAttribute("country", s.Country ?? "");
                el.SetAttribute("tsp", s.TspName ?? "");
                el.SetAttribute("name", s.ServiceName ?? "");
                el.SetAttribute("type", s.ServiceType ?? "");
                el.SetAttribute("status", s.Status ?? "");
                el.SetAttribute("since", s.StatusStartingTime ?? "");
                el.SetAttribute("sha256", s.CertSha256 ?? "");
                el.SetAttribute("subject", s.SubjectDn ?? "");
                root.AppendChild(el);
            }

            doc.Save(tmpPath);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmpPath, path);

            _cachedMemory = data;
            _cacheLoadedFromDisk = true;
        }

        public static List<KeyValuePair<string, string>> ScaricaElencoPuntatoriTsl()
        {
            ConfiguraSicurezzaTls();
            List<KeyValuePair<string, string>> lista = new List<KeyValuePair<string, string>>();
            lista.Add(new KeyValuePair<string, string>("IT", URL_TSL_IT));

            byte[] lotlBytes = ScaricaBytesConFallback("EU", URL_EU_LOTL, 22000);
            XmlDocument doc = new XmlDocument();
            using (MemoryStream ms = new MemoryStream(lotlBytes))
                doc.Load(ms);

            XmlNodeList pointers = doc.SelectNodes("//*[local-name()='OtherTSLPointer']");
            if (pointers != null)
            {
                foreach (XmlNode ptr in pointers)
                {
                    XmlNode locNode = ptr.SelectSingleNode("*[local-name()='TSLLocation']");
                    if (locNode == null) continue;
                    string url = (locNode.InnerText ?? "").Trim();
                    if (!url.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;

                    string mime = "";
                    XmlNode mimeNode = ptr.SelectSingleNode(".//*[local-name()='MimeType']");
                    if (mimeNode != null) mime = (mimeNode.InnerText ?? "").Trim().ToLowerInvariant();
                    if (!string.IsNullOrEmpty(mime) && !mime.Contains("xml")) continue;

                    string tslType = "";
                    XmlNode typeNode = ptr.SelectSingleNode(".//*[local-name()='TSLType']");
                    if (typeNode != null) tslType = (typeNode.InnerText ?? "").Trim().ToLowerInvariant();
                    if (tslType.Contains("lotl")) continue;

                    string territory = "";
                    XmlNode terrNode = ptr.SelectSingleNode(".//*[local-name()='SchemeTerritory']");
                    if (terrNode != null) territory = (terrNode.InnerText ?? "").Trim().ToUpperInvariant();

                    if (territory == "EU" || url.Equals(URL_EU_LOTL, StringComparison.OrdinalIgnoreCase)) continue;
                    if (territory == "IT")
                    {
                        lista[0] = new KeyValuePair<string, string>("IT", url);
                        continue;
                    }

                    string label = string.IsNullOrEmpty(territory) ? "UE" : territory;
                    if (!lista.Any(x => x.Value.Equals(url, StringComparison.OrdinalIgnoreCase)))
                        lista.Add(new KeyValuePair<string, string>(label, url));
                }
            }

            return lista;
        }

        public static List<EutlServiceEntry> ScaricaEEstraiServiziTsl(string countryCode, string tslUrl)
        {
            ConfiguraSicurezzaTls();
            List<EutlServiceEntry> risultati = new List<EutlServiceEntry>();
            string normCountry = (countryCode ?? "").Trim().ToUpperInvariant();
            byte[] rawBytes = ScaricaBytesConFallback(normCountry, tslUrl, 20000);

            string rawStart = Encoding.UTF8.GetString(rawBytes, 0, Math.Min(64, rawBytes.Length)).TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
            if (rawStart.StartsWith("{") || rawStart.StartsWith("["))
            {
                return EstraiServiziDaJsonEfda(normCountry, Encoding.UTF8.GetString(rawBytes));
            }

            XmlDocument doc = new XmlDocument();
            using (MemoryStream ms = new MemoryStream(rawBytes))
                doc.Load(ms);

            string territory = normCountry;
            XmlNode terrNode = doc.SelectSingleNode("//*[local-name()='SchemeInformation']/*[local-name()='SchemeTerritory']");
            if (terrNode != null && !string.IsNullOrWhiteSpace(terrNode.InnerText))
                territory = terrNode.InnerText.Trim().ToUpperInvariant();

            XmlNodeList tspNodes = doc.SelectNodes("//*[local-name()='TrustServiceProvider']");
            if (tspNodes == null) return risultati;

            foreach (XmlNode tspNode in tspNodes)
            {
                string tspName = EstraiNomeMultilingua(tspNode.SelectSingleNode("*[local-name()='TSPInformation']/*[local-name()='TSPName']"));
                XmlNodeList svcNodes = tspNode.SelectNodes(".//*[local-name()='TSPService']");
                if (svcNodes == null) continue;

                foreach (XmlNode svcNode in svcNodes)
                {
                    XmlNode infoNode = svcNode.SelectSingleNode("*[local-name()='ServiceInformation']");
                    if (infoNode == null) continue;

                    string svcType = TestoNodo(infoNode.SelectSingleNode("*[local-name()='ServiceTypeIdentifier']"));
                    string svcName = EstraiNomeMultilingua(infoNode.SelectSingleNode("*[local-name()='ServiceName']"));
                    string svcStatus = TestoNodo(infoNode.SelectSingleNode("*[local-name()='ServiceStatus']"));
                    string statusSince = TestoNodo(infoNode.SelectSingleNode("*[local-name()='StatusStartingTime']"));

                    XmlNodeList certNodes = infoNode.SelectNodes(".//*[local-name()='X509Certificate']");
                    if (certNodes == null) continue;

                    foreach (XmlNode certNode in certNodes)
                    {
                        string b64 = (certNode.InnerText ?? "").Trim();
                        if (string.IsNullOrEmpty(b64)) continue;
                        try
                        {
                            byte[] rawDer = Convert.FromBase64String(b64);
                            X509Certificate2 x2 = new X509Certificate2(rawDer);
                            string sha256 = CalcolaSha256Hex(rawDer);

                            risultati.Add(new EutlServiceEntry
                            {
                                Country = territory,
                                TspName = tspName,
                                ServiceName = svcName,
                                ServiceType = svcType,
                                Status = svcStatus,
                                StatusStartingTime = statusSince,
                                CertSha256 = sha256,
                                SubjectDn = x2.Subject
                            });
                        }
                        catch { }
                    }
                }
            }

            return risultati;
        }

        private static List<EutlServiceEntry> EstraiServiziDaJsonEfda(string countryCode, string jsonText)
        {
            List<EutlServiceEntry> lista = new List<EutlServiceEntry>();
            if (string.IsNullOrWhiteSpace(jsonText)) return lista;

            MatchCollection b64Matches = Regex.Matches(jsonText, "\"base64\"\\s*:\\s*\"([A-Za-z0-9+/=\\r\\n]+)\"");
            if (b64Matches.Count == 0)
                b64Matches = Regex.Matches(jsonText, "\"cert(?:ificate)?(?:B64|Base64)?\"\\s*:\\s*\"(MII[A-Za-z0-9+/=\\r\\n]+)\"");

            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in b64Matches)
            {
                string b64 = m.Groups[1].Value.Replace("\\r", "").Replace("\\n", "").Replace("\r", "").Replace("\n", "").Trim();
                if (b64.Length < 100) continue;
                try
                {
                    byte[] rawDer = Convert.FromBase64String(b64);
                    string sha256 = CalcolaSha256Hex(rawDer);
                    if (seen.Contains(sha256)) continue;
                    seen.Add(sha256);

                    X509Certificate2 x2 = new X509Certificate2(rawDer);
                    int startCtx = Math.Max(0, m.Index - 900);
                    int lenCtx = Math.Min(jsonText.Length - startCtx, 1400);
                    string ctx = jsonText.Substring(startCtx, lenCtx);

                    string svcType = "http://uri.etsi.org/TrstSvc/Svctype/CA/QC";
                    Match mType = Regex.Match(ctx, "\"(?:serviceType|type)\"\\s*:\\s*\"([^\"]+)\"");
                    if (mType.Success) svcType = mType.Groups[1].Value;

                    string svcStatus = "http://uri.etsi.org/TrstSvc/TrustedList/Svcstatus/granted";
                    Match mStat = Regex.Match(ctx, "\"(?:currentStatus|status)\"\\s*:\\s*\"([^\"]+)\"");
                    if (mStat.Success) svcStatus = mStat.Groups[1].Value;

                    string tspName = "";
                    Match mTsp = Regex.Match(ctx, "\"(?:tspName|name)\"\\s*:\\s*\"([^\"]+)\"");
                    if (mTsp.Success) tspName = mTsp.Groups[1].Value;

                    lista.Add(new EutlServiceEntry
                    {
                        Country = countryCode,
                        TspName = tspName,
                        ServiceName = tspName,
                        ServiceType = svcType,
                        Status = svcStatus,
                        StatusStartingTime = "",
                        CertSha256 = sha256,
                        SubjectDn = x2.Subject
                    });
                }
                catch { }
            }
            return lista;
        }

        private static string EstraiCodicePaeseCertificato(X509Certificate2 cert)
        {
            if (cert == null) return "EU";
            string[] dns = new string[] { cert.Issuer ?? "", cert.Subject ?? "" };
            foreach (string dn in dns)
            {
                Match m = Regex.Match(dn, @"(?:^|,\s*)C\s*=\s*([A-Za-z]{2})\b");
                if (m.Success)
                    return m.Groups[1].Value.Trim().ToUpperInvariant();
            }
            return "EU";
        }

        private static string FormattaEtichettaListaNazionale(string countryCode)
        {
            if (string.IsNullOrEmpty(countryCode) || countryCode == "EU")
                return "EUTL";
            if (countryCode == "IT")
                return "TL-IT (AgID)";
            return "TL-" + countryCode;
        }

        private static string NormalizzaDnPerConfronto(string dn)
        {
            if (string.IsNullOrWhiteSpace(dn)) return "";
            string[] parts = dn.Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> normParts = new List<string>();
            foreach (string p in parts)
            {
                string trimmed = Regex.Replace(p.Trim(), @"\s+", " ").ToUpperInvariant();
                if (!string.IsNullOrEmpty(trimmed))
                    normParts.Add(trimmed);
            }
            normParts.Sort(StringComparer.Ordinal);
            return string.Join("|", normParts);
        }

        public static EutlVerificationOutcome VerificaCertificatoFirma(X509Certificate2 signerCert, BcX509.X509Certificate bcSignerCert, DateTime dataRif)
        {
            EutlCacheData cache = CaricaCache(false);
            bool qcAsn1 = HasQcStatementQualifier(bcSignerCert);
            bool feaNazionale = IsCaIstituzionaleFeaNazionale(signerCert);
            string countryCode = EstraiCodicePaeseCertificato(signerCert);
            string nomeLista = FormattaEtichettaListaNazionale(countryCode);

            bool listaPaeseDisponibile = false;
            string dataAggStr = "";
            if (cache != null && cache.Services != null && cache.Services.Count > 0)
            {
                dataAggStr = cache.LastUpdatedUtc.ToLocalTime().ToString("dd.MM.yyyy");
                if (countryCode == "EU")
                    listaPaeseDisponibile = cache.DownloadedCountries.Count > 0;
                else
                    listaPaeseDisponibile = cache.DownloadedCountries.Contains(countryCode);
            }

            if (!listaPaeseDisponibile)
            {
                if (qcAsn1)
                {
                    return new EutlVerificationOutcome
                    {
                        CachePresente = (cache != null),
                        ListaPaesePresente = false,
                        CodicePaese = countryCode,
                        NomeListaNazionale = nomeLista,
                        TrovatoInEutl = false,
                        IsQualificato = true,
                        IsRevocatoInEutl = false,
                        IsFeaIstituzionale = false,
                        ColoreCategoria = "VERDONE",
                        TestoRigaReport = "CERTIFICATO QUALIFICATO CONFORME eIDAS\n(Profilo ETSI QCStatements | Lista " + nomeLista + ": non scaricata)"
                    };
                }
                else
                {
                    return new EutlVerificationOutcome
                    {
                        CachePresente = (cache != null),
                        ListaPaesePresente = false,
                        CodicePaese = countryCode,
                        NomeListaNazionale = nomeLista,
                        TrovatoInEutl = false,
                        IsQualificato = false,
                        IsRevocatoInEutl = false,
                        IsFeaIstituzionale = feaNazionale,
                        ColoreCategoria = "BLU",
                        TestoRigaReport = "CA Non Qualificata — Lista " + nomeLista + " non scaricata\n(Firma Elettronica Avanzata conforme eIDAS/CAD | Lista " + nomeLista + ": non scaricata)"
                    };
                }
            }

            List<X509Certificate2> catena = CostruisciCatenaCompleta(signerCert);
            HashSet<string> impronteCatena = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> dnCatena = new HashSet<string>(StringComparer.Ordinal);
            foreach (X509Certificate2 c in catena)
            {
                impronteCatena.Add(CalcolaSha256Hex(c.RawData));
                string nSub = NormalizzaDnPerConfronto(c.Subject);
                string nIss = NormalizzaDnPerConfronto(c.Issuer);
                if (!string.IsNullOrEmpty(nSub)) dnCatena.Add(nSub);
                if (!string.IsNullOrEmpty(nIss)) dnCatena.Add(nIss);
            }

            List<EutlServiceEntry> matches = cache.Services
                .Where(s => !string.IsNullOrEmpty(s.CertSha256) && impronteCatena.Contains(s.CertSha256))
                .ToList();

            if (matches.Count == 0 && dnCatena.Count > 0)
            {
                matches = cache.Services
                    .Where(s => !string.IsNullOrEmpty(s.SubjectDn) && dnCatena.Contains(NormalizzaDnPerConfronto(s.SubjectDn)))
                    .ToList();
            }

            if (matches.Count > 0)
            {
                EutlServiceEntry matchQc = matches.FirstOrDefault(m =>
                    !string.IsNullOrEmpty(m.ServiceType) &&
                    m.ServiceType.IndexOf("CA/QC", StringComparison.OrdinalIgnoreCase) >= 0);

                EutlServiceEntry best = matchQc ?? matches.First();
                string listaEffettiva = FormattaEtichettaListaNazionale(!string.IsNullOrEmpty(best.Country) ? best.Country : countryCode);
                bool isQcType = matchQc != null;
                bool isGranted = !string.IsNullOrEmpty(best.Status) &&
                                 (best.Status.IndexOf("granted", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                  best.Status.IndexOf("recognisedatnationallevel", StringComparison.OrdinalIgnoreCase) >= 0);
                bool isWithdrawn = !string.IsNullOrEmpty(best.Status) &&
                                   (best.Status.IndexOf("withdrawn", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    best.Status.IndexOf("revoked", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    best.Status.IndexOf("deprecated", StringComparison.OrdinalIgnoreCase) >= 0);

                if (isWithdrawn && !isGranted)
                {
                    return new EutlVerificationOutcome
                    {
                        CachePresente = true,
                        ListaPaesePresente = true,
                        CodicePaese = countryCode,
                        NomeListaNazionale = listaEffettiva,
                        TrovatoInEutl = true,
                        IsQualificato = false,
                        IsRevocatoInEutl = true,
                        IsFeaIstituzionale = false,
                        ColoreCategoria = "GRANATA",
                        TestoRigaReport = "ATTENZIONE — Prestatore/Servizio revocato o non più attivo nella " + listaEffettiva + "\n(Aggiornamento " + listaEffettiva + ": " + dataAggStr + ")"
                    };
                }

                if (isQcType && isGranted)
                {
                    if (qcAsn1 || !feaNazionale)
                    {
                        return new EutlVerificationOutcome
                        {
                            CachePresente = true,
                            ListaPaesePresente = true,
                            CodicePaese = countryCode,
                            NomeListaNazionale = listaEffettiva,
                            TrovatoInEutl = true,
                            IsQualificato = true,
                            IsRevocatoInEutl = false,
                            IsFeaIstituzionale = false,
                            ColoreCategoria = "VERDONE",
                            TestoRigaReport = "PRESENTE IN " + listaEffettiva + " — Prestatore Qualificato CA/QC attivo\n(Qualifica eIDAS verificata | Aggiornamento " + listaEffettiva + ": " + dataAggStr + ")"
                        };
                    }
                }

                return new EutlVerificationOutcome
                {
                    CachePresente = true,
                    ListaPaesePresente = true,
                    CodicePaese = countryCode,
                    NomeListaNazionale = listaEffettiva,
                    TrovatoInEutl = true,
                    IsQualificato = false,
                    IsRevocatoInEutl = false,
                    IsFeaIstituzionale = true,
                    ColoreCategoria = "BLU",
                    TestoRigaReport = "CA Non Qualificata — Censita in " + listaEffettiva + "\n(Firma Elettronica Avanzata conforme eIDAS/CAD | Aggiornamento " + listaEffettiva + ": " + dataAggStr + ")"
                };
            }

            if (qcAsn1)
            {
                return new EutlVerificationOutcome
                {
                    CachePresente = true,
                    ListaPaesePresente = true,
                    CodicePaese = countryCode,
                    NomeListaNazionale = nomeLista,
                    TrovatoInEutl = false,
                    IsQualificato = true,
                    IsRevocatoInEutl = false,
                    IsFeaIstituzionale = false,
                    ColoreCategoria = "VERDONE",
                    TestoRigaReport = "CERTIFICATO QUALIFICATO CONFORME eIDAS\n(Profilo ETSI QCStatements | Aggiornamento " + nomeLista + ": " + dataAggStr + ")"
                };
            }

            return new EutlVerificationOutcome
            {
                CachePresente = true,
                ListaPaesePresente = true,
                CodicePaese = countryCode,
                NomeListaNazionale = nomeLista,
                TrovatoInEutl = false,
                IsQualificato = false,
                IsRevocatoInEutl = false,
                IsFeaIstituzionale = true,
                ColoreCategoria = "AMBRA",
                TestoRigaReport = "CA Non Qualificata — Non censita in " + nomeLista + "\n(Firma Elettronica Avanzata conforme eIDAS/CAD | Aggiornamento " + nomeLista + ": " + dataAggStr + ")"
            };
        }

        public static EutlVerificationOutcome VerificaCertificatoTsa(X509Certificate2 tsaCert, BcX509.X509Certificate bcTsaCert, bool isQtsFallback)
        {
            EutlCacheData cache = CaricaCache(false);
            string countryCode = EstraiCodicePaeseCertificato(tsaCert);
            string nomeLista = FormattaEtichettaListaNazionale(countryCode);

            bool listaPaeseDisponibile = false;
            string dataAggStr = "";
            if (cache != null && cache.Services != null && cache.Services.Count > 0)
            {
                dataAggStr = cache.LastUpdatedUtc.ToLocalTime().ToString("dd.MM.yyyy");
                if (countryCode == "EU")
                    listaPaeseDisponibile = cache.DownloadedCountries.Count > 0;
                else
                    listaPaeseDisponibile = cache.DownloadedCountries.Contains(countryCode);
            }

            if (!listaPaeseDisponibile)
            {
                return new EutlVerificationOutcome
                {
                    CachePresente = (cache != null),
                    ListaPaesePresente = false,
                    CodicePaese = countryCode,
                    NomeListaNazionale = nomeLista,
                    TrovatoInEutl = false,
                    IsQualificato = isQtsFallback,
                    IsRevocatoInEutl = false,
                    ColoreCategoria = isQtsFallback ? "VERDONE" : "BLU",
                    TestoRigaReport = (isQtsFallback ? "SERVIZIO TSA QUALIFICATO CONFORME eIDAS" : "SERVIZIO TSA CONFORME RFC 3161") +
                                      "\n(Lista " + nomeLista + ": non scaricata)"
                };
            }

            List<X509Certificate2> catena = CostruisciCatenaCompleta(tsaCert);
            HashSet<string> impronteCatena = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> dnCatena = new HashSet<string>(StringComparer.Ordinal);
            foreach (X509Certificate2 c in catena)
            {
                impronteCatena.Add(CalcolaSha256Hex(c.RawData));
                string nSub = NormalizzaDnPerConfronto(c.Subject);
                string nIss = NormalizzaDnPerConfronto(c.Issuer);
                if (!string.IsNullOrEmpty(nSub)) dnCatena.Add(nSub);
                if (!string.IsNullOrEmpty(nIss)) dnCatena.Add(nIss);
            }

            List<EutlServiceEntry> matches = cache.Services
                .Where(s => !string.IsNullOrEmpty(s.CertSha256) && impronteCatena.Contains(s.CertSha256))
                .ToList();

            if (matches.Count == 0 && dnCatena.Count > 0)
            {
                matches = cache.Services
                    .Where(s => !string.IsNullOrEmpty(s.SubjectDn) && dnCatena.Contains(NormalizzaDnPerConfronto(s.SubjectDn)))
                    .ToList();
            }

            if (matches.Count > 0)
            {
                EutlServiceEntry matchQtst = matches.FirstOrDefault(m =>
                    !string.IsNullOrEmpty(m.ServiceType) &&
                    (m.ServiceType.IndexOf("TSA/QTST", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     m.ServiceType.IndexOf("CA/QC", StringComparison.OrdinalIgnoreCase) >= 0));

                EutlServiceEntry best = matchQtst ?? matches.First();
                string listaEffettiva = FormattaEtichettaListaNazionale(!string.IsNullOrEmpty(best.Country) ? best.Country : countryCode);
                bool isGranted = !string.IsNullOrEmpty(best.Status) &&
                                 best.Status.IndexOf("granted", StringComparison.OrdinalIgnoreCase) >= 0;
                bool isWithdrawn = !string.IsNullOrEmpty(best.Status) &&
                                   (best.Status.IndexOf("withdrawn", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                    best.Status.IndexOf("revoked", StringComparison.OrdinalIgnoreCase) >= 0);

                if (isWithdrawn && !isGranted)
                {
                    return new EutlVerificationOutcome
                    {
                        CachePresente = true,
                        ListaPaesePresente = true,
                        CodicePaese = countryCode,
                        NomeListaNazionale = listaEffettiva,
                        TrovatoInEutl = true,
                        IsQualificato = false,
                        IsRevocatoInEutl = true,
                        ColoreCategoria = "GRANATA",
                        TestoRigaReport = "ATTENZIONE — Servizio TSA revocato o non più attivo nella " + listaEffettiva + "\n(Aggiornamento " + listaEffettiva + ": " + dataAggStr + ")"
                    };
                }

                if (matchQtst != null && isGranted)
                {
                    return new EutlVerificationOutcome
                    {
                        CachePresente = true,
                        ListaPaesePresente = true,
                        CodicePaese = countryCode,
                        NomeListaNazionale = listaEffettiva,
                        TrovatoInEutl = true,
                        IsQualificato = true,
                        IsRevocatoInEutl = false,
                        ColoreCategoria = "VERDONE",
                        TestoRigaReport = "PRESENTE IN " + listaEffettiva + " — Servizio TSA Qualificato TSA/QTST attivo\n(Qualifica eIDAS verificata | Aggiornamento " + listaEffettiva + ": " + dataAggStr + ")"
                    };
                }
            }

            if (isQtsFallback)
            {
                return new EutlVerificationOutcome
                {
                    CachePresente = true,
                    ListaPaesePresente = true,
                    CodicePaese = countryCode,
                    NomeListaNazionale = nomeLista,
                    TrovatoInEutl = false,
                    IsQualificato = true,
                    IsRevocatoInEutl = false,
                    ColoreCategoria = "VERDONE",
                    TestoRigaReport = "SERVIZIO TSA QUALIFICATO CONFORME eIDAS\n(Policy QTS / QTSP | Aggiornamento " + nomeLista + ": " + dataAggStr + ")"
                };
            }

            return new EutlVerificationOutcome
            {
                CachePresente = true,
                ListaPaesePresente = true,
                CodicePaese = countryCode,
                NomeListaNazionale = nomeLista,
                TrovatoInEutl = false,
                IsQualificato = false,
                IsRevocatoInEutl = false,
                ColoreCategoria = "BLU",
                TestoRigaReport = "SERVIZIO TSA CONFORME RFC 3161\n(Marca Temporale Elettronica | Aggiornamento " + nomeLista + ": " + dataAggStr + ")"
            };
        }

        public static bool HasQcStatementQualifier(BcX509.X509Certificate c)
        {
            if (c == null) return false;
            try
            {
                Asn1OctetString e = c.GetExtensionValue(X509Extensions.QCStatements);
                if (e == null) return false;
                string d = BitConverter.ToString(e.GetOctets());
                return d.Contains("04-00-8E-46-01-01") || d.Contains("04-00-8E-46-01-04");
            }
            catch { return false; }
        }

        public static bool IsCaIstituzionaleFeaNazionale(X509Certificate2 c2)
        {
            if (c2 == null) return false;
            string all = ((c2.Subject ?? "") + " " + (c2.Issuer ?? "")).ToUpperInvariant();
            if (all.Contains("ITALIAN ELECTRONIC IDENTITY CARD") ||
                all.Contains("MINISTERO DELL'INTERNO") ||
                all.Contains("MINISTERO DELLE FINANZE") ||
                all.Contains("MINISTERO DELL'ECONOMIA") ||
                all.Contains("CARTA NAZIONALE DEI SERVIZI") ||
                all.Contains("TS-CNS") ||
                all.Contains("REGIONE ") ||
                all.Contains("PROVINCIA AUTONOMA") ||
                all.Contains("SERVIZI E-GOVERNMENT") ||
                all.Contains("AGENZIA DELLE ENTRATE") ||
                all.Contains("INPS") ||
                all.Contains("SOGEI") ||
                all.Contains("INFOCAMERE") ||
                all.Contains("LEPIDA"))
            {
                return true;
            }
            return false;
        }

        private static List<X509Certificate2> CostruisciCatenaCompleta(X509Certificate2 cert)
        {
            List<X509Certificate2> list = new List<X509Certificate2> { cert };
            try
            {
                X509Chain ch = new X509Chain();
                ch.ChainPolicy.RevocationMode = X509RevocationMode.NoCheck;
                ch.ChainPolicy.UrlRetrievalTimeout = TimeSpan.FromSeconds(5);
                ch.Build(cert);
                if (ch.ChainElements.Count > 1)
                {
                    list.Clear();
                    foreach (X509ChainElement el in ch.ChainElements)
                        list.Add(el.Certificate);
                }
            }
            catch { }
            return list;
        }

        private static byte[] ScaricaBytesConFallback(string countryCode, string url, int timeoutMs)
        {
            Exception lastEx = null;
            List<string> candidateUrls = new List<string> { url };

            if (url.Equals(URL_TSL_IT, StringComparison.OrdinalIgnoreCase) ||
                url.IndexOf("eidas.agid.gov.it/TL/TSL-IT.xml", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                if (!candidateUrls.Contains(URL_TSL_IT_HTTP))
                    candidateUrls.Add(URL_TSL_IT_HTTP);
            }

            if (!string.IsNullOrEmpty(countryCode) && countryCode != "EU" && countryCode.Length == 2)
            {
                candidateUrls.Add("https://eidas.ec.europa.eu/efda/api/v2/browse/eidas/tl/download/" + countryCode);
                candidateUrls.Add("https://eidas.ec.europa.eu/efda/tl-browser/api/v1/browser/download/" + countryCode);
                candidateUrls.Add("https://eidas.ec.europa.eu/efda/tl-browser/api/v1/tl/" + countryCode);
            }

            foreach (string u in candidateUrls)
            {
                try
                {
                    byte[] webData = ScaricaConHttpWebRequest(u, timeoutMs);
                    if (IsValidXmlOrJsonPayload(webData))
                        return webData;
                }
                catch (Exception ex1)
                {
                    lastEx = ex1;
                }

                if (u.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        byte[] bcData = ScaricaConBouncyCastleTls(u, timeoutMs);
                        if (IsValidXmlOrJsonPayload(bcData))
                            return bcData;
                    }
                    catch (Exception exBc)
                    {
                        lastEx = exBc;
                    }
                }

                try
                {
                    byte[] urlMonData = ScaricaConUrlMon(u);
                    if (IsValidXmlOrJsonPayload(urlMonData))
                        return urlMonData;
                }
                catch (Exception ex2)
                {
                    lastEx = ex2;
                }
            }

            throw lastEx ?? new WebException("Impossibile scaricare un file XML/JSON valido da " + url);
        }

        private static bool IsValidXmlOrJsonPayload(byte[] data)
        {
            if (data == null || data.Length < 100) return false;
            int inspectLen = Math.Min(512, data.Length);
            string head = Encoding.UTF8.GetString(data, 0, inspectLen).TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
            if (head.StartsWith("<!DOCTYPE", StringComparison.OrdinalIgnoreCase) ||
                head.StartsWith("<html", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            return head.StartsWith("<") || head.StartsWith("{") || head.StartsWith("[");
        }

        private static byte[] ScaricaConBouncyCastleTls(string url, int timeoutMs, int redirectDepth = 0)
        {
            if (redirectDepth > 5)
                throw new WebException("Troppi reindirizzamenti HTTP/HTTPS.");

            Uri uri = new Uri(url);
            string host = uri.Host;
            int port = uri.Port > 0 ? uri.Port : 443;

            using (TcpClient tcp = new TcpClient())
            {
                IAsyncResult ar = tcp.BeginConnect(host, port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(timeoutMs))
                    throw new TimeoutException("Timeout connessione TCP verso " + host);
                tcp.EndConnect(ar);
                tcp.ReceiveTimeout = timeoutMs;
                tcp.SendTimeout = timeoutMs;

                SecureRandom random = new SecureRandom();
                TlsClientProtocol protocol = new TlsClientProtocol(tcp.GetStream(), random);
                CustomSniTlsClient client = new CustomSniTlsClient(host);
                protocol.Connect(client);

                try
                {
                    string pathAndQuery = string.IsNullOrEmpty(uri.PathAndQuery) ? "/" : uri.PathAndQuery;
                    string reqStr =
                        "GET " + pathAndQuery + " HTTP/1.1\r\n" +
                        "Host: " + host + "\r\n" +
                        "User-Agent: Mozilla/5.0 (Windows NT 10.0; Win64; x64) eIDASign/1.3\r\n" +
                        "Accept: application/xml,text/xml,application/json,*/*\r\n" +
                        "Accept-Encoding: gzip, identity\r\n" +
                        "Connection: close\r\n\r\n";

                    byte[] reqBytes = Encoding.ASCII.GetBytes(reqStr);
                    protocol.Stream.Write(reqBytes, 0, reqBytes.Length);
                    protocol.Stream.Flush();

                    using (MemoryStream rawResp = new MemoryStream())
                    {
                        byte[] buf = new byte[8192];
                        int read;
                        while ((read = protocol.Stream.Read(buf, 0, buf.Length)) > 0)
                            rawResp.Write(buf, 0, read);

                        byte[] allBytes = rawResp.ToArray();
                        int headerEnd = TrovaFineHeaderHttp(allBytes);
                        if (headerEnd < 0)
                            throw new WebException("Risposta HTTP non valida dal server TLS.");

                        string headerText = Encoding.ASCII.GetString(allBytes, 0, headerEnd);
                        string[] headerLines = headerText.Split(new string[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
                        if (headerLines.Length == 0)
                            throw new WebException("Intestazione HTTP vuota.");

                        string statusLine = headerLines[0];
                        int statusCode = 0;
                        string[] statusParts = statusLine.Split(' ');
                        if (statusParts.Length >= 2)
                            int.TryParse(statusParts[1], out statusCode);

                        string location = null;
                        bool isChunked = false;
                        bool isGzip = false;
                        for (int i = 1; i < headerLines.Length; i++)
                        {
                            int colon = headerLines[i].IndexOf(':');
                            if (colon <= 0) continue;
                            string hName = headerLines[i].Substring(0, colon).Trim().ToLowerInvariant();
                            string hVal = headerLines[i].Substring(colon + 1).Trim();
                            if (hName == "location") location = hVal;
                            else if (hName == "transfer-encoding" && hVal.ToLowerInvariant().Contains("chunked")) isChunked = true;
                            else if (hName == "content-encoding" && hVal.ToLowerInvariant().Contains("gzip")) isGzip = true;
                        }

                        if ((statusCode == 301 || statusCode == 302 || statusCode == 303 || statusCode == 307 || statusCode == 308) && !string.IsNullOrEmpty(location))
                        {
                            Uri nextUri = new Uri(uri, location);
                            if (nextUri.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
                                return ScaricaConBouncyCastleTls(nextUri.ToString(), timeoutMs, redirectDepth + 1);
                            return ScaricaConHttpWebRequest(nextUri.ToString(), timeoutMs);
                        }

                        if (statusCode < 200 || statusCode >= 300)
                            throw new WebException("Errore HTTP " + statusCode + " da " + host);

                        int bodyOffset = headerEnd + 4;
                        int bodyLen = allBytes.Length - bodyOffset;
                        byte[] bodyBytes = new byte[bodyLen];
                        Buffer.BlockCopy(allBytes, bodyOffset, bodyBytes, 0, bodyLen);

                        if (isChunked)
                            bodyBytes = DecodificaHttpChunked(bodyBytes);

                        if (isGzip)
                        {
                            using (MemoryStream gzIn = new MemoryStream(bodyBytes))
                            using (GZipStream gz = new GZipStream(gzIn, CompressionMode.Decompress))
                            using (MemoryStream gzOut = new MemoryStream())
                            {
                                gz.CopyTo(gzOut);
                                bodyBytes = gzOut.ToArray();
                            }
                        }

                        return bodyBytes;
                    }
                }
                finally
                {
                    try { protocol.Close(); } catch { }
                }
            }
        }

        private static int TrovaFineHeaderHttp(byte[] data)
        {
            for (int i = 0; i <= data.Length - 4; i++)
            {
                if (data[i] == 13 && data[i + 1] == 10 && data[i + 2] == 13 && data[i + 3] == 10)
                    return i;
            }
            return -1;
        }

        private static byte[] DecodificaHttpChunked(byte[] chunked)
        {
            using (MemoryStream outMs = new MemoryStream())
            {
                int pos = 0;
                while (pos < chunked.Length)
                {
                    int lineEnd = -1;
                    for (int i = pos; i <= chunked.Length - 2; i++)
                    {
                        if (chunked[i] == 13 && chunked[i + 1] == 10)
                        {
                            lineEnd = i;
                            break;
                        }
                    }
                    if (lineEnd < 0) break;
                    string hexLine = Encoding.ASCII.GetString(chunked, pos, lineEnd - pos).Trim();
                    int semi = hexLine.IndexOf(';');
                    if (semi >= 0) hexLine = hexLine.Substring(0, semi).Trim();
                    int chunkSize = 0;
                    if (!int.TryParse(hexLine, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out chunkSize) || chunkSize <= 0)
                        break;

                    pos = lineEnd + 2;
                    if (pos + chunkSize > chunked.Length)
                        chunkSize = chunked.Length - pos;
                    outMs.Write(chunked, pos, chunkSize);
                    pos += chunkSize + 2;
                }
                return outMs.ToArray();
            }
        }

        private class CustomSniTlsClient : DefaultTlsClient
        {
            private readonly string _hostName;

            public CustomSniTlsClient(string hostName)
            {
                _hostName = hostName;
            }

            public override IDictionary GetClientExtensions()
            {
                IDictionary ext = base.GetClientExtensions();
                if (ext == null)
                    ext = TlsExtensionsUtilities.EnsureExtensionsInitialised(null);
                if (!string.IsNullOrEmpty(_hostName))
                {
                    ServerName sn = new ServerName(NameType.host_name, _hostName);
                    ServerNameList snl = new ServerNameList(new List<ServerName> { sn });
                    TlsExtensionsUtilities.AddServerNameExtension(ext, snl);
                }
                return ext;
            }

            public override TlsAuthentication GetAuthentication()
            {
                return new PermissiveTlsAuthentication();
            }
        }

        private class PermissiveTlsAuthentication : TlsAuthentication
        {
            public void NotifyServerCertificate(Certificate serverCertificate)
            {
            }

            public TlsCredentials GetClientCredentials(Org.BouncyCastle.Crypto.Tls.CertificateRequest certificateRequest)
            {
                return null;
            }
        }

        private static byte[] ScaricaConHttpWebRequest(string url, int timeoutMs)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.AllowAutoRedirect = true;
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";
            req.Accept = "application/xml,text/xml,application/json,*/*";
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream s = resp.GetResponseStream())
            using (MemoryStream ms = new MemoryStream())
            {
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }

        private static byte[] ScaricaConUrlMon(string url)
        {
            string tmpFile = Path.Combine(Path.GetTempPath(), "eidasign_tsl_" + Guid.NewGuid().ToString("N") + ".xml");
            try
            {
                int hr = URLDownloadToFileW(IntPtr.Zero, url, tmpFile, 0, IntPtr.Zero);
                if (hr == 0 && File.Exists(tmpFile))
                {
                    byte[] data = File.ReadAllBytes(tmpFile);
                    if (data.Length > 100)
                        return data;
                }
            }
            finally
            {
                if (File.Exists(tmpFile))
                {
                    try { File.Delete(tmpFile); } catch { }
                }
            }
            return null;
        }

        private static string EstraiNomeMultilingua(XmlNode parentNode)
        {
            if (parentNode == null) return "";
            XmlNodeList names = parentNode.SelectNodes("*[local-name()='Name']");
            if (names == null || names.Count == 0) return (parentNode.InnerText ?? "").Trim();

            string fallback = "";
            foreach (XmlNode n in names)
            {
                XmlElement el = n as XmlElement;
                if (el == null) continue;
                string lang = (el.GetAttribute("xml:lang") ?? el.GetAttribute("lang") ?? "").ToLowerInvariant();
                string txt = (el.InnerText ?? "").Trim();
                if (string.IsNullOrEmpty(fallback) && !string.IsNullOrEmpty(txt)) fallback = txt;
                if (lang == "it" && !string.IsNullOrEmpty(txt)) return txt;
            }
            foreach (XmlNode n in names)
            {
                XmlElement el = n as XmlElement;
                if (el == null) continue;
                string lang = (el.GetAttribute("xml:lang") ?? el.GetAttribute("lang") ?? "").ToLowerInvariant();
                string txt = (el.InnerText ?? "").Trim();
                if (lang == "en" && !string.IsNullOrEmpty(txt)) return txt;
            }
            return fallback;
        }

        private static string TestoNodo(XmlNode node)
        {
            return node != null ? (node.InnerText ?? "").Trim() : "";
        }

        private static string CalcolaSha256Hex(byte[] data)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(data);
                return BitConverter.ToString(hash).Replace("-", "").ToUpperInvariant();
            }
        }
    }
}
