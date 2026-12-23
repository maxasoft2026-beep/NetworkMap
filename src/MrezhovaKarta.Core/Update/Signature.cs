using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace MrezhovaKarta.Core.Update;

/// <summary>Цял и валиден подпис (проверява го Windows) със сертификата на MaxaSoft от Certum.</summary>
public static class Signature
{
    public const string Subject = "Open Source Developer OGNYAN GEORGIEV ZDRAVKOV";

    public static bool IsMaxaSoft(string file)
    {
        if (!Trusted(file)) return false;
        try
        {
#pragma warning disable SYSLIB0057 // единственият начин да се вземе подписалият от .exe
            using var c = new X509Certificate2(X509Certificate.CreateFromSignedFile(file));
#pragma warning restore SYSLIB0057
            return c.GetNameInfo(X509NameType.SimpleName, false) == Subject
                   && c.Issuer.Contains("Certum", StringComparison.OrdinalIgnoreCase);
        }
        catch (CryptographicException) { return false; }
    }

    private static bool Trusted(string file)
    {
        var fi = new FileInfoW { Size = (uint)Marshal.SizeOf<FileInfoW>(), Path = file };
        var pf = Marshal.AllocHGlobal(Marshal.SizeOf<FileInfoW>());
        try
        {
            Marshal.StructureToPtr(fi, pf, false);
            var d = new TrustData { Size = (uint)Marshal.SizeOf<TrustData>(), Ui = 2, Choice = 1, File = pf, State = 1, Flags = 0x1000 };
            var action = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            int r = WinVerifyTrust(new IntPtr(-1), ref action, ref d);
            d.State = 2;
            WinVerifyTrust(new IntPtr(-1), ref action, ref d);
            return r == 0;
        }
        finally { Marshal.DestroyStructure<FileInfoW>(pf); Marshal.FreeHGlobal(pf); }
    }

    [DllImport("wintrust.dll")]
    private static extern int WinVerifyTrust(IntPtr hwnd, ref Guid action, ref TrustData data);

    [StructLayout(LayoutKind.Sequential)]
    private struct FileInfoW
    {
        public uint Size;
        [MarshalAs(UnmanagedType.LPWStr)] public string Path;
        public IntPtr Handle, KnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TrustData
    {
        public uint Size;
        public IntPtr Policy, Sip;
        public uint Ui, Revocation, Choice;
        public IntPtr File;
        public uint State;
        public IntPtr StateData, Url;
        public uint Flags, UiContext;
        public IntPtr SignatureSettings;
    }
}
