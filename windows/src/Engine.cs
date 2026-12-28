using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace ByeDPI.Windows
{
    /// <summary>Runs the ByeDPI engine (ciadpi.exe, embedded in ByeDPI.exe) as a SOCKS5 proxy on 127.0.0.1.</summary>
    internal sealed class Engine : IDisposable
    {
        private const string Resource = "ByeDPI.ciadpi.exe";
        private static readonly object extractLock = new object();
        private static string exePath;

        private Process proc;
        private volatile bool stopping;

        public event Action<string> Output;
        /// <summary>Raised when the engine exits by itself (not through Stop). Argument: exit code.</summary>
        public event Action<int> Crashed;

        public int Port { get; private set; }

        public bool Running
        {
            get { try { return proc != null && !proc.HasExited; } catch { return false; } }
        }

        /// <summary>
        /// Path of the engine. The embedded copy is written once to %LOCALAPPDATA%\ByeDPI\engine,
        /// named by its hash, so an update never runs a stale engine.
        /// </summary>
        public static string ExePath
        {
            get
            {
                lock (extractLock)
                {
                    if (exePath != null && File.Exists(exePath)) return exePath;
                    using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource))
                    {
                        if (s == null)
                        {
                            // Development build without the embedded engine: use the one next to the exe.
                            exePath = Path.Combine(Path.GetDirectoryName(System.Windows.Forms.Application.ExecutablePath) ?? ".", "ciadpi.exe");
                            return exePath;
                        }
                        var ms = new MemoryStream();
                        s.CopyTo(ms);
                        byte[] bytes = ms.ToArray();
                        string hash;
                        using (var sha = SHA256.Create())
                            hash = string.Concat(sha.ComputeHash(bytes).Take(6).Select(b => b.ToString("x2")));
                        string dir = Path.Combine(Installer.DataDir, "engine");
                        Directory.CreateDirectory(dir);
                        string target = Path.Combine(dir, "ciadpi-" + hash + ".exe");
                        if (!File.Exists(target) || new FileInfo(target).Length != bytes.Length)
                        {
                            string tmp = target + "." + Process.GetCurrentProcess().Id + ".tmp";
                            File.WriteAllBytes(tmp, bytes);
                            try { if (File.Exists(target)) File.Delete(target); File.Move(tmp, target); }
                            catch { try { File.Delete(tmp); } catch { } }
                        }
                        foreach (var old in Directory.GetFiles(dir, "ciadpi-*.exe"))
                            if (!string.Equals(old, target, StringComparison.OrdinalIgnoreCase))
                                try { File.Delete(old); } catch { }
                        exePath = target;
                        return exePath;
                    }
                }
            }
        }

        public static bool PortFree(int port)
        {
            try
            {
                var l = new TcpListener(IPAddress.Loopback, port);
                l.Start();
                l.Stop();
                return true;
            }
            catch (SocketException) { return false; }
        }

        public static int FreePort()
        {
            var l = new TcpListener(IPAddress.Loopback, 0);
            l.Start();
            int p = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            return p;
        }

        public void Start(int port, string userArgs, bool quiet = false)
        {
            if (Running) return;
            string exe = ExePath;
            if (!File.Exists(exe)) throw new FileNotFoundException(S.MissingEngine, exe);

            string args = "-i 127.0.0.1 -p " + port + " " + (userArgs ?? "").Trim();
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = Path.GetDirectoryName(exe),
            };
            stopping = false;
            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            if (!quiet)
            {
                p.OutputDataReceived += (s, e) => { if (e.Data != null) Output?.Invoke(e.Data); };
                p.ErrorDataReceived += (s, e) => { if (e.Data != null) Output?.Invoke(e.Data); };
            }
            p.Exited += (s, e) =>
            {
                int code = 0;
                try { code = p.ExitCode; } catch { }
                if (!stopping) Crashed?.Invoke(code);
            };
            p.Start();
            try { Native.BindToApp(p.Handle); } catch { }
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            proc = p;
            Port = port;
            if (!quiet) Output?.Invoke("> ciadpi " + args);
        }

        public void Stop()
        {
            var p = proc;
            proc = null;
            if (p == null) return;
            stopping = true;
            try
            {
                if (!p.HasExited)
                {
                    p.Kill();
                    p.WaitForExit(3000);
                }
            }
            catch { }
            finally { p.Dispose(); }
        }

        public void Dispose() => Stop();
    }
}
