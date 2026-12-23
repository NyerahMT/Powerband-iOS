using System;
namespace Powerband {
public partial class Tune {
    // Offsets keep older saved calibrations at the reference hardware dimensions.
    public double RunnerDelta,ThrottleDelta,PipeDelta,RailDelta,VoltageDelta,PumpLph,
        PhaseLow,PhaseHigh,SweepDelta,IdleGain;
    public bool FixedRail;
    public int TrialId,TrialStart;
    public double RotorDelta,GateDelta,CoreDrop;
    internal bool TrialSolved(){
        return TrialId==1?VoltageDelta>=-1:TrialId==2?PumpLph>40:TrialId==3?PipeDelta>=0:false;
    }
    internal bool SystemsValid(){
        return RotorDelta>=-40&&RotorDelta<=80&&GateDelta>=-2&&GateDelta<=5&&CoreDrop>=0&&CoreDrop<=20&&
            TrialId>=0&&TrialId<=3&&TrialStart>=0&&RunnerDelta>=-160&&RunnerDelta<=200&&ThrottleDelta>=-30&&ThrottleDelta<=30&&
            PipeDelta>=-25&&PipeDelta<=35&&RailDelta>=-100&&RailDelta<=200&&VoltageDelta>=-4&&VoltageDelta<=1&&
            PumpLph>=0&&PumpLph<=600&&PhaseLow>=-20&&PhaseLow<=20&&PhaseHigh>=-20&&PhaseHigh<=20&&
            SweepDelta>=-50&&SweepDelta<=100&&IdleGain>=-50&&IdleGain<=100;
    }
}
public struct ShaftOutput {
    public readonly double RadPerSec,NetNm,Inertia;
    internal ShaftOutput(double rpm,double nm,double inertia){
        RadPerSec=rpm*Math.PI/30;NetNm=nm;Inertia=inertia;
    }
}
public partial class Engine {
    public double RailKpa=300,PumpUse,InletLoss,BackPressure,CamPhase,PistonSpeed,OilTemp,KnockMargin;
    public bool CellFan;
    public double CoolerLoss;
    double loadNm,reflected,crankNm;
    bool coupled;
    // One fixed Dt. Positive torque resists the crank, negative torque backdrives it.
    // Inertia is reflected to the engine side of the clutch in kg m².
    public ShaftOutput StepCoupled(double throttle,double resistingNm,double inertia){
        if(Holding||Run!=null||coupled)throw new InvalidOperationException("Release the dyno before coupling");
        if(!(throttle>=0&&throttle<=1&&Math.Abs(resistingNm)<=1e6&&inertia>=0&&inertia<=1e6))
            throw new ArgumentOutOfRangeException();
        coupled=true;loadNm=resistingNm;reflected=inertia;Pedal=throttle;roller=0;
        try{Tick();return new ShaftOutput(Rpm,crankNm,T.Spec.Inertia);}
        finally{coupled=false;loadNm=reflected=0;}
    }
    void LoadShaft(double r,double size,bool hold,bool stage,double set,bool lifting,out double brake,out double inertia){
        inertia=T.Spec.Inertia;
        if(coupled){brake=loadNm;inertia+=reflected;return;}
        brake=hold?C((r-set)*3*size+Torque,0,2200):0;
        if(Run!=null&&!stage){
            brake=size*(24+Math.Max(0,.004*(r-1900)));
            double rollers=2.35*size*(T.Turbo==0?1:1.32);
            inertia+=Math.Max(0,rollers-Hardware.All[T.Model].Inertia)*(1+T.SweepDelta/100);
        }else if(hold)inertia=Math.Max(inertia,.32*size);
        if(hold||Run!=null)roller=1;
        else{roller*=lifting?Math.Exp(-Dt/.085):0;inertia+=roller*size*1.65;}
    }
    static double Head(double grams,double density,double mm){
        double area=Math.PI*.00000025*mm*mm;
        return .0005*density*Sq(grams*.001/(density*area));
    }
    void GasPath(double r){
        // Reference VE and friction already include stock tract losses.
        double rho=100/(.287*(273.15+Iat)),hot=100/(.287*(273.15+Exhaust));
        InletLoss=C(1.8*(Head(Air,rho,70+T.ThrottleDelta)-Head(Air,rho,70)),-8,35);
        BackPressure=C(2.4*(Head(Air,hot,65+T.PipeDelta)-Head(Air,hot,65)),-18,90);
        CamPhase+=(Tune.Mix(T.PhaseLow,T.PhaseHigh,C((r-2200)/3400,0,1))-CamPhase)*Dt*8;
        double stroke=T.Build!=null?T.Build.Stroke:Hardware.All[T.Model].Litres*4e6/
            (Math.PI*Sq(T.Model==3?103.25:T.Model==2?95:86)*T.Spec.Count);
        PistonSpeed=r*stroke/30000;
    }
    double Breathing(double r,double p){
        // Longer runners return the pressure wave at a lower resonant speed.
        double shifted=Tune.Axis(Tune.R,r*(1+T.RunnerDelta/360*C((r-900)/4200,0,.55))+54*CamPhase);
        return T.TrueVE(shifted,p);
    }
    double FuelMass(double cycle,double p){
        double volts=14+T.VoltageDelta;
        double dead=.82*14/volts*Math.Sqrt(1+T.RailDelta/600);
        double open=Math.Max(0,Pw-dead);
        double rated=open/cycle*T.Injector*T.Spec.Count*.06;
        double supply=T.PumpLph*volts/14;
        double target=300+T.RailDelta-(T.FixedRail?p-100:0);
        PumpUse=supply>0?100*rated*Math.Sqrt(Math.Max(0,target)/300)/supply:0;
        if(supply>0&&rated>0)target=Math.Min(target,300*Sq(supply/rated));
        RailKpa+=(Math.Max(15,target)-RailKpa)*Dt*16;
        return open*T.Injector*.745/60*Math.Sqrt(RailKpa/300);
    }
    void Thermal(bool live,double size){
        OilTemp+=Dt*((Ect-OilTemp)*.022+(live?Math.Max(0,Power)*.003/size:0));
        if(CellFan){
            Ect-=Dt*Math.Max(0,Ect-24)*.008;
            Iat-=Dt*Math.Max(0,Iat-24)*.06;
        }
        if(live)Damage+=Dt*(.22*Sq(Math.Max(0,PistonSpeed-26))+.045*Sq(Math.Max(0,OilTemp-140))
            +C((55-OilTemp)/35,0,1)*.08*Sq(Math.Max(0,PistonSpeed-15)));
    }
}
}
