using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ByeDPI.Windows
{
    /// <summary>Runs the ByeDPI engine (ciadpi.exe) as a local SOCKS4/5 proxy on 127.0.0.1.</summary>
    internal sealed class Engine : IDisposable
    {
        public static readonly string ExePath = Path.Combine(
            Path.GetDirectoryName(System.Windows.Forms.Application.ExecutablePath) ?? ".", "ciadpi.exe");

        private Process proc;
        private bool stopping;

        public event Action<string> Output;
        /// <summary>Raised when the engine exits by itself (not through Stop). Argument: exit code.</summary>
        public event Action<int> Crashed;

        public bool Running => proc != null && !proc.HasExited;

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

        public void Start(int port, string userArgs)
        {
            if (Running) return;
            if (!File.Exists(ExePath)) throw new FileNotFoundException(ExePath);

            string args = "-i 127.0.0.1 -p " + port + " " + (userArgs ?? "").Trim();
            var psi = new ProcessStartInfo(ExePath, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
                WorkingDirectory = Path.GetDirectoryName(ExePath),
            };
            stopping = false;
            var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
            p.OutputDataReceived += (s, e) => { if (e.Data != null) Output?.Invoke(e.Data); };
            p.ErrorDataReceived += (s, e) => { if (e.Data != null) Output?.Invoke(e.Data); };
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
            Output?.Invoke("> ciadpi " + args);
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
