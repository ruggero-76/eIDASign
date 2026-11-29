using System;
using System.IO;
using System.IO.Compression;
using System.Net;

class Downloader {
    static void Main() {
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        string[] pkgs = {
            "itext7.commons/7.2.5",
            "itext7.kernel/7.2.5",
            "itext7.io/7.2.5",
            "itext7.layout/7.2.5",
            "itext7.forms/7.2.5",
            "itext7.sign/7.2.5",
            "itext7.barcodes/7.2.5",
            "itext7.pdfa/7.2.5",
            "itext7.styledxmlparser/7.2.5",
            "itext7.svg/7.2.5",
            "Portable.BouncyCastle/1.8.9",
            "Microsoft.Extensions.Logging.Abstractions/5.0.0",
            "Microsoft.Extensions.Logging/5.0.0",
            "Microsoft.Extensions.Options/5.0.0",
            "Microsoft.Extensions.DependencyInjection.Abstractions/5.0.0",
            "Microsoft.Extensions.DependencyInjection/5.0.0",
            "System.Text.Encoding.CodePages/4.7.1",
            "System.Runtime.CompilerServices.Unsafe/4.7.1"
        };

        string baseUrl = "https:" + "//www.nuget.org" + "/api/v2/package/";

        using (var wc = new WebClient()) {
            foreach (var p in pkgs) {
                string name = p.Substring(0, p.IndexOf('/'));
                Console.WriteLine("Scarico " + name + "...");
                string zip = name + ".zip";
                wc.DownloadFile(baseUrl + p, zip);

                using (var arch = ZipFile.OpenRead(zip)) {
                    foreach (var e in arch.Entries) {
                        if ((e.FullName.StartsWith("lib/net461/") ||
                             e.FullName.StartsWith("lib/net40/") ||
                             e.FullName.StartsWith("lib/netstandard2.0/")) &&
                            e.Name.EndsWith(".dll")) {
                            if (!File.Exists(e.Name)) {
                                e.ExtractToFile(e.Name, true);
                            }
                        }
                    }
                }
                File.Delete(zip);
            }
        }
        Console.WriteLine("TUTTE LE 18 LIBRERIE .DLL SONO STATE ESTRATTE CON SUCCESSO!");
    }
}
