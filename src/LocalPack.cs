using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace Yiban
{
    // Only known JSON members are read. No scripts, client processes or service endpoints.
    internal static class Data
    {
        public static T Decode<T>(byte[] bytes) where T:class {
            var settings = new DataContractJsonSerializerSettings {
                UseSimpleDictionaryFormat=true, MaxItemsInObjectGraph=350000, IgnoreExtensionDataObject=true
            };
            using(var s=new MemoryStream(bytes,false)) {
                var obj=new DataContractJsonSerializer(typeof(T),settings).ReadObject(s) as T;
                if(obj==null)throw new InvalidDataException("缺少数据。");
                return obj;
            }
        }
        public static void Fill(Stream s, byte[] buffer, int length) {
            int n=0;
            while (n<length) {
                int got=s.Read(buffer,n,length-n);
                if(got==0)throw new EndOfStreamException();
                n+=got;
            }
        }
        public static byte[] At(Stream s,long offset,int count) {
            if(offset<0 || count<0 || count>s.Length-offset)throw new InvalidDataException();
            s.Position=offset;
            var buffer=new byte[count];
            Fill(s,buffer,count);
            return buffer;
        }
        public static Stream Open(string path) {
            return new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete,65536,FileOptions.RandomAccess);
        }
    }

    [DataContract]
    internal sealed class Message {
        [DataMember(Name="message")]public string Text {get;set;}
    }

    internal sealed class LocalPack
    {
        public readonly Dictionary<string,string> English;
        public readonly Dictionary<string,string> Simplified;
        public readonly Dictionary<string,string> Traditional;
        internal LocalPack(Dictionary<string,string> en,Dictionary<string,string> cn,Dictionary<string,string> tw) {
            English=en;Simplified=cn;Traditional=tw;
        }
        const int MaxBlock=96*1024*1024, MaxDocument=6*1024*1024;
        static Dictionary<string,string> LoadLocale(ZipArchive zip, string language) {
            var filename="i18n/"+language+".json";
            var slots=zip.Entries.Where(e=>e.FullName==filename).Take(2).ToArray();
            var values=new Dictionary<string,string>(StringComparer.Ordinal);
            if(slots.Length==0)return values;
            var slot=slots[0];
            if(slots.Length!=1 || slot.Length<2 || slot.Length>MaxDocument || slot.CompressedLength>MaxDocument)
                throw new InvalidDataException("语言表重复或长度异常。");
            var buffer=new byte[(int)slot.Length];
            using(var input=slot.Open()) {
                Data.Fill(input,buffer,buffer.Length);
                if(input.ReadByte()!=-1)throw new InvalidDataException("语言表长度异常。");
            }
            foreach(var pair in Data.Decode<Dictionary<string,Message>>(buffer)){
                var text=pair.Value==null?null:pair.Value.Text;
                if(pair.Key.Length<1 || pair.Key.Length>128 || String.IsNullOrWhiteSpace(text)
                    || text.Length>8192 || text.IndexOf('\0')>=0)continue;
                values.Add(pair.Key,text.Trim());
            }
            return values;
        }
        // Standard ZIP directory in a local resource container. It may have data on both sides.
        // Read at most 96 MiB per candidate and only inflate the three permitted files in memory.
        public static LocalPack Read(Stream stream, bool allowSourceOnly=false) {
            if(!stream.CanSeek || !stream.CanRead)throw new ArgumentException("需要可定位的输入。");
            long total=stream.Length;
            if(total<22 || total>1024L*1024*1024)return null;
            const int chunk=1024*1024;
            byte[] data=new byte[chunk+21];
            long end=total;
            int candidates=0;
            while(end>0){
                long begin=Math.Max(0,end-chunk);
                int len=(int)(Math.Min(total,end+21)-begin);
                stream.Position=begin;
                Data.Fill(stream,data,len);
                for(int i=Math.Min((int)(end-begin)-1,len-22);i>=0;--i) {
                    if(data[i]!=0x50 || data[i+1]!=0x4b || data[i+2]!=5 || data[i+3]!=6)continue;
                    if(BitConverter.ToUInt32(data,i+4)!=0)continue;
                    int entries=BitConverter.ToUInt16(data,i+10);
                    if(entries<1 || entries>8192 || BitConverter.ToUInt16(data,i+8)!=entries)continue;
                    long dirLength=BitConverter.ToUInt32(data,i+12);
                    long offset=BitConverter.ToUInt32(data,i+16);
                    int trailer=22+BitConverter.ToUInt16(data,i+20);
                    long size=dirLength+offset+trailer;
                    long start=begin+i-offset-dirLength;
                    if(start<0 || size>MaxBlock || start+size>total || dirLength<46L*entries ||
                       dirLength>4*1024*1024 || offset<30 || ++candidates>16)continue;
                    if(BitConverter.ToUInt32(Data.At(stream,start,4),0)!=0x04034b50 ||
                       BitConverter.ToUInt32(Data.At(stream,start+offset,4),0)!=0x02014b50)continue;
                    try {
                        var bytes=Data.At(stream,start,(int)size);
                        using(var raw=new MemoryStream(bytes,false))
                        using(var z=new ZipArchive(raw,ZipArchiveMode.Read)){
                            if(z.Entries.Count!=entries || !z.Entries.Any(e=>e.FullName=="i18n/en.json"))continue;
                            var en=LoadLocale(z,"en");
                            var cn=LoadLocale(z,"zh-CN");
                            if(en.Count==0 || (!allowSourceOnly && !cn.Keys.Any(en.ContainsKey)))continue;
                            return new LocalPack(en,cn,LoadLocale(z,"zh-TW"));
                        }
                    }catch(InvalidDataException){}catch(SerializationException){}
                     catch(ArgumentException){}catch(EndOfStreamException){}catch(System.Xml.XmlException){}
                }
                end=begin;
            }
            return null;
        }
    }
}
