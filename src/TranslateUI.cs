using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;

namespace Yiban
{
    internal sealed partial class View
    {
        enum Stage { Queue, Configure, Review }
        Stage phase;
        CancellationTokenSource runningRequest;
        readonly HashSet<string> picked=new HashSet<string>(StringComparer.Ordinal);
        readonly List<TextBox> editors=new List<TextBox>();
        int page;
        string[] batch;
        const int PageSize=12;
        bool preparing;
        bool committing;
        internal Func<Uri,string,string,IList<string>,CancellationToken,Task<string[]>> SendRequest=Translator.Send;
        internal WordStore UserStore=Installation.Store();
        PasswordBox Secret {get{return Part<PasswordBox>("ApiSecret");}}
        TextBox Url {get{return Part<TextBox>("BaseAddress");}}
        TextBox Model {get{return Part<TextBox>("ModelName");}}
        int StatusTab {get{return Radio("AutoTab").IsChecked==true?1:Radio("SavedTab").IsChecked==true?2:0;}}
        void InitTranslation(){
            foreach(var key in new[]{"PendingTab","AutoTab","SavedTab"})
                Radio(key).Checked+=delegate{if(!preparing && session!=null){page=0;picked.Clear();ShowQueue();}};
            Url.TextChanged+=delegate{Secret.Clear();AddressFeedback();};
            Button("SelectPage").Click+=delegate{SelectPage();};
            Button("PrevQueue").Click+=delegate{page--;ShowQueue();};
            Button("NextQueue").Click+=delegate{page++;ShowQueue();};
            Button("CompareAgain").Click+=async delegate{if(!busy)await Scan(requested);};
            Button("Configure").Click+=delegate{Start(true);};
            Button("Manual").Click+=delegate{Start(false);};
            Button("BackQueue").Click+=delegate{Back();};
            Button("Send").Click+=async delegate{await SendNow();};
            Button("Save").Click+=async delegate{await CommitWords();};
            Window.Closed+=delegate{if(runningRequest!=null)runningRequest.Cancel();Secret.Clear();};
        }
        void AddressFeedback(){
            if(String.IsNullOrWhiteSpace(Url.Text)){
                Set("FinalAddress","远程用 HTTPS，本机可用 http://localhost:11434/v1");return;
            }
            try{Set("FinalAddress","请求地址  "+Translator.Endpoint(Url.Text).AbsoluteUri);}
            catch(UserNotice){Set("FinalAddress","请填写有效的 HTTPS 地址，或本机回环地址。");}
        }
        void RefreshQueue(){
            preparing=true;
            picked.Clear();page=0;
            var list=session.Lex.Plan;
            if(list.Pending.Count>0 || list.EnglishCount==0)Radio("PendingTab").IsChecked=true;
            else if(list.Local.Count>0)Radio("AutoTab").IsChecked=true;
            else Radio("SavedTab").IsChecked=true;
            preparing=false;
            ShowQueue();
        }
        void SetPhase(Stage next){
            phase=next;
            bool list=next==Stage.Queue;
            Show("QueuePanel",list);
            Show("EndpointPanel",next==Stage.Configure);
            Show("ProofPanel",next==Stage.Review);
            Show("BackQueue",!list);
            Show("Configure",list && StatusTab!=2);
            Show("Manual",list && StatusTab!=2);
            Show("CompareAgain",list);
            Show("Send",phase==Stage.Configure);
            Show("Save",phase==Stage.Review);
            foreach(string id in new[]{"Refresh","Choose","AutoFind"})Button(id).IsEnabled=list&&!busy;
            Button("BackQueue").IsEnabled=true;Button("BackQueue").Content="返回";
            Button("Save").IsEnabled=true;
        }
        TextBlock Line(string text,double size=14,string color="#233753"){
            return new TextBlock{Text=text,FontSize=size,LineHeight=22,TextWrapping=TextWrapping.Wrap,Foreground=Color(color),
                VerticalAlignment=VerticalAlignment.Center};
        }
        Border Row(){
            return new Border{Padding=new Thickness(5,10,7,10),MinHeight=43,BorderThickness=new Thickness(0,0,0,1),BorderBrush=Color("#E2E8F0")};
        }
        IEnumerable<string> Candidates(){
            var plan=session.Lex.Plan;
            return StatusTab==0 ? (IEnumerable<string>)plan.Pending : plan.Local.Keys.OrderBy(k=>k,StringComparer.Ordinal);
        }
        IEnumerable<string> PageRows(){
            return Candidates().Skip(page*PageSize).Take(PageSize);
        }
        void ShowQueue(){
            SetPhase(Stage.Queue);
            var plan=session.Lex.Plan;
            int tab=StatusTab;
            Set("TransTitle","简体中文补译");
            Set("TransExplain",plan.EnglishCount==0?"未读到桌面版英文资源，无法检查缺项。":plan.Pending.Count==0?
                "本机词表当前没有待补项。开启窗口汉化后，会给能匹配的英文控件显示本地译文。":
                "优先用本机词表补齐漏译。剩下的可手工补译，或选中后发给你的模型。");
            Button("Manual").Content=tab==1?"手动改译":"自己填";
            Button("Configure").Content=tab==1?"用 API 重译":"用 API 补译";
            Radio("PendingTab").Content="待补译 "+plan.Pending.Count;
            Radio("AutoTab").Content="自动补齐 "+plan.Local.Count;
            Radio("SavedTab").Content="已保存 "+plan.Saved.Count;
            var stack=Part<StackPanel>("QueueRows");
            stack.Children.Clear();
            var table=tab==1?plan.Local:plan.Saved;
            int count=tab==0?plan.Pending.Count:table.Count;
            int pages=Math.Max(1,(count+PageSize-1)/PageSize);
            page=Math.Min(pages-1,Math.Max(0,page));
            Show("QueueEmpty",count==0);
            Show("SelectPage",tab==0 && count>0 && !session.CacheBlocked);
            Show("Configure",tab!=2 && count>0);
            Show("Manual",tab!=2 && count>0);
            Show("PageNav",pages>1);
            Set("PageText",String.Format("{0} / {1}",page+1,pages));
            Button("PrevQueue").IsEnabled=page>0;
            Button("NextQueue").IsEnabled=page+1<pages;
            Set("QueueEmptyTitle",tab==1?"暂时没有自动补齐的词条":tab==2?"还没有正在使用的自选译文":plan.EnglishCount==0?"先检查桌面版":"本次没有待补的词条");
            Set("QueueEmptyHint",tab==2?"选中待补词条后，可自行填写，也可用自己的模型翻译。":
                tab==1?"这里显示内置词表对本机缺项的匹配结果。":plan.EnglishCount==0?"前往「版本检查」选择 Antigravity.exe。":"更新客户端后，点「重新比对」即可。");
            if(tab!=2) {
                foreach(string term in PageRows()){
                    var en=term;
                    var block=Row();
                    FrameworkElement label=Line(en,15);
                    if(tab==1){
                        var columns=new Grid();
                        columns.ColumnDefinitions.Add(new ColumnDefinition());
                        columns.ColumnDefinitions.Add(new ColumnDefinition());
                        var source=Line(en);source.Margin=new Thickness(0,0,16,0);
                        var dest=Line(plan.Local[en],14,"#24559F");
                        Grid.SetColumn(dest,1);
                        columns.Children.Add(source);columns.Children.Add(dest);label=columns;
                    }
                    var box=new CheckBox{
                        Content=label,Padding=new Thickness(8,1,0,1),IsChecked=picked.Contains(en),
                        VerticalContentAlignment=VerticalAlignment.Center,HorizontalContentAlignment=HorizontalAlignment.Stretch,
                        Cursor=System.Windows.Input.Cursors.Hand,IsEnabled=!session.CacheBlocked && Supplements.Eligible(en)};
                    AutomationProperties.SetName(box,tab==1?en+"，"+plan.Local[en]:en);
                    box.Checked+=delegate{
                        if(picked.Count>=Translator.Limit || picked.Sum(t=>t.Length)+en.Length>Translator.Characters){
                            box.IsChecked=false;Set("TransHint","每批最多 12 条、3,000 个字符。请先处理已选项。");return;
                        }
                        picked.Add(en);SelectionHint();
                    };
                    box.Unchecked+=delegate{picked.Remove(en);SelectionHint();};
                    block.Child=box;stack.Children.Add(block);
                }
                Set("QueueSub",tab==1?"已用内置词表补齐，无需请求。想换个译法时再勾选。":"只列简体中文缺项。快捷键、格式符和部分专名保留原文。");
                SelectionHint();
            }else{
                foreach(var kv in table.OrderBy(k=>k.Key,StringComparer.Ordinal).Skip(page*PageSize).Take(PageSize)){
                    var block=Row();var grid=new Grid();
                    grid.ColumnDefinitions.Add(new ColumnDefinition());grid.ColumnDefinitions.Add(new ColumnDefinition());
                    var left=Line(kv.Key);left.Margin=new Thickness(0,0,18,0);
                    var right=Line(kv.Value,14,"#2354A0");Grid.SetColumn(right,1);
                    grid.Children.Add(left);grid.Children.Add(right);block.Child=grid;stack.Children.Add(block);
                }
                Set("QueueSub","此处显示当前可用的译文。官方补齐后，工具优先采用官方版本。");
                Set("TransHint","译文保存在程序旁的 YiBan-data 文件夹，可用于窗口汉化。");
            }
            if(session.CacheBlocked)Set("TransHint","本地译文文件不可读。请先备份并检查 YiBan-data，暂不发送或写入。");
            Part<ScrollViewer>("QueueScroll").ScrollToTop();
        }
        void SelectionHint(){
            int n=picked.Count;
            bool ready=n>0 && !session.CacheBlocked;
            Button("Manual").IsEnabled=ready;Button("Configure").IsEnabled=ready;
            Button("SelectPage").Content=PageRows().All(picked.Contains)?"清空本页":"选择本页";
            Set("TransHint",n==0?"默认离线，更新客户端后重新比对即可。":"已选 "+n+" 条  ·  "+picked.Sum(t=>t.Length)+" 字符");
        }
        void SelectPage(){
            var pageRows=PageRows().ToArray();bool clear=pageRows.All(picked.Contains);
            foreach(var s in pageRows){
                if(!Supplements.Eligible(s))continue;
                if(clear)picked.Remove(s);
                else if(picked.Count<Translator.Limit && picked.Sum(t=>t.Length)+s.Length<=Translator.Characters)picked.Add(s);
            }
            ShowQueue();
            if(!clear && !pageRows.Where(Supplements.Eligible).All(picked.Contains))Set("TransHint","已达每批上限。请先处理本批，再选其余词条。");
        }
        void Start(bool byApi){
            if(session==null || session.CacheBlocked || picked.Count==0 || phase!=Stage.Queue)return;
            batch=Candidates().Where(picked.Contains).ToArray();
            if(batch.Length==0 || StatusTab==2)return;
            if(!byApi){Proof(null);return;}
            SetPhase(Stage.Configure);
            Set("TransTitle","核对翻译请求");
            Set("TransExplain","使用你自己的 OpenAI 兼容接口。只有点击「发送」才会联网，搜索内容和聊天记录不会加入请求。");
            var host=Part<StackPanel>("SendRows");host.Children.Clear();
            for(int i=0;i<batch.Length;i++){
                var row=Row();row.Child=Line((i+1)+".   "+batch[i]+(OverlayMap.CanLabel(batch[i])?"":"　·　仅供查词，窗口不显示"));host.Children.Add(row);
            }
            Set("TransHint","共 "+batch.Length+" 条  ·  "+batch.Sum(t=>t.Length)+" 个原文字符");
            Button("Send").Content="发送 "+batch.Length+" 条";
            Button("Send").IsEnabled=true;
            Part<ScrollViewer>("ConfigScroll").ScrollToTop();
            Url.Focus();AddressFeedback();
        }
        void Proof(string[] drafts){
            SetPhase(Stage.Review);
            Set("TransTitle",drafts==null?"填写译文":"核对译文");
            Set("TransExplain","可以修改下方文字，留空就跳过。请保留英文中的数字、缩写和占位符。");
            var host=Part<StackPanel>("ProofRows");host.Children.Clear();editors.Clear();
            for(int i=0;i<batch.Length;i++){
                var label=Line((i+1)+".   "+batch[i],14);
                label.Margin=new Thickness(0,7,0,7);host.Children.Add(label);
                var editor=new TextBox{Text=drafts==null?(session.Lex.Plan.Local.ContainsKey(batch[i])?session.Lex.Plan.Local[batch[i]]:""):drafts[i],MaxLength=480,AcceptsReturn=false,TextWrapping=TextWrapping.Wrap,
                    Style=(Style)Window.FindResource("TextField")};
                AutomationProperties.SetName(editor,"第 "+(i+1)+" 条简体中文译文");
                host.Children.Add(new Border{Child=editor,Style=(Style)Window.FindResource("InputBorder"),Margin=new Thickness(0,0,0,10)});
                editors.Add(editor);
            }
            Part<ScrollViewer>("ProofPanel").ScrollToTop();
            Set("TransHint","仅存中英词对，保存在程序旁的 YiBan-data。");
            if(editors.Count>0)editors[0].Focus();
        }
        void Back(){
            if(committing)return;
            if(runningRequest!=null){
                Button("BackQueue").IsEnabled=false;
                runningRequest.Cancel();return;
            }
            Secret.Clear();
            editors.Clear();batch=null;
            Part<StackPanel>("ProofRows").Children.Clear();
            ShowQueue();
        }
        async Task SendNow(){
            if(runningRequest!=null || phase!=Stage.Configure || batch==null)return;
            Uri target;string model=Model.Text.Trim();
            try{
                target=Translator.Endpoint(Url.Text);
                Translator.Validate(target,model,batch);
                if(!batch.All(k=>session.Lex.Plan.Pending.Contains(k)||session.Lex.Plan.Local.ContainsKey(k)))throw new UserNotice("词表有变动，请返回重新选择。");
            }catch(UserNotice e){Set("TransHint",e.Message);return;}
            string key=Secret.Password;
            Secret.Clear();
            var request=new CancellationTokenSource();
            runningRequest=request;
            Button("BackQueue").Content="取消请求";Button("Send").IsEnabled=false;
            Part<ScrollViewer>("ConfigScroll").IsEnabled=false;
            Set("TransHint","等待模型返回… 可取消，不自动重试。");
            try{
                string[] result=await SendRequest(target,model,key,batch,request.Token);
                if(closed)return;
                request.Token.ThrowIfCancellationRequested();
                Proof(result);
            }catch(OperationCanceledException){if(!closed)Set("TransHint","已取消。服务端可能已收到请求，未保存译文。");}
             catch(UserNotice e){if(!closed)Set("TransHint",e.Message);}
             catch(Exception){if(!closed)Set("TransHint","接口返回异常，未保存或自动重试。");}
            finally{
                key=null;runningRequest=null;request.Dispose();
                if(!closed){
                    Part<ScrollViewer>("ConfigScroll").IsEnabled=true;
                    Button("BackQueue").Content="返回";Button("BackQueue").IsEnabled=true;Button("Send").IsEnabled=true;
                }
            }
        }
        async Task CommitWords(){
            if(committing || phase!=Stage.Review || editors.Count==0)return;
            var map=new Dictionary<string,string>(StringComparer.Ordinal);
            for(int i=0;i<editors.Count;i++){
                string value=editors[i].Text.Trim();
                if(value.Length==0)continue;
                if(!Supplements.Valid(batch[i],value)){
                    Set("TransHint","第 "+(i+1)+" 条请填写中文，保留数字和占位符，不含链接或代码。");
                    editors[i].Focus();editors[i].BringIntoView();return;
                }
                map.Add(batch[i],value);
            }
            if(map.Count==0){Set("TransHint","至少填一条译文后再保存。");return;}
            committing=true;
            Button("Save").IsEnabled=false;Button("BackQueue").IsEnabled=false;Part<ScrollViewer>("ProofPanel").IsEnabled=false;
            try{
                await Task.Run(()=>UserStore.Save(map));
                if(closed)return;
                editors.Clear();batch=null;Part<StackPanel>("ProofRows").Children.Clear();
                SetPhase(Stage.Queue);
                await Scan(requested);
                if(closed)return;
                if(map.All(t=>session.Lex.Plan.Saved.ContainsKey(t.Key))){
                    Radio("SavedTab").IsChecked=true;
                    Set("TransHint","已保存 "+map.Count+" 条。窗口汉化会使用能匹配的译文。");
                }else Set("TransHint","文件已保存。本机词表有变化，部分译文暂未启用。");
            }catch(Exception){if(!closed)Set("TransHint","无法保存，请检查目录写入权限、原文件及其他窗口的更新。");}
            finally{
                committing=false;
                if(!closed){Button("Save").IsEnabled=true;Button("BackQueue").IsEnabled=true;Part<ScrollViewer>("ProofPanel").IsEnabled=true;}
            }
        }
    }
}
