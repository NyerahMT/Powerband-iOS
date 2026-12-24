using System;

namespace Powerband {
// Values belong to the selected tune bank. Engine state and held keys never serialize.
public sealed class DriveSettings {
    public double CutIn=2180,CutOut=1550,DelayMs=220,ClosedTps=.9,MinEct=45;
    public double LimitRetard,DropDelta,SoftBand,LiftDegrees,LiftFuel,DurationDelta,DeadComp;
    public double ResumeDrop{get{return 155+DropDelta;}}
    public double LiftDuration{get{return 950+DurationDelta;}}
    public bool Enabled;
    public double MinSpeed=3200,MinPedal=70,Boost=7,Retard=22,Seconds=3;
    public DriveSettings Copy(){return (DriveSettings)MemberwiseClone();}
    public bool Valid(){
        return LimitRetard>=0&&LimitRetard<=40&&ResumeDrop>=40&&ResumeDrop<=600&&SoftBand>=0&&SoftBand<=900&&LiftDegrees>=0&&LiftDegrees<=60&&
            LiftFuel>=0&&LiftFuel<=30&&LiftDuration>=150&&LiftDuration<=3500&&DeadComp>=0&&DeadComp<=150&&
            CutIn>=1500&&CutIn<=5500&&CutOut>=1000&&CutOut<=CutIn-100&&DelayMs>=0&&DelayMs<=2000&&
            ClosedTps>=.2&&ClosedTps<=6&&MinEct>=0&&MinEct<=95&&MinSpeed>=2000&&MinSpeed<=5500&&
            MinPedal>=40&&MinPedal<=100&&Boost>=2&&Boost<=15&&Retard>=5&&Retard<=40&&Seconds>=.5&&Seconds<=5;
    }
}
public partial class Tune {
    public DriveSettings Drive=new DriveSettings();
}
public partial class Engine {
    public bool RollKey,Rolling,RollSkip,Inhibited;
    public string RollStop="";
    public double RollSpeed,RollTime,RollRetard,Decel;
    double cutDelay,lateBurn,nextCrackle;
    public double RollTarget{get{return Math.Min(T.Drive.Boost,T.BoostLimit-1);}}
    public void ReleaseRoll(){
        RollKey=Rolling=Inhibited=RollSkip=false;RollStop="";
        RollTime=RollSpeed=RollRetard=lateBurn=0;
    }
    void EndRoll(string reason){
        RollStop=reason;Inhibited=true;Rolling=RollSkip=false;RollRetard=lateBurn=0;
    }
    void UpdateRoll(double r,bool live){
        var d=T.Drive;
        if(!RollKey){ReleaseRoll();return;}
        if(Inhibited)return;
        if(!live||!d.Enabled||T.Turbo==0||Run!=null||Holding||Damage>=100){EndRoll("UNAVAILABLE");return;}
        if(Over){EndRoll("OVERBOOST");return;}
        if(Limit||r>=T.Limit-100){EndRoll("RPM LIMIT");return;}
        if(Exhaust>=1000||Ect>=110){EndRoll("HEAT LIMIT");return;}
        if(RollTime>=d.Seconds){EndRoll("TIME LIMIT");return;}
        if(PedalPct<d.MinPedal||r<d.MinSpeed-(Rolling?250:0)){
            if(Rolling)EndRoll("BELOW MIN");
            return;
        }
        if(!Rolling){
            Rolling=true;RollSpeed=r;nextCrackle=Time+.09;
        }
        RollTime+=Dt;
        // Late combustion and skipped sparks divert energy from the crank to
        // the turbine. Back off retard if the engine falls away from the hold.
        double catchup=C((r-RollSpeed+135)/125,0,1);
        RollRetard=d.Retard*catchup;
        lateBurn=C(RollRetard/38+(RollSkip?.28:0),0,1);
    }
    void UpdateOverrun(bool live,double rpm,double idle){
        var d=T.Drive;
        bool lifted=live&&Run==null&&!Holding&&!Rolling&&PedalPct<.5;
        closedFor=lifted&&Tps<.9?closedFor+Dt:0;
        Decel=lifted?C((rpm-idle-100)/950,0,1)*C((14-Tps)/12,0,1):0;
        // Separate threshold for returning fuel. The delay only counts when
        // all entry conditions are met. Pedal demand cancels cut immediately.
        bool eligible=lifted&&T.DFCO&&Tps<=d.ClosedTps&&Ect>=d.MinEct;
        double resume=Math.Max(d.CutOut,idle+120);
        if(!eligible||rpm<=(Cut?resume:Math.Max(d.CutIn,resume+100))){
            cutDelay=0;Cut=false;return;
        }
        cutDelay+=Dt;Cut=Cut||cutDelay*1000+1e-8>=d.DelayMs;
    }
    void RollCombustion(double rpm,bool cut){
        // Update only on crank crossings, retaining the decision between
        // events. This yields an uneven firing sequence around captured rpm.
        RollSkip=Rolling&&!cut&&rpm>=RollSpeed;
        if(RollSkip&&Pw>0&&Time>=nextCrackle&&Time>=readyAt){
            BurstType=2;Pops++;PopEnergy=.22+.31*lateBurn+.08*C(Boost/10,0,1);
            nextCrackle=readyAt=Time+.18+.15*Scatter();
        }
    }
}
}
