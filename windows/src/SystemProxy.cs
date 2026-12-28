using System;
using System.Runtime.InteropServices;

namespace ByeDPI.Windows
{
    /// <summary>Snapshot of the user's Windows proxy settings (default connection).</summary>
    internal sealed class ProxySnapshot
    {
        public int Flags = Native.PROXY_TYPE_DIRECT;
        public string Server = "";
        public string Bypass = "";
        public string AutoConfigUrl = "";
    }

    /// <summary>
    /// Points the Windows proxy (WinINet, used by Edge, Chrome and most apps) at the local
    /// engine, and puts the user's old settings back afterwards.
    /// </summary>
    internal static class SystemProxy
    {
        public static readonly string Bypass = BuildBypass();

        private static string BuildBypass()
        {
            var sb = new System.Text.StringBuilder("<local>;localhost;127.*;10.*;192.168.*;169.254.*");
            for (int i = 16; i <= 31; i++) sb.Append(";172.").Append(i).Append(".*");
            return sb.ToString();
        }

        public static ProxySnapshot Query()
        {
            var snap = new ProxySnapshot();
            int[] ids = { Native.INTERNET_PER_CONN_FLAGS, Native.INTERNET_PER_CONN_PROXY_SERVER,
                          Native.INTERNET_PER_CONN_PROXY_BYPASS, Native.INTERNET_PER_CONN_AUTOCONFIG_URL };
            int optSize = Marshal.SizeOf(typeof(Native.INTERNET_PER_CONN_OPTION));
            IntPtr opts = Marshal.AllocCoTaskMem(optSize * ids.Length);
            try
            {
                for (int i = 0; i < ids.Length; i++)
                    Marshal.StructureToPtr(new Native.INTERNET_PER_CONN_OPTION { dwOption = ids[i] },
                        opts + i * optSize, false);

                var list = new Native.INTERNET_PER_CONN_OPTION_LIST
                {
                    dwSize = Marshal.SizeOf(typeof(Native.INTERNET_PER_CONN_OPTION_LIST)),
                    pszConnection = IntPtr.Zero,
                    dwOptionCount = ids.Length,
                    pOptions = opts,
                };
                int len = list.dwSize;
                if (!Native.InternetQueryOption(IntPtr.Zero, Native.INTERNET_OPTION_PER_CONNECTION_OPTION, ref list, ref len))
                    return snap;

                for (int i = 0; i < ids.Length; i++)
                {
                    var o = (Native.INTERNET_PER_CONN_OPTION)Marshal.PtrToStructure(opts + i * optSize,
                        typeof(Native.INTERNET_PER_CONN_OPTION));
                    if (ids[i] == Native.INTERNET_PER_CONN_FLAGS)
                    {
                        snap.Flags = (int)o.value.ToInt64();
                        continue;
                    }
                    string s = o.value == IntPtr.Zero ? "" : Marshal.PtrToStringUni(o.value) ?? "";
                    if (o.value != IntPtr.Zero) Native.GlobalFree(o.value);
                    if (ids[i] == Native.INTERNET_PER_CONN_PROXY_SERVER) snap.Server = s;
                    else if (ids[i] == Native.INTERNET_PER_CONN_PROXY_BYPASS) snap.Bypass = s;
                    else snap.AutoConfigUrl = s;
                }
            }
            finally { Marshal.FreeCoTaskMem(opts); }
            return snap;
        }

        /// <summary>True if the Windows proxy currently points at our local engine.</summary>
        public static bool IsOurs(int port)
        {
            var s = Query();
            return (s.Flags & Native.PROXY_TYPE_PROXY) != 0 && s.Server == ServerString(port);
        }

        // HTTP(S) apps send CONNECT with the host name, so DNS is resolved by us over DoH.
        // socks= covers apps that only speak SOCKS.
        public static string ServerString(int port) =>
            "http=127.0.0.1:" + port + ";https=127.0.0.1:" + port + ";socks=127.0.0.1:" + port;

        public static bool Apply(int port)
        {
            return Set(new ProxySnapshot
            {
                Flags = Native.PROXY_TYPE_DIRECT | Native.PROXY_TYPE_PROXY,
                Server = ServerString(port),
                Bypass = Bypass,
                AutoConfigUrl = "",
            });
        }

        public static bool Restore(ProxySnapshot snap) => Set(snap ?? new ProxySnapshot());

        private static bool Set(ProxySnapshot snap)
        {
            int optSize = Marshal.SizeOf(typeof(Native.INTERNET_PER_CONN_OPTION));
            IntPtr opts = Marshal.AllocCoTaskMem(optSize * 4);
            IntPtr server = Marshal.StringToHGlobalUni(snap.Server ?? "");
            IntPtr bypass = Marshal.StringToHGlobalUni(snap.Bypass ?? "");
            IntPtr pac = Marshal.StringToHGlobalUni(snap.AutoConfigUrl ?? "");
            IntPtr listPtr = IntPtr.Zero;
            try
            {
                var items = new[]
                {
                    new Native.INTERNET_PER_CONN_OPTION { dwOption = Native.INTERNET_PER_CONN_FLAGS, value = new IntPtr(snap.Flags) },
                    new Native.INTERNET_PER_CONN_OPTION { dwOption = Native.INTERNET_PER_CONN_PROXY_SERVER, value = server },
                    new Native.INTERNET_PER_CONN_OPTION { dwOption = Native.INTERNET_PER_CONN_PROXY_BYPASS, value = bypass },
                    new Native.INTERNET_PER_CONN_OPTION { dwOption = Native.INTERNET_PER_CONN_AUTOCONFIG_URL, value = pac },
                };
                for (int i = 0; i < items.Length; i++)
                    Marshal.StructureToPtr(items[i], opts + i * optSize, false);

                var list = new Native.INTERNET_PER_CONN_OPTION_LIST
                {
                    dwSize = Marshal.SizeOf(typeof(Native.INTERNET_PER_CONN_OPTION_LIST)),
                    pszConnection = IntPtr.Zero,
                    dwOptionCount = items.Length,
                    pOptions = opts,
                };
                listPtr = Marshal.AllocCoTaskMem(list.dwSize);
                Marshal.StructureToPtr(list, listPtr, false);

                bool ok = Native.InternetSetOption(IntPtr.Zero, Native.INTERNET_OPTION_PER_CONNECTION_OPTION, listPtr, list.dwSize);
                Native.InternetSetOption(IntPtr.Zero, Native.INTERNET_OPTION_PROXY_SETTINGS_CHANGED, IntPtr.Zero, 0);
                Native.InternetSetOption(IntPtr.Zero, Native.INTERNET_OPTION_SETTINGS_CHANGED, IntPtr.Zero, 0);
                Native.InternetSetOption(IntPtr.Zero, Native.INTERNET_OPTION_REFRESH, IntPtr.Zero, 0);
                return ok;
            }
            finally
            {
                if (listPtr != IntPtr.Zero) Marshal.FreeCoTaskMem(listPtr);
                Marshal.FreeCoTaskMem(opts);
                Marshal.FreeHGlobal(server);
                Marshal.FreeHGlobal(bypass);
                Marshal.FreeHGlobal(pac);
            }
        }
    }
}
