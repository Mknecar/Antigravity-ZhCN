// Offline illustration. No HWND, screen capture, desktop UI, account, or accessible window.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Drawing.Imaging;
using System.IO;
using Yiban;
class Sample{
    static void Text(Graphics g,string text,int x,int y,float size,Color ink,bool bold=false){
        using(var f=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(ink))g.DrawString(text,f,b,x,y,StringFormat.GenericTypographic);
    }
    static Color Rgb(string html){return ColorTranslator.FromHtml(html);}
    public static int Main(string[] args){
        if(args.Length!=1)throw new ArgumentException("output PNG");
        var pack=Installation.Scan(null);
        if(pack==null || !pack.Available)throw new InvalidDataException("需要适用的本机静态资源。");
        var map=new OverlayMap(pack.Lex,false);
        string[] sources={"Default Plugins","Loading PDF viewer","Verification required","New Window"};
        using(var canvas=new Bitmap(1280,480))
        using(var g=Graphics.FromImage(canvas)){
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            for(int side=0;side<2;side++){
                bool dark=side==1;
                int left=640*side;
                var tone=Rgb(dark?"#E6EEF8":"#172F50");
                var note=Rgb(dark?"#B2C4DC":"#546982");
                using(var bg=new SolidBrush(Rgb(dark?"#121A27":"#F7F9FE")))g.FillRectangle(bg,left,0,640,480);
                Text(g,dark?"深色标签":"浅色标签",left+42,36,28,tone,true);
                Text(g,"离屏示例    /    控件名称与中文显示",left+43,88,17,note);
                var anchors=new List<Anchor>();
                for(int i=0;i<sources.Length;i++){
                    int y=141+77*i;
                    using(var pen=new Pen(Rgb(dark?"#293748":"#DEE7F3")))g.DrawLine(pen,left+43,y,left+594,y);
                    Text(g,sources[i],left+43,y+24,21,tone);
                    var type=i==3?LabelKind.Menu:LabelKind.Text;
                    var bounds=new Rectangle(left+327-(type==LabelKind.Menu?45:0),y+10,300,54);
                    if(type==LabelKind.Menu)bounds.Width=343;
                    anchors.Add(new Anchor(type,sources[i],bounds));
                }
                var view=new Rectangle(left,0,640,480);
                var labels=Painter.Layout(map,anchors,view,1.8f);
                if(labels.Count!=anchors.Count)throw new InvalidDataException("当前版本的示例词条不同，请更新示例。");
                using(var art=Painter.Frame(labels,view,dark))g.DrawImageUnscaled(art,left,0);
            }
            canvas.Save(args[0],ImageFormat.Png);
        }
        return 0;
    }
}
