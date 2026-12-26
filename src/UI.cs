using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Yiban
{
    internal sealed partial class View
    {
        internal readonly Window Window;
        private readonly TextBox query;
        private readonly ListBox results;
        private readonly DispatcherTimer typing, toast;
        private readonly Action<string> copyAction;
        private readonly List<Step> steps=new List<Step>();
        private readonly List<Translation> choices=new List<Translation>();
        private Installation session;
        private string requested;
        private bool busy, rendering, closed;
        private bool Traditional {get{return Radio("Traditional").IsChecked==true;}}
        private int Filter {get{return Radio("Classic").IsChecked==true?2:Radio("Official").IsChecked==true?1:Radio("Variants").IsChecked==true?3:0;}}
        private string NormalHint;
        internal const string Sample="Settings > Appearance > Language";
        internal const string Disclaimer="检查范围限于安装资源和已知标记。语言菜单是否可用，请以客户端实际界面为准。";

        internal T Part<T>(string name) where T:FrameworkElement{
            var el=Window.FindName(name) as T;
            if(el==null)throw new InvalidOperationException("Missing control "+name);
            return el;
        }
        private Button Button(string id){return Part<Button>(id);}
        private RadioButton Radio(string id){return Part<RadioButton>(id);}
        private void Set(string id,string label){Part<TextBlock>(id).Text=label;}
        private void Show(string id,bool on){Part<FrameworkElement>(id).Visibility=on?Visibility.Visible:Visibility.Collapsed;}
        private static Brush Color(string hex){
            var brush=(SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            brush.Freeze();return brush;
        }
        internal View(Action<string> copy){
            copyAction=copy;
            using(var source=Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml"))
                Window=(Window)XamlReader.Load(source);
            query=Part<TextBox>("Query");
            results=Part<ListBox>("Results");
            typing=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(98)};
            typing.Tick+=delegate{Render();};
            toast=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2.3)};
            toast.Tick+=delegate{ResetHint();};
            foreach(var item in new[]{"PanelNav","DictNav","GuideNav","CheckNav","TransNav"})Radio(item).Checked+=delegate{SwitchPage();};
            foreach(var item in new[]{"All","Classic","Official","Variants","Traditional","Simplified"})
                Radio(item).Checked+=delegate{if(!rendering)Render();};
            Button("ExamplePath").Click+=delegate{Lookup(Sample);};
            Button("ShowPath").Click+=delegate{Lookup(Sample);};
            Button("GuideCheck").Click+=delegate{Radio("CheckNav").IsChecked=true;};
            Button("Refresh").Click+=async delegate{await Scan(requested);};
            Button("AutoFind").Click+=async delegate{await Scan(null);};
            Button("Choose").Click+=async delegate{await ChooseClient();};
            Button("InspectBackup").Click+=async delegate{await Inspect();};
            Button("Clear").Click+=delegate{Lookup("");};
            Button("ResetFilter").Click+=delegate{ChangeFilter();};
            Button("CopyPath").Click+=delegate{Copy(Sample,"CopyPath");};
            Button("CopyStatus").Click+=delegate{if(session!=null)Copy(session.Summary(),"CheckHint");};
            Button("CopyEn").Click+=delegate{CopySelection(true);};
            Button("CopyZh").Click+=delegate{CopySelection(false);};
            query.TextChanged+=delegate{
                Show("Watermark",query.Text.Length==0);
                Show("Hotkey",query.Text.Length==0);Show("Clear",query.Text.Length!=0);
                CanCopy(false);typing.Stop();typing.Start();
            };
            results.SelectionChanged+=delegate{if(steps.Count==0)CanCopy(results.SelectedItem!=null);};
            Window.PreviewKeyDown+=Key;
            Window.SizeChanged+=delegate{Layout(Window.ActualWidth);};
            Window.Closed+=delegate{closed=true;typing.Stop();toast.Stop();};
            Window.SourceInitialized+=delegate{
                var area=SystemParameters.WorkArea;
                Window.MinHeight=Math.Min(Window.MinHeight,Math.Max(460,area.Height-12));
                if(Window.Width>area.Width)Window.Width=Math.Max(Window.MinWidth,area.Width-12);
                if(Window.Height>area.Height)Window.Height=Math.Max(Window.MinHeight,area.Height-12);
            };
            InitTranslation();
            InitPanel();
            CanCopy(false);
            Busy(true);
        }

        private void Layout(double width) {
            bool small=width<938;
            Part<Grid>("MainPanel").Margin=small?new Thickness(19,20,19,16):new Thickness(34,27,34,21);
            ((ColumnDefinition)Window.FindName("RailWidth")).Width=new GridLength(small?178:203);
        }
        private void Busy(bool active) {
            busy=active;
            foreach(string id in new[]{"Refresh","AutoFind","Choose","InspectBackup","CopyStatus","ShowPath","ExamplePath","GuideCheck"})
                Button(id).IsEnabled=!active;
            Part<Grid>("LookupPage").IsEnabled=!active;
            Part<Grid>("TransPage").IsEnabled=!active;
            if(active){
                Set("SideStatus","正在检查…");Set("CheckTitle","正在检查…");Set("CheckMessage","读取客户端的语言资源和版本信息。");
                Set("BackupResult","");Set("Hint","正在建立本机索引…");
            }
            PanelBusy(active);
        }
        int scanGeneration;
        internal async Task Scan(string directory){
            if(phase!=Stage.Queue || runningRequest!=null || closed)return;
            int ticket=++scanGeneration;
            Busy(true);
            try{
                var next=await Task.Run(()=>Installation.Scan(directory,UserStore));
                if(closed || ticket!=scanGeneration)return;
                requested=directory;
                Apply(next);
            }catch(Exception){
                if(closed || ticket!=scanGeneration)return;
                desired=false;StopDrawing();Busy(false);
                Button("CopyStatus").IsEnabled=session!=null;
                Button("InspectBackup").IsEnabled=session!=null;
                Part<Grid>("TransPage").IsEnabled=false;
                Button("PanelTerms").IsEnabled=false;
                Set("CheckTitle","检查中断");Set("CheckMessage","请确认官方更新已完成，然后重新检查。");
                Set("SideStatus","请重新检查");
                PanelReady("窗口汉化已暂停","没有读到一套完整的资源，请点「检查或选择客户端」重试。");
                Button("ToggleLayer").IsEnabled=false;
            }
        }
        internal void Apply(Installation found){
            session=found;
            Busy(false);
            var bank=found.Lex;
            bool warn=found.NeedsReview;
            string version=found.Version??found.PackageVersion;
            Part<System.Windows.Shapes.Ellipse>("StatusDot").Fill=Color(warn?"#B7751B":"#16846D");
            Set("SideStatus",found.Caption);
            Set("SideVersion",version==null?"Antigravity Desktop":"Antigravity "+version);
            Set("SideWords",found.Available?bank.NativeCount.ToString("N0")+" 条英简对应":bank.ClassicCount.ToString("N0")+" 条旧译");
            Set("GuideTop","请在 Antigravity 桌面版内打开设置。以下是官方语言选项的路径。");
            string guide="Google 从 2.43.0 开始分批推出多语言。2.43.1 修复了部分已登录用户看不到语言选项的问题。";
            if(!found.Available)guide+=" 这次没有读到本机中英词表。请先核对是否选择了桌面版，以及客户端是否已更新。";
            else guide+=" 本机带有中文资源，但这不能确定你的账号已出现该菜单。可以在设置中搜索 Language，或等下一次官方更新。";
            Set("GuideAdvice",guide);
            Set("CheckTitle",found.Caption);Set("CheckMessage",found.Advice);
            Part<Border>("CheckBanner").Background=Color(warn?"#FFF4DF":"#E9F7F0");
            Part<TextBlock>("CheckTitle").Foreground=Color(warn?"#84520D":"#116456");
            Part<TextBlock>("CheckMessage").Foreground=Color(warn?"#704819":"#325B5A");
            Set("CheckExe",version==null?"未核实":"Antigravity "+(found.Version??"版本未知")+(found.Running?"   ·   运行中":""));
            Set("CheckAsar",found.PackageVersion??"未能核实版本");
            Set("CheckPack",found.Available?"简体 "+bank.NativeCount.ToString("N0")+" 条　  繁體 "+bank.TraditionalCount.ToString("N0")+" 条":"未读取到匹配的中英资源");
            Set("CheckGloss",bank.ClassicCount.ToString("N0")+" 条可用  ·  来自 1.0");
            Set("CheckMarker",found.MarkerText);
            Set("CheckSwap",String.IsNullOrEmpty(found.DirectoryName)?"未核实":found.SwapBackup?"发现 app.asar.swap_bak":"未发现");
            Set("CheckHint",Disclaimer);
            rendering=true;
            Radio("Official").IsEnabled=found.Available;
            Radio("Variants").IsEnabled=found.Available;
            Radio("Traditional").IsEnabled=bank.TraditionalCount!=0;
            if(bank.TraditionalCount==0)Radio("Simplified").IsChecked=true;
            if(!found.Available && Filter!=2)Radio("All").IsChecked=true;
            rendering=false;
            RefreshQueue();
            Render();
            PanelRefresh();
        }

        private async Task ChooseClient(){
            var picker=new OpenFileDialog{Title="选择 Antigravity 桌面程序（不会执行）",Filter="Antigravity 桌面版|Antigravity.exe",
                CheckFileExists=true,AddExtension=false,Multiselect=false,DereferenceLinks=false};
            if(picker.ShowDialog(Window)!=true)return;
            if(!Installation.Local(picker.FileName)||!String.Equals("Antigravity.exe",Path.GetFileName(picker.FileName),StringComparison.OrdinalIgnoreCase)){
                Set("CheckHint","请选择本机安装目录内的 Antigravity.exe，已保留上次结果。");return;
            }
            await Scan(Path.GetDirectoryName(picker.FileName));
        }
        private async Task Inspect(){
            var picker=new OpenFileDialog{Title="检查 1.0 备份和同目录清单（只读）",Filter="旧版备份|app.asar.original",
                CheckFileExists=true,AddExtension=false,Multiselect=false,DereferenceLinks=false};
            if(picker.ShowDialog(Window)!=true || session==null)return;
            var file=picker.FileName;
            var current=session.ChangedDuringScan||session.PackageMismatch?null:session.Version;
            Button("InspectBackup").IsEnabled=false;
            Set("BackupResult","核对文件版本与校验清单…");
            var started=session;
            string report=await Task.Run(()=>Backup.Check(file,current));
            if(closed || started!=session)return;
            Button("InspectBackup").IsEnabled=true;
            Set("BackupResult",report);
            Part<TextBlock>("BackupResult").BringIntoView();
        }
        private void SwitchPage(){
            bool panel=Radio("PanelNav").IsChecked==true;
            bool dict=Radio("DictNav").IsChecked==true;
            bool guide=Radio("GuideNav").IsChecked==true;
            bool check=Radio("CheckNav").IsChecked==true;
            bool translation=Radio("TransNav").IsChecked==true;
            if(!translation && phase==Stage.Configure)Secret.Clear();
            Show("PanelPage",panel);
            Show("LookupPage",dict);
            Show("GuidePage",guide);
            Show("CheckPage",check);
            Show("TransPage",translation);
            if(dict)query.Focus();
            else if(panel)Part<ScrollViewer>("PanelPage").ScrollToTop();
            else if(check)Part<ScrollViewer>("CheckPage").ScrollToTop();
            else if(guide)Part<ScrollViewer>("GuidePage").ScrollToTop();
        }
        internal void Lookup(string value){
            Radio("DictNav").IsChecked=true;
            rendering=true;
            Radio("All").IsChecked=true;
            query.Text=value;query.CaretIndex=query.Text.Length;
            rendering=false;Render();query.Focus();
        }
        private void Key(object sender,KeyEventArgs e){
            var mods=Keyboard.Modifiers;
            if((mods==ModifierKeys.Control && e.Key==System.Windows.Input.Key.K) ||
               (mods==ModifierKeys.Control && e.Key==System.Windows.Input.Key.F)){
                Radio("DictNav").IsChecked=true;query.Focus();query.SelectAll();e.Handled=true;
            }else if(e.Key==System.Windows.Input.Key.F5 && !busy && phase==Stage.Queue){
                Button("Refresh").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));e.Handled=true;
            }else if(Radio("DictNav").IsChecked==true && !busy){
                if(e.Key==System.Windows.Input.Key.Escape && query.IsKeyboardFocused){Lookup("");e.Handled=true;}
                if((e.Key==System.Windows.Input.Key.Down || e.Key==System.Windows.Input.Key.Enter) && query.IsKeyboardFocused){
                    if(typing.IsEnabled)Render();
                    if(steps.Count==0 && results.Items.Count>0){
                        results.Focus();results.SelectedIndex=0;results.ScrollIntoView(results.SelectedItem);
                        var element=results.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem;
                        if(element!=null)element.Focus();
                        e.Handled=true;
                    }
                }else if(results.IsKeyboardFocusWithin && e.Key==System.Windows.Input.Key.C && mods==ModifierKeys.Control){
                    CopySelection(false);e.Handled=true;
                }
            }
        }
        private void CanCopy(bool yes){
            Button("CopyEn").IsEnabled=yes;Button("CopyZh").IsEnabled=yes;
        }
        internal void Render(){
            typing.Stop();
            if(session==null || rendering || busy)return;
            rendering=true;
            try{
                bool traditional=Traditional;
                Radio("Classic").IsEnabled=!traditional;
                if(traditional && Filter==2)Radio("All").IsChecked=true;
                string q=query.Text.Trim();
                bool home=q.Length==0 && Filter==0;
                steps.Clear();choices.Clear();
                Part<StackPanel>("MenuSteps").Children.Clear();
                steps.AddRange(session.Lex.Menu(q,traditional));
                bool path=steps.Count>0;
                Show("Example",home && session.Available);Show("MenuPanel",path);Show("WordPanel",!path);
                Set("ChineseLabel",traditional?"繁體中文":"简体中文");
                Button("CopyEn").Content=path?"复制英文路径":"复制英文";
                Button("CopyZh").Content=path?"复制中文路径":"复制中文";
                if(path){RenderPath();return;}
                var list=session.Lex.Search(q,traditional,Filter);
                int shown=Math.Min(list.Count,300);
                Set("ResultCount",home?"常用词条":list.Count.ToString("N0")+" 条结果");
                Show("Empty",list.Count==0);
                Set("EmptyTip",Filter!=0?"试着切到「全部」，或缩短搜索词。":"试试更短的按钮名称，或输入一两个关键词。");
                Button("ResetFilter").Content=Filter!=0?"查看全部来源":"清空查询";
                results.ItemsSource=list.Take(shown).ToList();
                if(shown>0){results.SelectedIndex=0;results.ScrollIntoView(results.SelectedItem);}
                CanCopy(shown>0);
                NormalHint=list.Any(x=>x.Filled)?"按提示语模板匹配，变量原样保留":list.Count>shown?"显示前 300 条，输入更多文字可缩小范围":Filter==2||!session.Available?"1.0 社区旧译，仅供参考":Filter==3?"同一英文有不同译法，请结合所在页面选择":"↑ ↓ 选择词条   ·   Ctrl + K 搜索";
                ResetHint();
            }finally{rendering=false;}
        }
        internal void ChangeFilter(){
            if(Filter!=0)Radio("All").IsChecked=true;else Lookup("");
        }
        private void ResetHint(){
            toast.Stop();Set("Hint",NormalHint??"");Set("CheckHint",Disclaimer);Button("CopyPath").Content="复制英文路径";
        }
        private void Copy(string value,string notice){
            if(String.IsNullOrWhiteSpace(value))return;
            bool ok=true;
            try{copyAction(value);}catch(Exception){ok=false;}
            ResetHint();
            string label=ok?"已复制":"剪贴板暂不可用，请重试";
            if(notice=="CopyPath")Button("CopyPath").Content=label;else Set(notice,label+(ok && notice=="CheckHint"?"，不含个人路径和搜索记录。":""));
            toast.Start();
        }
        internal void CopySelection(bool english){
            if(!Button("CopyZh").IsEnabled || typing.IsEnabled || busy)return;
            if(steps.Count>0){
                if(choices.Any(x=>x==null))return;
                Copy(String.Join(" > ",choices.Select(x=>english?x.English:x.Chinese)),"Hint");return;
            }
            var item=results.SelectedItem as Translation;
            if(item!=null)Copy(english?item.English:item.Chinese,"Hint");
        }
        private void RenderPath(){
            var stack=Part<StackPanel>("MenuSteps");
            Part<ScrollViewer>("MenuPanel").ScrollToTop();
            Set("MenuTitle","逐项对照　·　"+steps.Count+" 步");
            Set("MenuTip",steps.Any(s=>s.Options.Count>1)?"下方有同名项，按教程里的意思选好再复制。":"按完整词条逐段匹配，路径顺序沿用你的输入。");
            for(int index=0;index<steps.Count;index++){
                var step=steps[index];
                var item=new Border{BorderBrush=Color("#DFE6EF"),BorderThickness=new Thickness(0,0,0,1),Padding=new Thickness(0,9,0,9)};
                var row=new Grid{MinHeight=39};
                item.Child=row;stack.Children.Add(item);
                row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(45)});
                row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(2,GridUnitType.Star)});
                row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star)});
                var icon=new Border{Width=28,Height=28,CornerRadius=new CornerRadius(14),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,Background=Color("#E7EEFF")};
                icon.Child=new TextBlock{Text=(index+1).ToString(),Foreground=Color("#3152BC"),FontWeight=FontWeights.SemiBold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
                row.Children.Add(icon);
                var label=new TextBlock{Text=step.Label,TextWrapping=TextWrapping.Wrap,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,16,0),FontSize=15};
                Grid.SetColumn(label,1);row.Children.Add(label);
                choices.Add(step.Options.Count==1?step.Options[0]:null);
                var col=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
                Grid.SetColumn(col,2);row.Children.Add(col);
                if(step.Options.Count==0){
                    col.Children.Add(new TextBlock{Text="未收录，试试单独查这一步",Foreground=Color("#935817"),TextWrapping=TextWrapping.Wrap});
                }
                else if(step.Options.Count==1){
                    Translation pick=step.Options[0];
                    bool english=Lexicon.Fold(step.Label)==pick.Left;
                    col.Children.Add(new TextBlock{Text=(english?pick.Chinese:pick.English+"    /    "+pick.Chinese)+(pick.FromLegacy?"    ·    旧译":(pick.Supplement==null?"":"    ·    "+pick.Supplement)),
                        FontSize=15,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap,Foreground=Color(pick.FromLegacy?"#855119":"#1C406D")});
                }else{
                    var alternatives=new WrapPanel();
                    bool sameEnglish=step.Options.Select(t=>t.Left).Distinct().Count()==1;
                    bool sameChinese=step.Options.Select(t=>t.Right).Distinct().Count()==1;
                    int pos=index;
                    foreach(var option in step.Options){
                        Translation choice=option;
                        string text=sameEnglish?choice.Chinese:(sameChinese?choice.English:choice.ToString());
                        var button=new RadioButton{GroupName="Route"+pos,Tag=choice,Style=Radio("All").Style,
                            Padding=new Thickness(10,5,10,5),FontSize=14,Margin=new Thickness(0,3,7,3),
                            Background=Color("#F1F5FA"),ToolTip=choice.ToString(),MaxWidth=271,
                            Content=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap}};
                        AutomationProperties.SetName(button,"第 "+(pos+1)+" 步，"+text);
                        button.Checked+=delegate{if(pos<choices.Count){choices[pos]=choice;UpdateRoute();}};
                        alternatives.Children.Add(button);
                    }
                    col.Children.Add(alternatives);
                }
            }
            UpdateRoute();
        }

        private void UpdateRoute(){
            int unknown=steps.Count(t=>t.Options.Count==0);
            int pending=choices.Count(v=>v==null)-unknown;
            bool ready=pending==0 && unknown==0;
            bool legacy=choices.Any(t=>t!=null&&t.FromLegacy);
            bool extended=choices.Any(t=>t!=null&&t.Supplement!=null);
            Set("RouteText",String.Join("  ›  ",choices.Select((t,i)=>t!=null?t.Chinese:(steps[i].Options.Count==0?"〔未收录〕":"〔待选〕"))));
            Set("RouteEn",String.Join("  ›  ",choices.Select((t,i)=>t!=null?t.English:steps[i].Label)));
            CanCopy(ready);
            NormalHint=unknown>0?"有 "+unknown+" 步未收录，未生成完整译文":pending>0?"还需选择 "+pending+" 步的译法":legacy?"含旧译，请核对当前界面":extended?"含本地补译，请核对当前界面":"已匹配 "+steps.Count+" 步，来自本机词表";
            ResetHint();
        }
    }
}
