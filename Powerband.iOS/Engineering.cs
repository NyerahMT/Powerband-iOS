using System;
namespace Powerband {
partial class Garage {
    void Meter(string name,double value,string units,double scale,float x,float y,float width,bool alarm){
        TextAt(name,x,y,14,Muted);
        TextAt(value.ToString("0.0")+" "+units,x+width,y,15,alarm?Gold:White,3,2);
        Box(x,y+16,width,3,ButtonColor);
        if(value>0)Box(x,y+16,width*(float)Tune.Clip(value/scale,0,1),3,alarm?Gold:Teal);
    }
    void SystemsPage(){
        var t=engine.T;
        float a=34,b=571,x=1108,w=W-x-34;
        Card(16,204,527,403);Card(553,204,527,403);Card(1090,204,W-1106,660);
        TextAt("Air path  /  valve timing",a,235,19,White,1);
        TextAt("Fuel supply  /  control",b,235,19,White,1);
        if(q.Run==null){
            Setting("Intake runner length    mm",360+t.RunnerDelta,200,560,20,a,286,v=>t.RunnerDelta=v-360);
            Setting("Inlet diameter    mm",70+t.ThrottleDelta,40,100,5,a,333,v=>t.ThrottleDelta=v-70);
            Setting("Exhaust bore    mm",65+t.PipeDelta,40,100,5,a,380,v=>t.PipeDelta=v-65);
            Setting("VVT advance    ≤ 2200 rpm",t.PhaseLow,-20,20,2,a,427,v=>t.PhaseLow=v);
            Setting("VVT advance    ≥ 5600 rpm",t.PhaseHigh,-20,20,2,a,474,v=>t.PhaseHigh=v);
            Setting("Roller inertia    %",100+t.SweepDelta,50,200,10,a,521,v=>t.SweepDelta=v-100);
            Setting("Pump    L/h at 3 bar  ·  0 unlimited",t.PumpLph,0,600,10,b,286,v=>t.PumpLph=v);
            Setting("Base fuel pressure    kPa",300+t.RailDelta,200,500,10,b,333,v=>t.RailDelta=v-300);
            Setting("Supply voltage    V",14+t.VoltageDelta,10,15,.25,b,380,v=>t.VoltageDelta=v-14);
            Toggle("Manifold reference",!t.FixedRail,b,427,()=>t.FixedRail=!t.FixedRail);
            Setting("Injector dead time    ms",t.Dead,.3,2,.01,b,474,v=>t.Dead=v);
            Setting("Idle controller gain    %",100+t.IdleGain,50,200,5,b,521,v=>t.IdleGain=v-100);
            TextAt("Positive advance moves cylinder filling toward lower rpm.",a,570,14,Muted);
            TextAt("Base pressure is measured with the reference disconnected.",b,570,14,Muted);
        }else{
            TextAt("Sweep in progress",a,315,22,White,1);
            TextAt("Minimum injector ΔP     "+q.Run.MinRail.ToString("F0")+" kPa",b,315,18,White);
            TextAt("Peak duty     "+q.Run.PeakDuty.ToString("F1")+" %",b,362,18,White);
        }
        TextAt("Live diagnostics",x,235,19,White,1);
        Meter("Injector ΔP",q.RailKpa,"kPa",500,x,286,w,q.RailKpa<.93*(300+t.RailDelta));
        Meter("Pump demand",q.PumpUse,"%",110,x,341,w,q.PumpUse>95);
        Meter("Injector duty",q.Duty,"%",100,x,396,w,q.Duty>90);
        Meter("Cam advance",q.CamPhase,"°",20,x,451,w,false);
        Meter("Inlet loss Δ",q.InletLoss,"kPa",20,x,506,w,q.InletLoss>5);
        Meter("Exhaust Δ",q.BackPressure,"kPa",50,x,561,w,q.BackPressure>15);
        Meter("Piston speed",q.PistonSpeed,"m/s",30,x,616,w,q.PistonSpeed>25);
        Meter("Oil",q.OilTemp,"°C",150,x,671,w,q.OilTemp>135);
        Meter("Wear",q.Damage,"%",100,x,726,w,q.Damage>0);
        Btn(q.State==0?"Start":"Stop",x,800,w*.47f,42,Ignite,2);
        Btn(q.Run==null?"Pull":"Abort",x+w*.51f,800,w*.49f,42,Sweep,1,q.State==2);
        Card(16,617,1064,247);
        string fault=q.State==0?"Start the engine to check delivery under load.":
            q.PumpUse>100?"Pump flow exhausted. Check voltage and pump capacity before adding fuel.":
            q.Duty>94?"Injector saturation. Increase fitted flow and match the ECU calibration.":
            q.PistonSpeed>26?"High piston speed. Shorten stroke or lower the limiter.":
            q.Kr>0?"Knock correction active. Review ignition, charge temperature and mixture.":
            q.Map>80&&q.Wb>1.02&&!q.Cut?"Lean under load. Check differential pressure and VE error.":
            q.Trim>12||q.Trim< -12?"Large fuel correction. Verify dead time and injector size before editing VE.":
            q.OilTemp<55?"Cold oil. Keep piston speed down until the oil warms up.":"No active warning";
        TextAt(fault,a,650,17,White,1);
        Btn("VE error",788,632,120,36,delegate{Navigate(0);map=0;showErrors=true;showKnock=false;});
        Btn("Knock history",920,632,140,36,delegate{Navigate(0);map=0;showKnock=true;showErrors=false;});
        Line(a,685,1060,685,LineColor);
        TextAt(t.TrialId==0?"Engineering trials":new[]{"","Restore at least 13 V","Fit a larger pump and stay within its rated flow","Restore at least 65 mm of exhaust bore"}[t.TrialId],a,717,18,White,1);
        TextAt("Apply a fault to this bank, fix the cause, then make a clean pull at the engine goal with ≤ 90% duty.",a,751,15,Muted);
        Btn("Low voltage  /  10 V",a,785,217,41,()=>Trial(0),0,q.Run==null);
        Btn("Weak pump  /  40 L/h",264,785,217,41,()=>Trial(1),0,q.Run==null);
        Btn("Restricted exhaust",494,785,217,41,()=>Trial(2),0,q.Run==null);
        var last=session.Runs.Find(u=>u.Tune.Matches(t)&&u.PeakDuty>0&&u.Number>t.TrialStart&&u.Tune.TrialId==t.TrialId&&u.Tune.TrialStart==t.TrialStart);
        string score=t.TrialId==0?"Choose a trial":last==null?"No recorded attempt":last.Clean&&last.Tune.TrialSolved()&&last.Points.TrueForAll(row=>row[30]<=100)&&last.HP>=t.Goal&&last.PeakDuty<=90?"Target met":"Review run #"+last.Number;
        TextAt(t.Goal+" hp   /   "+score,738,806,16,Teal,1);
    }
    void Trial(int n){
        if(!Editable())return;
        Snapshot();var t=engine.T;t.TrialId=n+1;t.TrialStart=session.Seq;
        if(n==0)t.VoltageDelta=-4;else if(n==1)t.PumpLph=40;else t.PipeDelta=-25;
        Dirty();Notice("Fault applied to active bank. Undo restores the previous setup.");
    }
}
}
