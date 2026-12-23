using System;
using System.Collections.Generic;

namespace Powerband {
public partial class Tune {
    public static readonly double[] R={600,900,1200,1600,2000,2500,3000,3500,4000,4500,5000,5500,6000,6500,7000,7500,8000};
    public static readonly double[] P={15,25,35,45,55,65,75,85,95,100};
    
    static readonly double[] Timing={14,15,17,19,21,23,24,25,25,25,26,27,28,29,30,31,32};
    public static readonly double[] Min={30,.68,-10,-40,0,-20,0,0}, Max={145,1.25,55,40,100,10,16,95};
    public double[] Table=new double[1360];
    public double Idle=900,Limit=7600,Flow=350,Dead=.82,Accel=75,Octane=93,Fan=94;
    public bool Closed=true,Guard=true,DFCO=true,FuelCut=false,Cold=false;
    public static double Clip(double v,double lo,double hi){return Math.Max(lo,Math.Min(hi,v));}
    public static double Mix(double a,double b,double t){return a+(b-a)*t;}
    public static double Axis(double[] a,double v){
        int i=0;while(i<a.Length-2 && v>a[i+1])i++;
        return i+Clip((v-a[i])/(a[i+1]-a[i]),0,1);
    }
    static double Curve(double[] a,double x){int i=Math.Min(15,(int)x);return Mix(a[i],a[i+1],x-i);}
    public static double MBT(double x,double p){return Curve(Timing,x)+(100-p)*(.21-.22*Clip((4-x)/3,0,1));}
    public bool Valid(){
        Upgrade();
        if(!SystemsValid()||!Drive.Valid()||Table==null||Table.Length!=1360||Model<0||Model>3||Turbo<0||Turbo>2)return false;
        if(Build==null?Serial!=0:Serial<1||Serial>1000000||!Build.Valid())return false;
        if(!(BoostLimit>=5&&BoostLimit<=18&&Proportional>=0&&Proportional<=12&&Integral>=0&&Integral<=20&&Intercooler>=0&&Intercooler<=95))return false;
        for(int k=0;k<Table.Length;k++)if(!(Table[k]>=Min[k/170]&&Table[k]<=Max[k/170]))return false;
        return Idle>=650&&Idle<=1600&&Limit>=4000&&Limit<=8200&&Flow>=150&&Flow<=4000&&FittedFlow>=0&&FittedFlow<=4000&&(FittedFlow==0||FittedFlow>=150)&&Dead>=.3&&Dead<=2&&Accel>=0&&Accel<=180&&Octane>=87&&Octane<=100&&Fan>=75&&Fan<=115;
    }
    public Tune Copy(){var t=(Tune)MemberwiseClone();t.Table=(double[])Table.Clone();t.Drive=Drive.Copy();if(Build!=null)t.Build=Build.Copy();return t;}
    public double Get(int m,int i,int j){return Table[m*170+j*17+i];}
    public void Set(int m,int i,int j,double v){Table[m*170+j*17+i]=Math.Round(Clip(v,Min[m],Max[m]),m==1?2:1,MidpointRounding.AwayFromZero);}
    public double Read(int m,double x,double y){
        int i=Math.Min(15,(int)x),j=Math.Min(8,(int)y);
        return Mix(Mix(Get(m,i,j),Get(m,i+1,j),x-i),Mix(Get(m,i,j+1),Get(m,i+1,j+1),x-i),y-j);
    }
}
public class Pull {
    public List<double[]> Points=new List<double[]>();
    public double Start,Launch,HP,TQ,PeakR,MaxKR,Lean,Damage,Elapsed;
    public int Knocks,Number;
    public bool Clean,Staging=true,Tripped;
    public double PeakBoost,PeakDuty,MinRail,PeakSpeed,PeakOil;
    public Tune Tune;
}
public partial class Engine {
    public const double Dt=1.0/240;
    public Tune T;
    public Pull Run,Result;
    public bool Holding,Limit,Cut,Closed,Knock,Fan;
    public int State,Knocks,Pops,Cylinder;
    public double Time,Rpm,Map=100,Tps,Pedal,Hold=3000,Pressure=65,X,Y,
        Ect,Iat=29,Damage,Kr,Trim,Phase,Pulse,Miss,Power,Torque,Air,Pw,Duty,Spark,
        Lambda=1,Wb=1,Target=1,BaseSpark;
    public string Message="";
    double age,idleI,closedFor,film,residue,lastPop,lopePhase,roller;
    public double PopEnergy;
    double[] delay=new double[28];
    int di;
    uint seed=3421;
    public Engine(Tune t){T=t;Exhaust=24;OilTemp=Ect=t.Cold?22:87;for(int i=0;i<delay.Length;i++)delay[i]=1;}
    public Engine Snapshot(){return (Engine)MemberwiseClone();}
    static double C(double v,double a,double b){return Tune.Clip(v,a,b);}
    static double Sq(double a){return a*a;}
    double Next(){seed=unchecked(1664525*seed+1013904223);return seed/4294967296.0;}
    public void Start(){
        if(State!=0||Damage>=100)return;
        ReleaseRoll();cutDelay=Decel=0;residue=PopEnergy=0;lastPop=Time;State=1;age=closedFor=Trim=Kr=idleI=film=Pedal=0;Message="";Cut=Limit=false;
    }
    public void Stop(string reason=""){
        ReleaseRoll();Decel=0;Abort(reason);State=0;Cut=Limit=Knock=Closed=false;
    }
    public void Begin(){
        if(State!=2||Run!=null)return;
        ReleaseRoll();Holding=false;Pedal=0;Message="";Run=new Pull{Start=Time,Damage=Damage,Tune=T.Copy()};
    }
    public void Abort(string reason="Pull aborted"){Run=null;Holding=false;Pedal=0;Message=reason;}
    public const int FrameWidth=38;
    public double[] Frame(){
        return new[]{Time,Rpm,Map,Tps,Wb*14.7,Target*14.7,Wb,Spark,Kr,Power,Torque*.737562,Duty,Pw,Trim,Iat,Ect,Air,Knocks,Damage,Over?3:Limit?2:Cut?1:Rolling?4:0,Boost,Aim,WG,Spool,Charge,Exhaust,PedalPct,Correction,Gate*100,
            RailKpa,PumpUse,InletLoss,BackPressure,CamPhase,PistonSpeed,OilTemp,KnockMargin,CoolerLoss};
    }
    public void Tick(){
        if(State==0 && Rpm==0&&(!coupled||loadNm>=0)){
            CoolerLoss=KnockMargin=crankNm=Air=Duty=Pw=PumpUse=PistonSpeed=InletLoss=BackPressure=0;
            Ect+=(22-Ect)*Dt*.0035;Iat+=(24+.24*(Ect-24)-Iat)*Dt*.04;
            Thermal(false,1);Spool=Charge=Boost=Vent=Gate=shaft=WG=0;Over=false;return;}
        Time+=Dt;
        var spec=T.Spec;double size=spec.Litres/2;
        double r=Rpm,cold=C((80-Ect)/60,0,1),idle=T.Idle+cold*340;
        bool live=State==2,on=State!=0,stage=Run!=null&&Run.Staging,hold=live&&(Holding||stage);
        double set=stage?1900:Hold,req=stage?92:Pressure,demand=Run!=null?1:Pedal;
        if(hold){
            double available=100+Charge*6.895;
            double plateForMAP=-Math.Log(C((100-req*100/available-Sq(r/8000)*1.8)/87,.0001,1))*(1+r/8000)/6.5;
            demand=C(plateForMAP-.041-idleI-.02*cold-(idle-900)*.000055+(req-Map)*.004,0,1);
        }
        // Hold uses a fixed virtual pedal for each requested load. The absorber's throttle
        // servo can then trim pressure without continually moving the boost setpoint.
        PedalPct=live?100*demand:0;
        if(hold&&!stage&&T.Turbo!=0)PedalPct=C((req-20)/1.65,0,100);
        Blade=hold?100*demand:T.Read(4,Tune.Axis(Tune.R,r),Tune.Axis(Tune.PedalP,PedalPct));
        if(PedalPct<.1)Blade=0;
        UpdateRoll(r,live);
        bool idleBand=live&&demand<.02&&r<idle+520;
        if(idleBand&&!hold)idleI=C(idleI+(idle-r)*.00015*(1+T.IdleGain/100)*Dt,-.03,.09);
        double bypass=C(.041+.02*cold+(idle-900)*.000055+idleI+(idleBand&&!hold?(idle-r)*.00015*(1+T.IdleGain/100):0),.003,.16);
        double coast=live&&!hold&&demand<.01?C((r-idle-100)/500,0,1):0;
        // A closing throttle has a faster return than the opening servo.
        bool lifting=coast>0&&Blade<1;
        Tps+=(Blade-Tps)*(1-Math.Exp(-Dt/(lifting?.016:.047)));
        double plate=C(bypass*(1-.92*coast)+Tps/100,0,1);
        double goal=100-C(r/420,0,1)*(87*Math.Exp(-plate*6.5/(1+r/8000))+Sq(r/8000)*1.8);
        Induction(r,plate,live);
        GasPath(r);goal*=1+(Charge*6.895-InletLoss-CoolerLoss)/100;
        double fillTime=.039+.045*(1-plate);
        if(lifting&&goal<Map)fillTime=Math.Min(fillTime,140/Math.Max(r,1000));
        Map=C(Map+(goal-Map)*(1-Math.Exp(-Dt/fillTime)),12,T.Turbo==0?100:245);
        double p=Map;X=Tune.Axis(Tune.R,r);Y=Tune.Axis(T.Rows(0),p);
        Boost=Math.Max(0,(p-100)/6.895);
        if(Boost>T.BoostLimit){Over=true;if(Rolling)EndRoll("OVERBOOST");}
        if(Boost<T.BoostLimit-2)Over=false;
        BoostPeak=Math.Max(BoostPeak,Boost);
        // Speed-density air charge in mg per cylinder. Physical breathing is independent of the ECU map.
        double charge=p*spec.Litres*1000/spec.Count/(.287*(273.15+Iat)),air=charge*Breathing(r,p)/100;
        Air=air*r*spec.Count/120000;Target=T.Read(1,X,Y);
        double warm=1+.18*cold+.085*Math.Exp(-age/1.7);
        double fuel=charge*T.Read(0,X,Y)/100/(14.7*Target)*(1+T.Read(3,X,Y)/100)*(1+Trim/100)*warm;
        double cycle=120000/Math.Max(200,r),filmTarget=4.2*fuel;
        double wet=C((filmTarget-film)/.32*cycle/1000,-fuel*.26,fuel*.42);
        UpdateOverrun(live,r,idle);

        if(r>=T.Limit)Limit=true;
        if(r<T.Limit-155||!live)Limit=false;
        bool injecting=on&&!Over&&!Cut&&!(Limit&&T.FuelCut);
        if(injecting)film+=wet*Dt*1000/cycle;else film*=Math.Exp(-Dt/.4);
        double wanted=T.Dead+(fuel+Math.Max(0,wet)*T.Accel/100)/(T.Flow*.745/60);
        Pw=injecting?Math.Min(wanted,.97*cycle):0;Duty=100*Pw/cycle;
        double delivered=Math.Max(.1,FuelMass(cycle,p)-wet);
        Lambda=injecting?C(air/(14.7*delivered),.45,1.7):1.7;
        // Hold the recent rich load through throttle closure. The wideband is already
        // lean by the time DFCO opens a fresh path for oxygen into the exhaust.
        double rich=live&&injecting&&p>72&&r>2350?C((.987-Lambda)*5.4,0,1)*C((r-1800)/2200,0,1):0;
        residue+=(rich-residue)*Dt/(rich>residue?.083:.67);
        bool sparkCut=live&&Limit&&injecting;
        if(live&&!Rolling&&Time-lastPop>.16&&((closedFor>.051&&r>1850&&residue>.115)||sparkCut&&residue>.09)){
            Pops++;PopEnergy=C(.31+residue*.95+(sparkCut?.08:0),.28,1.15);
            lastPop=Time;residue*=sparkCut?.46:.09;
        }
        Wb+=(delay[di]-Wb)*Dt/.088;delay[di]=on?Lambda:1;di=(di+1)%delay.Length;
        Closed=T.Closed&&live&&age>3&&Ect>57&&p<72&&r<4800&&!Cut&&!Limit&&!Rolling;
        Trim=C(Trim+(Closed?((Duty>=96||PumpUse>100)&&Wb>Target?0:(Wb-Target)*62):-Trim*7)*Dt,-20,20);
        BaseSpark=T.Read(2,X,Y);
        Correction=T.Read(5,X,MapY(5));
        double mbt=T.BestSpark(X,p),spark=BaseSpark+Correction+(idleBand?C((idle-r)*.026,-7,7):0);
        // Empirical knock threshold and combustion variation, sampled each firing event.
        double ceiling=mbt+3.1+(96-Math.Min(100,p))*.26-.052*Math.Max(0,p-100)+(T.Octane-93)*.92-(Lambda-.88)*24
            -(Iat-30)*.17-Math.Max(0,Ect-95)*.25-2.6*Math.Exp(-Sq((r-4400)/1200));
        if(T.Build!=null)ceiling-=(T.Build.Compression-Blueprint.FactoryCompression[T.Model])*1.2*C((p-48)/52,0,1);
        Kr=T.Guard?Math.Max(0,Kr-Dt*1.6):0;Spark=spark-Kr-RollRetard;
        double excess=Spark-ceiling;KnockMargin=-excess;
        Miss=C(Math.Max((.72-Lambda)*4.7,(Lambda-1.14)*3.1)+Damage*.001,0,1);
        Phase+=r*Dt*spec.Count/120;
        bool cut=Limit||Cut||Over||!on;
        while(Phase>=1){
            Phase--;Cylinder=(Cylinder+1)%spec.Count;
            RollCombustion(r,cut);
            Knock=live&&!cut&&!RollSkip&&excess>Next()*.9;
            Pulse=Next()<Miss?-1:(Next()-.5)*(.08+.35*Miss+.07*(1-Math.Min(1,p/100)));
            if(live&&!cut&&T.Build!=null){
                double overlap=T.Build.Lope*C((2050-r)/1050,0,1);
                lopePhase+=2*Math.PI/spec.Count*.55;
                if(Pulse>-.9)Pulse+=overlap*(.36*Math.Sin(lopePhase)+.32*(Next()-.5)-.09);
            }
            if(Knock){
                Knocks++;if(Run!=null&&!stage)Run.Knocks++;
                if(T.Guard)Kr=Math.Min(12,Kr+1.9);
                Damage+=Math.Max(.002,Math.Pow(excess,1.65)*.006);
            }
        }
        if(cut)Knock=false;
        // Lean cycles cannot release more energy than the fuel actually delivered.
        double burn=Math.Min(1,1/Lambda)*C(1-Sq(Lambda-.89)*2.4,.15,1)*C(1-Sq(mbt-Spark)*.0013,.1,1);
        // Indicated energy per 720 degrees less friction and pumping loss. Absorber can only remove torque.
        double work=spec.Count*air*43/14.7*.432*spec.Eff/(4*Math.PI);
        double friction=size*(16+.0012*r+.00000019*r*r+8*cold+.134*Math.Max(0,100-p)+(Fan?1.4:0)+Math.Max(0,p-100)*(T.Turbo==1?.11:.055));
        friction+=BackPressure*spec.Litres/(4*Math.PI);
        double gross=live&&!cut&&!RollSkip?work*C(.46+p*.009,.5,1)*burn*(1+Pulse)*(1-Damage*.005):0;
        Torque=Tune.Mix(Torque,live?gross-friction:0,Dt/.06);Power=Torque*r/7120.91;
        double brake,inertia;
        LoadShaft(r,size,hold,stage,set,lifting,out brake,out inertia);
        crankNm=gross-friction;
        double drive=crankNm-brake;
        if(State==1){
            crankNm=size*(115-r*.17);drive=crankNm-brake;
            if(age>.46&&Miss<.85){State=2;film=filmTarget;age=0;}
            else if(age>2.2)Stop("Failed to start");
        }
        Rpm=Math.Max(0,r+drive*Dt*30/(Math.PI*inertia));
        if(!on&&Rpm<100&&!coupled){Rpm=Torque=Power=Tps=0;Map=100;}
        if(live&&Rpm<340)Stop("Engine stalled");
        if(on)age+=Dt;
        if(Ect>T.Fan)Fan=true;if(Ect<T.Fan-4)Fan=false;
        Ect+=Dt*((live?.36+Math.Max(0,Power)*.008/size:0)-(Ect-22)*(.0035+(Fan?.020:0)));
        if(T.Turbo==0)Iat+=Dt*((24+(Ect-24)*.2-Air*.054/size)-Iat)*.08;
        if(live&&!cut&&p>81&&r>2500)Damage+=Dt*(Math.Max(0,Lambda-1.02)*14+Math.Max(0,Ect-110)*.5);
        Thermal(live,size);
        if(Damage>=100){Damage=100;Stop("Engine damaged  /  Reset required");}
        if(Run!=null)Record(r,stage);
    }
    void Record(double r,bool stage){
        var u=Run;
        if(stage&&Math.Abs(r-1900)<25&&Map>86&&Time-u.Start>1){u.Staging=false;u.Launch=Time;}
        else if(!stage){
            u.PeakDuty=Math.Max(u.PeakDuty,Duty);u.MinRail=u.MinRail==0?RailKpa:Math.Min(u.MinRail,RailKpa);
            u.PeakSpeed=Math.Max(u.PeakSpeed,PistonSpeed);u.PeakOil=Math.Max(u.PeakOil,OilTemp);
            if(Over)u.Tripped=true;u.PeakBoost=Math.Max(u.PeakBoost,Boost);
            if(Lambda>1.02)u.Lean+=Dt;
            u.MaxKR=Math.Max(u.MaxKR,Kr);
            if(r>=2000&&(u.Points.Count==0||r>=u.Points[u.Points.Count-1][1]+40)){
                u.Points.Add(Frame());
                if(Power>u.HP){u.HP=Power;u.PeakR=r;}
                u.TQ=Math.Max(u.TQ,Torque*.737562);
            }
            if(r>=T.Limit-15){
                u.Damage=Damage-u.Damage;u.Clean=!u.Tripped&&u.Knocks==0&&u.Lean<.1&&u.Damage<.05;
                u.Elapsed=Time-u.Launch;Result=u;Abort(u.Clean?"Clean pull":"Review pull");
            }
        }
        if(Run!=null&&Time-u.Start>24)Abort("Pull timed out");
    }
}
}
