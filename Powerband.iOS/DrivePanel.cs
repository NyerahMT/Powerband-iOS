using System;

namespace Powerband {
partial class Garage {
    // Both editors use the same ranges. Studio edits remain on the chosen
    // preview copy until explicitly installed. One undo entry per ECU drag.
    int studioPage;
    void DriveEdit(Audition take,Action edit,bool first){
        if(take==null&&!Editable())return;
        if(take==null&&first)Snapshot();
        edit();
        if(take==null)Dirty();
        else{take.DriveEdited=true;take.Refresh();}
    }
    void DriveSlider(Audition take,string label,double value,double low,double high,double delta,string unit,
                     float x,float y,float w,Action<double> edit){
        bool first=true;
        Slider(label,value.ToString(delta<1?"0.0":"0")+unit,x,y,w,(value-low)/(high-low),fraction=>{
            double next=Math.Round(low+Math.Round(fraction*(high-low)/delta)*delta,2);
            DriveEdit(take,()=>edit(Tune.Clip(next,low,high)),first);first=false;
        });
    }
    void DrivePanel(Audition take,Engine preview,bool roll,float x,float y,float w){
        var t=take==null?engine.T:take.Source;
        var d=t.Drive;
        bool enabled=roll?d.Enabled:t.DFCO;
        TextAt(roll?"Rolling anti-lag":"Deceleration fuel cut",x,y+18,17,White,1);
        Btn(roll&&t.Turbo==0?"Turbo only":enabled?"Enabled":"Disabled",x+w-108,y,108,36,delegate{
            DriveEdit(take,delegate{if(roll)d.Enabled=!d.Enabled;else t.DFCO=!t.DFCO;},true);
        },enabled?3:0,!roll||t.Turbo!=0);
        float top=y+62;
        if(roll){
            DriveSlider(take,"Minimum speed",d.MinSpeed,2000,5500,50," rpm",x,top,w,v=>d.MinSpeed=v);
            DriveSlider(take,"Minimum pedal",d.MinPedal,40,100,1,"%",x,top+56,w,v=>d.MinPedal=v);
            DriveSlider(take,"Boost target",d.Boost,2,15,.1," psi",x,top+112,w,v=>d.Boost=v);
            DriveSlider(take,"Spark retard",d.Retard,5,40,1,"°",x,top+168,w,v=>d.Retard=v);
            DriveSlider(take,"Time limit",d.Seconds,.5,5,.1," s",x,top+224,w,v=>d.Seconds=v);
        }else{
            DriveSlider(take,"Cut above",d.CutIn,1500,5500,10," rpm",x,top,w,v=>{d.CutIn=v;d.CutOut=Math.Min(d.CutOut,v-100);});
            DriveSlider(take,"Resume below",d.CutOut,1000,d.CutIn-100,10," rpm",x,top+56,w,v=>d.CutOut=v);
            DriveSlider(take,"Entry delay",d.DelayMs,0,2000,10," ms",x,top+112,w,v=>d.DelayMs=v);
            DriveSlider(take,"Closed throttle threshold",d.ClosedTps,.2,6,.1,"%",x,top+168,w,v=>d.ClosedTps=v);
            DriveSlider(take,"Minimum coolant",d.MinEct,0,95,1," °C",x,top+224,w,v=>d.MinEct=v);
        }
        Line(x,y+336,x+w,y+336,LineColor);
        string state=roll?(t.Turbo==0?"TURBO REQUIRED":!enabled?"OFF":preview.Inhibited?preview.RollStop:preview.Rolling?"HOLD  "+preview.RollSpeed.ToString("F0")+" RPM":"ARMED"):
            !enabled?"OFF":preview.Cut?"FUEL CUT":"STANDBY";
        TextAt(state,x,y+360,14,Teal,1);
        TextAt(roll?preview.Boost.ToString("F1")+" psi    /    "+preview.RollTime.ToString("F1")+" s":
            preview.Rpm.ToString("F0")+" rpm    /    "+preview.Pw.ToString("F2")+" ms",x+w,y+360,16,White,3,2);
        if(roll){
            TextAt("Free rev    Hold L + W, then release L to go.",x,y+393,14,White);
            TextAt("Target capped at "+(t.BoostLimit-1).ToString("0.#")+" psi. Lift or timeout cancels.",x,y+418,14,Muted);
            if(d.MinSpeed>=t.Limit-100)TextAt("Minimum speed is too close to or above the limiter.",x,y+443,14,Gold);
            else TextAt("Turbo only. Disabled during scored pulls.",x,y+443,14,Muted);
        }else{
            TextAt("Lift to start the delay. Pedal input restores fuel.",x,y+393,14,White);
            TextAt("Fuel resumes at least 120 rpm above idle.",x,y+418,14,Muted);
            TextAt("Decel volume is independent of fuel delivery.",x,y+443,14,Muted);
        }
    }
    void DriveOverlay(float x,float y){
        bool roll=panel=="rolling";
        Options(new[]{"DFCO","Rolling anti-lag"},roll?1:0,x,y-12,500,k=>panel=k==0?"dfco":"rolling");
        DrivePanel(null,q,roll,x,y+42,500);
        float b=x+Math.Min(726,(W-96)/2);
        Line(b-48,y,b-48,y+552,LineColor);
        if(!roll)LiftControls(null,q,b,y+42,501);
        else{
            TextAt("Rolling launch",b,y+60,18,White,1);
            TextAt("In Free rev, hold LT and squeeze RT. Release LT to launch.",b,y+102,15,Muted);
            Meter("Boost",q.Boost,"psi",18,b,y+165,501,q.Over);
            Meter("Spark retard",q.RollRetard,"°",40,b,y+226,501,false);
            Meter("Exhaust gas",q.Exhaust,"°C",1100,b,y+287,501,q.Exhaust>975);
            Meter("Coolant",q.Ect,"°C",120,b,y+348,501,q.Ect>105);
            Meter("Time on anti-lag",q.RollTime,"s",q.T.Drive.Seconds,b,y+409,501,q.Inhibited);
        }
        Btn("Log cut and lift",b,y+519,220,41,()=>FlowLog(12));
        Btn("Back to ECU setup",x,y+519,227,41,()=>panel="setup");
        Btn("Preview in Studio",x+237,y+519,263,41,delegate{
            OpenStudio();if(studio!=null)StudioProgram(roll?6:5);
        },3,!roll||engine.T.Turbo!=0);
    }
    void StudioProgram(int mode){
        studio.Select(mode);
        if(mode>=5)studioPage=mode-4;else if(workspace==12)workspace=8;
    }
}
}
