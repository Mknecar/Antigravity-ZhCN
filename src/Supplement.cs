using System;
using System.Linq;
using System.IO;
using System.Reflection;
using System.Text;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Yiban
{
    // Only static English interface labels are candidates. Never enqueue queries, conversation text, paths or logs.
    internal sealed class Supplements
    {
        public readonly List<string> Pending=new List<string>();
        public readonly Dictionary<string,string> Local=new Dictionary<string,string>(StringComparer.Ordinal);
        public readonly Dictionary<string,string> Saved=new Dictionary<string,string>(StringComparer.Ordinal);
        public readonly int Preserved,Reused,Native,EnglishCount;
        static readonly Regex nonText=new Regex(@"[\x00-\x1f\x7f\u202A-\u202E\u2066-\u2069<>\\@]|://|www\.|\bfile:|\b(?:password|token|secret|key)\s*[:=]\s*\S{6,}|(?:gh[pousr]_|github_pat_|sk-|AKIA)[A-Za-z0-9_-]{8,}|[A-Za-z0-9_+/=-]{42,}|\b\d{7,}\b|(?<!\w)(?:\d{1,3}\.){3}\d{1,3}\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        static readonly Regex latin=new Regex("[A-Za-z]{2}",RegexOptions.CultureInvariant);
        static readonly Regex han=new Regex(@"[\u3400-\u9fff]",RegexOptions.CultureInvariant);
        static readonly Regex variable=new Regex(@"\$[A-Za-z][A-Za-z0-9_]*\$|\{\{?[A-Za-z0-9_]+\}?\}|%(?:[1-9]\d*\$)?[sdif]|\$\d+|\d+(?:[.,]\d+)*|\b[A-Z]{2,7}\b",RegexOptions.CultureInvariant);
        static readonly Regex code=new Regex(@"^[A-Z][A-Z0-9._-]{1,11}$|^(?:(?:Ctrl|Shift|Alt|Cmd|Enter|Esc|Tab|Win|Meta|Option|Del|Space|Backspace|Delete)\+)*(?:Ctrl|Shift|Alt|Cmd|Enter|Esc|Tab|Win|Meta|Option|Del|Space|Backspace|Delete|[A-Z0-9]|F\d{1,2})$");
        static readonly HashSet<string> names=new HashSet<string>(new[]{
            "px","pid","url","uri","ms","kb","mb","gb","id","UI","CSS","CLI","Cookie","Bearer","OAuth","OAuth2","Drive","Gemini","Gemini Enterprise","Google","Google Drive",
            "Antigravity","Gemini platform API","Workforce Identity Federation URL","GitHub","Claude","Codex","Git",
            "Chrome","OpenAI","VS Code","Python","macOS","Windows","Linux","Bash","PowerShell","JavaScript",
            "TypeScript","Sidecar","Skill","Skills","Hook","Hooks","Notebook","Fork","Plugin","Jetski","Markdown","JSON","Node.js"
        },StringComparer.OrdinalIgnoreCase);
        // Short standalone fallback translations independent of product versions.
        static readonly Dictionary<string,string> extra=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
            {"Language","语言"},{"Display language","显示语言"},{"System default","跟随系统"},
            {"Default Plugins","默认插件"},{"Loading PDF viewer","正在加载 PDF 查看器"},
            {"Unable to load PDF viewer.","无法加载 PDF 查看器。"},{"Basic","基础"},
            {"Hide holiday hat","隐藏节日帽子"},{"Holiday gift","节日礼物"},{"Happy holidays.","节日快乐。"},
            {"Select ABFS Workspace (Beta)","选择 ABFS 工作区（测试版）"},{"Create ABFS Workspace (Beta)","创建 ABFS 工作区（测试版）"},
            {"Include Jetski default plugins","包含 Jetski 默认插件"},{"Jetski Chat","Jetski 聊天"}
        };
        private static readonly Dictionary<string,string> baseline=ReadSeed();
        static Dictionary<string,string> ReadSeed(){
            var result=new Dictionary<string,string>(StringComparer.Ordinal);
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("supplement.tsv"))
            using(var reader=new StreamReader(stream,Encoding.UTF8)){
                string line;
                while((line=reader.ReadLine())!=null){
                    var fields=line.Split('\t');
                    if(fields.Length==2 && fields[0].Length==64)result.Add(fields[0],fields[1]);
                }
            }
            return result;
        }
        public static string Fingerprint(string input) {
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(input))).Replace("-","").ToLowerInvariant();
        }
        static bool RawSafe(string s){
            return !String.IsNullOrWhiteSpace(s) && s.Length<=480 && !nonText.IsMatch(s) &&
                s.IndexOf((char)96)<0 && !s.Contains("[[") && !s.Contains("](") && !s.Contains("{{{");
        }
        public static bool Eligible(string s){
            if(!RawSafe(s) || !latin.IsMatch(s) || code.IsMatch(s) || names.Contains(s.Trim(' ','.',':')))return false;
            string plain=variable.Replace(s," ").Trim(' ','-','/','+','(',')',':','.');
            if(plain.Contains("{")||plain.Contains("}")||plain.Contains("$")||plain.Contains("%")||plain.Contains("/"))return false;
            return latin.IsMatch(plain) && !names.Contains(plain) && !han.IsMatch(plain);
        }
        public static bool Valid(string source,string translation){
            if(!Eligible(source)||!RawSafe(translation)||!han.IsMatch(translation)||translation.Trim().Length>source.Length*4+80)return false;
            string rest=variable.Replace(translation,"");
            if(rest.IndexOfAny(new[]{'$','{','}','%'})>=0)return false;
            var a=variable.Matches(source).Cast<Match>().Select(x=>x.Value).OrderBy(x=>x,StringComparer.Ordinal);
            var b=variable.Matches(translation).Cast<Match>().Select(x=>x.Value).OrderBy(x=>x,StringComparer.Ordinal);
            return a.SequenceEqual(b);
        }
        public static bool Untranslated(string english,string translation){
            return String.IsNullOrWhiteSpace(translation) || String.Equals(english.Trim(),translation.Trim(),StringComparison.Ordinal);
        }
        public Supplements(LocalPack pack,IEnumerable<Translation> classic,Dictionary<string,string> saved) {
            if(pack==null)return;
            var exact=classic.GroupBy(t=>t.English,StringComparer.OrdinalIgnoreCase)
                .Where(g=>g.Select(t=>t.Chinese).Distinct().Count()==1)
                .ToDictionary(g=>g.Key,g=>g.First().Chinese,StringComparer.OrdinalIgnoreCase);
            foreach(var a in extra)exact[a.Key]=a.Value;
            var nativeByText=new Dictionary<string,HashSet<string>>(StringComparer.Ordinal);
            var all=new HashSet<string>(StringComparer.Ordinal);
            EnglishCount=pack.English.Count;
            foreach(var kv in pack.English){
                string local;
                if(pack.Simplified.TryGetValue(kv.Key,out local) && !Untranslated(kv.Value,local)){
                    HashSet<string> matches;
                    if(!nativeByText.TryGetValue(kv.Value,out matches)){
                        matches=new HashSet<string>(StringComparer.Ordinal); nativeByText.Add(kv.Value,matches);
                    }
                    matches.Add(local); Native++;
                }else all.Add(kv.Value);
            }
            foreach(string en in all.OrderBy(v=>v,StringComparer.Ordinal)){
                HashSet<string> candidates;
                if(nativeByText.TryGetValue(en,out candidates) && candidates.Count==1){
                    var suggested=candidates.First();
                    if(suggested.Any(ch=>ch>='\u3400' && ch<='\u9fff') &&
                       variable.Matches(en).Cast<Match>().Select(x=>x.Value).OrderBy(x=>x).SequenceEqual(
                       variable.Matches(suggested).Cast<Match>().Select(x=>x.Value).OrderBy(x=>x)) &&
                       !Eligible(en)){
                       Local.Add(en,suggested); continue;
                    }
                }
                if(!Eligible(en)){Preserved++;continue;}
                string text;
                if(saved!=null && saved.TryGetValue(en,out text) && Valid(en,text)){Saved.Add(en,text);continue;}
                if(candidates!=null && candidates.Count==1 && Valid(en,candidates.First())){Local.Add(en,candidates.First());continue;}
                if((exact.TryGetValue(en,out text)||baseline.TryGetValue(Fingerprint(en),out text)) && Valid(en,text)){Local.Add(en,text);continue;}
                Pending.Add(en);
            }
            Reused=Saved.Count+Local.Count;
        }
    }
}
