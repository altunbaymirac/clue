// Windows'ta Node'un tek başına yapamadığı işler. win.mjs bu dosyayı Windows'la gelen PowerShell ile derleyip çalıştırır.
// PowerShell 5.1'in derleyicisi C# 5 bilir: daha yeni yazımlar kullanılmaz.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

public static class Clue
{
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);

    // ---------- işlem listesi: gelen her satıra karşılık açık ajanlar, sonunda tek noktalı satır ----------
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct ISLEM
    {
        public int boy, kullanim, pid; public IntPtr yigin; public int modul, is_, ust, oncelik, bayrak;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string ad;
    }
    [DllImport("kernel32")] static extern IntPtr CreateToolhelp32Snapshot(int ne, int pid);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr h, ref ISLEM p);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr h, ref ISLEM p);
    [DllImport("kernel32")] static extern IntPtr OpenProcess(int hak, bool miras, int pid);
    [DllImport("kernel32")] static extern bool ReadProcessMemory(IntPtr h, IntPtr yer, byte[] b, IntPtr boy, IntPtr okunan);
    [DllImport("ntdll")] static extern int NtQueryInformationProcess(IntPtr h, int ne, IntPtr b, int boy, out int gereken);
    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern IntPtr CommandLineToArgvW(string s, out int adet);
    [DllImport("kernel32")] static extern IntPtr LocalFree(IntPtr p);

    static readonly HashSet<string> ADLAR = new HashSet<string>(new[] { "node.exe", "bun.exe", "codex.exe", "agy.exe", "gemini.exe" }, StringComparer.OrdinalIgnoreCase);

    static byte[] Oku(IntPtr h, long yer, int boy)
    {
        var b = new byte[boy];
        return ReadProcessMemory(h, new IntPtr(yer), b, new IntPtr(boy), IntPtr.Zero) ? b : null;
    }
    static string[] Komut(IntPtr h)
    {
        int n; NtQueryInformationProcess(h, 60, IntPtr.Zero, 0, out n); if (n <= 0) return null;   // ProcessCommandLineInformation
        var b = Marshal.AllocHGlobal(n);
        try
        {
            if (NtQueryInformationProcess(h, 60, b, n, out n) != 0) return null;
            var s = Marshal.PtrToStringUni(Marshal.ReadIntPtr(b, IntPtr.Size), Marshal.ReadInt16(b) / 2); if (s.Length == 0) return null;
            int adet; var l = CommandLineToArgvW(s, out adet); if (l == IntPtr.Zero) return null;
            var o = new string[adet]; for (int i = 0; i < adet; i++) o[i] = Marshal.PtrToStringUni(Marshal.ReadIntPtr(l, i * IntPtr.Size));
            LocalFree(l); return o;
        }
        finally { Marshal.FreeHGlobal(b); }
    }
    // Başka bir işlemin klasörünü veren bir Windows çağrısı yok: işlemin kendi başlangıç bilgisinden okunur (64 bit yerleşimi)
    static string Klasor(IntPtr h)
    {
        if (IntPtr.Size != 8) return null;
        int n; var b = Marshal.AllocHGlobal(48);
        try
        {
            if (NtQueryInformationProcess(h, 0, b, 48, out n) != 0) return null;
            var p = Oku(h, Marshal.ReadInt64(b, 8) + 0x20, 8); if (p == null) return null;
            var k = Oku(h, BitConverter.ToInt64(p, 0) + 0x38, 16); if (k == null) return null;
            var m = Oku(h, BitConverter.ToInt64(k, 8), BitConverter.ToUInt16(k, 0));
            return m == null ? null : Encoding.Unicode.GetString(m);
        }
        finally { Marshal.FreeHGlobal(b); }
    }
    static string Kodla(string s) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(s)); }

    public static void Islemler()
    {
        while (Console.In.ReadLine() != null)
        {
            var cikti = new StringBuilder(); var liste = CreateToolhelp32Snapshot(2, 0); var p = new ISLEM(); p.boy = Marshal.SizeOf(typeof(ISLEM));
            for (var var_ = Process32FirstW(liste, ref p); var_; var_ = Process32NextW(liste, ref p))
            {
                if (!ADLAR.Contains(p.ad)) continue;
                var h = OpenProcess(0x1010, false, p.pid); if (h == IntPtr.Zero) continue;   // yalnız bilgi sorma ve okuma hakkı
                try
                {
                    var k = Komut(h); var yer = k == null ? null : Klasor(h); if (yer == null) continue;
                    cikti.Append(p.pid).Append('\t').Append(p.ust).Append('\t').Append(Kodla(yer)).Append('\t').Append(Kodla(string.Join("\0", k))).Append('\n');
                }
                finally { CloseHandle(h); }
            }
            CloseHandle(liste); Console.Out.Write(cikti.Append(".\n").ToString()); Console.Out.Flush();
        }
    }
}
