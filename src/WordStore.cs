using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace Yiban
{
    // Only reviewed English/simplified Chinese pairs, never key, endpoint, request or response.
    [DataContract]
    internal sealed class UserTerm {
        [DataMember(Name="en")]public string En {get;set;}
        [DataMember(Name="zh-CN")]public string Zh {get;set;}
    }
    internal sealed class WordStore
    {
        readonly string location;
        public WordStore(string programDir){ location=Path.Combine(programDir,"YiBan-data","zh-CN.json"); }
        public Dictionary<string,string> Load(){
            var data=new Dictionary<string,string>(StringComparer.Ordinal);
            string dir=Path.GetDirectoryName(location);
            if(Directory.Exists(dir) && (File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
            if(!File.Exists(location))return data;
            if((File.GetAttributes(location)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
            using(var s=Data.Open(location)){
                if(s.Length<2||s.Length>6*1024*1024)throw new InvalidDataException();
                foreach(var row in Data.Decode<List<UserTerm>>(Data.At(s,0,(int)s.Length))){
                    if(row==null || !Supplements.Valid(row.En,row.Zh) || data.ContainsKey(row.En))throw new InvalidDataException();
                    data.Add(row.En,row.Zh);
                }
            }
            return data;
        }
        public void Save(IDictionary<string,string> chosen){
            if(chosen.Count==0)return;
            if(chosen.Count>12 || chosen.Any(t=>!Supplements.Valid(t.Key,t.Value)))throw new InvalidDataException();
            string parent=Path.GetDirectoryName(location);
            Directory.CreateDirectory(parent);
            string temp=location+"."+Guid.NewGuid().ToString("N")+".new";
            using(var guard=new System.Threading.Mutex(false,@"Local\YiBanPublishTranslations")){
                bool held=false;
                try{
                    try{held=guard.WaitOne(1500);}catch(System.Threading.AbandonedMutexException){held=true;}
                    if(!held)throw new IOException();
                    var merged=Load();
                    foreach(var t in chosen){
                        if(merged.ContainsKey(t.Key) && merged[t.Key]!=t.Value.Trim())throw new IOException("已有更新，请先刷新。");
                        merged[t.Key]=t.Value.Trim();
                    }
                    var rows=merged.OrderBy(t=>t.Key,StringComparer.Ordinal).Select(t=>new UserTerm{En=t.Key,Zh=t.Value}).ToList();
                    using(var s=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        new DataContractJsonSerializer(typeof(List<UserTerm>)).WriteObject(s,rows);
                        if(s.Length>6*1024*1024)throw new InvalidDataException();
                        s.Flush(true);
                    }
                    if(File.Exists(location))File.Replace(temp,location,null);
                    else File.Move(temp,location);
                }finally{
                    if(held)guard.ReleaseMutex();
                    if(File.Exists(temp))File.Delete(temp);
                }
            }
        }
    }
}
