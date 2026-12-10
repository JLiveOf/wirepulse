using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace WirePulse;

internal static class WindowsCiderToken
{
    [StructLayout(LayoutKind.Sequential)]
    struct Blob { public int Size; public IntPtr Buffer; }

    [DllImport("crypt32.dll",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool CryptProtectData(ref Blob input,IntPtr description,IntPtr entropy,IntPtr reserved,IntPtr prompt,int flags,out Blob output);

    [DllImport("crypt32.dll",SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool CryptUnprotectData(ref Blob input,IntPtr description,IntPtr entropy,IntPtr reserved,IntPtr prompt,int flags,out Blob output);

    [DllImport("kernel32.dll")]
    static extern IntPtr LocalFree(IntPtr pointer);

    internal static string Protect(string token) => token.Length==0?"":Convert.ToBase64String(Transform(Encoding.UTF8.GetBytes(token),true));

    internal static string Unprotect(string token)
    {
        if(token.Length==0)return "";
        try{return Encoding.UTF8.GetString(Transform(Convert.FromBase64String(token),false));}
        catch(FormatException){return "";}
        catch(Win32Exception){return "";}
    }

    static byte[] Transform(byte[] bytes,bool protect)
    {
        var input=new Blob{Size=bytes.Length,Buffer=Marshal.AllocHGlobal(bytes.Length)};
        Blob output=default;
        try{
            Marshal.Copy(bytes,0,input.Buffer,bytes.Length);
            // Current-user protection, with the credential UI disabled.
            bool ok=protect
                ? CryptProtectData(ref input,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,1,out output)
                : CryptUnprotectData(ref input,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero,1,out output);
            if(!ok)throw new Win32Exception(Marshal.GetLastWin32Error());
            var result=new byte[output.Size];
            Marshal.Copy(output.Buffer,result,0,result.Length);
            return result;
        }finally{
            Marshal.FreeHGlobal(input.Buffer);
            if(output.Buffer!=IntPtr.Zero)LocalFree(output.Buffer);
        }
    }
}
