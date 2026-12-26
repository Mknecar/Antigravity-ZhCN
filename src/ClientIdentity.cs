using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace Yiban
{
    internal static class ClientIdentity
    {
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct FileSubject{
            internal uint Size;
            [MarshalAs(UnmanagedType.LPWStr)]internal string PathName;
            internal IntPtr File,KnownSubject;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Trust{
            internal uint Size;
            internal IntPtr Policy,Client;
            internal uint UiChoice,Revocation,Choice;
            internal IntPtr Subject;
            internal uint StateAction;
            internal IntPtr State,Url;
            internal uint Flags,Context;
            internal IntPtr Settings;
        }
        [DllImport("wintrust.dll",ExactSpelling=true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int WinVerifyTrust(IntPtr owner,[In]ref Guid policy,[In,Out]ref Trust data);
        static bool OfflineTrust(string path){
            var policy=new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
            var info=new FileSubject{Size=(uint)Marshal.SizeOf(typeof(FileSubject)),PathName=path};
            var ptr=Marshal.AllocHGlobal((int)info.Size);
            try{
                Marshal.StructureToPtr(info,ptr,false);
                try{
                    // WTD_UI_NONE, WTD_CHOICE_FILE, WTD_CACHE_ONLY_URL_RETRIEVAL.
                    // Verify using local trust state only. No online revocation lookups.
                    var trust=new Trust{Size=(uint)Marshal.SizeOf(typeof(Trust)),UiChoice=2,Choice=1,Subject=ptr,Flags=0x1000};
                    return WinVerifyTrust(new IntPtr(-1),ref policy,ref trust)==0;
                }finally{Marshal.DestroyStructure(ptr,typeof(FileSubject));}
            }finally{Marshal.FreeHGlobal(ptr);}
        }
        internal static bool Valid(string file){
            try{
                if(!Installation.Local(file)||!String.Equals(Path.GetFileName(file),"Antigravity.exe",StringComparison.OrdinalIgnoreCase)
                   || !File.Exists(file) || (File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return false;
                using(var held=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    if(held.Length<1024 || FileVersionInfo.GetVersionInfo(file).ProductName!="Antigravity" ||
                       !OfflineTrust(file))return false;
                    using(var cert=X509Certificate.CreateFromSignedFile(file))
                    using(var x=new X509Certificate2(cert))
                        return String.Equals(x.GetNameInfo(X509NameType.SimpleName,false),"Google LLC",StringComparison.Ordinal);
                }
            }catch(Exception){return false;}
        }
        internal static string Edition(string directory){
            if(!Installation.Local(directory))return null;
            try{
                string result="";
                foreach(var relative in new[]{@"Antigravity.exe",@"resources\app.asar",@"resources\bin\language_server.exe"}){
                    var file=new FileInfo(Path.Combine(directory,relative));
                    if(!file.Exists || (file.Attributes&FileAttributes.ReparsePoint)!=0)return null;
                    result+="|"+file.Length+"-"+file.LastWriteTimeUtc.Ticks;
                }
                return result;
            }catch(Exception){return null;}
        }
    }
}
