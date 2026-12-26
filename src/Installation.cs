using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.Serialization;
using System.Globalization;

namespace Yiban
{
    internal sealed class ShellInfo
    {
        [DataContract] private class Item {
            [DataMember(Name="offset")]public string Offset{get;set;}
            [DataMember(Name="size")]public long Size{get;set;}
        }
        [DataContract] private class Dist {
            [DataMember(Name="preload.js")]public Item Preload{get;set;}
        }
        [DataContract] private class Folder {
            [DataMember(Name="files")]public Dist Files{get;set;}
        }
        [DataContract] private class Top {
            [DataMember(Name="package.json")]public Item Package{get;set;}
            [DataMember(Name="dist")]public Folder Folder{get;set;}
        }
        [DataContract] private class Header {
            [DataMember(Name="files")]public Top Files{get;set;}
        }
        [DataContract] private class PackageInfo {
            [DataMember(Name="name")]public string Name{get;set;}
            [DataMember(Name="version")]public string Number{get;set;}
        }
        public string Version {get;private set;}
        public bool HasV1 {get;private set;}
        private static byte[] ReadFile(Stream s,Item entry, long start,int limit){
            long offset;
            if(entry==null || !Int64.TryParse(entry.Offset,NumberStyles.None,CultureInfo.InvariantCulture,out offset)
                || offset<0 || offset>s.Length-start || entry.Size<1 || entry.Size>limit)
                throw new InvalidDataException();
            return Data.At(s,start+offset,(int)entry.Size);
        }
        // Interpret the two entries in place, never unpack or evaluate app scripts.
        public static ShellInfo Read(Stream s) {
            try{
                var h=Data.At(s,0,16);
                int size=BitConverter.ToInt32(h,4), body=BitConverter.ToInt32(h,12);
                if(BitConverter.ToInt32(h,0)!=4 || size<12 || size>12*1024*1024 || size%4!=0 ||
                    BitConverter.ToInt32(h,8)!=size-4 || body<1 || body>size-8 || body<size-11)return null;
                var files=Data.Decode<Header>(Data.At(s,16,body)).Files;
                if(files==null || files.Folder==null || files.Folder.Files==null)return null;
                var meta=Data.Decode<PackageInfo>(ReadFile(s,files.Package,8L+size,512*1024));
                Version v;
                if(!String.Equals("antigravity",meta.Name,StringComparison.OrdinalIgnoreCase) ||
                    !System.Version.TryParse(meta.Number,out v) || v.Build<0)return null;
                var text=new UTF8Encoding(false,true).GetString(ReadFile(s,files.Folder.Files.Preload,8L+size,6*1024*1024));
                bool marked=text.Contains("// === AntigravityZhcn Injected Runtime ===") ||
                       text.Contains("__antigravity_zhcn_installed") || text.Contains("__antigravity_zhcn_reapply");
                return new ShellInfo{Version=v.ToString(),HasV1=marked};
            }catch(IOException){} catch(InvalidDataException){} catch(SerializationException){}
             catch(ArgumentException){} catch(System.Xml.XmlException){}
            return null;
        }
    }

    internal sealed class Installation
    {
        public string DirectoryName {get;private set;}
        public string Version {get;private set;}
        public string PackageVersion {get;private set;}
        public bool? Marker {get;private set;}
        public bool SwapBackup {get;private set;}
        public bool Running {get;private set;}
        internal string SourceStamp {get;private set;}
        public bool ChangedDuringScan {get;private set;}
        public bool PackageMismatch {get;private set;}
        public string Reason {get;private set;}
        public Lexicon Lex {get;private set;}
        public bool CacheBlocked {get;private set;}
        internal static WordStore Store(){return new WordStore(AppDomain.CurrentDomain.BaseDirectory);}
        public bool Available {get{return Lex.NativeCount>0;}}
        public bool NeedsReview {get{return !Available || Marker!=false || SwapBackup || PackageMismatch || ChangedDuringScan;}}
        public string Caption {
            get {
                if(ChangedDuringScan)return "客户端正在更新";
                if(PackageMismatch)return "安装版本不一致";
                if(String.IsNullOrEmpty(DirectoryName))return "未找到桌面版";
                if(Marker==true)return "检出旧版汉化";
                if(SwapBackup)return "发现旧交换备份";
                if(!Available)return "使用旧版词表";
                if(!Marker.HasValue)return "补丁状态待核对";
                return "本机词表可用";
            }
        }
        public string MarkerText {get{
            return !Marker.HasValue?"未能核实":Marker.Value?"发现 1.0 注入标记":"未发现 1.0 注入标记";
        }}
        public string Advice {get{
            if(ChangedDuringScan)return "扫描时安装文件有变化。等更新完成后重新检查即可。";
            if(PackageMismatch)return "桌面程序和应用包的版本不同。等更新结束后重新检查，别拿旧版备份覆盖新版。";
            if(String.IsNullOrEmpty(DirectoryName))return "选择桌面版安装目录中的 Antigravity.exe。选中后只读取资源，不会启动程序。";
            if(Marker==true)return "请改用官方入口启动，别再运行旧汉化启动器。如要恢复客户端，先检查同版本备份，或使用官方安装程序修复。";
            if(SwapBackup)return "旧工具可能在替换文件时中断。先保留备份，确认当前安装完好后再处理。";
            if(!Available)return Reason+" 可先查 1.0 旧译，更新桌面版后再检查一次。";
            if(!Marker.HasValue)return "可查本机译文，但未能检查应用包。不要据此判断客户端是否为原版。";
            return "已读取本机语言资源。请在客户端的外观设置里确认语言选项，本工具不会改动安装文件。";
        }}
        private static List<string> ActiveFolders(){
            var paths=new List<string>();
            try{
                foreach(var process in Process.GetProcessesByName("Antigravity")){
                    using(process){
                        try{
                            string exe=process.MainModule.FileName;
                            if(String.Equals(Path.GetFileName(exe),"Antigravity.exe",StringComparison.OrdinalIgnoreCase))
                                paths.Add(Path.GetDirectoryName(exe));
                        }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}catch(NotSupportedException){}
                    }
                }
            }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
            return paths.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
        internal static bool Local(string f){
            if(String.IsNullOrWhiteSpace(f) || !Path.IsPathRooted(f) || f.StartsWith(@"\\") || f.StartsWith("//"))return false;
            try{
                string root=Path.GetPathRoot(f);
                if(root.Length!=3 || root[1]!=':')return false;
                var type=new DriveInfo(root).DriveType;
                return type==DriveType.Fixed || type==DriveType.Removable || type==DriveType.Ram;
            }catch(Exception){return false;}
        }
        private static string Find(List<string> active){
            var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var candidates=active.Concat(new[]{
                Path.Combine(local,"Programs","antigravity"),Path.Combine(local,"antigravity"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Antigravity"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Antigravity")});
            return candidates.FirstOrDefault(p=>Local(p) && File.Exists(Path.Combine(p,"Antigravity.exe")) && Directory.Exists(Path.Combine(p,"resources")));
        }
        private static string Stamp(IEnumerable<string> files) {
            return String.Join("|",files.Select(p=>{
                FileInfo f=new FileInfo(p);
                return f.Exists?f.Length.ToString()+"-"+f.LastWriteTimeUtc.Ticks.ToString():"-";
            }));
        }
        public static string NormalizeVersion(string text){
            System.Version n;
            return System.Version.TryParse(text,out n) && n.Build>=0 ? (n.Revision>0?n.ToString():n.ToString(3)):null;
        }
        public static Installation Scan(string requestedFolder, WordStore userStore=null){
            var session=new Installation();
            LocalPack pack=null;
            try{
                var active=ActiveFolders();
                string dir=requestedFolder==null?Find(active):requestedFolder;
                if(Local(dir) && File.Exists(Path.Combine(dir,"Antigravity.exe")) && Directory.Exists(Path.Combine(dir,"resources"))){
                    var exe=Path.Combine(dir,"Antigravity.exe");
                    var asar=Path.Combine(dir,"resources","app.asar");
                    var bin=Path.Combine(dir,"resources","bin","language_server.exe");
                    var tracked=new[]{exe,asar,bin};
                    session.DirectoryName=dir;
                    session.Running=active.Contains(dir,StringComparer.OrdinalIgnoreCase);
                    string initial=Stamp(tracked);
                    session.SourceStamp=ClientIdentity.Edition(dir);
                    session.SwapBackup=File.Exists(asar+".swap_bak");
                    try{session.Version=NormalizeVersion(FileVersionInfo.GetVersionInfo(exe).ProductVersion);}
                    catch(System.ComponentModel.Win32Exception){}catch(IOException){}
                    ShellInfo info=null;
                    if(File.Exists(asar)){
                        try{using(var s=Data.Open(asar))info=ShellInfo.Read(s);}
                        catch(IOException){}catch(UnauthorizedAccessException){}
                    }
                    if(info!=null) {
                        session.PackageVersion=NormalizeVersion(info.Version);
                        session.Marker=info.HasV1;
                        session.PackageMismatch=session.Version!=null && session.PackageVersion!=session.Version;
                    }
                    if(!session.PackageMismatch && File.Exists(bin)){
                        using(var s=Data.Open(bin))pack=LocalPack.Read(s,true);
                    }
                    if(initial!=Stamp(tracked) || session.SourceStamp!=ClientIdentity.Edition(dir)) {
                        pack=null;session.ChangedDuringScan=true;
                        session.Marker=null;session.PackageVersion=null;
                    }
                    if(pack==null || pack.Simplified.Count==0)session.Reason="当前版本没有可读的中英词表，或资源格式有变化。";
                }
            }catch(UnauthorizedAccessException){session.Reason="没有权限读取资源。";}
             catch(IOException){session.Reason="暂时无法读取安装文件。";}
             catch(Exception){session.Reason="没有读到可识别的安装资源。";}
            Dictionary<string,string> saved=null;
            try{saved=(userStore??Store()).Load();}catch(Exception){session.CacheBlocked=true;}
            session.Lex=new Lexicon(pack,saved);
            return session;
        }
        public string Summary(){
            return "Antigravity 中文补全 2.0  /  本机检查\r\n客户端 "+(Version??"未核实")+"  ·  应用包 "+(PackageVersion??"未核实")+
                "\r\n英简对应 "+Lex.NativeCount+"  ·  英繁对应 "+Lex.TraditionalCount+"  ·  旧译 "+Lex.ClassicCount+
                "\r\n自动补齐 "+Lex.Plan.Local.Count+"  ·  已复用 "+Lex.Plan.Saved.Count+"  ·  待补简中 "+Lex.Plan.Pending.Count+
                "\r\n"+Caption+"  ·  "+MarkerText+"\r\n交换备份  "+(String.IsNullOrEmpty(DirectoryName)?"未核实":SwapBackup?"发现":"未发现")+
                "\r\n仅检查本机资源和已知标记，未检查账号开通状态。";
        }
    }
}
