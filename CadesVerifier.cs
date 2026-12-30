using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using Org.BouncyCastle.Asn1.Cms;
using Org.BouncyCastle.Cms;
using Org.BouncyCastle.X509.Store;
using BcX509 = Org.BouncyCastle.X509;

namespace eIDASign
{
    public static class CadesVerifier
    {
        public static List<InfoFirmaVerificata> AnalizzaP7m(string srcP7m, DateTime dataVer, out byte[] contenutoEstratto, out string profiloCades)
        {
            List<InfoFirmaVerificata> lista = new List<InfoFirmaVerificata>();
            byte[] currentBytes = File.ReadAllBytes(srcP7m);
            contenutoEstratto = null;
            int idx = 1;
            int livelloStrato = 0;

            while (currentBytes != null && currentBytes.Length > 0)
            {
                byte[] candidateBytes = NormalizzaDerDaEventualeBase64(currentBytes);
                CmsSignedData cms = ProvaLeggiCms(candidateBytes);

                if (cms == null)
                {
                    if (livelloStrato == 0)
                        throw new InvalidDataException("Il file selezionato non è una busta CAdES (.p7m) valida o è corrotto.");
                    break;
                }

                livelloStrato++;

                byte[] innerBytes = null;
                if (cms.SignedContent != null)
                {
                    using (MemoryStream ms = new MemoryStream())
                    {
                        cms.SignedContent.Write(ms);
                        innerBytes = ms.ToArray();
                    }
                }

                IX509Store certStore = cms.GetCertificates("Collection");
                var allStoreCerts = certStore.GetMatches(null).OfType<BcX509.X509Certificate>().ToList();
                SignerInformationStore signers = cms.GetSignerInfos();

                foreach (SignerInformation si in signers.GetSigners())
                {
                    var matches = certStore.GetMatches(si.SignerID);
                    BcX509.X509Certificate bcCert = matches.OfType<BcX509.X509Certificate>().FirstOrDefault();
                    if (bcCert == null) continue;

                    bool okInt = false;
                    try { okInt = si.Verify(bcCert); } catch { okInt = false; }

                    DateTime? dtSig = EstraiSigningTime(si);
                    X509Certificate2 c2 = new X509Certificate2(bcCert.GetEncoded());
                    EutlVerificationOutcome eutlRes = EutlManager.VerificaCertificatoFirma(c2, bcCert, dataVer);

                    string statoFirma = dtSig.HasValue
                        ? dtSig.Value.ToString("dd.MM.yyyy HH:mm:ss") + (dtSig.Value >= c2.NotBefore && dtSig.Value <= c2.NotAfter ? " [Valido alla firma]" : " [NON valido alla firma]")
                        : "Data non incorporata nella busta CMS (Verifica riferita alla data selezionata)";

                    string sufStrato = livelloStrato > 1 ? (" (Busta interna liv. " + livelloStrato + ")") : "";

                    bool isQualificata = eutlRes.IsQualificato && !eutlRes.IsRevocatoInEutl;
                    string livelloBase = isQualificata
                        ? "Firma Elettronica Qualificata (FEQ — Art. 25 Reg. UE 910/2014)"
                        : "Firma Elettronica Avanzata (FEA — Art. 26 Reg. UE 910/2014 e Art. 21 CAD)";

                    string esitoBase = !okInt
                        ? "NON VALIDA — Busta CAdES alterata o firma corrotta" + sufStrato
                        : (eutlRes.IsRevocatoInEutl
                            ? "NON VALIDA — Prestatore/Certificato revocato o non più attivo nella EUTL" + sufStrato
                            : "VALIDA — Integrità crittografica della busta CAdES verificata" + sufStrato);

                    InfoFirmaVerificata info = new InfoFirmaVerificata
                    {
                        NomeCampo = "Firmatario_CAdES_" + idx + sufStrato,
                        Firmatario = TsaVerifierHelper.FormattaFirmatarioConCodice(c2, CertHelper.EstraiNomeFirmatario(c2)),
                        Ente = TsaVerifierHelper.FormattaEnteConVatIt(c2, true, CertHelper.EstraiEnteCertificatore(c2)),
                        Seriale = c2.SerialNumber,
                        EsitoStr = esitoBase,
                        LivelloStr = livelloBase,
                        StatoFirmaStr = statoFirma,
                        StatoVerificaStr = dataVer >= c2.NotBefore && dataVer <= c2.NotAfter ? "ATTIVO (Valido dal " + c2.NotBefore.ToString("dd.MM.yyyy") + " al " + c2.NotAfter.ToString("dd.MM.yyyy") + ")" : "SCADUTO il " + c2.NotAfter.ToString("dd.MM.yyyy"),
                        CatenaCa = TsaVerifierHelper.CostruisciCatenaCaTsa(c2, allStoreCerts),
                        UrlCa = VerificaEngine.EstraiUrlCaPuliti(bcCert),
                        EutlVerificaStr = eutlRes.TestoRigaReport,
                        EutlColore = eutlRes.ColoreCategoria,
                        EutlRevocato = eutlRes.IsRevocatoInEutl,
                        EutlNonCensita = (eutlRes.ColoreCategoria == "AMBRA"),
                        EutlNomeLista = eutlRes.NomeListaNazionale
                    };
                    CadesXadesTsaHelper.AnalizzaTsaEProfiloCades(si, dataVer, info);
                    lista.Add(info);
                    idx++;
                }

                if (innerBytes != null && innerBytes.Length > 0)
                {
                    contenutoEstratto = innerBytes;
                    currentBytes = innerBytes;
                }
                else
                {
                    break;
                }
            }

            profiloCades = lista.Count + " (" + TsaVerifierHelper.CostruisciDescrizioneProfilo(srcP7m, false, lista) + ")";
            return lista;
        }

        private static byte[] NormalizzaDerDaEventualeBase64(byte[] data)
        {
            if (data != null && data.Length > 0 && data.First() != 0x30)
            {
                string txt = System.Text.Encoding.ASCII.GetString(data)
                    .Replace("-----BEGIN PKCS7-----", "")
                    .Replace("-----END PKCS7-----", "")
                    .Replace("-----BEGIN CMS-----", "")
                    .Replace("-----END CMS-----", "")
                    .Trim();
                try { return Convert.FromBase64String(txt); } catch { }
            }
            return data;
        }

        private static CmsSignedData ProvaLeggiCms(byte[] derBytes)
        {
            try
            {
                if (derBytes == null || derBytes.Length < 16) return null;
                CmsSignedData cms = new CmsSignedData(derBytes);
                if (cms != null && cms.GetSignerInfos() != null && cms.GetSignerInfos().Count > 0)
                    return cms;
            }
            catch { }
            return null;
        }

        private static DateTime? EstraiSigningTime(SignerInformation si)
        {
            try
            {
                if (si.SignedAttributes == null) return null;
                Org.BouncyCastle.Asn1.Cms.Attribute attr = si.SignedAttributes[CmsAttributes.SigningTime];
                if (attr != null && attr.AttrValues.Count > 0)
                    return Org.BouncyCastle.Asn1.Cms.Time.GetInstance(attr.AttrValues.OfType<Org.BouncyCastle.Asn1.Asn1Encodable>().First()).Date.ToLocalTime();
            }
            catch { }
            return null;
        }
    }
}
