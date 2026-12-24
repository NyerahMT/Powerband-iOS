using System;

namespace Powerband {
// Fictional engines. Table axes, displacement, inertia, bank order and flow are part of the hardware.
public sealed class Hardware {
    public readonly string Name,Layout;
    public readonly int Count,Idle,Limit;
    public readonly double Litres,Inertia,Injector,Timing,Eff;
    public readonly double[] VE;
    public readonly int[] Order;
    public readonly bool Split;
    internal Hardware(string name,string layout,double litres,int idle,int limit,double inertia,double flow,double timing,double eff,
        double[] curve,params int[] order){
        Name=name;Layout=layout;Litres=litres;Idle=idle;Limit=limit;Inertia=inertia;Injector=flow;Timing=timing;Eff=eff;
        VE=curve;Order=order;Count=order.Length;Split=layout.StartsWith("V");
    }
    public static readonly Hardware[] All={
        new Hardware("NW20","I4",2.0,900,7600,.245,350,0,1,
            new double[]{74,77,80,83,86,90,93,92,96,101,106,108,110,109,108,105,97},1,3,4,2),
        new Hardware("NW30","I6",3.0,800,7200,.33,350,-1,.985,
            new double[]{77,81,84,88,93,96,99,103,105,107,108,107,105,103,99,93,84},1,5,3,6,2,4),
        new Hardware("NW36","V6",3.6,750,7300,.345,410,-2,.99,
            new double[]{76,79,82,85,89,93,96,98,102,104,106,107,108,106,103,97,87},1,2,3,4,5,6),
        new Hardware("NW62","V8",6.2,750,6600,.49,470,1,.95,
            new double[]{78,83,87,90,95,99,103,105,107,108,106,104,101,97,91,83,72},1,8,7,2,6,5,4,3)
    };
    public static readonly string[] Packages={"Natural","S48","R68"};
    public string Label {get{return Name+"   /   "+Litres.ToString("F1")+"L "+Layout;}}
    public static readonly int[,] Goals={{200,290,340},{255,365,430},{325,450,545},{460,640,760}};
}

public partial class Tune {
    public int Model,Turbo;
    public bool AutoBoost=true;
    public double BoostLimit=16,Proportional=3.4,Integral=4.5,Intercooler=72;
    public int Goal{get{return Hardware.Goals[Model,Turbo];}}
    public double FittedFlow;
    public double Injector{get{return FittedFlow>0?FittedFlow:Turbo==0?Spec.Injector:Turbo==1?550:700;}}
    public string Kit{get{return Turbo==0?"NA":(Model==3?"Twin ":"")+Hardware.Packages[Turbo];}}
    public static readonly double[] BoostP={15,30,45,65,85,100,125,150,180,220};
    public static readonly double[] PedalP={0,5,10,20,30,40,55,70,85,100};
    public static readonly double[] Temps={-10,0,10,20,30,40,50,60,80,100};
    public double[] Rows(int m){return m==5?Temps:m>=4?PedalP:Turbo==0?P:BoostP;}
    public double TrueVE(double x,double p){
        double ve=Curve(Spec.VE,x)-(100-Math.Min(p,100))*.134;
        double exhaust=Turbo==1?.082:Turbo==2?.037:0;
        return ve-exhaust*Math.Max(0,p-100)*Clip((x-5)/9,0,1);
    }
    public double BestSpark(double x,double p){
        return MBT(x,Math.Min(p,100))+Spec.Timing-.072*Math.Max(0,p-100);
    }
    public Tune():this(0,0){}
    public Tune(int model,int turbo){
        Model=model;Turbo=turbo;Idle=Spec.Idle;Limit=Spec.Limit;Flow=Injector;
        for(int j=0;j<10;j++)for(int i=0;i<17;i++){
            double p=Rows(0)[j],r=R[i],load=Clip((p-55)/40,0,1),boost=Math.Max(0,p-100);
            Set(0,i,j,TrueVE(i,p)*(1+load*(.036*Math.Sin(r/910)+.035)-.015*(1-load)));
            Set(1,i,j,1-load*(.143+.02*Clip((r-4000)/3000,0,1))-.00043*boost);
            Set(2,i,j,BestSpark(i,p)-2-load*(2+1.6*Math.Sin(r/740))-.041*boost);
            Set(4,i,j,PedalP[j]);
            Set(5,i,j,-Math.Max(0,Temps[j]-40)*.115*Clip(r/2400,0,1));
            double feel=Clip((PedalP[j]-25)/70,0,1);
            double target=feel*(Turbo==1?8.5:12.5)*Clip((r-1100)/2000,.18,1);
            Set(6,i,j,target);
            Set(7,i,j,Clip((target-3.5)*5.6,0,85));
        }
    }
    public void Upgrade(){
        if(Drive==null)Drive=new DriveSettings();
        if(Table==null||Table.Length!=680||Model!=0||Turbo!=0)return;
        var fresh=new Tune();Array.Copy(Table,fresh.Table,680);Table=fresh.Table;
        AutoBoost=true;BoostLimit=16;Proportional=3.4;Integral=4.5;Intercooler=72;
    }
}

public partial class Engine {
    public double PedalPct,Boost,Aim,WG,Spool,Vent,Correction,Charge,Exhaust,Gate,Blade,BoostPeak;
    public bool Over;
    double shaft,integrator;
    public double MapY(int m){
        return m==5?Tune.Axis(Tune.Temps,Iat):m>=4?Tune.Axis(Tune.PedalP,PedalPct):Y;
    }
    // Compressor pressure upstream of the throttle. The rotor stores energy between firing events.
    // Exhaust mass flow and temperature set turbine drive; bypass and compressor flow unload the rotor.
    void Induction(double r,double plate,bool live){
        double retard=C(T.BestSpark(X,Map)-Spark,-15,65);
        double exhaustGoal=T.Ambient;
        if(live){
            // Mixture, late combustion and unlit cylinders change turbine inlet heat.
            double firing=300+4.4*Math.Min(Map,100)+1.05*Math.Max(0,Map-100)+145*r/8000;
            firing+=retard*3.8+185*C(Lambda-.91,-.22,.12);
            double unlit=Cut||Over?1:RollSkip?.16:CutFraction*(T.FuelCut?1:.36);
            exhaustGoal=Tune.Mix(firing,125+.55*Ect,unlit);
        }
        Exhaust+=Dt*(C(exhaustGoal,T.Ambient,1120)-Exhaust)/.53;
        if(T.Turbo==0){CoolerLoss=Boost=Aim=WG=Spool=Vent=Charge=Gate=0;Over=false;ChargeCooling(1);return;}
        double x=Tune.Axis(Tune.R,r),j=Tune.Axis(Tune.PedalP,PedalPct);
        Aim=Rolling?RollTarget:T.Read(6,x,j);
        double error=Aim-Boost;
        if(Rolling||!live||PedalPct<20||!T.AutoBoost)integrator=0;
        else if(Spool>25&&Boost>1&&Math.Abs(error)<3.0)
            integrator=C(integrator+error*T.Integral*Dt,-18,18);
        // Less pre-load when the compressor is still catching up to the target.
        double effectiveError=C(Aim-Math.Max(Boost,Charge-.55),-12,2.1);
        double duty=T.Read(7,x,j)+(T.AutoBoost?effectiveError*T.Proportional+integrator:0);
        if(Rolling)duty=(Aim-3.2)/.165+effectiveError*6;
        WG+=Dt*((live&&PedalPct>12&&!Over?C(duty,0,95):0)-WG)/.055;
        double crack=3.2+T.GateDelta+.165*WG;
        Gate+=Dt*(C((Charge-crack)*.28,0,.98)-Gate)/.032;
        bool small=T.Turbo==1;
        double perUnit=T.Model==3?.5:1;
        double correctedFlow=Air*perUnit/Math.Max(1,1+Boost/14.5);
        double drive=live&&!Cut&&!Over?correctedFlow*Math.Sqrt(Math.Max(0,Exhaust)/780)*(1-CutFraction*(T.FuelCut?1:.58))*(.3+.7*plate):0;
        // Turbine work follows the available expansion ratio across the wheel.
        double outlet=100+BackPressure;
        double inlet=100+Math.Max(25,Charge*10);
        drive*=Math.Max(0,1-Math.Pow(outlet/inlet,.25))/(1-Math.Pow(100/inlet,.25));
        if(Rolling)drive*=1+.92*lateBurn;
        double turbine=C((drive-(small?16:32))/(small?64:111),0,1);
        // Limited corrected flow makes the small turbo run out of breath at high speed.
        double choke=C((correctedFlow/(small?154:260)-.75)*.92,0,.78);
        double rpmGoal=turbine*(1-.56*Gate)*(1-.5*choke);
        // The bypass can unload the rotor at the rolling target. Supply
        // still depends on actual exhaust flow, turbo size and shaft lag.
        if(Rolling)rpmGoal=Math.Min(rpmGoal,Math.Sqrt(Aim/(small?18.5:24)));
        double tau=(1+T.RotorDelta/100)*(small?.24:.54)*(rpmGoal<shaft?.66:1);
        shaft+=Dt*(rpmGoal-shaft)/tau;
        Spool=shaft*(small?168:137);
        double potential=(small?18.5:24)*shaft*shaft;
        double release=C((.28-plate)*5,0,1)*Charge;
        Vent+=Dt*(release-Vent)/(release>Vent?.012:.11);
        Charge+=Dt*((potential-Charge)/.072-release/.018);
        Charge=C(Charge,0,22);
        CoolerLoss=C(T.CoreDrop*Sq(Air*perUnit/250)/(1+Charge/14.5),0,40);
        double island=correctedFlow/(small?116:191);
        double efficiency=(small?.71:.77)-.14*Sq(island-1)-.11*Sq(Charge/13-1);
        ChargeCooling(C(efficiency,.53,.78));
    }
}
}
