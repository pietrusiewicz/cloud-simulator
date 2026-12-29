using System;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Globalization;
using System.Security;

sealed class DesignGraph {
    internal readonly List<SimProject.Tile> Tiles;
    readonly List<SimProject.Link> links;
    readonly string title;
    readonly Dictionary<string,SimProject.Tile> index;
    internal string Selected="";
    internal readonly HashSet<string> Flow=new HashSet<string>();
    internal int Width {get{return Math.Max(720,Tiles.Select(t=>t.Box.Right+28).DefaultIfEmpty().Max());}}
    internal int Height {get{return Math.Max(280,Tiles.Select(t=>t.Box.Bottom+40).DefaultIfEmpty().Max());}}
    internal DesignGraph(SimProject model,string project){
        Tiles=model.Tiles();links=model.Links().ToList();
        index=Tiles.GroupBy(t=>t.Id).ToDictionary(g=>g.Key,g=>g.First());
        title=project+"    /    Hour "+model.Hour+"    /    "+model.Rate.ToString("0.####")+" credits per hour";
    }
    internal SimProject.Tile Hit(Point p){return Tiles.LastOrDefault(t=>t.Box.Contains(p));}
    sealed class Paper:IDisposable {
        readonly Graphics g;
        internal readonly StringBuilder Svg=new StringBuilder();
        readonly Font small=new Font("Segoe UI",12,FontStyle.Regular,GraphicsUnit.Pixel),bold=new Font("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel);
        internal Paper(Graphics graphics,int w,int h){
            g=graphics;
            if(g==null)Svg.AppendFormat("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 {0} {1}' width='{0}' height='{1}'>",w,h);
            else g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        }
        static string Hex(Color c){return "#"+c.R.ToString("X2")+c.G.ToString("X2")+c.B.ToString("X2");}
        internal void Box(Rectangle r,Color fill,Color edge){
            if(g==null){Svg.AppendFormat("<rect x='{0}' y='{1}' width='{2}' height='{3}' fill='{4}' stroke='{5}'/>",r.X,r.Y,r.Width,r.Height,Hex(fill),Hex(edge));return;}
            using(var b=new SolidBrush(fill))g.FillRectangle(b,r);
            using(var p=new Pen(edge))g.DrawRectangle(p,r);
        }
        internal void Text(string s,int x,int y,Color ink,bool strong=false,int limit=26){
            if(s.Length>limit)s=s.Substring(0,limit-1)+"…";
            if(g==null){Svg.AppendFormat("<text x='{0}' y='{1}' font-family='Segoe UI,sans-serif' font-size='{2}' font-weight='{3}' fill='{4}'>{5}</text>",x,y+13,strong?14:12,strong?700:400,Hex(ink),SecurityElement.Escape(s));return;}
            using(var b=new SolidBrush(ink))g.DrawString(s,strong?bold:small,b,x,y);
        }
        internal void Line(Point a,Point b,Color c,int width){
            if(g==null){Svg.AppendFormat("<line x1='{0}' y1='{1}' x2='{2}' y2='{3}' stroke='{4}' stroke-width='{5}'/>",a.X,a.Y,b.X,b.Y,Hex(c),width);return;}
            using(var p=new Pen(c,width))g.DrawLine(p,a,b);
        }
        public void Dispose(){small.Dispose();bold.Dispose();}
    }
    internal string Paint(Graphics g){
        using(var paper=new Paper(g,Width,Height)){
            paper.Box(new Rectangle(0,0,Width,Height),Redwood.Page,Redwood.Page);
            paper.Text(title,22,13,Redwood.Ink,true,85);
            if(Tiles.Count==0)paper.Text("Drag a resource here or open a template.",26,90,Redwood.Muted,false,60);
            foreach(var group in Tiles.GroupBy(t=>t.Group)){
                int left=group.Min(t=>t.Box.Left)-11,top=group.Min(t=>t.Box.Top)-39;
                var r=Rectangle.FromLTRB(left,top,group.Max(t=>t.Box.Right)+11,group.Max(t=>t.Box.Bottom)+12);
                paper.Box(r,Redwood.Page,Redwood.Line);paper.Text(group.Key,left+9,top+10,Redwood.Link,true,26);
            }
            foreach(var l in links){
                SimProject.Tile a,b;
                if(!index.TryGetValue(l.A,out a)||!index.TryGetValue(l.B,out b))continue;
                var color=l.Up?(Flow.Contains(l.A)&&Flow.Contains(l.B)?Redwood.Accent:Redwood.Green):Redwood.Red;
                int w=Flow.Contains(l.A)&&Flow.Contains(l.B)?4:2;
                bool same=Math.Abs(a.Box.Left-b.Box.Left)<190;
                int dir=same?(b.Box.Top>a.Box.Top?1:-1):(b.Box.Left>a.Box.Left?1:-1);
                var p=same?new Point(a.Box.Left+95,dir==1?a.Box.Bottom:a.Box.Top):new Point(dir==1?a.Box.Right:a.Box.Left,a.Box.Top+37);
                var q=same?new Point(b.Box.Left+95,dir==1?b.Box.Top:b.Box.Bottom):new Point(dir==1?b.Box.Left:b.Box.Right,b.Box.Top+37);
                var m=same?new Point(p.X,(p.Y+q.Y)/2):new Point((p.X+q.X)/2,p.Y);
                var n=same?new Point(q.X,m.Y):new Point(m.X,q.Y);
                paper.Line(p,m,color,w);paper.Line(m,n,color,w);paper.Line(n,q,color,w);
                foreach(var k in new[]{-5,5})paper.Line(q,same?new Point(q.X+k,q.Y-dir*8):new Point(q.X-dir*8,q.Y+k),color,2);
            }
            foreach(var t in Tiles){
                var r=t.Box;var ink=t.Up?Redwood.Green:Redwood.Red;
                paper.Box(r,t.Id==Selected?Redwood.Active:Redwood.Surface,Flow.Contains(t.Id)||t.Id==Selected?Redwood.Accent:Redwood.Line);
                paper.Box(new Rectangle(r.X,r.Y,4,r.Height),ink,ink);
                paper.Text(t.Type,r.X+12,r.Y+6,Redwood.Muted,false,19);
                paper.Text(t.Up?"UP":"DOWN",r.Right-45,r.Y+6,ink);
                paper.Text(t.Id,r.X+12,r.Y+25,Redwood.Ink,true,20);
                paper.Text(t.Detail,r.X+12,r.Y+49,Redwood.Muted,false,27);
            }
            return g==null?paper.Svg.Append("</svg>").ToString():"";
        }
    }
    internal void Export(string file){
        string ext=Path.GetExtension(file).ToLowerInvariant();
        if(ext==".svg"){File.WriteAllText(file,Paint(null),new UTF8Encoding(false));return;}
        if(ext!=".png"&&ext!=".pdf")throw new Exception("Choose PNG, SVG or PDF.");
        float scale=Math.Min(1.5f,Math.Min(6400f/Width,6400f/Height));
        if(scale<.15f)throw new Exception("Use SVG for this large diagram.");
        using(var image=new Bitmap((int)Math.Ceiling(Width*scale),(int)Math.Ceiling(Height*scale))){
            using(var g=Graphics.FromImage(image)){g.ScaleTransform(scale,scale);Paint(g);}
            if(ext==".png"){image.Save(file,ImageFormat.Png);return;}
            using(var jpeg=new MemoryStream()){
                image.Save(jpeg,ImageFormat.Jpeg);
                using(var output=File.Create(file))Pdf(output,image.Width,image.Height,jpeg.ToArray());
            }
        }
    }
    static void Pdf(Stream f,int w,int h,byte[] jpg){
        var offsets=new List<long>();
        Action<string> write=s=>{var b=Encoding.ASCII.GetBytes(s);f.Write(b,0,b.Length);};
        Action<string> obj=s=>{offsets.Add(f.Position);write(offsets.Count+" 0 obj\n"+s+"\n");};
        write("%PDF-1.4\n");
        obj("<< /Type /Catalog /Pages 2 0 R >>\nendobj");
        obj("<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj");
        obj("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 "+w+" "+h+"] /Resources << /XObject << /Graph 4 0 R >> >> /Contents 5 0 R >>\nendobj");
        obj("<< /Type /XObject /Subtype /Image /Width "+w+" /Height "+h+" /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length "+jpg.Length+" >>\nstream");
        f.Write(jpg,0,jpg.Length);write("\nendstream\nendobj\n");
        var data="q "+w+" 0 0 "+h+" 0 0 cm /Graph Do Q\n";
        obj("<< /Length "+data.Length+" >>\nstream\n"+data+"endstream\nendobj");
        long xref=f.Position;write("xref\n0 6\n0000000000 65535 f \n");
        foreach(long offset in offsets)write(offset.ToString("D10",CultureInfo.InvariantCulture)+" 00000 n \n");
        write("trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n"+xref+"\n%%EOF\n");
    }
}
