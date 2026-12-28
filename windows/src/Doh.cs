using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace ByeDPI.Windows
{
    /// <summary>
    /// Resolves host names over DNS-over-HTTPS (Cloudflare, then Google), so ISP DNS blocks
    /// and poisoned answers do not matter. Falls back to the system resolver.
    /// No admin rights and no change to Windows DNS settings.
    /// </summary>
    internal sealed class Doh
    {
        private sealed class Entry { public IPAddress Ip; public DateTime Expires; }

        private static readonly string[] Endpoints =
        {
            "https://1.1.1.1/dns-query?type=A&name=",
            "https://1.0.0.1/dns-query?type=A&name=",
            "https://8.8.8.8/resolve?type=A&name=",
        };

        private static readonly Regex AnswerRx = new Regex(
            "\\{[^{}]*\"type\"\\s*:\\s*1\\s*,[^{}]*\\}", RegexOptions.Compiled);
        private static readonly Regex DataRx = new Regex("\"data\"\\s*:\\s*\"([0-9.]+)\"", RegexOptions.Compiled);
        private static readonly Regex TtlRx = new Regex("\"TTL\"\\s*:\\s*(\\d+)", RegexOptions.Compiled);

        private readonly ConcurrentDictionary<string, Entry> cache = new ConcurrentDictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

        public bool Enabled = true;

        static Doh()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            ServicePointManager.DefaultConnectionLimit = Math.Max(ServicePointManager.DefaultConnectionLimit, 16);
        }

        public IPAddress Resolve(string host)
        {
            if (IPAddress.TryParse(host, out var literal)) return literal;
            if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)) return IPAddress.Loopback;

            if (cache.TryGetValue(host, out var e) && e.Expires > DateTime.UtcNow) return e.Ip;

            IPAddress ip = null;
            int ttl = 300;
            if (Enabled)
            {
                foreach (var ep in Endpoints)
                {
                    if (TryDoh(ep, host, out ip, out ttl)) break;
                }
            }
            if (ip == null)
            {
                ttl = 60;
                try
                {
                    var all = Dns.GetHostAddresses(host);
                    ip = all.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork) ?? all.FirstOrDefault();
                }
                catch { }
            }
            if (ip == null) throw new SocketException((int)SocketError.HostNotFound);

            cache[host] = new Entry { Ip = ip, Expires = DateTime.UtcNow.AddSeconds(Math.Max(60, Math.Min(ttl, 3600))) };
            return ip;
        }

        private static bool TryDoh(string endpoint, string host, out IPAddress ip, out int ttl)
        {
            ip = null;
            ttl = 300;
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(endpoint + Uri.EscapeDataString(host));
                req.Proxy = null; // never through the Windows proxy, which points at us
                req.Accept = "application/dns-json";
                req.Timeout = 4000;
                req.ReadWriteTimeout = 4000;
                req.UserAgent = "ByeDPI";
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var r = new StreamReader(resp.GetResponseStream()))
                {
                    string json = r.ReadToEnd();
                    foreach (Match m in AnswerRx.Matches(json))
                    {
                        var d = DataRx.Match(m.Value);
                        if (!d.Success || !IPAddress.TryParse(d.Groups[1].Value, out var a)) continue;
                        var t = TtlRx.Match(m.Value);
                        if (t.Success) int.TryParse(t.Groups[1].Value, out ttl);
                        ip = a;
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }
    }
}
