using System;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Yiban
{
    internal enum LabelKind { Unknown, Button, Menu, Tab, Choice, Text, Link, Heading }
    internal sealed class Anchor {
        internal readonly LabelKind Kind;
        internal readonly string Name;
        internal readonly Rectangle Bounds;
        internal Anchor(LabelKind kind,string name,Rectangle bounds){Kind=kind;Name=name;Bounds=bounds;}
    }
    // A map of *literal* short controls. The window reader cannot add terms or feed the API.
    internal sealed class OverlayMap
    {
        readonly Dictionary<string,string> labels=new Dictionary<string,string>(StringComparer.Ordinal);
        readonly HashSet<string> exact=new HashSet<string>(StringComparer.Ordinal);
        readonly HashSet<string> menuOnly=new HashSet<string>(StringComparer.Ordinal);
        internal readonly string[] StaticNames;
        internal readonly string[] StrictNames;
        internal int Count {get{return labels.Count;}}
        static readonly Regex danger=new Regex(@"\b(accept|allow|approve|auth(enticate|orize|orization)?|block|buy|charge|checkout|confirm|consent|continue|credentials?|decline|delete|deny|disable|discard|download|enable|erase|execute|export|grant|install|keys?|login|logout|password|payment|permit|publish|purchase|reject|remove|reset|revoke|run|security|send|share|sign[ -]?(in|out)|submit|subscribe|terminal|token|trust|uninstall|upload|yes|no)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        static readonly Regex unsafeText=new Regex(@"[\u0000-\u001f\u007f\u200b-\u200f\u202a-\u202e\u2066-\u2069<>@$%{}\\]|://|\]\(|\b\d{7,}\b");
        internal static bool CanLabel(string text){return Fits(text,"中文");}
        static bool Fits(string en,string cn){
            return !String.IsNullOrWhiteSpace(en) && !String.IsNullOrWhiteSpace(cn) && en.Length<=160 && cn.Length<=100 &&
                !danger.IsMatch(en) && !unsafeText.IsMatch(en) && !unsafeText.IsMatch(cn) &&
                !en.Any(c=>c>='\u3400'&&c<='\u9fff') && cn.Any(c=>c>='\u3400'&&c<='\u9fff');
        }
        static readonly Dictionary<string,string> menu=new Dictionary<string,string>(StringComparer.Ordinal){
            {"New Window","新建窗口"},{"Docs","文档"},{"Connect to WSL","连接到 WSL"},{"Reopen Locally","在本地重新打开"},
            {"Zoom In","放大"},{"Zoom Out","缩小"},{"Actual Size","实际大小"},{"Toggle Developer Tools","切换开发者工具"},
            {"File","文件"},{"Edit","编辑"},{"View","视图"},{"Window","窗口"},{"Help","帮助"},
            {"Minimize","最小化"},{"Maximize","最大化"},{"Select All","全选"},{"Find","查找"},{"Check for Updates","检查更新"},
            {"Cut","剪切"},{"Copy","复制"},{"Paste","粘贴"},{"Undo","撤销"},{"Redo","重做"},{"Close Window","关闭窗口"}
        };
        internal OverlayMap(Lexicon lex,bool english){
            var plan=lex.Plan;
            // UIA supplies the displayed name, not the language key. A localized control
            // is never matched, and multiple meanings are skipped rather than guessed.
            var current=new HashSet<string>(StringComparer.Ordinal);
            foreach(var group in lex.Simple.Where(t=>!t.FromLegacy && t.Supplement==null).GroupBy(t=>t.English,StringComparer.Ordinal)){
                current.Add(group.Key);
                if(!english)continue;
                var variants=group.Select(x=>x.Chinese).Distinct().Take(2).ToArray();
                if(variants.Length==1 && Fits(group.Key,variants[0]))labels[group.Key]=variants[0];
            }
            if(english){
                foreach(var group in lex.Legacy.GroupBy(x=>x.English,StringComparer.Ordinal)){
                    var variants=group.Select(x=>x.Chinese).Distinct().Take(2).ToArray();
                    if(!current.Contains(group.Key) && variants.Length==1 && Supplements.Eligible(group.Key) &&
                       Fits(group.Key,variants[0]))labels[group.Key]=variants[0];
                }
            }
            foreach(var pair in menu){
                if(!labels.ContainsKey(pair.Key) && Fits(pair.Key,pair.Value)){
                    labels.Add(pair.Key,pair.Value);
                    menuOnly.Add(pair.Key);
                }
            }
            foreach(var pair in plan.Saved.Concat(plan.Local)){
                if(!Fits(pair.Key,pair.Value))continue;
                menuOnly.Remove(pair.Key);
                labels[pair.Key]=pair.Value;
                if(exact.Count<64)exact.Add(pair.Key);
            }
            StaticNames=exact.OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            StrictNames=labels.Count<=100?labels.Keys.OrderBy(x=>x,StringComparer.Ordinal).ToArray():null;
        }
        internal string Lookup(string name,LabelKind kind){
            if(kind==LabelKind.Unknown || String.IsNullOrEmpty(name) || name.Length>176)return null;
            name=name.Trim();
            if(kind==LabelKind.Menu){
                int suffix=name.IndexOf('\t');
                if(suffix>0)name=name.Substring(0,suffix).TrimEnd();
                if(name.StartsWith("&",StringComparison.Ordinal))name=name.Substring(1);
            }
            if((kind==LabelKind.Text && !exact.Contains(name)) || (kind!=LabelKind.Menu && menuOnly.Contains(name)))return null;
            string target;
            return labels.TryGetValue(name,out target)?target:null;
        }
    }
}
