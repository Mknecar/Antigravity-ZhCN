using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Yiban
{
    // Match a complete menu message with named placeholders. Client strings are always literals.
    internal sealed class Phrase
    {
        private static readonly Regex Slot=new Regex(@"\$[A-Za-z][A-Za-z0-9_]{0,79}\$",RegexOptions.CultureInvariant);
        readonly string[] fixedText, slots;
        readonly string target;
        readonly bool forward;
        readonly bool alternatives;
        string note;
        Phrase(string[] parts,string[] keys,string other,bool english,bool many){
            fixedText=parts;slots=keys;target=other;forward=english;alternatives=many;
        }
        public static Phrase Build(Translation entry, bool english) {
            string source=english?entry.English:entry.Chinese;
            string dest=english?entry.Chinese:entry.English;
            if(entry.FromLegacy || !source.Contains("$") || !dest.Contains("$"))return null;
            var names=Slot.Matches(source).Cast<Match>().Select(t=>t.Value).ToArray();
            if(names.Length==0 || names.Length>6)return null;
            var other=Slot.Matches(dest).Cast<Match>().Select(t=>t.Value).ToArray();
            if(!names.OrderBy(t=>t,StringComparer.Ordinal).SequenceEqual(other.OrderBy(t=>t,StringComparer.Ordinal)))return null;
            var parts=Slot.Split(source);
            if(parts.Skip(1).Take(names.Length-1).Any(s=>String.IsNullOrWhiteSpace(s)))return null;
            if(parts.Sum(s=>s.Count(Char.IsLetter))<(english?7:4))return null;
            return new Phrase(parts,names,dest,english,entry.IsVariant){note=entry.Supplement};
        }
        public Translation Match(string input){
            var comparison=StringComparison.OrdinalIgnoreCase;
            string end=fixedText[fixedText.Length-1];
            if(!input.StartsWith(fixedText[0],comparison)||!input.EndsWith(end,comparison))return null;
            int from=fixedText[0].Length;
            int last=input.Length-end.Length;
            if(last<=from)return null;
            var captured=new Dictionary<string,string>(StringComparer.Ordinal);
            for(int i=0;i<slots.Length;i++){
                string splitter=fixedText[i+1];
                if(last<=from)return null;
                int until=last;
                if(i+1<slots.Length) {
                    until=input.IndexOf(splitter,from,last-from,comparison);
                    if(until<from)return null;
                    int next=until+splitter.Length;
                    if(next>last || input.IndexOf(splitter,next,last-next,comparison)>=0)return null;
                }
                if(until<=from)return null;
                string value=input.Substring(from,until-from);
                string previous;
                if(String.IsNullOrWhiteSpace(value)||Slot.IsMatch(value)||
                   (captured.TryGetValue(slots[i],out previous) && value!=previous))return null;
                captured[slots[i]]=value;
                from=until+splitter.Length;
            }
            string translated=Slot.Replace(target,m=>captured[m.Value]);
            if(translated.Length>8192)return null;
            return new Translation(forward?input:translated,forward?translated:input,false){Filled=true,IsVariant=alternatives,Supplement=note};
        }
    }
}
