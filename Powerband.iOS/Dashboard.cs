using UIKit;
using Foundation;
using CoreGraphics;
using System.Diagnostics;
namespace Powerband;
public sealed class Dashboard:UIViewController {
    readonly Garage garage=new(false);
    public override bool PrefersStatusBarHidden()=>true;
    public override void ViewDidLoad(){
        base.ViewDidLoad();
        View.BackgroundColor=UIColor.Black;
        var surface=new WorkSurface(garage){TranslatesAutoresizingMaskIntoConstraints=false};
        View.AddSubview(surface);
        var safe=View.SafeAreaLayoutGuide;
        NSLayoutConstraint.ActivateConstraints(new[]{
            surface.LeadingAnchor.ConstraintEqualTo(safe.LeadingAnchor),surface.TrailingAnchor.ConstraintEqualTo(safe.TrailingAnchor),
            surface.TopAnchor.ConstraintEqualTo(safe.TopAnchor),surface.BottomAnchor.ConstraintEqualTo(safe.BottomAnchor)});
    }
    public void Resume()=>garage.Resume(View.Subviews.OfType<WorkSurface>().First());
    public void Suspend()=>garage.Suspend();
}
sealed class WorkSurface: UIView{
    readonly Garage garage;
    nfloat zoom=1,dx,dy;
    void ClampView(){
        dx=NMathClamp(dx,Bounds.Width*(1-zoom),0);
        dy=NMathClamp(dy,Bounds.Height*(1-zoom),0);
        SetNeedsDisplay();
    }
    static nfloat NMathClamp(nfloat v,nfloat lo,nfloat hi)=>v<lo?lo:v>hi?hi:v;
    public WorkSurface(Garage g){
        garage=g;Opaque=true;BackgroundColor=UIColor.Black;ContentMode=UIViewContentMode.Redraw;
        AddGestureRecognizer(new UIPinchGestureRecognizer(p=>{
            if(p.State!=UIGestureRecognizerState.Changed)return;
            var center=p.LocationInView(this);
            var next=NMathClamp(zoom*p.Scale,1,3);
            dx=center.X-(center.X-dx)*next/zoom;dy=center.Y-(center.Y-dy)*next/zoom;
            zoom=next;p.Scale=1;ClampView();
        }));
        AddGestureRecognizer(new UIPanGestureRecognizer(p=>{
            if(p.State!=UIGestureRecognizerState.Changed)return;
            var delta=p.TranslationInView(this);p.SetTranslation(CGPoint.Empty,this);
            dx+=delta.X;dy+=delta.Y;ClampView();
        }){MinimumNumberOfTouches=2});
    }
    public override void Draw(CGRect rect){
        if(Bounds.Width<=0||Bounds.Height<=0)return;
        var ctx=UIGraphics.GetCurrentContext();ctx.SaveState();
        ctx.TranslateCTM(dx,dy);ctx.ScaleCTM(zoom,zoom);
        garage.Paint(new Graphics(ctx),(int)Bounds.Width,(int)Bounds.Height);
        ctx.RestoreState();
    }
    public override void TouchesBegan(NSSet touches,UIEvent e){
        if(touches.AnyObject is UITouch t){var p=t.LocationInView(this);garage.Touch((float)((p.X-dx)/zoom),(float)((p.Y-dy)/zoom),true,t.TapCount>=2);SetNeedsDisplay();}
    }
    public override void TouchesMoved(NSSet touches,UIEvent e){
        if(touches.AnyObject is UITouch t){var p=t.LocationInView(this);garage.Touch((float)((p.X-dx)/zoom),(float)((p.Y-dy)/zoom),false,false);SetNeedsDisplay();}
    }
    public override void TouchesEnded(NSSet touches,UIEvent e)=>garage.EndTouch();
    public override void TouchesCancelled(NSSet touches,UIEvent e)=>garage.EndTouch();
}
partial class Garage {
    readonly Audio audio=new();
    NSTimer timer;
    readonly Stopwatch clock=new();
    readonly short[] silent=new short[400];
    double last,carry;
    bool touching;
    public void Paint(Graphics context,int width,int height){
        Draw(context,width,height);
        DrawPadCursor();
    }
    public void Touch(float x,float y,bool start,bool twice){
        if(sx<=0||sy<=0)return;
        touching=true;
        if(start)Down(x/sx,y/sy,twice);else Move(x/sx,y/sy);
    }
    public void EndTouch(){touching=false;Up();mx=my=-1;}
    public void Resume(UIView view){
        if(timer!=null)return;
        waitPadRelease=true;audio.Render=Fill;audio.Start();clock.Restart();last=carry=0;
        timer=NSTimer.CreateRepeatingScheduledTimer(TimeSpan.FromSeconds(1.0/60),_=>{
            double now=clock.Elapsed.TotalSeconds;
            if(!audio.Online){carry+=Math.Min(.1,now-last);while(carry>=Engine.Dt){Fill(silent);carry-=Engine.Dt;}}
            last=now;
            lock(gate){
                PollPad();
                if(engine.Result!=null)Finish();
                if(blip>0&&engine.Time>blip)Lift();
            }
            if(dirty&&DateTime.UtcNow>=saveAt)Save();
            view.SetNeedsDisplay();
        });
    }
    public void Suspend(){
        timer?.Invalidate();timer=null;audio.Stop();ReleasePad();Lift();EndTouch();
        if(engine.Run!=null)engine.Abort();
        if(dirty)Save();
    }
}