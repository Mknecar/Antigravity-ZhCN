using System;
using System.IO;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace Yiban
{
    internal sealed partial class View
    {
        readonly Stopwatch elapsed=Stopwatch.StartNew();
        readonly FrameGuard frameGuard=new FrameGuard();
        readonly DispatcherTimer clock=new DispatcherTimer(DispatcherPriority.Normal);
        readonly Glass glass=new Glass();
        ControlReader reader;
        OverlayMap map;
        WindowStamp visible;
        CancellationTokenSource lifetime;
        bool desired,starting,reading,recheck;
        int revision;
        long nextPoll,versionAt,startedAt;
        IntPtr sampled;
        bool delayed;
        string fingerprint,activeDirectory;
        bool Broad {get{return Part<CheckBox>("ExtendEnglish").IsChecked==true;}}
        bool Dark {get{return Part<CheckBox>("LayerDark").IsChecked==true;}}
        bool Supported {get{return session!=null && !session.NeedsReview && session.Version!=null &&
            session.PackageVersion==session.Version && !String.IsNullOrEmpty(session.DirectoryName);}}
        void InitPanel(){
            clock.Interval=TimeSpan.FromMilliseconds(55);
            clock.Tick+=delegate{LayerTick();};
            Button("PanelGuide").Click+=delegate{Radio("GuideNav").IsChecked=true;};
            Button("PanelCheck").Click+=delegate{Radio("CheckNav").IsChecked=true;};
            Button("PanelTerms").Click+=delegate{Radio("TransNav").IsChecked=true;};
            Button("ToggleLayer").Click+=async delegate{
                if(desired){
                    desired=false;StopDrawing();
                    PanelReady("窗口汉化已停止","中文标签已撤下。随时可以重新开启。");
                }else if(Supported && !busy){
                    desired=true;await LaunchLayer();
                }
            };
            Part<CheckBox>("ExtendEnglish").Click+=delegate{PanelRefresh();};
            Part<CheckBox>("LayerDark").Click+=delegate{ClearFrame();nextPoll=0;};
            Window.Closed+=delegate{desired=false;StopDrawing();glass.Dispose();};
        }
        void PanelReady(string title,string message){
            Set("LayerStatus",title);Set("LayerMessage",message);
            Button("ToggleLayer").Content=desired?"停止窗口汉化":"开启窗口汉化";
            Button("ToggleLayer").IsEnabled=!busy && (Supported || desired);
        }
        void PanelBusy(bool active){
            foreach(var key in new[]{"PanelTerms","PanelGuide","PanelCheck","ToggleLayer"})Button(key).IsEnabled=!active;
            Part<CheckBox>("ExtendEnglish").IsEnabled=!active;
            Part<CheckBox>("LayerDark").IsEnabled=!active;
            if(active){
                StopDrawing();
                PanelReady("正在对照本机语言资源…","正在识别桌面版和本机补译。");
            }
        }
        async void PanelRefresh(){
            if(session==null || busy || closed)return;
            StopDrawing();
            if(activeDirectory!=null && !String.Equals(activeDirectory,session.DirectoryName,StringComparison.OrdinalIgnoreCase))desired=false;
            var plan=session.Lex.Plan;
            map=new OverlayMap(session.Lex,Broad);
            Set("LayerStats","自动补齐 "+plan.Local.Count+" 条　·　已采纳 "+plan.Saved.Count+" 条　·　待补译 "+plan.Pending.Count+" 条");
            Set("LayerRecent","可匹配 "+map.Count.ToString("N0")+" 种控件名称，实际命中取决于当前页面。");
            if(!Supported){
                desired=false;
                PanelReady("请先核对官方桌面版",session.Advice);
                return;
            }
            if(desired){await LaunchLayer();return;}
            PanelReady("已识别 Antigravity "+session.Version,"开启后切回 Antigravity。匹配的英文控件会在原位置显示中文，保持本工具运行即可。");
        }
        void ClearFrame(){
            frameGuard.Drop();visible=null;glass.Hide();
        }
        void StopDrawing(){
            revision++;clock.Stop();ClearFrame();
            if(lifetime!=null){lifetime.Cancel();lifetime.Dispose();lifetime=null;}
            reader=null;starting=false;recheck=false;
            // Never clear 'reading' here. The outstanding provider call owns its slot
            // until it returns, even across rapid stop/start or language changes.
        }
        async Task LaunchLayer(){
            if(starting || !Supported || closed)return;
            starting=true;int gen=++revision;
            string folder=session.DirectoryName;
            string exe=Path.Combine(folder,"Antigravity.exe");
            var selected=map;
            PanelReady("正在核对官方程序…","只核对本机安装路径和 Google 签名。");
            try{
                string stamp=ClientIdentity.Edition(folder);
                var candidate=await Task.Run(()=>stamp!=null && ClientIdentity.Valid(exe)?new ControlReader(exe,selected):null);
                if(closed||gen!=revision||!desired)return;
                if(candidate==null || stamp!=session.SourceStamp || stamp!=ClientIdentity.Edition(folder)){
                    desired=false;PanelReady("暂未开启","无法核对官方签名，或客户端刚刚发生了更新。请先重新检查版本。");return;
                }
                lifetime=new CancellationTokenSource();
                activeDirectory=folder;fingerprint=stamp;
                reader=candidate;
                versionAt=elapsed.ElapsedMilliseconds+3000;nextPoll=0;
                PanelReady("窗口汉化已开启","切回 Antigravity 即可。切走时自动隐藏，最小化本工具后仍会工作。");
                clock.Start();
            }catch(Exception){
                if(!closed&&gen==revision){
                    desired=false;StopDrawing();PanelReady("暂未开启","请核对当前安装和 Windows 辅助功能是否可用。");
                }
            }finally{if(gen==revision)starting=false;}
        }
        sealed class Result {
            internal WindowStamp Target;
            internal List<Tag> Tags;
        }
        async void LayerTick(){
            if(closed || !desired || reader==null || lifetime==null)return;
            var now=elapsed.ElapsedMilliseconds;
            try{
                if(reading && now-startedAt>3500 && !delayed){
                    delayed=true;ClearFrame();
                    Set("LayerRecent","窗口没有及时响应，已暂停显示。等待它恢复后继续，不会重复发起读取。");
                }
                if((reading && sampled!=IntPtr.Zero && sampled!=ControlReader.Foreground()) ||
                   (visible!=null && (!frameGuard.Fresh(visible,now)||!ControlReader.StillHere(visible)))){
                    ClearFrame();sampled=IntPtr.Zero;
                }
                if(now>=versionAt){
                    versionAt=now+3000;
                    if(fingerprint!=ClientIdentity.Edition(activeDirectory)){
                        recheck=true;ClearFrame();
                        PanelReady("检测到客户端更新","本轮显示已暂停。结束当前补译操作后将重新比对。");
                    }
                }
                if(recheck){
                    if(!busy && !committing && phase==Stage.Queue && runningRequest==null)await Scan(requested);
                    return;
                }
            }catch(Exception){ClearFrame();return;}
            if(reading||now<nextPoll)return;
            reading=true;delayed=false;startedAt=now;sampled=ControlReader.Foreground();
            int gen=revision;
            var token=lifetime.Token;var from=reader;var dictionary=map;
            var serial=frameGuard.Next();
            try{
                var result=await Task.Run(()=>{
                    if(token.IsCancellationRequested)return null;
                    var dest=from.Target();
                    if(dest==null)return null;
                    var data=from.Read(dest,token);
                    if(token.IsCancellationRequested)return null;
                    return new Result{Target=dest,Tags=Painter.Layout(dictionary,data,dest.Area,dest.Dpi/96f)};
                });
                if(closed || gen!=revision || token.IsCancellationRequested || recheck)return;
                long current=elapsed.ElapsedMilliseconds;
                nextPoll=current+(result==null?420:285);
                if(result==null){if(visible!=null)ClearFrame();return;}
                if(sampled!=result.Target.Handle || !frameGuard.Commit(serial,result.Target,ControlReader.Observe(result.Target.Handle),now,current)){
                    ClearFrame();
                    if(current-now>FrameGuard.Deadline)Set("LayerRecent","上次读取超时，已撤下旧标签。");
                    return;
                }
                if(ClientIdentity.Edition(activeDirectory)!=fingerprint){
                    ClearFrame();recheck=true;return;
                }
                visible=result.Target;
                glass.Display(result.Target,result.Tags,Dark);
                Set("LayerRecent",result.Tags.Count==0?"上次窗口检查没有匹配项。已是中文或控件没有提供可识别名称时会跳过。":
                    "上次窗口检查匹配 "+result.Tags.Count+" 处。切回 Antigravity 查看。");
            }catch(Exception){
                if(!closed && gen==revision){
                    ClearFrame();nextPoll=elapsed.ElapsedMilliseconds+1400;
                    Set("LayerRecent","暂时无法定位控件，已撤下标签。稍后自动重试。");
                }
            }finally{reading=false;sampled=IntPtr.Zero;}
        }
    }
}
