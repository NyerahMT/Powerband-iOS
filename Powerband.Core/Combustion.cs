using System;
namespace Powerband {
// One decision per cylinder crossing. The mixer consumes this same small buffer
// immediately after Tick, including both crossings when a V8 is at high RPM.
internal struct Firing {
    public int Cylinder,Sample;
    public double Variation;
    public bool Lit;
}
public partial class Engine {
    internal Firing[] Firings=new Firing[4];
    internal int FiringCount;
    public double CutFraction,LiftRetard,DeadCommand;
    public int BurstType;
    double skipDebt,liftTime,tailFuel,readyAt;
    uint soundSeed=59321;
    double Scatter(){
        soundSeed=unchecked(soundSeed*1664525+1013904223);
        return soundSeed/4294967296.0;
    }
    double PrepareStrategies(double r,bool live){
        var d=T.Drive;
        if(r>=T.Limit)Limit=true;
        if(r<T.Limit-d.ResumeDrop||!live)Limit=false;
        double zone=d.SoftBand>0?C(1-(T.Limit-r)/d.SoftBand,0,1):0;
        CutFraction=!live||Cut||Over?0:Limit?1:.58*zone*zone;
        if(CutFraction==0)skipDebt=0;
        // Only a real lift can arm the extra overrun maps. Resume fueling
        // after DFCO without a second artificial burst of enrichment.
        if(Decel<=.01)liftTime=0;
        else liftTime=Cut?10:liftTime+Dt;
        double taper=C((d.LiftDuration-liftTime*1000)/260,0,1);
        double amount=live&&!Cut&&r>1500?Decel*taper*C((Ect-38)/24,0,1):0;
        LiftRetard=amount*d.LiftDegrees;
        return 1+amount*d.LiftFuel*.01;
    }
    // Exhaust fuel and heat are prerequisites for ignition. A loaded lift
    // leaves one finite charge. Continuing pops require continuing fuel.
    void TailBurn(double r,double fuel,bool injecting,bool live){
        tailFuel*=Math.Exp(-Dt/.35);
        if(!live||Cut||Over||Rolling||r<1550){tailFuel=0;return;}
        if(!injecting)return;
        double late=C((-Spark+2)/32,0,1);
        double unburned=T.FuelCut?0:CutFraction;
        double rich=C((.984-Lambda)*5,0,1);
        double rate=fuel*r*T.Spec.Count/120000;
        double heat=C((Exhaust-285)/305,0,1);
        bool lifted=closedFor>.020&&r>1750;
        if(!lifted&&Map>72&&r>2350){
            double carried=rich*C(rate/9,0,1)*.53;
            tailFuel+=Math.Max(0,carried-tailFuel)*Dt*15;
        }
        double feed=rate*(unburned*.225+(lifted?late*(.48+.95*rich):0));
        tailFuel=Math.Min(1.5,tailFuel+feed*Dt);
        bool onLimit=!T.FuelCut&&CutFraction>.02;
        if(!(lifted||onLimit)||Time<readyAt||tailFuel<.145||heat<.12)return;
        BurstType=onLimit?1:0;
        PopEnergy=C(Math.Sqrt(tailFuel)*(.34+.64*heat)*(.86+.26*Scatter()),.07,onLimit?1.08:.82);
        Pops++;
        tailFuel*=.05;
        readyAt=Time+(onLimit?.205:.275)+(.13+.12*(1-late))*Scatter()+.08*(1-heat);
    }
    double Combust(double r,double p,double excess,bool cut,bool stage,bool live){
        int count=T.Spec.Count;
        double delta=r*Dt*count/120;
        Phase+=delta;
        double total=0;
        Knock=false;
        while(Phase>=1){
            Phase--;Cylinder=(Cylinder+1)%count;
            skipDebt+=CutFraction;
            bool skip=skipDebt>=1;
            if(skip)skipDebt-=1;
            RollCombustion(r,cut||skip);
            bool fire=live&&!cut&&!skip&&!RollSkip;
            Pulse=fire&&Next()>=Miss?(Next()-.5)*(.08+.35*Miss+.07*(1-Math.Min(1,p/100))):-1;
            if(fire&&T.Build!=null){
                double overlap=T.Build.Lope*C((2050-r)/1050,0,1);
                lopePhase+=2*Math.PI/count*.55;
                if(Pulse>-.9)Pulse+=overlap*(.36*Math.Sin(lopePhase)+.32*(Next()-.5)-.09);
            }
            if(Pulse>-.9&&excess>Next()*.9){
                Knock=true;Knocks++;if(Run!=null&&!stage)Run.Knocks++;
                if(T.Guard)Kr=Math.Min(12,Kr+1.9);
                Damage+=Math.Max(.002,Math.Pow(excess,1.65)*.006);
            }
            if(FiringCount<Firings.Length){
                Firings[FiringCount++]=new Firing{Cylinder=Cylinder,Sample=(int)C((1-Phase/delta)*200,0,199),
                    Variation=Pulse,Lit=Pulse>-.9};
            }
            total+=Math.Max(0,1+Pulse);
        }
        return cut||!live?0:FiringCount>0?total/FiringCount:Math.Max(0,1+Pulse);
    }
}
}
