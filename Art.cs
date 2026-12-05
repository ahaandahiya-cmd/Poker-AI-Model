using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Tellbook
{
    internal static class Art
    {
        internal const string Ink = "#ECF1F5", Sub = "#A4B3C1", Border = "#33414E", Paper = "#10151D",
            Green = "#68E6C2", Lime = "#9DF6D8", White = "#1B242E", Gold = "#E5C487", Red = "#FFA49B";
        internal static Color C(string hex) { return ColorTranslator.FromHtml(hex); }
        internal static GraphicsPath Shape(float x, float y, float w, float h, float r)
        {
            GraphicsPath p = new GraphicsPath();
            p.AddArc(x,y,r*2,r*2,180,90); p.AddArc(x+w-r*2,y,r*2,r*2,270,90);
            p.AddArc(x+w-r*2,y+h-r*2,r*2,r*2,0,90); p.AddArc(x,y+h-r*2,r*2,r*2,90,90);
            p.CloseFigure(); return p;
        }
        internal static void Box(Graphics g, float x,float y,float w,float h,float r,string fill,string edge)
        {
            using(GraphicsPath p=Shape(x,y,w,h,r))
            {
                if(fill!=null) using(Brush b=new SolidBrush(C(fill))) g.FillPath(b,p);
                if(edge!=null) using(Pen pen=new Pen(C(edge))) g.DrawPath(pen,p);
            }
        }
        internal static void Line(Graphics g,float x,float y,float x2,float y2,string color,float width)
        { using(Pen p=new Pen(C(color),width)) g.DrawLine(p,x,y,x2,y2); }
        internal static void Txt(Graphics g,string s,float x,float y,float w,float h,float size,string color,
            bool bold=false,string family="Segoe UI",StringAlignment align=StringAlignment.Near)
        {
            using(Font f=new Font(family,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(Brush b=new SolidBrush(C(color)))
            using(StringFormat sf=new StringFormat())
            {
                sf.Alignment=align; sf.LineAlignment=StringAlignment.Center; sf.Trimming=StringTrimming.EllipsisCharacter;
                sf.FormatFlags=StringFormatFlags.NoWrap;
                g.DrawString(s,f,b,new RectangleF(x,y,w,h),sf);
            }
        }
        internal static void Small(Graphics g,string s,float x,float y,float w,string color)
        { Txt(g,s,x,y,w,20,12,color,true,"Consolas"); }
        internal static void Disc(Graphics g,float x,float y,float d,string color)
        { using(Brush b=new SolidBrush(C(color))) g.FillEllipse(b,x,y,d,d); }
        internal static void Logo(Graphics g,float x,float y)
        {
            GraphicsState state=g.Save(); g.TranslateTransform(x,y); g.RotateTransform(-12);
            Box(g,-12,-13,21,28,3,Green,null); g.RotateTransform(22); Box(g,-5,-12,19,28,3,Lime,Ink);
            Txt(g,"♠",-6,-10,21,23,19,"#143C39",false,"Segoe UI Symbol",StringAlignment.Center); g.Restore(state);
        }
        internal static void Chip(Graphics g,float x,float y)
        {
            for(int i=2;i>=0;i--)
            {
                using(Brush b=new SolidBrush(C("#8E8759"))) g.FillEllipse(b,x,y+i*3,26,13);
                using(Brush b=new SolidBrush(C(Gold))) g.FillEllipse(b,x,y+i*3-1,26,12);
            }
            using(Pen p=new Pen(C("#998656"),1)) g.DrawEllipse(p,x+4,y+1,18,7);
            Line(g,x+4,y+1,x+7,y+3,White,2); Line(g,x+19,y+8,x+22,y+10,White,2);
        }
        internal static void Card(Graphics g,float cx,float cy,float size,float angle,int rank,bool back)
        {
            GraphicsState state=g.Save();
            g.TranslateTransform(cx,cy); g.RotateTransform(angle); g.ScaleTransform(size,size);
            Box(g,-32,-46,70,98,6,"#11382F",null);
            Box(g,-35,-49,70,98,6,"#F9F5EA","#D4D4B7");
            if(back)
            {
                Box(g,-31,-45,62,90,4,"#244C45",Gold);
                GraphicsState clip=g.Save();
                using(GraphicsPath path=Shape(-28,-42,56,84,3)) g.SetClip(path,CombineMode.Intersect);
                for(int x=-115;x<120;x+=8)
                {
                    Line(g,x,-43,x+84,43,"#718971",.9f);
                    Line(g,x,43,x+84,-43,"#718971",.9f);
                }
                g.Restore(clip);
                Disc(g,-15,-15,30,Gold); Disc(g,-13,-13,26,"#1C4B49");
                Txt(g,"♠",-13,-14,26,26,22,Gold,false,"Segoe UI Symbol",StringAlignment.Center);
            }
            else
            {
                string color=rank==1?"#A34044":"#172A33";
                string suit=rank==0?"♣":rank==1?"♦":"♠";
                for(int i=0;i<2;i++)
                {
                    Txt(g,Kuhn.Ranks[rank],-31,-48,20,23,19,color,true,"Georgia",StringAlignment.Center);
                    Txt(g,suit,-30,-28,18,14,13,color,false,"Segoe UI Symbol",StringAlignment.Center);
                    g.RotateTransform(180);
                }
                using(Pen p=new Pen(C("#CBBF9F"),.9f))
                {
                    g.DrawPolygon(p,new PointF[]{new PointF(0,-27),new PointF(20,0),new PointF(0,27),new PointF(-20,0)});
                    g.DrawPolygon(p,new PointF[]{new PointF(0,-23),new PointF(17,0),new PointF(0,23),new PointF(-17,0)});
                }
                Txt(g,suit,-22,-24,44,45,32,color,false,"Segoe UI Symbol",StringAlignment.Center);
            }
            g.Restore(state);
        }
    }
}
