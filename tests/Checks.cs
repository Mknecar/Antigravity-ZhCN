using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using Yiban;

internal static class Checks
{
    static int count;
    static void Expect(bool valid,string label) {
        if (!valid) throw new Exception("FAIL " + label);
        Console.WriteLine("PASS  "+label);
        count++;
    }
    static byte[] Pack(string en, string cn, string tw) {
        var m=new MemoryStream();
        using (var z=new ZipArchive(m,ZipArchiveMode.Create,true)){
            foreach(var a in new[]{new[]{"en",en},new[]{"zh-CN",cn},new[]{"zh-TW",tw}}) {
                if(a[1]==null) continue;
                using(var io=new StreamWriter(z.CreateEntry("i18n/"+a[0]+".json").Open(),new UTF8Encoding(false)))io.Write(a[1]);
            }
        }
        return Encoding.UTF8.GetBytes("File prefix: unrelated data").Concat(m.ToArray()).Concat(new byte[129]).ToArray();
    }
    const string en="{\"001\":{\"message\":\"Settings\"},\"002\":{\"message\":\"Appearance\"},\"003\":{\"message\":\"Language\"}}";
    const string cn="{\"003\":{\"message\":\"语言\"},\"001\":{\"message\":\"设置\"},\"002\":{\"message\":\"外观\"}}";
    const string tw="{\"001\":{\"message\":\"設定\"},\"002\":{\"message\":\"外觀\"},\"003\":{\"message\":\"語言\"}}";
    static MemoryStream Shell(string text,string version="2.11.0",string name="antigravity") {
        byte[] pkg=Encoding.UTF8.GetBytes("{\"name\":\""+name+"\",\"version\":\""+version+"\",\"main\":\"dist/main.js\"}");
        string table="{\"files\":{\"package.json\":{\"size\":"+pkg.Length+",\"offset\":\"0\"},\"dist\":{\"files\":{\"preload.js\":{\"size\":"+Encoding.UTF8.GetByteCount(text)+",\"offset\":\""+pkg.Length+"\"}}}}}";
        byte[] json=Encoding.UTF8.GetBytes(table);
        int padded=(json.Length+3)&~3;
        var stream=new MemoryStream();
        using(var w=new BinaryWriter(stream,Encoding.UTF8,true)){
            w.Write(4);w.Write(padded+8);w.Write(padded+4);w.Write(json.Length);
            w.Write(json);w.Write(new byte[padded-json.Length]);w.Write(pkg);w.Write(Encoding.UTF8.GetBytes(text));
        }
        stream.Position=0;return stream;
    }
    public static int Main(string[] args) {
        try {
            Console.OutputEncoding=new UTF8Encoding(false);
            var raw=Pack(en,cn,tw);
            var bank=LocalPack.Read(new MemoryStream(raw));
            Expect(bank!=null && bank.English["001"]=="Settings" && bank.Simplified["001"]=="设置" && bank.Traditional["003"]=="語言","match embedded locales by ID, not enumeration order");
            Expect(LocalPack.Read(new MemoryStream(new byte[60]))==null,"no data never implies native language support");
            Expect(LocalPack.Read(new MemoryStream(Pack(en,null,tw)))==null,"missing simplified Chinese");
            Expect(LocalPack.Read(new MemoryStream(Pack(en,"{\"109\":{\"message\":\"错位\"}}",tw)))==null,"unrelated ids cannot align");
            Expect(LocalPack.Read(new MemoryStream(Pack(en,cn,null))).Traditional.Count==0,"optional traditional pack is not fabricated");
            Expect(LocalPack.Read(new MemoryStream(Pack(en,"not a JSON object",tw)))==null,"malformed document");
            Expect(LocalPack.Read(new MemoryStream(raw.Take(raw.Length-142).ToArray()))==null,"interrupted image");
            var crossing=raw.Concat(new byte[1024*1024-146]).ToArray();
            Expect(LocalPack.Read(new MemoryStream(crossing))!=null,"ZIP footer split on a read boundary");
            if (args.Contains("--local-app")){
                string resources=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Antigravity","resources");
                using(var input=File.OpenRead(Path.Combine(resources,"bin","language_server.exe"))) {
                    var sw=System.Diagnostics.Stopwatch.StartNew();
                    var pack=LocalPack.Read(input);
                    Expect(pack!=null && pack.English.Keys.Intersect(pack.Simplified.Keys).Count()>0,"real app English/Simplified match");
                    int triples=pack.English.Keys.Intersect(pack.Simplified.Keys).Intersect(pack.Traditional.Keys).Count();
                    Console.WriteLine("Native: en={0} cn={1} tw={2}, triples={3}, ms={4}",pack.English.Count,pack.Simplified.Count,pack.Traditional.Count,triples,sw.ElapsedMilliseconds);
                    using(var sha=System.Security.Cryptography.SHA256.Create()){
                        var joined=new StringBuilder();
                        foreach(var id in pack.English.Keys.OrderBy(x=>x,StringComparer.Ordinal)){
                            string a,b;pack.Simplified.TryGetValue(id,out a);pack.Traditional.TryGetValue(id,out b);
                            joined.Append(id).Append('\0').Append(pack.English[id]).Append('\0').Append(a).Append('\0').Append(b).Append('\n');
                        }
                        Console.WriteLine("Combined corpus fingerprint: "+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(joined.ToString()))).Replace("-","").ToLowerInvariant());
                    }
                    Expect(pack.English.Any(p=>p.Value=="Settings" && pack.Simplified.ContainsKey(p.Key)&&pack.Simplified[p.Key]=="设置"),"live Settings key pair");
                }
            }
            var lex=new Lexicon(bank);
            var ranked=lex.Search("  APPEARANCE… ",false);
            Expect(ranked.Count>0 && ranked[0].Chinese=="外观" && !ranked[0].FromLegacy,"prefer current term to V1 glossary, ignoring case and ellipsis");
            var full=lex.Menu("Settings  >  Appearance → Language",false);
            Expect(full.Count==3 && String.Join("/",full.Select(s=>s.Options.Single().Chinese))=="设置/外观/语言","menu path pasted from a guide");
            Expect(lex.Menu("设置 › 外观 › 语言",false)[2].Options.Single().English=="Language","reverse menu lookup");
            Expect(lex.Menu("Settings -> 外觀 ＞ Language",false)[1].Options.Single().Chinese=="外观","mixed script lookup across locales");
            Expect(lex.Menu("设置 » Appearance",true)[0].Options.Single().Chinese=="設定","Simplified lookup to Traditional");
            Expect(lex.Menu("设置 > 完全不存在的项",false)[1].Options.Count==0,"never fill missing path by guessing");
            Expect(lex.Menu("设置 > 界面外观",false)[1].Options.Single().Chinese=="外观","old Chinese alias maps to updated translation");
            Expect(lex.Menu("foo > > bar",false).Count==0 && lex.Menu("C:/one/two",false).Count==0 && lex.Menu("file:///home/>demo",false).Count==0,"malformed paths are not commands");
            Expect(lex.Search("設定",false).First().English=="Settings" && lex.Search("settings",true).First().Chinese=="設定","Traditional lookup both directions");
            Expect(lex.Search("app ear",false).First().Chinese=="外观","multi-part search");
            var offline=new Lexicon(null);
            Expect(offline.Search("Open Folder",false).First().FromLegacy && offline.Search("Open Folder",true).Count==0,"offline legacy fallback never presented as native");
            Expect(offline.Search("",false,2).Count==offline.ClassicCount,"dedicated legacy tab retains original entries");
            var sample=new Lexicon(LocalPack.Read(new MemoryStream(Pack(en.Replace("Language","Settings"),cn,tw))));
            Expect(sample.Menu("Settings > Appearance",false)[0].Options.Count==2 && sample.Search("Settings",false,3).Count==2,"same source phrase with two translations keeps both");
            Expect(lex.Search("T-T 不存在这句话",false).Count==0 && lex.Search(new string('a',1025),false).Count==0,"empty and overlimit results safe");
            var marked=ShellInfo.Read(Shell("header\n// === AntigravityZhcn Injected Runtime ===\n"));
            Expect(marked!=null && marked.HasV1 && marked.Version=="2.11.0","recognise old injected preload by exact marker");
            var clean=ShellInfo.Read(Shell("window.renderExample();","2.43.1"));
            Expect(clean!=null && !clean.HasV1 && clean.Version=="2.43.1","clean shell has no V1 marker");
            Expect(ShellInfo.Read(Shell("nothing","2.43.1","some-other-product"))==null,"unrelated shell classified unknown");
            var badShell=Shell("contents");
            badShell.SetLength(badShell.Length-1);
            Expect(ShellInfo.Read(badShell)==null,"truncated preload classified unknown");
            Expect(ShellInfo.Read(new MemoryStream(new byte[]{0,1}))==null,"short header never marked clean");
            Expect(Installation.NormalizeVersion("2.43.1.0")=="2.43.1" && Installation.NormalizeVersion("2.43.1.1")!="2.43.1","Windows version normalization");
            Expect(Installation.NormalizeVersion("beta")==null && Installation.NormalizeVersion("9.8")==null,"unsupported versions remain unknown");
            Expect(!Installation.Local(@"\\example.invalid\demo") && !Installation.Local("/") && !Installation.Local(null),"no network paths or implicit fallback");
            var notFound=Installation.Scan(@"Z:\DirDoesNotExist-YiBan-Tests\");
            Expect(!notFound.Available && notFound.Marker==null && notFound.Lex.ClassicCount>0,"explicit missing path cannot silently switch to real installation");
            if(args.Contains("--local-app")){
                var sw=System.Diagnostics.Stopwatch.StartNew();
                var installed=Installation.Scan(null);
                Console.WriteLine(installed.Summary());
                Expect(installed.Available && installed.Marker.HasValue && installed.Version!=null && installed.PackageVersion==installed.Version,"real installed executable, package version, marker and locale results");
                Expect(!installed.Summary().Contains(@":\") && !installed.Summary().Contains(Environment.UserName),"copyable diagnostics contain no paths or username");
                Expect(installed.Lex.Menu("Settings > Appearance > Language",false).Select(t=>t.Options.Single().Chinese).SequenceEqual(new[]{"设置","外观","语言"}),"real Settings path");
                var reverse=installed.Lex.Menu("設定 › 外觀 › 語言",false);
                Expect(reverse.Count==3 && reverse[0].Options.Any(t=>t.English=="Setup") && reverse[0].Options.Any(t=>t.English=="Settings")
                    && reverse[1].Options.Single().English=="Appearance" && reverse[2].Options.Single().English=="Language","real Traditional menu preserves Setup and Settings");
                Expect(installed.Lex.Search("New Conversation",false,3).Select(t=>t.Chinese).Distinct().Count()>=2,"real ambiguous label not silently resolved");
                Console.WriteLine("Complete scan ms "+sw.ElapsedMilliseconds);
            }
            string sampleDir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fixtures","2.11.0.0");
            Directory.CreateDirectory(sampleDir);
            string file=Path.Combine(sampleDir,"app.asar.original");
            File.WriteAllBytes(file,Shell("unmodified demo","2.11.0").ToArray());
            Expect(Backup.Check(file,"2.43.1").Contains("版本不符"),"old backup must not be suggested for a different build");
            Expect(Backup.Check(file,null).Contains("未核实"),"unknown host version not treated as compatible");
            Expect(Backup.Check(file+"-other","2.11.0").StartsWith("请选择"),"only named backup accepted");
            string manifest=Path.Combine(sampleDir,"manifest.json");
            var bytes=File.ReadAllBytes(file);string digest;
            using(var hash=System.Security.Cryptography.SHA256.Create())digest=BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","");
            string sidecar="{\"version\":\"2.11.0.0\",\"fileSize\":"+bytes.Length+",\"originalHash\":\""+digest+"\"}";
            File.WriteAllText(manifest,sidecar.Replace(digest,new string('F',64)));
            Expect(Backup.Check(file,"2.11.0").Contains("指纹不符"),"tampered digest reported");
            File.WriteAllText(manifest,sidecar);
            Expect(Backup.Check(file,"2.11.0").Contains("清单一致") && bytes.SequenceEqual(File.ReadAllBytes(file)),"backup consistency test is read-only");
            File.WriteAllBytes(file,Shell("window.__antigravity_zhcn_reapply = true").ToArray());
            Expect(Backup.Check(file,"2.11.0").Contains("含有"),"a patched backup is not pristine");
            string missing=Path.Combine(sampleDir,"no-manifest","app.asar.original");
            Directory.CreateDirectory(Path.GetDirectoryName(missing));
            File.WriteAllBytes(missing,bytes);
            Expect(Backup.Check(missing,"2.11.0").Contains("缺少"),"missing manifest not passed by version alone");
            var sentence=new Lexicon(new LocalPack(
                new Dictionary<string,string>{{"1","Opening $FILE$ in $APP$…"},{"2","Failed to create workspace: $DETAIL$"},{"3","Select $ANY$"},{"4","$X$ and $Y$"}},
                new Dictionary<string,string>{{"1","正在 $APP$ 中打开 $FILE$…"},{"2","未能创建工作区：$DETAIL$"},{"3","挑选 $OTHER$"},{"4","$X$ 和 $Y$"}},
                new Dictionary<string,string>()));
            var translated=sentence.Search("Opening notes.md in Antigravity…",false);
            Expect(translated.Count>0 && translated.First().Chinese=="正在 Antigravity 中打开 notes.md…","interpolated values retained in translated order");
            Expect(sentence.Search("未能创建工作区：demo-123",false).First().English=="Failed to create workspace: demo-123","reverse message translation");
            Expect(sentence.Search("Failed to create workspace: x$1+()[]",false).First().Chinese=="未能创建工作区：x$1+()[]","project names treated literally");
            Expect(!sentence.Search("Select demo",false).Any(i=>i.Filled),"inconsistent placeholder mapping never substituted");
            Expect(!sentence.Search("foo and bar",false).Any(i=>i.Filled),"generic split words never treated as a template");
            Expect(!sentence.Search("Opening test in demo in app…",false).Any(i=>i.Filled),"ambiguous variable boundary not guessed");
            Expect(!sentence.Search("abc",false).Any(i=>i.English.Contains("notes.md")),"queries are not appended to the glossary");
            var current=new LocalPack(
                new Dictionary<string,string>{{"1","Open Folder"},{"2","Settings"},{"3","Preview workspace"},{"4","Preview workspace"},{"5","Ctrl+Enter"},{"6","New menu action"},{"7","$NAME$ · $STATUS$"},{"8","Gemini Enterprise"}},
                new Dictionary<string,string>{{"1","Open Folder"},{"2","设置"},{"3","Preview workspace"},{"5","Ctrl+Enter"},{"7","$NAME$ · $STATUS$"},{"8","Gemini Enterprise"}},
                new Dictionary<string,string>());
            var plan=new Supplements(current,offline.Legacy,new Dictionary<string,string>());
            Expect(plan.Pending.Count==2 && plan.Pending.Contains("Preview workspace") && plan.Pending.Contains("New menu action") && plan.Local["Open Folder"]=="打开文件夹","auto-fill exact glossary before requesting only missing UI labels");
            var work=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"cache-test-"+Guid.NewGuid().ToString("N"));
            var store=new WordStore(work);
            var initial=store.Load();
            Expect(initial.Count==0&&!Directory.Exists(work),"no configuration or cache written just by opening");
            store.Save(new Dictionary<string,string>{{"Preview workspace","预览工作区"}});
            store.Save(new Dictionary<string,string>{{"New menu action","新菜单操作"}});
            var targets=store.Load();
            var reuse=new Supplements(current,offline.Legacy,targets);
            Expect(reuse.Pending.Count==0 && reuse.Saved.Count==2,"reuse accepted text across sessions");
            var changed=new LocalPack(new Dictionary<string,string>{{"001","Preview workspace"},{"6","Changed menu action"}},
                new Dictionary<string,string>{{"001","Preview workspace"}},new Dictionary<string,string>());
            var update=new Supplements(changed,offline.Legacy,targets);
            Expect(update.Saved.Count==1 && update.Pending.SequenceEqual(new[]{"Changed menu action"}),"ID changed with same text reuses translation, edited source needs review");
            changed.Simplified["001"]="已支持的预览工作区";
            Expect(new Supplements(changed,offline.Legacy,targets).Saved.Count==0,"official update supersedes saved term");
            bool refused=false;
            try{store.Save(new Dictionary<string,string>{{"Open $ITEM$","打开项目"}});}catch(InvalidDataException){refused=true;}
            Expect(refused && store.Load().Count==2,"placeholder loss rejected without replacing prior cache");
            Expect(Supplements.Valid("Open $NAME$ in 2 windows","在 2 个窗口中打开 $NAME$") && !Supplements.Valid("Open $NAME$ in 2 windows","在 3 个窗口中打开 $NAME$"),"variable and numbers must survive");
            Expect(!Supplements.Eligible("Email test@example.com") && !Supplements.Eligible(@"C:\demo\file") && !Supplements.Eligible("https://example.org") && !Supplements.Eligible("Esc") && !Supplements.Eligible("OAuth"),"contact and technical strings not billed");
            bool blocked=false;
            try{store.Save(new Dictionary<string,string>{{"Preview workspace","另一份译文"}});}catch(IOException){blocked=true;}
            Expect(blocked && store.Load()["Preview workspace"]=="预览工作区","concurrent competing update preserves first approval");
            var integrated=new Lexicon(current,targets);
            Expect(integrated.Search("Preview workspace",false).First().Chinese=="预览工作区" && integrated.Search("Preview workspace",false).First().Supplement=="已补译","cache used in default lookup");
            Expect(integrated.Menu("Settings > Preview workspace",false).Last().Options.Single().Chinese=="预览工作区","supplement works for full paths");
            Expect(integrated.Search("Preview workspace",false,1).Count==0,"saved translation is not labelled official");
            Expect(new Lexicon(changed,targets).Search("Preview workspace",false).First().Chinese=="已支持的预览工作区","fresh official translation wins in search");
            var noCn=LocalPack.Read(new MemoryStream(Pack(en,null,null)),true);
            Expect(noCn!=null && new Lexicon(noCn).Plan.Local.Count==3,"English-only pack permits default offline fallback");
            if(args.Contains("--local-app")){
                var real=Installation.Scan(null).Lex.Plan;
                Console.WriteLine("Local coverage: native-different={0}, passthrough={1}, auto={2}, reused={3}, pending={4}",real.Native,real.Preserved,real.Local.Count,real.Saved.Count,real.Pending.Count);
                Expect(real.Pending.Distinct().Count()==real.Pending.Count && !real.Pending.Any(t=>!Supplements.Eligible(t)),"local supplemental plan is unique and filtered");
                Console.WriteLine(String.Join(" | ",real.Pending.Select(t=>t.Substring(0,Math.Min(32,t.Length)))));
            }
            Expect(!Supplements.Eligible("0px") && !Supplements.Eligible("pid $PROCESS_ID$") && !Supplements.Eligible("url"),"unit, identifier and URL abbreviation excluded");
            var address=Translator.Endpoint("https://example.org/v1/");
            Expect(address!=null && address.AbsoluteUri=="https://example.org/v1/chat/completions","resolve explicit API base without hiding the final destination");
            TransportChecks.Run(Expect);
            var seedCheck=new Supplements(new LocalPack(new Dictionary<string,string>{{"1","Code search is only available for local workspaces."}},
                new Dictionary<string,string>(),new Dictionary<string,string>()),offline.Legacy,null);
            Expect(seedCheck.Local.Count==1 && seedCheck.Pending.Count==0,"shipped supplemental translation bypasses network");
            var sameLabel=new LocalPack(new Dictionary<string,string>{{"111","Default Plugins"},{"222","Default Plugins"},{"333","Restore window state"}},
                new Dictionary<string,string>{{"111","默认插件"},{"222","Default Plugins"}},new Dictionary<string,string>());
            var duplicatePlan=new Supplements(sameLabel,offline.Legacy,new Dictionary<string,string>());
            Expect(duplicatePlan.Local.ContainsKey("Default Plugins") && duplicatePlan.Local["Default Plugins"]=="默认插件","one officially translated label must not mask untranslated sibling keys");
            WindowChecks.Run(Expect,args.Contains("--local-app"));
            Expect(!ClientIdentity.Valid(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Check.exe")),"unrelated or unsigned process rejected");
            if(args.Contains("--local-app")){
                var verifiedDesktop=Installation.Scan(null);
                Expect(ClientIdentity.Valid(Path.Combine(verifiedDesktop.DirectoryName,"Antigravity.exe")),"Google desktop publisher verified offline from signed executable");
            }
            Console.WriteLine("Verified "+count+" checks.");return 0;
        }catch(Exception ex){ Console.Error.WriteLine(ex.GetType().Name+": "+ex.Message);return 1; }
    }
}
