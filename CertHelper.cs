using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Windows.Forms;
using iText.Signatures;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Security;
using BcX509 = Org.BouncyCastle.X509;

namespace eIDASign
{
    public static class CertHelper
    {
        public static X509Certificate2 SelezionaCertificato()
        {
            X509Store store = new X509Store(StoreName.My, StoreLocation.CurrentUser);
            store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);

            try
            {
                X509Certificate2Collection validi = new X509Certificate2Collection();
                DateTime now = DateTime.Now;

                foreach (X509Certificate2 c in store.Certificates)
                {
                    if (c.HasPrivateKey && now >= c.NotBefore && now <= c.NotAfter)
                        validi.Add(c);
                }

                if (validi.Count == 0)
                {
                    MessageBox.Show(
                        "Nessun certificato di firma valido trovato.\nAssicurati che la Smart Card (Aruba o TS-CNS) sia inserita nel lettore.",
                        "eIDASign - Certificato non trovato",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning
                    );
                    return null;
                }

                X509Certificate2Collection selezionati = X509Certificate2UI.SelectFromCollection(
                    validi,
                    "eIDASign - Selezione Certificato di Firma",
                    "Seleziona il certificato della tua Smart Card con cui firmare il documento:",
                    X509SelectionFlag.SingleSelection
                );

                if (selezionati != null && selezionati.Count > 0)
                    return selezionati.OfType<X509Certificate2>().First();

                return null;
            }
            finally
            {
                store.Close();
            }
        }

        public static string EstraiNomeFirmatario(X509Certificate2 cert)
        {
            try
            {
                BcX509.X509Certificate bcCert = DotNetUtilities.FromX509Certificate(cert);
                X509Name subject = bcCert.SubjectDN;

                string givenName = OttieniValoreOid(subject, X509Name.GivenName);
                string surname = OttieniValoreOid(subject, X509Name.Surname);

                if (!string.IsNullOrWhiteSpace(givenName) && !string.IsNullOrWhiteSpace(surname))
                    return FormattaNomeProprio(givenName.Trim() + " " + surname.Trim());

                string cn = OttieniValoreOid(subject, X509Name.CN);
                if (!string.IsNullOrWhiteSpace(cn))
                    return cn.Trim();
            }
            catch { }

            return cert.GetNameInfo(X509NameType.SimpleName, false);
        }

        public static string EstraiEnteCertificatore(X509Certificate2 cert)
        {
            try
            {
                BcX509.X509Certificate bcCert = DotNetUtilities.FromX509Certificate(cert);
                X509Name issuer = bcCert.IssuerDN;

                string cn = OttieniValoreOid(issuer, X509Name.CN);
                if (!string.IsNullOrWhiteSpace(cn))
                    return cn.Trim();

                string org = OttieniValoreOid(issuer, X509Name.O);
                if (!string.IsNullOrWhiteSpace(org))
                    return org.Trim();
            }
            catch { }

            return cert.GetNameInfo(X509NameType.SimpleName, true);
        }

        private static string OttieniValoreOid(X509Name name, DerObjectIdentifier oid)
        {
            var list = name.GetValueList(oid);
            if (list != null && list.Count > 0)
                return list.OfType<string>().FirstOrDefault();
            return null;
        }

        private static string FormattaNomeProprio(string testo)
        {
            var parole = testo.ToLower().Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parole.Length; i++)
            {
                string p = parole.ElementAt(i);
                if (p.Length > 0)
                    parole.SetValue(char.ToUpper(p.First()) + p.Substring(1), i);
            }
            return string.Join(" ", parole);
        }

        public static string CalcolaSha256(string filePath)
        {
            using (FileStream fs = File.OpenRead(filePath))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(fs);
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }
    }

    public class X509Certificate2Signature : IExternalSignature
    {
        private readonly X509Certificate2 _certificate;
        private readonly string _hashAlgorithm;

        public X509Certificate2Signature(X509Certificate2 certificate, string hashAlgorithm)
        {
            _certificate = certificate;
            _hashAlgorithm = DigestAlgorithms.GetDigest(DigestAlgorithms.GetAllowedDigest(hashAlgorithm));
        }

        public string GetHashAlgorithm() { return _hashAlgorithm; }
        public string GetEncryptionAlgorithm() { return "RSA"; }

        public byte[] Sign(byte[] message)
        {
            using (RSA rsa = _certificate.GetRSAPrivateKey())
            {
                if (rsa == null)
                    throw new InvalidOperationException("Impossibile accedere alla chiave privata sulla Smart Card.");

                HashAlgorithmName hashName = new HashAlgorithmName(_hashAlgorithm);
                return rsa.SignData(message, hashName, RSASignaturePadding.Pkcs1);
            }
        }
    }
}
