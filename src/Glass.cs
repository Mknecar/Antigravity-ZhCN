using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Yiban
{
    // A non-activating, click-through, non-topmost popup. It has no control over
    // the target window. Draws only our own premultiplied memory bitmap.
    internal sealed class Glass : NativeWindow, IDisposable
    {
        const int WS_POPUP=unchecked((int)0x80000000),WS_EX_LAYERED=0x80000,WS_EX_TRANSPARENT=0x20,
            WS_EX_NOACTIVATE=0x08000000,WS_EX_TOOLWINDOW=0x80;
        const int WM_NCHITTEST=0x84,WM_MOUSEACTIVATE=0x21,HTTRANSPARENT=-1,MA_NOACTIVATE=3;
        const int SWP_NOACTIVATE=0x10,SWP_SHOWWINDOW=0x40,SW_HIDE=0;
        [StructLayout(LayoutKind.Sequential)]
        struct DIB {
            internal uint Size;
            internal int Width,Height;
            internal ushort Planes,Bits;
            internal uint Compression,ImageSize;
            internal int Xppm,Yppm;
            internal uint Used,Important;
        }
        [StructLayout(LayoutKind.Sequential,Pack=1)]
        struct Blend { internal byte Operation,Flags,Alpha,Format; }
        [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr device);
        [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr device);
        [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")]static extern IntPtr CreateDIBSection(IntPtr dc,ref DIB info,uint usage,out IntPtr bits,IntPtr section,uint offset);
        [DllImport("user32.dll",SetLastError=true)]static extern bool UpdateLayeredWindow(IntPtr win,IntPtr dc,ref Point at,ref Size size,
            IntPtr source,ref Point from,int key,ref Blend blend,int mode);
        [DllImport("user32.dll",SetLastError=true)]static extern bool SetWindowPos(IntPtr win,IntPtr order,int x,int y,int width,int height,int flags);
        [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr win,int how);
        [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr hwnd,uint command);
        bool shown,darkMode;
        List<Tag> prior;
        WindowStamp target;
        protected override void WndProc(ref System.Windows.Forms.Message msg){
            if(msg.Msg==WM_NCHITTEST){msg.Result=new IntPtr(HTTRANSPARENT);return;}
            if(msg.Msg==WM_MOUSEACTIVATE){msg.Result=new IntPtr(MA_NOACTIVATE);return;}
            base.WndProc(ref msg);
        }
        public void Hide(){
            if(Handle!=IntPtr.Zero && shown)ShowWindow(Handle,SW_HIDE);
            shown=false;prior=null;target=null;
        }
        public void Dispose(){
            Hide();
            if(Handle!=IntPtr.Zero)DestroyHandle();
        }
        static bool Same(IList<Tag> a,IList<Tag> b){
            if(a==null||b==null||a.Count!=b.Count)return false;
            for(int n=0;n<a.Count;n++)if(a[n].Bounds!=b[n].Bounds || a[n].FontSize!=b[n].FontSize || a[n].Text!=b[n].Text)return false;
            return true;
        }
        public void Display(WindowStamp active,List<Tag> labels,bool dark){
            if(labels.Count==0 || !ControlReader.StillHere(active)){Hide();return;}
            if(shown && target!=null && target.Same(active) && dark==darkMode && Same(prior,labels)){
                // GW_HWNDPREV is the window immediately above the target in Z order.
                if(GetWindow(active.Handle,3)!=Handle && ControlReader.StillHere(active) &&
                   !SetWindowPos(Handle,IntPtr.Zero,0,0,0,0,SWP_NOACTIVATE|0x01|0x02))throw new Win32Exception();
                return;
            }
            var clip=labels.Select(t=>t.Bounds).Aggregate(Rectangle.Union);
            if((long)clip.Width*clip.Height>Painter.MaxPixels){Hide();return;}
            if(Handle==IntPtr.Zero)CreateHandle(new CreateParams{
                Caption="Antigravity 中文补全",Style=WS_POPUP,
                ExStyle=WS_EX_LAYERED|WS_EX_NOACTIVATE|WS_EX_TRANSPARENT|WS_EX_TOOLWINDOW
            });
            using(var bitmap=Painter.Frame(labels,clip,dark))Push(bitmap,clip.Location,active);
            if(!ControlReader.StillHere(active)){Hide();return;}
            if(!SetWindowPos(Handle,IntPtr.Zero,clip.Left,clip.Top,clip.Width,clip.Height,SWP_NOACTIVATE|SWP_SHOWWINDOW))
                throw new Win32Exception();
            shown=true;prior=labels;target=active;darkMode=dark;
        }
        void Push(Bitmap bitmap,Point position,WindowStamp active){
            IntPtr dc=IntPtr.Zero,dib=IntPtr.Zero,previous=IntPtr.Zero;
            try{
                var w=bitmap.Width;var h=bitmap.Height;
                dc=CreateCompatibleDC(IntPtr.Zero);
                if(dc==IntPtr.Zero)throw new Win32Exception();
                var spec=new DIB{Size=(uint)Marshal.SizeOf(typeof(DIB)),Width=w,Height=-h,Planes=1,Bits=32};
                IntPtr buffer;
                dib=CreateDIBSection(dc,ref spec,0,out buffer,IntPtr.Zero,0);
                if(dib==IntPtr.Zero || buffer==IntPtr.Zero)throw new Win32Exception();
                var locked=bitmap.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
                try{
                    var row=new byte[w*4];
                    for(int n=0;n<h;n++){
                        Marshal.Copy(IntPtr.Add(locked.Scan0,n*locked.Stride),row,0,row.Length);
                        Marshal.Copy(row,0,IntPtr.Add(buffer,n*row.Length),row.Length);
                    }
                }finally{bitmap.UnlockBits(locked);}
                previous=SelectObject(dc,dib);
                if(previous==IntPtr.Zero || previous==new IntPtr(-1))throw new Win32Exception();
                var zero=new Point();var size=bitmap.Size;
                var blend=new Blend{Alpha=255,Format=1};
                if(!ControlReader.StillHere(active)){Hide();return;}
                if(!UpdateLayeredWindow(Handle,IntPtr.Zero,ref position,ref size,dc,ref zero,0,ref blend,2))
                    throw new Win32Exception();
            }finally{
                if(previous!=IntPtr.Zero && previous!=new IntPtr(-1))SelectObject(dc,previous);
                if(dib!=IntPtr.Zero)DeleteObject(dib);
                if(dc!=IntPtr.Zero)DeleteDC(dc);
            }
        }
    }
}
