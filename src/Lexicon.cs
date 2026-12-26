using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace Yiban
{
    public sealed class Translation
    {
        public string English {get;private set;}
        public string Chinese {get;private set;}
        public bool FromLegacy {get;private set;}
        public bool IsVariant {get;internal set;}
        public bool Filled {get;internal set;}
        public string Supplement {get;internal set;}
        public string Origin {get{return Supplement??(FromLegacy?"1.0 旧译":(Filled?"本机 · 模板":(IsVariant?"本机 · 多译":"本机")));}}
        internal readonly string Left,Right;
        internal readonly HashSet<string> Aliases=new HashSet<string>(StringComparer.Ordinal);
        internal Translation(string en,string zh,bool legacy){
            English=en;Chinese=zh;FromLegacy=legacy;
            Left=Lexicon.Fold(en);Right=Lexicon.Fold(zh);
        }
        public override string ToString(){return English+"    /    "+Chinese;}
    }

    public sealed class Step {
        public string Label {get;set;}
        public List<Translation> Options {get;set;}
    }
    internal sealed class Lexicon
    {
        internal readonly List<Translation> Simple,Traditional,Legacy;
        private readonly List<Phrase> cnPhrases=new List<Phrase>(),twPhrases=new List<Phrase>();
        internal readonly int NativeCount,TraditionalCount,ClassicCount;
        static readonly Regex spacing=new Regex(@"\s+",RegexOptions.CultureInvariant);
        static readonly string[] featured={"Settings","Appearance","Language","New Conversation","Open Folder",
            "Worktree","Artifacts","Terminal","Agents","Allow once","Open Settings","Project","Check for Updates"};
        public static string Fold(string value) {
            return spacing.Replace((value??"").Replace("\u200B","").Replace("\u00A0"," ").Trim()," ")
                .TrimEnd('.','…',':','：','。',' ').Trim().ToLowerInvariant();
        }
        public readonly Supplements Plan;
        public Lexicon(LocalPack pack,Dictionary<string,string> saved=null){
            Simple=new List<Translation>();Traditional=new List<Translation>();
            var left=new Dictionary<string,Translation>(StringComparer.Ordinal);
            var right=new Dictionary<string,Translation>(StringComparer.Ordinal);
            var legacy=Legacy=new List<Translation>();
            using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("legacy.tsv"))
            using(var reader=new StreamReader(source,Encoding.UTF8)) {
                string line;
                while((line=reader.ReadLine())!=null) {
                    var items=line.Split('\t');
                    if(items.Length==2 && items[0].Length>0 && items[1].Length>0)
                        legacy.Add(new Translation(items[0],items[1],true));
                }
            }
            ClassicCount=legacy.Count;
            Plan=new Supplements(pack,legacy,saved);
            if(pack!=null){
                foreach(var kv in pack.English){
                    string cn,tw;
                    bool hasCn=pack.Simplified.TryGetValue(kv.Key,out cn);
                    bool hasTw=pack.Traditional.TryGetValue(kv.Key,out tw);
                    if(hasCn)NativeCount++;
                    string note=null,replacement;
                    if(hasCn && !Supplements.Untranslated(kv.Value,cn)) { /* leave an official sibling intact */ }
                    else if(Plan.Saved.TryGetValue(kv.Value,out replacement)){note="已补译";cn=replacement;}
                    else if(Plan.Local.TryGetValue(kv.Value,out replacement)){note="自动补齐";cn=replacement;}
                    if(note!=null || (hasCn && !Supplements.Untranslated(kv.Value,cn)))Add(Simple,left,kv.Value,cn,tw,note);
                    if(hasTw){TraditionalCount++; Add(Traditional,right,kv.Value,tw,cn);}
                }
            }
            var old=legacy.ToLookup(x=>x.Left,StringComparer.Ordinal);
            foreach(var list in new[]{Simple,Traditional}){
                foreach(var group in list.GroupBy(x=>x.Left)){
                    bool many=group.Select(x=>x.Right).Distinct().Skip(1).Any();
                    foreach(var entry in group){
                        entry.IsVariant=many;
                        var phrases=list==Traditional?twPhrases:cnPhrases;
                        foreach(var language in new[]{true,false}){
                            var pattern=Phrase.Build(entry,language);
                            if(pattern!=null)phrases.Add(pattern);
                        }
                        foreach(var alias in old[group.Key])entry.Aliases.Add(alias.Right);
                    }
                }
            }
            // Legacy translations are explicitly labelled. They never masquerade as Traditional.
            foreach(var item in legacy)if(!left.ContainsKey(item.Left+"\0"+item.Right))Simple.Add(item);
        }

        static void Add(List<Translation> list, Dictionary<string,Translation> used,string en,string zh,string alt,string note=null){
            var pair=new Translation(en,zh,false){Supplement=note};
            string id=pair.Left+"\0"+pair.Right;
            if(pair.Left.Length==0 || pair.Right.Length==0)return;
            Translation unique;
            if(!used.TryGetValue(id,out unique)){
                list.Add(pair);
                used.Add(id,pair);
                unique=pair;
            }
            if(!String.IsNullOrWhiteSpace(alt))unique.Aliases.Add(Fold(alt));
        }

        private static readonly Regex divider=new Regex(@"(?:->|=>|[›»→\u279C＞>⟩])",RegexOptions.CultureInvariant);
        public List<Step> Menu(string text, bool traditional) {
            var output=new List<Step>();
            if(String.IsNullOrWhiteSpace(text) || text.Length>1024 || text.Contains("<") || text.Contains("://"))return output;
            var parts=divider.Split(text);
            if(parts.Length<2 || parts.Length>16 || parts.Any(p=>String.IsNullOrWhiteSpace(p)))return output;
            var list=traditional?Traditional:Simple;
            foreach(var part in parts){
                var label=part.Trim().Trim('、','「','」','“','”','\u0060','"').Trim();
                var q=Fold(label);
                if(q.Length==0)return new List<Step>();
                var matches=list.Where(t=>!t.FromLegacy && (t.Left==q || t.Right==q)).ToList();
                if(matches.Count==0)matches=list.Where(t=>!t.FromLegacy && t.Aliases.Contains(q)).ToList();
                if(matches.Count==0 && !traditional)
                    matches=Legacy.Where(t=>t.Left==q || t.Right==q).ToList();
                output.Add(new Step {Label=label,Options=matches.OrderBy(m=>m.English,StringComparer.Ordinal)
                    .ThenBy(m=>m.Chinese,StringComparer.Ordinal).ToList()});
            }
            return output;
        }
        static int Score(Translation entry,string q,string[] parts){
            if(entry.Left==q || entry.Right==q)return entry.FromLegacy?2:0;
            if(entry.Aliases.Contains(q))return 1;
            if(entry.Left.StartsWith(q,StringComparison.Ordinal)||entry.Right.StartsWith(q,StringComparison.Ordinal))return 3;
            if(entry.Left.IndexOf(q,StringComparison.Ordinal)>=0 || entry.Right.IndexOf(q,StringComparison.Ordinal)>=0)return 4;
            if(parts.Length>1 && parts.All(term=>entry.Left.IndexOf(term,StringComparison.Ordinal)>=0 ||
                                            entry.Right.IndexOf(term,StringComparison.Ordinal)>=0))return 5;
            return -1;
        }
        public List<Translation> Search(string query,bool traditional,int filter=0) {
            string q=Fold(query);
            if(q.Length>1024)return new List<Translation>();
            var words=q.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            if(words.Length>20)words=new string[0];
            var list=traditional?Traditional:Simple;
            IEnumerable<Translation> source=list;
            if(filter==1)source=source.Where(t=>!t.FromLegacy && t.Supplement==null);
            if(filter==2)source=traditional?Enumerable.Empty<Translation>():Legacy;
            if(filter==3)source=source.Where(t=>t.IsVariant);
            if(q.Length==0){
                if(filter>0)return source.OrderBy(t=>t.Left,StringComparer.Ordinal).ThenBy(t=>t.Right.Length).ToList();
                var top=new List<Translation>();
                foreach(var name in featured){
                    string f=Fold(name);
                    var hit=list.FirstOrDefault(e=>e.Left==f);
                    if(hit!=null)top.Add(hit);
                }
                return top.Count>0?top:source.Take(12).ToList();
            }
            var ranked=source.Select(t=>new {Item=t, Rank=Score(t,q,words)}).Where(x=>x.Rank>=0)
                .OrderBy(x=>x.Rank).ThenBy(x=>x.Item.FromLegacy).ThenBy(x=>x.Item.Left.Length+x.Item.Right.Length)
                .ThenBy(x=>x.Item.Left,StringComparer.Ordinal).ThenBy(x=>x.Item.Right,StringComparer.Ordinal)
                .Select(x=>x.Item).ToList();
            if(filter!=2 && q.Length>=5 && (ranked.Count==0 || (ranked[0].Left!=q && ranked[0].Right!=q))){
                var rows=traditional?twPhrases:cnPhrases;
                var direct=new List<Translation>();
                var seen=new HashSet<string>(StringComparer.Ordinal);
                foreach(var phrase in rows){
                    var match=phrase.Match(query.Trim());
                    if(match!=null && (filter!=1 || match.Supplement==null) && (filter!=3 || match.IsVariant) && seen.Add(match.Left+"\0"+match.Right))direct.Add(match);
                }
                if(direct.Count!=0)ranked.InsertRange(0,direct.OrderBy(r=>r.Right.Length));
            }
            return ranked;
        }
    }
}
