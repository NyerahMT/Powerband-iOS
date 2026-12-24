using System;
using System.Drawing;

using System.Linq;

namespace Powerband {
partial class Garage {
    ListeningRoom studio;
    static readonly string[] Programs={"Sweep","Idle","Hold","Backfire","Bypass","Decel","Roll ALS","Limiter"};
    static readonly string[] Layouts={"I4","I6","V6","V8"},Kits={"Naturally asp.","S48","R68"};
    static readonly string[] Pipes={"Street","Track","Open"},Mics={"Room","Tailpipe","Engine bay"},Valves={"Recirc","Blow-off","Flutter"};
    void OpenStudio(){
        if(!Editable()||studio!=null)return;
        if(engine.Result!=null)Finish();
        Lift();slide=null;dragGrid=false;zones.Clear();studioPage=0;workspace=8;panel="studio";studio=new ListeningRoom(session);
    }
    void ExitStudio(bool sound,bool install){
        var a=studio.Current;
        if(install){
            if(a.Edited){
                var t=a.Live.Copy();
                t.Rebuild(a.Recipe,session.NextSerial());
                Install(t.Model,t.Turbo,t);
            }else{
                Install(a.Source.Model,a.Source.Turbo,a.Source);
                if(a.DriveEdited){
                    Snapshot();
                    var updated=engine.T.Copy();
                    updated.FuelCut=a.Live.FuelCut;updated.Limit=a.Live.Limit;updated.DFCO=a.Live.DFCO;updated.Drive=a.Live.Drive.Copy();Change(updated);
                    Notice("Drive settings and mix applied. Ctrl Z undoes ECU edits.");
                }
            }
        }
        if(sound||install){
            session.Sound=a.Mix.Copy();session.Mute=studio.Muted;session.Volume=studio.Volume;Dirty();
            if(!install)Notice("Mix applied to "+engine.T.Spec.Name+". Hardware and ECU unchanged.");
        }
        slide=null;zones.Clear();studio=null;panel="";
    }
    void SetBase(int model,int turbo){
        var a=studio.Current;
        var s=session.Find(model*3+turbo);
        var b=a.Recipe.Copy();bool same=a.Source.Model==model;
        a.Load(s==null?new Tune(model,turbo):s.Banks[s.Bank],a.Mix);
        if(same){a.Recipe=b;a.Refresh();}
    }
    void BrowseBuild(int move){
        var list=session.Stored.Concat(new[]{session.Find(engine.T.Id)}).Where(h=>h.Banks[0].Build!=null).OrderBy(h=>h.Banks[0].Serial).ToList();
        if(list.Count==0)return;
        var a=studio.Current;
        int id=list.FindIndex(h=>h.Banks[0].Id==a.Source.Id);
        var slot=list[id<0?(move>0?0:list.Count-1):(id+move+list.Count)%list.Count];
        a.Load(slot.Banks[slot.Bank],slot.Sound??session.Sound);
    }
    void Options(string[] names,int select,float x,float y,float width,Action<int> change){
        float w=(width+7)/names.Length;
        for(int i=0;i<names.Length;i++){
            int n=i;
            Btn(names[i],x+i*w,y,w-7,34,()=>change(n),i==select?3:0);
        }
    }
    void Part(string title,double value,double min,double max,double step,string unit,float x,float y,float w,Action<double> update){
        Slider(title,value.ToString(step<1?"F1":"F0")+unit,x,y,w,(value-min)/(max-min),v=>{
            update(Math.Round(min+Math.Round((max-min)*v/step)*step,2));studio.Current.Refresh();
        });
    }
    void Fader(string title,double v,double max,float x,float y,float w,Action<double> update){
        Slider(title,(v*100).ToString("F0")+"%",x,y,w,v/max,f=>update(Math.Round(f*max,2)));
    }
    void Powerplant(Audition a,float x,float w){
        var b=a.Recipe;
        TextAt("Short block",x,272,22,White,1);
        TextAt(b.Litres(a.Live.Spec.Count).ToString("F2")+" L   "+a.Live.Spec.Layout,x+w,272,27,Teal,2,2);
        Options(Layouts,a.Source.Model,x,303,w,i=>{if(i!=a.Source.Model)SetBase(i,a.Source.Turbo);});
        Options(Kits,a.Source.Turbo,x,346,w,i=>{if(i!=a.Source.Turbo)SetBase(a.Source.Model,i);});
        Part("Bore",b.Bore,70,116,.1," mm",x,407,w,v=>b.Bore=v);
        Part("Stroke",b.Stroke,60,120,.1," mm",x,460,w,v=>b.Stroke=v);
        Part("Compression ratio",b.Compression,8,14,.1," : 1",x,513,w,v=>b.Compression=v);
        Part("Rotating inertia",b.Rotating,55,160,1,"%",x,566,w,v=>b.Rotating=v);
        Line(x,616,x+w,616,LineColor);
        Btn(b.Alternate?"Reverse order":"Firing order",x,623,128,32,delegate{b.Alternate=!b.Alternate;a.Refresh();});
        TextAt(string.Join(" – ",a.Live.Spec.Order),x+w,640,14,White,1,2);
        TextAt("Fuel map",x,686,14,White);
        Options(new[]{"Keep VE","Rescale VE"},a.Adapt?1:0,x+103,669,w-103,i=>{a.Adapt=i==1;a.Refresh();});
        TextAt(a.Adapt?"Rescale VE follows changes in airflow.":"Keep VE uses the source tune as-is.",x,724,14,Muted);
        int count=session.NextSerial()-1;
        TextAt("Saved builds",x,772,15,White,1);
        Btn("‹",x+w-232,754,36,36,()=>BrowseBuild(-1),0,count>0);
        TextAt(count==0?"None yet":a.Source.Build==null?count+" available":a.Source.Spec.Name+"  /  "+a.Source.Kit,x+w-116,772,15,Teal,1,1);
        Btn("›",x+w-36,754,36,36,()=>BrowseBuild(1),0,count>0);
    }
    void ValveTrain(Audition a,float x,float w){
        var b=a.Recipe;
        Btn("Factory",x,303,(w-14)/3,34,delegate{
            var f=Blueprint.Base(a.Source.Model);
            b.Intake=f.Intake;b.Exhaust=f.Exhaust;b.InLift=f.InLift;b.ExLift=f.ExLift;
            b.Separation=f.Separation;b.Advance=f.Advance;a.Refresh();
        });
        Btn("Street",x+(w+7)/3,303,(w-14)/3,34,delegate{
            b.Intake=224;b.Exhaust=230;b.InLift=13;b.ExLift=12.5;b.Separation=112;b.Advance=4;a.Refresh();
        });
        Btn("Race",x+2*(w+7)/3,303,(w-14)/3,34,delegate{
            b.Intake=244;b.Exhaust=252;b.InLift=15.5;b.ExLift=15;b.Separation=108;b.Advance=2;a.Refresh();
        });
        Part("Intake duration at 0.050 in",b.Intake,184,272,1,"°",x,366,w,v=>b.Intake=v);
        Part("Exhaust duration at 0.050 in",b.Exhaust,184,280,1,"°",x,415,w,v=>b.Exhaust=v);
        Part("Intake valve lift",b.InLift,7,17,.1," mm",x,464,w,v=>b.InLift=v);
        Part("Exhaust valve lift",b.ExLift,7,17,.1," mm",x,513,w,v=>b.ExLift=v);
        Part("Lobe separation",b.Separation,102,122,1,"°",x,562,w,v=>b.Separation=v);
        Part("Cam advance",b.Advance,-10,12,1,"°",x,611,w,v=>b.Advance=v);
        Box(x,660,w,99,Ink,5);
        for(int j=1;j<8;j++)Line(x+j*w/8,665,x+j*w/8,753,j==4?Muted:LineColor);
        Line(x,746,x+w,746,LineColor);
        for(int i=0;i<2;i++){
            var points=new PointF[181];
            for(int k=0;k<=180;k++)points[k]=new PointF(x+k*w/180,752-5*(float)b.Lift(k*4-360,i==1));
            using(var pen=new Pen(i==0?Gold:Teal,2.4f))g.DrawLines(pen,points);
        }
        TextAt("EXH",x+10,678,12,Gold,1);TextAt("INT",x+w-10,678,12,Teal,1,2);
        TextAt("TDC",x+w/2,779,13,Muted,1,1);
        TextAt(b.Overlap<0?"Gap  "+(-b.Overlap)+"°":"Overlap  "+b.Overlap+"°",x,779,14,White,1);
        TextAt("ICL  "+b.ICL+"°",x+w,779,14,White,1,2);
    }
    void RoomControls(Audition a,float x,float w){
        var m=a.Mix;
        TextAt("Sound",x,272,22,White,1);
        Btn("Reset mix",x+w-104,256,104,32,()=>a.Mix=new MixPreset(),2);
        Options(Pipes,m.Pipe,x,303,w,i=>m.Pipe=i);
        Options(Mics,m.Mic,x,346,w,i=>m.Mic=i);
        Options(Valves,m.Valve,x,389,w,i=>m.Valve=i);
        Slider("Intake   /   Exhaust",m.Mix.ToString("F2"),x,444,w,(m.Mix-.25)/1.35,v=>m.Mix=.25+v*1.35);
        Fader("Exhaust texture",m.Body,2,x,488,w,v=>m.Body=v);
        Fader("Decel volume",m.DecelLevel,2,x,532,w,v=>m.DecelVolume=v);
        Fader("Backfire",m.PopLevel,1.5,x,576,w,v=>m.PopLevel=v);
        Fader("Turbo and valve",m.TurboLevel,1.5,x,620,w,v=>m.TurboLevel=v);
        Fader("Mic distance",m.Distance,1,x,664,w,v=>m.Distance=v);
        Fader("Reflections",m.Room,1,x,708,w,v=>m.Room=v);
        Fader("Reverb decay",m.Decay,1,x,752,w*.46f,v=>m.Decay=v);
        Slider("Tail length",m.TailLength.ToString("F2")+" m",x+w*.53f,752,w*.47f,(m.TailLength-1)/2.6,
            v=>m.TailOffset=Math.Round(v*2.6-1.15,2));
    }
    void DrawStudio(){
        var s=studio;var a=s.Current;
        Engine sim;int frame;double peak;var scope=new double[120];
        lock(gate){
            sim=a.Sim.Snapshot();frame=s.Frame;peak=s.Peak;
            for(int j=0;j<120;j++)scope[j]=Math.Max(s.Scope[(s.Cursor+2*j)%240],s.Scope[(s.Cursor+2*j+1)%240]);
        }
        Header();
        Box(0,60,W,58,Surface);
        TextAt(workspace==6?"ENGINE BUILDER":workspace==7?"CAM DESIGNER":"AUDIO STUDIO",24,89,19,White,1);
        for(int j=0;j<2;j++){
            int n=j;var take=s.Pair[n];
            Btn((n==0?"A":"B")+"    "+take.Live.Spec.Litres.ToString("F1")+"L "+take.Live.Spec.Layout+"  "+take.Live.Kit,268+174*n,69,166,39,()=>s.Side=n,j==s.Side?3:0);
        }
        Btn(s.Side==0?"Copy A → B":"Copy B → A",622,69,119,39,()=>s.Pair[1-s.Side].CopyFrom(a));
        Btn("Match level",754,69,118,39,()=>s.MatchLevel=!s.MatchLevel,s.MatchLevel?3:0);
        Fader("Master",s.Volume,1,W-500,77,222,v=>s.Volume=v);
        Btn(s.Muted?"Unmute":"Mute",W-252,69,92,39,()=>s.Muted=!s.Muted,s.Muted?4:0);
        Btn("Close    Esc",W-144,69,126,39,()=>ExitStudio(false,false),2);
        Card(16,124,W-32,132);
        Options(Programs,s.Mode,36,142,669,StudioProgram);
        Btn(s.Paused?"Play":"Pause",716,142,83,34,()=>s.Paused=!s.Paused);
        Btn("Replay",807,142,83,34,()=>s.Select(s.Mode));
        if(s.Mode==2){
            Slider("Hold speed",s.Hold+" rpm",38,197,381,(s.Hold-1200)/6500,v=>s.Hold=1200+Math.Round(v*130)*50);
            Slider("Requested MAP",s.Pressure+" kPa",464,197,423,(s.Pressure-45)/165,v=>s.Pressure=45+Math.Round(v*165));
        }else{
            float f=frame/(s.Solo?360f:1800f);
            string line=s.Mode==0?(frame<336?"IDLE":frame<1248?"ACCELERATION":"LIFT-OFF"):s.Mode==1?"FREE IDLE":s.Mode==3?"ISOLATED AFTERFIRE":"ISOLATED VALVE";
            if(s.Mode==5)line=frame<420?"LOAD":sim.Cut?"DFCO   /   0 ms":sim.Decel>.08?"FUELED DECEL":"IDLE";
            if(s.Mode==7)line=frame<300?"STAGING":frame>=1080?"LIFT-OFF":(a.Live.FuelCut?"FUEL CUT":"SPARK CUT")+"    /    "+(100*sim.CutFraction).ToString("F0")+"%   /   "+a.Live.Limit+" RPM";
            if(s.Mode==6)line=frame>=1092?"LIFT-OFF":frame>=1008?"RELEASE":a.Live.Turbo==0?"SELECT A TURBO":!a.Live.Drive.Enabled?"ALS OFF   /   ENABLE IN ROLLING ANTI-LAG":sim.Inhibited?"ALS   /   "+sim.RollStop:sim.Rolling?"HOLDING   "+sim.RollSpeed.ToString("F0")+" RPM":"ROLLING START";
            TextAt(line,36,197,14,Teal,1);
            TextAt(s.Mode==1?"Unloaded":s.Solo?"Every 1.5 s":(frame/240.0).ToString("F1")+"  /  7.5 s",889,197,14,Muted,1,2);
            Box(36,220,853,5,LineColor,3);
            if(s.Mode!=1){Box(36,220,f*853,5,Teal,3);Circle(36+853*f,222,6,Teal);}
            if(s.Mode==0||s.Mode>=5){
                var marks=s.Mode==0?new[]{336,1248}:s.Mode==5?new[]{420}:s.Mode==7?new[]{300,1080}:new[]{432,1008,1092};
                foreach(int j in marks)Box(36+853f*j/1800,215,2,15,White);
            }
        }
        Line(914,143,914,244,LineColor);
        float x=940,span=W-x-40;
        TextAt(s.Solo?"FX ONLY":sim.Rpm.ToString("N0")+" RPM",x,164,26,White,2);
        if(!s.Solo){
            TextAt(sim.Boost.ToString("F1")+" psi",x+.39f*span,164,22,Blue,2);
            TextAt(sim.Cut?"CUT":"λ  "+sim.Wb.ToString("F2"),x+.63f*span,164,21,Gold,2);
        }
        TextAt(peak<.0001?"−∞ dB":(20*Math.Log10(peak)).ToString("F1")+" dB",x+span,164,16,Muted,3,2);
        Box(x,188,span,59,Ink,5);
        for(int i=0;i<120;i++){
            float h=1+28*(float)scope[i];
            Box(x+i*span/120,217-h,span/120-1,h*2,i>108?Teal:Hex(0x449e92));
        }
        float w=Math.Min(650,(W-70)/2);
        Card(16,264,w+42,548);Card(w+72,264,W-w-88,548);
        if(workspace==6)Powerplant(a,37,w);
        else if(workspace==7)ValveTrain(a,37,w);
        else RoomControls(a,37,w);
        float info=w+96;
        TextAt(workspace==6?"ENGINE SPECIFICATION":workspace==7?"VALVE TRAIN":"LISTENING SESSION",info,288,15,Muted,1);
        TextAt(a.Live.Spec.Label,info,330,28,White,1);
        TextAt(a.Live.Kit,info,368,18,Teal);
        TextAt("Displacement   "+a.Recipe.Litres(a.Live.Spec.Count).ToString("F2")+" L",info,410,16,White);
        TextAt("Compression   "+a.Recipe.Compression.ToString("F1")+" : 1",info,444,16,White);
        TextAt("Cam overlap   "+a.Recipe.Overlap+"°",info,478,16,White);
        TextAt("Preview changes are isolated until applied.",info,540,15,Muted);
        if(workspace==8&&s.Mode>=5)Btn("Edit preview ECU strategy",info,590,250,36,()=>workspace=12,3);
        if(workspace==12){
            Box(info-8,275,W-info-20,520,Surface);
            float ww=Math.Min(500,W-info-32);
            if(s.Mode==5)Options(new[]{"Fuel cut","Lift-off"},studioPage==4?1:0,info,277,ww,k=>studioPage=k==0?1:4);
            if(s.Mode==7)LimitControls(a,sim,info,320,ww);
            else if(s.Mode==5&&studioPage==4)LiftControls(a,sim,info,321,ww);
            else DrivePanel(a,sim,s.Mode==6,info,318,ww);
        }
        bool full=a.Edited&&session.NextSerial()>128;
        TextAt(output!=null&&!output.Online?"Audio device offline":full?"Garage full":a.Edited?"New build   /   C"+session.NextSerial().ToString("00")+"   from   "+a.Source.Spec.Name:"Preview   /   "+a.Source.Spec.Label,24,844,16,White,1);
        TextAt("A / B   Compare       1–8   Mode       Space   Pause       R   Replay       Esc   Discard",24,874,14,Muted);
        Btn("Reset side",W-601,834,128,45,()=>a.Load(engine.T,session.Sound));
        Btn("Apply sound only",W-461,834,193,45,()=>ExitStudio(true,false),3);
        Btn(a.Edited?"Save build + install":a.DriveEdited?"Install ECU + mix":"Install setup + mix",W-256,834,240,45,()=>ExitStudio(true,true),1,!full);
    }
}
}
