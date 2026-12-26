using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using Yiban;

internal static class WindowChecks {
    public static void Run(Action<bool,string> expect,bool local) {
        var pack=new LocalPack(
            new Dictionary<string,string>{{"1","Default Plugins"},{"2","Default Plugins"},{"3","Settings"},{"4","New daily plan"},{"5","Delete project"},{"6","Open $NAME$"},{"7","Approve"},{"8","New daily plan"},{"9","Preview workspace"}},
            new Dictionary<string,string>{{"1","默认插件"},{"2","Default Plugins"},{"3","设置"},{"5","删除项目"},{"6","打开 $NAME$"},{"7","批准"},{"9","预览工作区"}},new Dictionary<string,string>());
        var saved=new Dictionary<string,string>{{"New daily plan","新建每日计划"},{"Preview workspace","旧译"},{"Default Plugins","常用插件"}};
        var lex=new Lexicon(pack,saved);
        var map=new OverlayMap(lex,false);
        expect(map.Lookup("Default Plugins",LabelKind.Button)=="常用插件","reviewed missing sibling shown on the English control");
        expect(map.Lookup("默认插件",LabelKind.Button)==null,"never cover an existing Chinese control");
        expect(map.Lookup(" New daily plan ",LabelKind.Tab)=="新建每日计划","supplement applies to matching visible title");
        expect(map.Lookup("New daily plan for work",LabelKind.Tab)==null,"no fuzzy rewriting after an update");
        expect(map.Lookup("New daily plan",LabelKind.Text)=="新建每日计划","known short untranslated static label allowed");
        expect(map.Lookup("Settings",LabelKind.Button)==null,"unmodified localised UI mode only fills gaps");
        expect(map.Lookup("New Window",LabelKind.Menu)=="新建窗口","extra desktop menus can be translated without touching app files");
        expect(map.Lookup("New Window",LabelKind.Text)==null,"extra desktop labels never match arbitrary body text");
        var all=new OverlayMap(lex,true);
        expect(all.Lookup("Settings",LabelKind.Button)=="设置" && all.Lookup("Preview workspace",LabelKind.Menu)=="预览工作区","current Chinese takes over when an official translation arrives");
        expect(all.Lookup("Open $NAME$",LabelKind.Button)==null && all.Lookup("Open Example",LabelKind.Button)==null,"variables and dynamic content not scraped");
        expect(all.Lookup("Approve",LabelKind.Button)==null && all.Lookup("Delete project",LabelKind.Button)==null,"preserve safety-critical confirmation labels");
        expect(all.Lookup("Settings",LabelKind.Unknown)==null && all.Lookup("Settings",LabelKind.Text)==null,"body text and unknown controls excluded");
        var area=new Rectangle(-900,10,880,600);
        var item=new Anchor(LabelKind.Button,"Default Plugins",new Rectangle(-700,35,180,36));
        var candidates=new[]{item,item,new Anchor(LabelKind.Button,"Settings",new Rectangle(-690,36,115,30)),
            new Anchor(LabelKind.Tab,"New daily plan",new Rectangle(-550,250,180,32)),
            new Anchor(LabelKind.Button,"Default Plugins",new Rectangle(-1200,15,160,30)),
            new Anchor(LabelKind.Button,"Default Plugins",new Rectangle(-80,45,120,40)),
            new Anchor(LabelKind.Unknown,"Settings",new Rectangle(-420,130,250,33))};
        var state=Painter.Layout(map,candidates,area,1.0f);
        expect(state.Count==2 && state.All(i=>area.Contains(i.Bounds)) && !state[0].Bounds.IntersectsWith(state[1].Bounds),"secondary monitor, overlapping controls, clipping and duplicate nodes");
        expect(Painter.Layout(map,new[]{new Anchor(LabelKind.Button,"Default Plugins",new Rectangle(5,5,9,10))},new Rectangle(0,0,700,800),1).Count==0,"no illegible narrow tags");
        foreach(float scale in new[]{1f,1.25f,1.5f,2f,3f}){
            var box=new Rectangle(0,0,(int)(240*scale),(int)(44*scale));
            var row=Painter.Layout(map,new[]{new Anchor(LabelKind.Button,"Default Plugins",box)},box,scale);
            expect(row.Count==1 && row[0].Text=="常用插件" && box.Contains(row[0].Bounds),"label fits DPI x"+scale);
            foreach(bool dark in new[]{false,true}){
                using(var bmp=Painter.Frame(row,box,dark)){
                    int color=0;
                    for(int y=0;y<bmp.Height;y+=2)for(int x=0;x<bmp.Width;x+=2)
                        if(bmp.GetPixel(x,y).A!=0)color++;
                    expect(bmp.GetPixel(0,0).A==0 && color>90,"real transparent drawing, "+(dark?"dark":"light")+" x"+scale);
                }
            }
        }
        var menuBox=new Rectangle(20,40,250,30);
        var menu=Painter.Layout(map,new[]{new Anchor(LabelKind.Menu,"New Window\tCtrl+N",menuBox)},menuBox,1);
        expect(menu.Count==1 && menu[0].Bounds.Right<=menuBox.Right-60 && menu[0].Bounds.Left>=menuBox.Left+25,"menu caption reserves shortcut and checkmark space");
        expect(map.StrictNames!=null && map.StrictNames.Contains("Default Plugins") && !map.StrictNames.Contains("Delete project"),"default names are filtered before any property cache");
        var updated=new DateTime(2026,12,22,10,0,0,DateTimeKind.Utc);
        expect(!SessionAge.Usable(updated.AddMinutes(-15),updated) && SessionAge.Usable(updated.AddMinutes(1),updated),"old process cannot receive a newer catalog after an in-place update");
        var active=new WindowStamp(new IntPtr(1),42,area,144);
        var moved=new WindowStamp(new IntPtr(1),42,new Rectangle(0,0,890,480),144);
        var other=new WindowStamp(new IntPtr(2),42,area,144);
        var reused=new WindowStamp(new IntPtr(1),43,area,144);
        var dpiChanged=new WindowStamp(new IntPtr(1),42,area,192);
        var frames=new FrameGuard();
        long first=frames.Next();
        expect(frames.Commit(first,active,active,100,492) && frames.Fresh(active,510),"stable target accepted");
        expect(!frames.Fresh(moved,511) && !frames.Fresh(other,511) && !frames.Fresh(reused,511) && !frames.Fresh(dpiChanged,511),"hide on movement, focus, process or monitor change");
        expect(!frames.Fresh(active,6000) && !frames.Commit(first,active,active,200,5000),"hung provider cannot leave a stale drawing");
        frames.Drop();
        expect(!frames.Fresh(active,540) && !frames.Commit(first,active,active,500,570),"late callback after stop discarded");
        if(local) {
            var desktop=Installation.Scan(null);
            var real=new OverlayMap(desktop.Lex,false);
            var more=new OverlayMap(desktop.Lex,true);
            expect(real.Lookup("Default Plugins",LabelKind.Text)=="默认插件" && real.Lookup("Loading PDF viewer",LabelKind.Text)=="正在加载 PDF 查看器","installed vocabulary maps to on-window static labels");
            expect(more.Lookup("Settings",LabelKind.Button)!=null && more.Count>real.Count,"optional English UI uses unambiguous current language pairs");
            Console.WriteLine("Offline label map: automatic={0}, optional={1}, supplement-visible={2}",real.Count,more.Count,real.StaticNames.Length);
            Console.WriteLine("Automatic labels: "+String.Join(" | ",real.StaticNames));
        }
    }
}
