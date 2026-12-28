using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Threading.Tasks;

namespace ByeDPI.Windows
{
    internal sealed class StrategyScore
    {
        public string Name;
        public string Args;
        public int Passed;
        public int Total;
        public long TotalMs;
    }

    /// <summary>
    /// Finds a working strategy by itself: starts one engine per candidate on a free port, then
    /// opens real TLS connections to sites that are commonly blocked in Turkey through each one.
    /// All candidates are tested at the same time, so a full scan takes a few seconds.
    /// </summary>
    internal static class AutoStrategy
    {
        // Sites that are DPI-blocked by Turkish ISPs, plus YouTube (often throttled).
        public static readonly string[] Hosts = { "discord.com", "www.roblox.com", "www.wattpad.com", "www.youtube.com" };

        private const int ProbeTimeoutMs = 7000;

        private static IEnumerable<KeyValuePair<string, string>> Candidates()
        {
            foreach (var p in Presets.All) yield return new KeyValuePair<string, string>(S.Tr ? p.NameTr : p.NameEn, p.Args);
            for (int i = 0; i < Presets.Extra.Length; i++)
                yield return new KeyValuePair<string, string>(string.Format(S.ExtraName, i + 1), Presets.Extra[i]);
        }

        /// <summary>All candidates, best first. Empty if the test sites could not even be resolved.</summary>
        public static async Task<List<StrategyScore>> ScanAsync(Doh dns, Action<string> log)
        {
            // Resolve once, over DoH, so DNS blocks do not spoil the test.
            var targets = new List<KeyValuePair<string, IPAddress>>();
            foreach (var h in Hosts)
            {
                try { targets.Add(new KeyValuePair<string, IPAddress>(h, await Task.Run(() => dns.Resolve(h)))); }
                catch { log?.Invoke("DNS: " + h + " ?"); }
            }
            if (targets.Count == 0) return new List<StrategyScore>();

            var engines = new List<Engine>();
            var scores = new List<StrategyScore>();
            try
            {
                foreach (var c in Candidates())
                {
                    var e = new Engine();
                    int port = Engine.FreePort();
                    try { e.Start(port, c.Value, quiet: true); }
                    catch { e.Dispose(); continue; }
                    engines.Add(e);
                    scores.Add(new StrategyScore { Name = c.Key, Args = c.Value, Total = targets.Count });
                }
                await Task.Delay(500);

                var probes = new List<Task>();
                for (int i = 0; i < engines.Count; i++)
                {
                    var score = scores[i];
                    int port = engines[i].Port;
                    foreach (var t in targets)
                    {
                        probes.Add(Task.Run(() =>
                        {
                            long ms = Probe(port, t.Key, t.Value);
                            if (ms >= 0)
                                lock (score) { score.Passed++; score.TotalMs += ms; }
                        }));
                    }
                }
                await Task.WhenAll(probes);
            }
            finally
            {
                foreach (var e in engines) e.Dispose();
            }

            foreach (var s in scores) log?.Invoke($"{s.Passed}/{s.Total}  {s.Name}");
            // Most sites opened wins. On a tie the earlier candidate wins (the presets come first),
            // so an unblocked network keeps the general strategy instead of a random latency winner.
            return scores.Select((s, i) => new { s, i })
                         .OrderByDescending(x => x.s.Passed)
                         .ThenBy(x => x.i)
                         .Select(x => x.s)
                         .ToList();
        }

        /// <summary>TLS handshake and one HTTP response through the engine. Milliseconds, or -1.</summary>
        private static long Probe(int enginePort, string host, IPAddress ip)
        {
            var sw = Stopwatch.StartNew();
            TcpClient c = null;
            try
            {
                c = LocalProxy.Socks5Connect(enginePort, ip, 443, ProbeTimeoutMs, out _);
                if (c == null) return -1;
                c.Client.ReceiveTimeout = ProbeTimeoutMs;
                c.Client.SendTimeout = ProbeTimeoutMs;
                using (var ssl = new SslStream(c.GetStream(), false))
                {
                    ssl.AuthenticateAsClient(host, null, SslProtocols.Tls12, false);
                    var req = Encoding.ASCII.GetBytes("HEAD / HTTP/1.1\r\nHost: " + host +
                        "\r\nUser-Agent: Mozilla/5.0\r\nConnection: close\r\n\r\n");
                    ssl.Write(req, 0, req.Length);
                    var buf = new byte[16];
                    int r = ssl.Read(buf, 0, buf.Length);
                    if (r <= 0 || Encoding.ASCII.GetString(buf, 0, r).IndexOf("HTTP/", StringComparison.Ordinal) != 0) return -1;
                }
                return sw.ElapsedMilliseconds;
            }
            catch { return -1; }
            finally { try { c?.Close(); } catch { } }
        }
    }
}
