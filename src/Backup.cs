using System;
using System.IO;
using System.Text;
using System.Runtime.Serialization;
using System.Security.Cryptography;

namespace Yiban
{
    internal static class Backup
    {
        [DataContract]
        private sealed class Manifest {
            [DataMember(Name="version")]public string Version{get;set;}
            [DataMember(Name="originalHash")]public string Original{get;set;}
            [DataMember(Name="fileSize")]public long Size{get;set;}
        }
        public static string Check(string file,string current){
            if(!Installation.Local(file)||!String.Equals(Path.GetFileName(file),"app.asar.original",StringComparison.OrdinalIgnoreCase))
                return "请选择本机旧版备份目录中的 app.asar.original。";
            try {
                if(!File.Exists(file)||(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return "没有找到可读取的本地备份。";
                using(var stream=Data.Open(file)){
                    if(stream.Length<16 || stream.Length>384*1024*1024)return "文件大小异常，无法核对。";
                    var info=ShellInfo.Read(stream);
                    if(info==null)return "读不到可识别的 Antigravity 包信息。请保留文件，暂勿使用。";
                    if(info.HasV1)return "备份含有 1.0 汉化脚本，不能当作未修改的客户端。";
                    var version=Installation.NormalizeVersion(info.Version);
                    var target=Installation.NormalizeVersion(current);
                    if(String.IsNullOrEmpty(target))return "备份版本 "+version+"。当前程序版本未核实，无法判断是否匹配。";
                    if(version!=target)return "版本不符。备份为 "+version+"，当前为 "+target+"，请勿跨版本还原。";
                    string sibling=Path.Combine(Path.GetDirectoryName(file),"manifest.json");
                    if(!File.Exists(sibling))return "版本同为 "+version+"。缺少随附的 manifest.json，无法核实文件指纹。";
                    if((File.GetAttributes(sibling)&FileAttributes.ReparsePoint)!=0)return "无法核实校验清单的来源。";
                    Manifest meta;
                    using(var source=Data.Open(sibling)){
                        if(source.Length==0 || source.Length>65536)return "校验清单的大小异常。";
                        meta=Data.Decode<Manifest>(Data.At(source,0,(int)source.Length));
                    }
                    if(Installation.NormalizeVersion(meta.Version)!=version || meta.Size!=stream.Length)
                        return "随附清单中的版本或大小与备份不符。请勿还原。";
                    string found;
                    stream.Position=0;
                    using(var hash=SHA256.Create())found=BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","");
                    if(!String.Equals(found,meta.Original,StringComparison.OrdinalIgnoreCase))return "文件指纹不符。请勿使用这份备份。";
                    return "备份版本 "+version+"，大小和 SHA-256 与随附清单一致。清单不能证明官方来源，未执行还原。";
                }
            }catch(UnauthorizedAccessException){return "无法读取备份。请检查文件权限。";}
             catch(Exception){return "文件或清单无法读取。未执行还原。";}
        }
    }
}
