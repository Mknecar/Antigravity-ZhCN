using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;

namespace Yiban
{
    internal sealed class Tag {
        public readonly string Text;
        public readonly Rectangle Bounds;
        public readonly float FontSize;
        public Tag(string text,Rectangle bounds,float fontSize){Text=text;Bounds=bounds;FontSize=fontSize;}
    }
    // Coordinates are physical pixels, including negative coordinates on a secondary display.
    // Both the window and the offline test fixture use exactly this renderer.
    internal static class Painter
    {
        public const int MaxPixels=16000000;
        static GraphicsPath Outline(RectangleF r,float radius){
            var p=new GraphicsPath();
            var d=Math.Min(Math.Min(r.Width,r.Height),radius*2);
            p.AddArc(r.Left,r.Top,d,d,180,90);
            p.AddArc(r.Right-d,r.Top,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);
            p.AddArc(r.Left,r.Bottom-d,d,d,90,90);
            p.CloseFigure();return p;
        }
        static Font Face(float size){return new Font("Microsoft YaHei UI",size,FontStyle.Regular,GraphicsUnit.Pixel);}
        static int Pixels(float n){return (int)Math.Round(n,MidpointRounding.AwayFromZero);}
        internal static List<Tag> Layout(OverlayMap map,IEnumerable<Anchor> items,Rectangle window,float scale) {
            var list=new List<Tag>();
            if(scale<0.6||scale>5||Single.IsNaN(scale)||window.Width<1 || window.Height<1 ||window.Width>16000||window.Height>16000)return list;
            using(var flat=new Bitmap(1,1))
            using(var g=Graphics.FromImage(flat))
            using(var format=(StringFormat)StringFormat.GenericTypographic.Clone()){
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                format.FormatFlags|=StringFormatFlags.NoWrap;
                foreach(var row in items.Take(500).OrderBy(x=>x.Kind==LabelKind.Text?1:0).ThenBy(x=>x.Bounds.Width)){
                    if(list.Count>=64)break;
                    var t=map.Lookup(row.Name,row.Kind);
                    if(t==null)continue;
                    var b=row.Bounds;
                    if(b.Width<22*scale || b.Height<14*scale || b.Height>90*scale || b.Width>960*scale ||
                       b.Left<-64000 || b.Top<-64000 || b.Left>64000 || b.Top>64000 || !window.Contains(b))continue;
                    var size=Math.Min(13.5f*scale,b.Height*0.70f);
                    int inset=row.Kind==LabelKind.Choice?Pixels(21*scale):row.Kind==LabelKind.Menu&&b.Width>110*scale?Pixels(25*scale):0;
                    int tail=row.Kind==LabelKind.Menu && b.Width>110*scale?Pixels(60*scale):0;
                    if(row.Kind==LabelKind.Menu && row.Name.Contains("\t"))tail=Math.Max(tail,Pixels(76*scale));
                    int available=b.Width-inset-tail;
                    int width=0,height=0;
                    if(available<22*scale)continue;
                    for(;size>=9.5f*scale;size-=.5f*scale){
                        using(var f=Face(size)){
                            var measured=g.MeasureString(t,f,4096,format);
                            int w=(int)Math.Ceiling(measured.Width)+Pixels(8*scale);
                            int h=(int)Math.Ceiling(measured.Height);
                            if(w>available || h>b.Height+scale)continue;
                            // Cover only the caption region. A menu's checkmark, icon and key hint stay outside it.
                            int original=(int)Math.Ceiling(g.MeasureString(row.Name.Split('\t')[0],f,4096,format).Width);
                            int room=Math.Min(available,original+Pixels(12*scale));
                            width=Math.Max(w,room);
                            height=Math.Min(b.Height,h+Pixels(4*scale));
                            break;
                        }
                    }
                    if(width==0 || height==0)continue;
                    int x=b.Left+inset+((inset==0 && row.Kind!=LabelKind.Text && row.Kind!=LabelKind.Heading)?(available-width)/2:0);
                    var bounds=new Rectangle(x,b.Top+(b.Height-height)/2,width,height);
                    if(!b.Contains(bounds) || list.Any(z=>z.Bounds.IntersectsWith(bounds)))continue;
                    list.Add(new Tag(t,bounds,size));
                }
            }
            return list;
        }
        internal static Bitmap Frame(IList<Tag> list,Rectangle viewport,bool dark){
            if(viewport.Width<1||viewport.Height<1||(long)viewport.Width*viewport.Height>MaxPixels)throw new ArgumentOutOfRangeException();
            var bmp=new Bitmap(viewport.Width,viewport.Height,PixelFormat.Format32bppPArgb);
            try{
                using(var g=Graphics.FromImage(bmp))
                using(var fill=new SolidBrush(dark?Color.FromArgb(32,46,65):Color.FromArgb(238,244,255)))
                using(var ink=new SolidBrush(dark?Color.FromArgb(211,231,255):Color.FromArgb(26,61,119)))
                using(var border=new Pen(dark?Color.FromArgb(61,83,111):Color.FromArgb(197,215,242)))
                using(var format=(StringFormat)StringFormat.GenericTypographic.Clone()){
                    format.Alignment=StringAlignment.Center;format.LineAlignment=StringAlignment.Center;
                    format.FormatFlags|=StringFormatFlags.NoWrap;
                    g.Clear(Color.Transparent);
                    g.SmoothingMode=SmoothingMode.AntiAlias;
                    g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                    foreach(var item in list){
                        var r=item.Bounds;
                        r.Offset(-viewport.X,-viewport.Y);
                        using(var path=Outline(new RectangleF(r.X+.5f,r.Y+.5f,r.Width-1,r.Height-1),item.FontSize*.34f))
                        using(var f=Face(item.FontSize)){
                            g.FillPath(fill,path);g.DrawPath(border,path);
                            g.DrawString(item.Text,f,ink,new RectangleF(r.Left,r.Top,r.Width,r.Height),format);
                        }
                    }
                }
                return bmp;
            }catch{bmp.Dispose();throw;}
        }
    }
}
