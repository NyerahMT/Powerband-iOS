using GameController;
using UIKit;
using Foundation;

namespace Powerband;
public sealed partial class Dashboard {
    NSTimer padTimer;
    GCExtendedGamepad pad;
    bool padThrottle,padRoll,armed;
    int buttons;
    double repeatAt;
    UIControl focus;
    static IEnumerable<UIControl> ControlsIn(UIView view){
        if(view.Hidden)yield break;
        if(view is UIButton or UISlider){yield return (UIControl)view;yield break;}
        if(view is UIScrollView or UIStackView)
            foreach(var child in view.Subviews)foreach(var item in ControlsIn(child))yield return item;
    }
    void ClearFocus(){if(focus!=null)focus.Layer.BorderWidth=0;focus=null;}
    void NavigateSettings(int key){
        if((key&960)==0||pages[station] is not UIScrollView scroll)return;
        var options=ControlsIn(scroll).ToList();if(options.Count==0)return;
        int at=options.IndexOf(focus);
        if(at<0)at=0;
        else if((key&768)!=0)at=(at+((key&256)!=0?options.Count-1:1))%options.Count;
        ClearFocus();focus=options[at];focus.Layer.BorderColor=accent.CGColor;focus.Layer.BorderWidth=2;
        scroll.ScrollRectToVisible(focus.ConvertRectToView(focus.Bounds,scroll),false);
        if((key&192)==0)return;
        int sign=(key&128)!=0?1:-1;
        if(focus is UISlider slider){
            slider.Value=Math.Clamp(slider.Value+sign*(slider.MaxValue-slider.MinValue)/100f,slider.MinValue,slider.MaxValue);
            slider.SendActionForControlEvents(UIControlEvent.ValueChanged);
        }else if(focus==engineButton||focus==kitButton){
            int model,turbo;
            lock(audio.Gate){var e=audio.Engine;if(e.Run!=null||e.State!=0)return;model=e.T.Model;turbo=e.T.Turbo;}
            if(focus==engineButton)model=(model+sign+Hardware.All.Length)%Hardware.All.Length;
            else turbo=(turbo+sign+Hardware.Packages.Length)%Hardware.Packages.Length;
            Replace(new Tune(model,turbo));
        }else if(sign>0&&(buttons&128)!=0&&firstRight)focus.SendActionForControlEvents(UIControlEvent.TouchUpInside);
    }
    bool firstRight;
    void DropPad(){
        ClearFocus();
        if(padThrottle||padRoll)Change(e=>{
            if(padThrottle){e.Pedal=0;pedal.Value=0;}
            if(padRoll){e.RollKey=false;e.ReleaseRoll();}
        });
        padThrottle=padRoll=armed=false;buttons=0;pad=null;
    }
    void ReadPad(){
        if(!foreground||PresentedViewController!=null){DropPad();return;}
        var p=GCController.Controllers.Select(c=>c.ExtendedGamepad).FirstOrDefault(x=>x!=null);
        if(p==null){if(pad!=null)DropPad();return;}
        if(pad!=p){DropPad();pad=p;}
        var d=p.DPad;
        int b=(p.LeftShoulder.Value>.5?1:0)|(p.RightShoulder.Value>.5?2:0)|
              (p.ButtonA.Value>.5?4:0)|(p.ButtonB.Value>.5?8:0)|
              (p.ButtonX.Value>.5?16:0)|(p.ButtonY.Value>.5?32:0)|
              (d.Left.Value>.5?64:0)|(d.Right.Value>.5?128:0)|
              (d.Up.Value>.5?256:0)|(d.Down.Value>.5?512:0)|
              (p.RightThumbstick.YAxis.Value>.6?1024:0)|(p.RightThumbstick.YAxis.Value<-.6?2048:0);
        float rt=p.RightTrigger.Value,lt=p.LeftTrigger.Value;
        if(!armed){armed=b==0&&rt<.04&&lt<.1;return;}
        int press=b&~buttons;buttons=b;firstRight=(press&128)!=0;
        bool Hit(int k)=>(press&k)!=0;
        if(Hit(8)){
            Change(e=>{e.Abort();e.Pedal=0;e.Holding=false;e.RollKey=false;e.ReleaseRoll();});
            pedal.Value=0;DropPad();return;
        }
        if(station==1&&Hit(4)){SwitchBank();press&=~4;}
        if(Hit(1)||Hit(2))Show((station+(Hit(1)?5:1))%6);
        if(Hit(32))Show(station==1?0:1);
        Change(e=>{
            if(Hit(4)){if(e.State==0)e.Start();else e.Stop();}
            if(Hit(16)&&e.Run==null)e.Begin();
            bool roll=lt>.16&&e.T.Drive.Enabled&&e.T.Turbo>0&&e.State==2&&e.Run==null&&!e.Holding;
            if(roll!=padRoll){e.RollKey=roll;if(!roll)e.ReleaseRoll();padRoll=roll;}
            if(e.Run!=null){padThrottle=false;return;}
            if((rt>.035&&e.State==2&&!e.Holding)||padThrottle){
                padThrottle=rt>.035&&e.State==2&&!e.Holding;
                e.Pedal=padThrottle?Math.Clamp((rt-.035)/.965,0,1):0;
                pedal.Value=(float)e.Pedal*100;
            }
        });
        double now=clock.Elapsed.TotalSeconds;
        if((press&4032)!=0)repeatAt=now+.36;
        else if(now>=repeatAt){press|=b&4032;repeatAt=now+.105;}
        if(station==1){
            if(Hit(64)||Hit(128)||Hit(256)||Hit(512)){
                col=Math.Clamp(col+(Hit(128)?1:0)-(Hit(64)?1:0),0,16);
                row=Math.Clamp(row+(Hit(256)?1:0)-(Hit(512)?1:0),0,9);
                Paint();
                if(grid?.Superview is UIScrollView scroll)
                    scroll.ScrollRectToVisible(cells[col,row].ConvertRectToView(cells[col,row].Bounds,scroll),false);
            }
            if(Hit(1024)||Hit(2048))Adjust(Hit(1024)?1:-1);
            float axis=p.LeftThumbstick.XAxis.Value;
            if(Math.Abs(axis)<.35)mapReady=true;
            if(mapReady&&Math.Abs(axis)>.7){mapReady=false;map=(map+(axis>0?1:maps.Length-1))%maps.Length;BuildGrid();}
        }else if(station>=2&&station<=4)NavigateSettings(press);
        else if(station==5&&(Hit(64)||Hit(128))){logMode=(logMode+(Hit(128)?1:7))%8;UpdateLogger();}
        else if(station==0&&Hit(256))Change(e=>{if(e.Run==null)e.Holding=!e.Holding;});
    }
    bool mapReady=true;
}