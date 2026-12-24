using System.Drawing;
using CoreGraphics;
using UIKit;
using Foundation;
namespace Powerband;
sealed class Pen(Color color,float width):IDisposable{
    public Color Color=color;public float Width=width;public bool Dashed;public void Dispose(){}
}
sealed class ColorBlend{public Color[] Colors;public float[] Positions;}
sealed class LinearGradientBrush(RectangleF area,Color start,Color end,float angle):IDisposable{
    public ColorBlend InterpolationColors=new(){Colors=new[]{start,end},Positions=new[]{0f,1f}};
    public bool Vertical=angle!=0&&area.Height>0;
    public void Dispose(){}
}
sealed class Graphics(CGContext c){
    static readonly Dictionary<(int,int,int),UIStringAttributes> styles=new();
    static UIColor Native(Color v)=>UIColor.FromRGBA(v.R,v.G,v.B,v.A);
    public int Save(){c.SaveState();return 0;}
    public void Restore(int state)=>c.RestoreState();
    public void ScaleTransform(float x,float y)=>c.ScaleCTM(x,y);
    public void TranslateTransform(float x,float y)=>c.TranslateCTM(x,y);
    public void RotateTransform(float degrees)=>c.RotateCTM(degrees*MathF.PI/180);
    public void SetClip(RectangleF r)=>c.ClipToRect(new CGRect(r.X,r.Y,r.Width,r.Height));
    public void FillRectangle(LinearGradientBrush brush,RectangleF r)=>FillRectangle(brush,r.X,r.Y,r.Width,r.Height);
    public void FillRectangle(LinearGradientBrush brush,float x,float y,float w,float h){
        var a=brush.InterpolationColors;
        using var space=CGColorSpace.CreateDeviceRGB();
        var parts=a.Colors.SelectMany(v=>new nfloat[]{v.R/255f,v.G/255f,v.B/255f,v.A/255f}).ToArray();
        using var grad=new CGGradient(space,parts,a.Positions.Select(v=>(nfloat)v).ToArray());
        c.SaveState();c.ClipToRect(new CGRect(x,y,w,h));c.DrawLinearGradient(grad,new CGPoint(x,y),new CGPoint(brush.Vertical?x:x+w,brush.Vertical?y+h:y),0);c.RestoreState();
    }
    void Stroke(Color v,float width){c.SetStrokeColor(v.R/255f,v.G/255f,v.B/255f,v.A/255f);c.SetLineWidth(width);}
    public void DrawRectangle(Pen p,float x,float y,float w,float h){Stroke(p.Color,p.Width);c.StrokeRect(new CGRect(x,y,w,h));}
    public void DrawLines(Pen p,PointF[] pts){
        if(pts.Length<2)return;
        c.SaveState();Stroke(p.Color,p.Width);if(p.Dashed)c.SetLineDash(0,new nfloat[]{6,4});
        c.BeginPath();c.MoveTo(pts[0].X,pts[0].Y);for(int i=1;i<pts.Length;i++)c.AddLineToPoint(pts[i].X,pts[i].Y);c.StrokePath();c.RestoreState();
    }
    public void Line(float x,float y,float u,float v,Color col,float width){
        Stroke(col,width);c.BeginPath();c.MoveTo(x,y);c.AddLineToPoint(u,v);c.StrokePath();
    }
    public void Box(float x,float y,float w,float h,Color v,float r,bool ellipse=false){
        if(w<=0||h<=0)return;
        c.SetFillColor(v.R/255f,v.G/255f,v.B/255f,v.A/255f);
        var rect=new CGRect(x,y,w,h);
        if(ellipse)c.FillEllipseInRect(rect);
        else if(r<=0)c.FillRect(rect);
        else{using var path=UIBezierPath.FromRoundedRect(rect,Math.Min(r,Math.Min(w,h)/2));c.AddPath(path.CGPath);c.FillPath();}
    }
    public void Text(string s,float x,float y,int size,Color col,int type,int align){
        if(string.IsNullOrEmpty(s))return;
        var key=(size,type,col.ToArgb());
        if(!styles.TryGetValue(key,out var attrs)){
            var font=type==3?UIFont.FromName("Menlo",size):type==2?UIFont.FromName("HelveticaNeue-CondensedBold",size):type==1?UIFont.BoldSystemFontOfSize(size):UIFont.SystemFontOfSize(size);
            attrs=new UIStringAttributes{Font=font??UIFont.SystemFontOfSize(size),ForegroundColor=Native(col)};
            if(styles.Count>1024)styles.Clear();styles[key]=attrs;
        }
        using var str=new NSString(s);
        var measure=str.GetSizeUsingAttributes(attrs);
        str.DrawString(new CGPoint(x-measure.Width*align/2,y-measure.Height/2),attrs);
    }
}