using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ByeDPI.Windows
{
    /// <summary>
    /// Front proxy on 127.0.0.1:port. Accepts HTTP (CONNECT and plain), SOCKS4/4a and SOCKS5,
    /// resolves host names with <see cref="Doh"/> and forwards every connection to the ByeDPI
    /// engine (SOCKS5 on 127.0.0.1:upstreamPort) by IP address.
    /// </summary>
    internal sealed class LocalProxy
    {
        private const int HandshakeTimeoutMs = 20000;
        private readonly Doh dns;
        private TcpListener listener;
        private int upstreamPort;
        private volatile bool running;


        public LocalProxy(Doh dns) { this.dns = dns; }

        public bool Running => running;

        public void Start(int port, int upstream)
        {
            upstreamPort = upstream;
            listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start(512);
            running = true;
            var t = new Thread(AcceptLoop) { IsBackground = true, Name = "ByeDPI accept" };
            t.Start();
        }

        public void Stop()
        {
            running = false;
            try { listener?.Stop(); } catch { }
            listener = null;
        }

        private void AcceptLoop()
        {
            var l = listener;
            while (running && l != null)
            {
                TcpClient c;
                try { c = l.AcceptTcpClient(); }
                catch { break; }
                Task.Run(() => Handle(c));
            }
        }

        private async Task Handle(TcpClient client)
        {
            TcpClient up = null;
            try
            {
                client.NoDelay = true;
                var cs = client.GetStream();
                client.Client.ReceiveTimeout = HandshakeTimeoutMs;
                client.Client.SendTimeout = HandshakeTimeoutMs;

                int first = cs.ReadByte();
                if (first < 0) return;

                byte[] leftover;
                if (first == 5) up = Socks5(cs, out leftover);
                else if (first == 4) up = Socks4(cs, out leftover);
                else up = Http(cs, (byte)first, out leftover);
                if (up == null) return;

                client.Client.ReceiveTimeout = 0;
                client.Client.SendTimeout = 0;
                var us = up.GetStream();
                if (leftover != null && leftover.Length > 0) us.Write(leftover, 0, leftover.Length);

                await Task.WhenAll(Pump(cs, up.Client, us), Pump(us, client.Client, cs)).ConfigureAwait(false);
            }
            catch { }
            finally
            {
                try { up?.Close(); } catch { }
                try { client.Close(); } catch { }
            }
        }

        private static async Task Pump(NetworkStream from, Socket toSocket, NetworkStream to)
        {
            try { await from.CopyToAsync(to, 65536).ConfigureAwait(false); } catch { }
            try { toSocket.Shutdown(SocketShutdown.Send); } catch { }
        }

        // ---------------- SOCKS5 ----------------

        private TcpClient Socks5(NetworkStream s, out byte[] leftover)
        {
            leftover = null;
            int n = ReadByteOrThrow(s);
            ReadExact(s, n); // methods; we only offer "no auth"
            s.Write(new byte[] { 5, 0 }, 0, 2);

            var h = ReadExact(s, 4); // VER CMD RSV ATYP
            if (h[0] != 5) return null;
            string host;
            switch (h[3])
            {
                case 1: host = new IPAddress(ReadExact(s, 4)).ToString(); break;
                case 3: host = Encoding.ASCII.GetString(ReadExact(s, ReadByteOrThrow(s))); break;
                case 4: host = new IPAddress(ReadExact(s, 16)).ToString(); break;
                default: Reply5(s, 8); return null;
            }
            var p = ReadExact(s, 2);
            int port = (p[0] << 8) | p[1];
            if (h[1] != 1) { Reply5(s, 7); return null; } // CONNECT only

            var up = Upstream(host, port, out byte err);
            Reply5(s, up == null ? err : (byte)0);
            return up;
        }

        private static void Reply5(NetworkStream s, byte rep)
        {
            var r = new byte[] { 5, rep, 0, 1, 0, 0, 0, 0, 0, 0 };
            s.Write(r, 0, r.Length);
        }

        // ---------------- SOCKS4 / 4a ----------------

        private TcpClient Socks4(NetworkStream s, out byte[] leftover)
        {
            leftover = null;
            var h = ReadExact(s, 7); // CMD PORT(2) IP(4)
            int port = (h[1] << 8) | h[2];
            ReadCString(s); // user id
            string host;
            if (h[3] == 0 && h[4] == 0 && h[5] == 0 && h[6] != 0) host = ReadCString(s); // 4a
            else host = new IPAddress(new[] { h[3], h[4], h[5], h[6] }).ToString();

            TcpClient up = h[0] == 1 ? Upstream(host, port, out _) : null;
            var r = new byte[] { 0, (byte)(up == null ? 0x5B : 0x5A), 0, 0, 0, 0, 0, 0 };
            s.Write(r, 0, r.Length);
            return up;
        }

        // ---------------- HTTP ----------------

        private TcpClient Http(NetworkStream s, byte first, out byte[] leftover)
        {
            leftover = null;
            var buf = new MemoryStream();
            buf.WriteByte(first);
            var chunk = new byte[4096];
            int headerEnd = -1;
            while (headerEnd < 0)
            {
                if (buf.Length > 65536) return null;
                int r = s.Read(chunk, 0, chunk.Length);
                if (r <= 0) return null;
                buf.Write(chunk, 0, r);
                headerEnd = IndexOfHeaderEnd(buf.GetBuffer(), (int)buf.Length);
            }
            byte[] all = buf.ToArray();
            string head = Encoding.ASCII.GetString(all, 0, headerEnd);
            int bodyStart = headerEnd + 4;
            byte[] rest = new byte[all.Length - bodyStart];
            Buffer.BlockCopy(all, bodyStart, rest, 0, rest.Length);

            var lines = head.Split(new[] { "\r\n" }, StringSplitOptions.None);
            var parts = lines[0].Split(' ');
            if (parts.Length < 3) return null;
            string method = parts[0], target = parts[1], version = parts[2];

            if (string.Equals(method, "CONNECT", StringComparison.OrdinalIgnoreCase))
            {
                SplitHostPort(target, 443, out string host, out int port);
                var up = Upstream(host, port, out _);
                string resp = up == null ? "HTTP/1.1 502 Bad Gateway\r\nContent-Length: 0\r\n\r\n"
                                         : "HTTP/1.1 200 Connection established\r\n\r\n";
                var rb = Encoding.ASCII.GetBytes(resp);
                s.Write(rb, 0, rb.Length);
                leftover = rest;
                return up;
            }

            // Plain HTTP through a proxy: absolute URI. Rewrite to origin form, one request per connection.
            if (!Uri.TryCreate(target, UriKind.Absolute, out var uri) || uri.Scheme != "http") return null;
            var upc = Upstream(uri.Host, uri.Port, out _);
            if (upc == null)
            {
                var rb = Encoding.ASCII.GetBytes("HTTP/1.1 502 Bad Gateway\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
                s.Write(rb, 0, rb.Length);
                return null;
            }
            var sb = new StringBuilder();
            sb.Append(method).Append(' ').Append(uri.PathAndQuery).Append(' ').Append(version).Append("\r\n");
            for (int i = 1; i < lines.Length; i++)
            {
                string l = lines[i];
                if (l.Length == 0) continue;
                if (l.StartsWith("Proxy-", StringComparison.OrdinalIgnoreCase) ||
                    l.StartsWith("Connection:", StringComparison.OrdinalIgnoreCase) ||
                    l.StartsWith("Keep-Alive:", StringComparison.OrdinalIgnoreCase)) continue;
                sb.Append(l).Append("\r\n");
            }
            sb.Append("Connection: close\r\n\r\n");
            byte[] newHead = Encoding.ASCII.GetBytes(sb.ToString());
            leftover = new byte[newHead.Length + rest.Length];
            Buffer.BlockCopy(newHead, 0, leftover, 0, newHead.Length);
            Buffer.BlockCopy(rest, 0, leftover, newHead.Length, rest.Length);
            return upc;
        }

        private static int IndexOfHeaderEnd(byte[] b, int len)
        {
            for (int i = 3; i < len; i++)
                if (b[i - 3] == '\r' && b[i - 2] == '\n' && b[i - 1] == '\r' && b[i] == '\n') return i - 3;
            return -1;
        }

        private static void SplitHostPort(string hp, int defPort, out string host, out int port)
        {
            port = defPort;
            if (hp.StartsWith("["))
            {
                int end = hp.IndexOf(']');
                host = end > 0 ? hp.Substring(1, end - 1) : hp;
                if (end > 0 && end + 2 < hp.Length && hp[end + 1] == ':') int.TryParse(hp.Substring(end + 2), out port);
                return;
            }
            int c = hp.LastIndexOf(':');
            if (c > 0 && int.TryParse(hp.Substring(c + 1), out int p)) { host = hp.Substring(0, c); port = p; }
            else host = hp;
        }

        // ---------------- upstream (ByeDPI engine, SOCKS5) ----------------

        private TcpClient Upstream(string host, int port, out byte err)
        {
            err = 4; // host unreachable
            IPAddress ip;
            try { ip = dns.Resolve(host); }
            catch { return null; }
            return Socks5Connect(upstreamPort, ip, port, HandshakeTimeoutMs, out err);
        }

        /// <summary>Opens a SOCKS5 CONNECT through the engine on 127.0.0.1:enginePort.</summary>
        internal static TcpClient Socks5Connect(int enginePort, IPAddress ip, int port, int timeoutMs, out byte err)
        {
            err = 1;
            var up = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true };
            try
            {
                var ar = up.BeginConnect(IPAddress.Loopback, enginePort, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(timeoutMs)) { up.Close(); return null; }
                up.EndConnect(ar);
                up.Client.ReceiveTimeout = timeoutMs;
                up.Client.SendTimeout = timeoutMs;
                var s = up.GetStream();
                s.Write(new byte[] { 5, 1, 0 }, 0, 3);
                var m = ReadExact(s, 2);
                if (m[0] != 5 || m[1] != 0) { up.Close(); return null; }

                byte[] addr = ip.GetAddressBytes();
                var req = new byte[4 + addr.Length + 2];
                req[0] = 5; req[1] = 1; req[2] = 0; req[3] = (byte)(addr.Length == 4 ? 1 : 4);
                Buffer.BlockCopy(addr, 0, req, 4, addr.Length);
                req[req.Length - 2] = (byte)(port >> 8);
                req[req.Length - 1] = (byte)port;
                s.Write(req, 0, req.Length);

                var r = ReadExact(s, 4);
                int alen = r[3] == 1 ? 4 : r[3] == 4 ? 16 : r[3] == 3 ? ReadByteOrThrow(s) : 0;
                ReadExact(s, alen + 2);
                if (r[1] != 0) { err = r[1]; up.Close(); return null; }

                up.Client.ReceiveTimeout = 0;
                up.Client.SendTimeout = 0;
                err = 0;
                return up;
            }
            catch
            {
                try { up.Close(); } catch { }
                return null;
            }
        }

        // ---------------- io helpers ----------------

        internal static byte[] ReadExact(Stream s, int n)
        {
            var b = new byte[n];
            int off = 0;
            while (off < n)
            {
                int r = s.Read(b, off, n - off);
                if (r <= 0) throw new EndOfStreamException();
                off += r;
            }
            return b;
        }

        private static int ReadByteOrThrow(Stream s)
        {
            int b = s.ReadByte();
            if (b < 0) throw new EndOfStreamException();
            return b;
        }

        private static string ReadCString(Stream s)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < 512; i++)
            {
                int b = ReadByteOrThrow(s);
                if (b == 0) break;
                sb.Append((char)b);
            }
            return sb.ToString();
        }
    }
}
