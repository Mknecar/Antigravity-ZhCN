using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Automation;

namespace Yiban
{
    // Used only after the user turns on the layer. There is no invocation, value,
    // selection, text-range, screenshot, clipboard, input or IPC API in this reader.
    internal sealed class ControlReader
    {
        readonly string exe;
        readonly OverlayMap lex;
        readonly DateTime installed;
        readonly Condition filter;
        [StructLayout(LayoutKind.Sequential)]struct Box {internal int Left,Top,Right,Bottom;}
        [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr hwnd,out Box rect);
        [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")]static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder name,int limit);
        static readonly Dictionary<ControlType,LabelKind> roles=new Dictionary<ControlType,LabelKind>{
            {ControlType.Button,LabelKind.Button},{ControlType.SplitButton,LabelKind.Button},
            {ControlType.MenuItem,LabelKind.Menu},{ControlType.TabItem,LabelKind.Tab},
            {ControlType.CheckBox,LabelKind.Choice},{ControlType.RadioButton,LabelKind.Choice},
            {ControlType.Hyperlink,LabelKind.Link},{ControlType.HeaderItem,LabelKind.Heading},
            {ControlType.Text,LabelKind.Text}
        };
        static Condition Only(AutomationProperty property,object value){return new PropertyCondition(property,value);}
        internal ControlReader(string executable,OverlayMap map){
            exe=executable;
            var root=Path.GetDirectoryName(executable);
            installed=new[]{exe,Path.Combine(root,@"resources\app.asar"),Path.Combine(root,@"resources\bin\language_server.exe")}.Select(path=>File.GetLastWriteTimeUtc(path)).Max();
            lex=map;
            var branches=roles.Keys.Where(k=>k!=ControlType.Text).Select(k=>Only(AutomationElement.ControlTypeProperty,k)).ToList();
            // A generic text element is queried only if its name already matches a
            // short, literal, known language resource. No generic document traversal.
            var literal=map.StaticNames.Select(n=>Only(AutomationElement.NameProperty,n)).ToArray();
            if(literal.Length>0)branches.Add(new AndCondition(Only(AutomationElement.ControlTypeProperty,ControlType.Text),
                literal.Length==1?literal[0]:new OrCondition(literal)));
            Condition byRole=new OrCondition(branches.ToArray());
            if(map.StrictNames!=null && map.StrictNames.Length>1){
                // Filter the default short list in the provider, before any match is cached.
                var known=map.StrictNames.Select(n=>Only(AutomationElement.NameProperty,n)).ToArray();
                byRole=new AndCondition(byRole,new OrCondition(known));
            }
            filter=new AndCondition(Only(AutomationElement.IsOffscreenProperty,false),
                Only(AutomationElement.IsPasswordProperty,false),byRole);
        }
        bool SameImage(uint pid,string expected) {
            try{
                using(var p=Process.GetProcessById(checked((int)pid))){
                    return String.Equals(p.ProcessName,"Antigravity",StringComparison.OrdinalIgnoreCase) &&
                        String.Equals(p.MainModule.FileName,expected,StringComparison.OrdinalIgnoreCase) &&
                        SessionAge.Usable(p.StartTime.ToUniversalTime(),installed);
                }
            }catch(Exception){return false;}
        }
        internal static IntPtr Foreground(){return GetForegroundWindow();}
        [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]static extern IntPtr GetWindowLongPtr(IntPtr win,int index);
        internal static WindowStamp Observe(IntPtr handle){
            if(handle==IntPtr.Zero || handle!=GetForegroundWindow() || IsIconic(handle) || !IsWindowVisible(handle) ||
               (GetWindowLongPtr(handle,-20).ToInt64() & 8L)!=0)return null;
            Box box;uint pid;
            if(GetWindowThreadProcessId(handle,out pid)==0 || !GetWindowRect(handle,out box))return null;
            return new WindowStamp(handle,pid,Rectangle.FromLTRB(box.Left,box.Top,box.Right,box.Bottom),GetDpiForWindow(handle));
        }
        internal static bool StillHere(WindowStamp id){return id!=null && id.Same(Observe(id.Handle));}
        internal WindowStamp Target() {
            var handle=GetForegroundWindow();
            uint pid;
            if(handle==IntPtr.Zero || GetWindowThreadProcessId(handle,out pid)==0 || !SameImage(pid,exe))return null;
            var name=new System.Text.StringBuilder(128);
            if(GetClassName(handle,name,name.Capacity)<1 || !name.ToString().StartsWith("Chrome_WidgetWin_",StringComparison.Ordinal))return null;
            Box b;
            if(!GetWindowRect(handle,out b))return null;
            var target=new WindowStamp(handle,pid,Rectangle.FromLTRB(b.Left,b.Top,b.Right,b.Bottom),GetDpiForWindow(handle));
            return StillHere(target)?target:null;
        }
        internal List<Anchor> Read(WindowStamp current,CancellationToken token){
            var output=new List<Anchor>();
            if(!StillHere(current)||!SameImage(current.Owner,exe)||token.IsCancellationRequested)return output;
            var root=AutomationElement.FromHandle(current.Handle);
            if(root==null || !StillHere(current))return output;
            var cache=new CacheRequest{TreeScope=TreeScope.Element,AutomationElementMode=AutomationElementMode.None};
            foreach(var p in new[]{AutomationElement.NameProperty,AutomationElement.ControlTypeProperty,
                     AutomationElement.BoundingRectangleProperty,AutomationElement.ProcessIdProperty})cache.Add(p);
            var allowed=new Dictionary<int,bool>{{(int)current.Owner,true}};
            using(cache.Activate()){
                var controls=root.FindAll(TreeScope.Descendants,filter);
                if(!StillHere(current)||token.IsCancellationRequested)return output;
                int limit=Math.Min(controls.Count,2400);
                for(int i=0;i<limit && output.Count<200;i++){
                    if(token.IsCancellationRequested)break;
                    var data=controls[i].Cached;
                    bool valid;
                    if(!allowed.TryGetValue(data.ProcessId,out valid))
                        allowed[data.ProcessId]=valid=data.ProcessId>0 && SameImage((uint)data.ProcessId,exe);
                    LabelKind kind;
                    if(!valid || !roles.TryGetValue(data.ControlType,out kind) || lex.Lookup(data.Name,kind)==null)continue;
                    var rect=data.BoundingRectangle;
                    if(rect.IsEmpty || rect.Width<=0 || rect.Width>6000 || rect.Height<=0 || rect.Height>800 ||
                       Math.Abs(rect.X)>64000 || Math.Abs(rect.Y)>64000)continue;
                    output.Add(new Anchor(kind,data.Name,new Rectangle((int)Math.Round(rect.X),(int)Math.Round(rect.Y),
                        (int)Math.Round(rect.Width),(int)Math.Round(rect.Height))));
                }
            }
            return output;
        }
    }
}
