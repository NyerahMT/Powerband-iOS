using System;
namespace Powerband {
partial class Garage {
    void LimitControls(Audition take,Engine sim,float x,float y,float w){
        var t=take==null?engine.T:take.Source;var d=t.Drive;
        TextAt("Rev limiter",x,y+17,18,White,1);
        Options(new[]{"Spark cut","Fuel cut"},t.FuelCut?1:0,x+w-245,y,245,
            i=>DriveEdit(take,()=>t.FuelCut=i==1,true));
        DriveSlider(take,"Hard limit",t.Limit,4000,8200,25," rpm",x,y+60,w,v=>t.Limit=v);
        DriveSlider(take,"Progressive cut window",d.SoftBand,0,900,25," rpm",x,y+115,w,v=>d.SoftBand=v);
        DriveSlider(take,"Resume below limit by",d.ResumeDrop,40,600,5," rpm",x,y+170,w,v=>d.DropDelta=v-155);
        DriveSlider(take,"Spark retard near limit",d.LimitRetard,0,40,1,"°",x,y+225,w,v=>d.LimitRetard=v);
        TextAt("Cut starts at "+(t.Limit-d.SoftBand)+" rpm    /    Hard cut resets at "+(t.Limit-d.ResumeDrop),x,y+277,14,Muted);
        Meter("Commanded cut",sim.CutFraction*100,"%",100,x,y+310,w,sim.Limit);
        TextAt(t.FuelCut?"Fuel cut stops injection on skipped cylinders.":"Spark cut sends unburned mixture into the exhaust.",x,y+353,14,White);
        TextAt("Scored sweeps finish at the start of the cut window.",x,y+377,14,Muted);
    }
    void LiftControls(Audition take,Engine sim,float x,float y,float w){
        var t=take==null?engine.T:take.Source;var d=t.Drive;
        TextAt("Lift-off calibration",x,y+17,18,White,1);
        TextAt(sim.Cut?"INJECTORS OFF":sim.Decel>.05?"ON OVERRUN":"STANDBY",x+w,y+17,13,sim.Cut?Gold:Teal,1,2);
        DriveSlider(take,"Extra retard",d.LiftDegrees,0,60,1,"°",x,y+64,w,v=>d.LiftDegrees=v);
        DriveSlider(take,"Extra fuel",d.LiftFuel,0,30,1,"%",x,y+120,w,v=>d.LiftFuel=v);
        DriveSlider(take,"Fade to base map by",d.LiftDuration,150,3500,25," ms",x,y+176,w,v=>d.DurationDelta=v-950);
        Line(x,y+232,x+w,y+232,LineColor);
        Meter("Applied retard",sim.LiftRetard,"°",60,x,y+267,w,false);
        Meter("Exhaust gas",sim.Exhaust,"°C",1100,x,y+317,w,sim.Exhaust>980);
        TextAt(t.DFCO?"DFCO takes priority after "+d.DelayMs+" ms of eligible lift.":"DFCO off. Fuel continues through coast-down.",x,y+367,14,Teal);
        TextAt("Active on a warm, closed-throttle lift above 1,500 rpm.",x,y+394,14,Muted);
        TextAt("Zero both offsets to use the base maps alone.",x,y+420,14,Muted);
    }
    void OpenProgram(int mode){
        OpenStudio();
        if(studio!=null){StudioProgram(mode);workspace=12;}
    }
    void FlowLog(int group){
        Navigate(2);channelSet=group;viewingRun=false;frozen=null;
    }
    void CoolerPreset(double eff,double kg,double drop){
        if(!Editable())return;
        Snapshot();var t=engine.T;
        t.Intercooler=eff;t.MassDelta=kg-6;t.CoreDrop=drop;Dirty();
    }
    void BoostPage(float x,float y){
        var t=engine.T;
        if(t.Turbo==0){
            TextAt("Naturally aspirated   /   Select a turbo to tune charge cooling and boost.",x,y+15,16,Muted);
            Btn("Hardware",x,y+54,189,38,Configure,3);return;
        }
        float b=x+Math.Min(726,(W-96)/2),w=501;
        TextAt("Wastegate control",x,y+9,18,White,1);
        Toggle("Closed-loop feedback",t.AutoBoost,x,y+57,()=>t.AutoBoost=!t.AutoBoost);
        Setting("Proportional gain    % per psi",t.Proportional,0,12,.2,x,y+101,v=>t.Proportional=v);
        Setting("Integral gain    % per psi s",t.Integral,0,20,.5,x,y+145,v=>t.Integral=v);
        Setting("Overboost fuel cut    psi",t.BoostLimit,5,18,.5,x,y+189,v=>t.BoostLimit=v);
        Setting("Rotor inertia    %",100+t.RotorDelta,60,180,10,x,y+233,v=>t.RotorDelta=v-100);
        Setting("Gate spring    psi",3.2+t.GateDelta,1.2,8.2,.5,x,y+277,v=>t.GateDelta=v-3.2);
        TextAt("Boost sets the target. WGDC sets base solenoid duty.",x,y+324,14,Muted);
        Meter("Manifold boost",q.Boost,"psi",20,x,y+369,w,q.Over);
        Meter("Compressor pressure",q.Charge,"psi",22,x,y+419,w,false);
        Meter("Wastegate duty",q.WG,"%",100,x,y+469,w,q.WG>94);
        Btn("Log boost",x,y+518,157,38,()=>FlowLog(5));
        Btn("Log gas path",x+166,y+518,157,38,()=>FlowLog(9));
        Btn("ECU setup",x+332,y+518,169,38,()=>panel="setup");
        Line(b-48,y-4,b-48,y+558,LineColor);
        TextAt("Charge cooling",b,y+9,18,White,1);
        Btn("Street",b+184,y-7,101,33,()=>CoolerPreset(71,4,4.5));
        Btn("Track",b+292,y-7,101,33,()=>CoolerPreset(84,8,2.8));
        Btn("Race",b+400,y-7,101,33,()=>CoolerPreset(93,14,1.7));
        Setting("Cold effectiveness    %",t.Intercooler,0,95,1,b,y+57,v=>t.Intercooler=v);
        Setting("Core mass    kg",t.CoreKg,2,22,.5,b,y+101,v=>t.MassDelta=v-6);
        Setting("Drop at 250 g/s per turbo    kPa",t.CoreDrop,0,20,.5,b,y+145,v=>t.CoreDrop=v);
        Setting("Cooling airflow    %",t.FaceFlow,20,180,5,b,y+189,v=>t.DuctDelta=v-100);
        Setting("Ambient temperature    °C",t.Ambient,-10,50,1,b,y+233,v=>t.AmbientDelta=v-24);
        TextAt("Dyno fan",b,y+277,15,White);
        Btn(q.CellFan?"On":"Off",b+401,y+262,100,31,()=>engine.CellFan=!engine.CellFan,q.CellFan?3:0);
        TextAt("Compressor",b,y+329,14,Muted);TextAt("Core",b+140,y+329,14,Muted);
        TextAt("Outlet",b+255,y+329,14,Muted);TextAt("IAT",b+386,y+329,14,Muted);
        TextAt(q.CompressorTemp.ToString("F1")+" °C",b,y+357,23,Gold,2);
        TextAt(q.CoreTemp.ToString("F1")+" °C",b+140,y+357,23,White,2);
        TextAt(q.OutletTemp.ToString("F1")+" °C",b+255,y+357,23,Blue,2);
        TextAt(q.Iat.ToString("F1")+" °C",b+386,y+357,23,Teal,2);
        Meter("Heat into core",q.CoreKW,"kW",100,b,y+409,w,false);
        Meter("Pressure drop",q.CoolerLoss,"kPa",18,b,y+461,w,q.CoolerLoss>10);
        Btn("Log cooling",b,y+518,157,38,()=>FlowLog(11),3);
        TextAt("Core heat carries into the next pull.",b+183,y+537,14,Muted);
    }
}
}
