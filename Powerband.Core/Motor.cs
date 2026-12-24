using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Diagnostics;
using System.Reflection;

namespace Powerband {
// The audio clock owns the physics step. One 200-frame buffer equals one 240 Hz tick.
// Place each firing event at the exact fractional crank crossing inside its buffer.
public partial class Motor {
    const double Rate=48000, Tau=2*Math.PI;
    readonly double[][] ir=new double[4][];
    readonly double[] gain=new double[3],ring=new double[32768];
    readonly double[] bias={1,1.05,.99,.96,1.02,.97,1.04,.95},header={.0002,.00032,.00008,.00058,.00041,.00018,.00060,.00015};
    int index,seed=7942,knocks,pops;
    double rpm,load,open,active,low,dc,hiss,air,chamber,tick,hit,bell,rev,rotation,volume;
    Engine lastEngine;
    public int Fires;
    public Motor(){
        using(var reader=new BinaryReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("motor.pcm"))){
            for(int i=0;i<4;i++){
                int n=reader.ReadInt32();ir[i]=new double[n];double sum=0;
                for(int j=0;j<n;j++){double v=reader.ReadInt16()/32768.0;ir[i][j]=v;sum+=v*v;}
                if(i<3)gain[i]=Math.Sqrt(14/sum);
            }
        }
    }
    double Noise(){uint x=(uint)seed;x^=x<<13;x^=x>>17;x^=x<<5;seed=(int)x;return seed/2147483648.0;}
    readonly DynoRoom space=new DynoRoom();
    readonly double[] side=new double[32768];
    double sideLow,sideDc,bay,tail,fan,whir,noiseLP,swell,storedBoost;
    public int LastBank,Releases;
    public double Room=.58,TurboLevel=.72,DecelLevel=1;
    double coastGain,coastAir;
    public int Mic;
    void Excite(int pipe,double amp,double lag,double stretch,double pan=0){
        var a=ir[pipe];double scale=gain[pipe]*amp,step=44100/Rate/stretch;
        int j=index+(int)(lag*Rate);
        for(double u=0;u<a.Length-1;u+=step){
            int i=(int)u,k=(j++)&32767;
            double v=scale*(a[i]+(a[i+1]-a[i])*(u-i));
            ring[k]+=v;side[k]+=v*pan;
        }
    }
    readonly double[] intakeWave=new double[256];
    int waveIndex;
    void Fire(Engine e,int pipe,Firing eventData){
        Fires++;
        var spec=e.T.Spec;
        int id=spec.Order[eventData.Cylinder]-1;
        int bank=spec.Split?(id%2==0?-1:1):0;
        LastBank=bank;
        double rough=Math.Min(.19,Math.Abs(e.Lambda-.93)*.24+.012+.026*(1-load));
        double power=(.19+.83*load+.013*e.Boost)*bias[id]*(1+Noise()*rough)*Math.Sqrt(4.0/spec.Count);
        double length=e.T.Model==3?1.25:e.T.Model==1?1.07:e.T.Model==2?.96:1;
        power*=Tune.Clip(1+eventData.Variation*.85,.36,1.55);
        // Charge mass governs pulse strength. Cam timing and bore change
        // spectral width. Keep the actual firing order and bank spacing.
        double cylinder=e.Air*120/Math.Max(400,e.Rpm)/spec.Count;
        power*=Tune.Clip(.81+.34*cylinder/(spec.Litres/spec.Count),.78,1.38);
        length*=Math.Pow((65+e.T.PipeDelta)/65,.19)*(1+.0016*e.CamPhase);
        if(e.T.Build!=null){
            power*=Math.Pow(spec.Litres/Hardware.All[e.T.Model].Litres,.31);
            length*=Math.Pow(spec.Litres/Hardware.All[e.T.Model].Litres,.18)*(1+.095*e.T.Build.Lope);
            power*=1+e.T.Build.Lope*.13*Noise();
        }
        double lag=header[id]+.42/Math.Sqrt(401*(273.15+e.Exhaust))+Math.Min(.002,Math.Max(0,(30-e.Spark)*.000023))+.000095*Noise();
        if(spec.Split)lag+=bank*(spec.Count==8?.00053:.00031)+.00053;
        double pan=bank*.35+(id-(spec.Count-1)*.5)*.028;
        tick=.022+.036*load+(e.State==1?.1:0);
        // With injectors off the rotating engine still pumps through the
        // valves and headers. Use the same crank crossings, bank and pipe.
        if(e.State==2&&coastGain>.002){
            double pump=coastGain*(.20+.14*rpm/8000)*bias[id]*Math.Sqrt(4.0/spec.Count);
            double path=length*(1.16+.018*Noise()+bank*.025);
            Excite(0,pump*(pipe==0?1:.73),lag+.00048,path,pan);
            if(pipe!=0)Excite(pipe,.55*pump,lag,path*.91,pan);
        }
        if(eventData.Lit){
            double amp=power*(1.18-rpm*.000053)*(e.T.Turbo==0?1:.79+.14*e.Gate);
            // Late ignition leaves more energy at exhaust opening.
            double late=Tune.Clip((e.T.BestSpark(e.X,e.Map)-e.Spark)/35,0,1);
            amp*=1+.16*late-.14*e.Miss;
            double width=length*(1+.09*late)*(1+Noise()*.013+(1-load)*.035+bank*.03);
            // Street provides low-end body for the two brighter pipe responses too.
            if(pipe!=0)Excite(0,.39*amp,lag+.00048,width,pan);
            Excite(pipe,amp*(pipe==0?1:.82),lag,width,pan);
            chamber+=.09+.20*load;
        }else if(e.State!=0){
            Excite(0,e.RollSkip?.13+.09*load:.06+.06*load,lag,1.2*length,pan);
        }
    }
    public void Block(Engine e,short[] pcm,int pipe,double mix,double level,bool paused){
        if(paused){Array.Clear(pcm,0,pcm.Length);volume=0;return;}
        if(e!=lastEngine){
            lastEngine=e;knocks=e.Knocks;pops=e.Pops;
            swell=e.Vent;storedBoost=e.Charge;
        }
        int count=e.T.Spec.Count,eventIndex=0;
        double inc=e.Rpm*count/(120*Rate);
        e.Tick();
        if(e.Knocks>knocks)hit=.24;
        if(e.Pops>pops)Pop(e.PopEnergy,pipe,65+e.T.PipeDelta,e.Exhaust,e.BurstType);
        tailpipe.Update(TailLength,65+e.T.PipeDelta,e.Exhaust,pipe,e.T.Turbo!=0);
        knocks=e.Knocks;pops=e.Pops;
        double demand=Tune.Clip((e.Map-14)/84,0,1),lit=e.State==2&&!e.Cut&&!e.Over&&!e.RollSkip?(1-e.Miss)*(1-e.CutFraction):0;
        double coastTarget=e.Decel*DecelLevel*(e.Cut?1:.76);
        double blower=(e.CellFan?.32:0)+(e.Fan?.34:0)+(e.Run!=null||e.Holding&&e.State==2?.48:0);
        storedBoost=Math.Max(storedBoost*.975,e.Charge);
        if(e.Vent>.53&&swell<=.53)VentNow(Tune.Clip(Math.Sqrt(storedBoost/9),.18,1.22));
        swell=e.Vent;
        compressor.Update(e,Valve);
        double room=Room*(Mic==0?1:Mic==1?.56:.62)*(.61+Distance*.93);
        space.Decay=Decay;
        int echo=(int)Math.Round(2*(360+e.T.RunnerDelta)*.001*Rate/Math.Sqrt(401*(273.15+e.Iat)));
        double restriction=1/(1+.006*Math.Max(0,e.BackPressure));
        for(int i=0;i<pcm.Length;i+=2){
            rpm+=(e.Rpm-rpm)*.00174;
            open+=(.01*e.Tps-open)*.00174;load+=(demand-load)*.00174;active+=(lit-active)*.00347;
            volume+=(level-volume)*.003;
            coastGain+=(coastTarget-coastGain)*.0012;
            double speed=rpm/8000;
            rev+=inc;if(rev>=36)rev-=36;
            rotation+=2*inc/count;if(rotation>=1)rotation-=1;
            while(eventIndex<e.FiringCount&&e.Firings[eventIndex].Sample<=i/2)
                Fire(e,pipe,e.Firings[eventIndex++]);
            double f=rev*Tau,n=Noise(),motion=Math.Min(1,rpm/270);
            double raw=ring[index],st=side[index];ring[index]=side[index]=0;
            dc+=(raw-dc)*175/Rate;low+=(raw-dc-low)*(7000+load*22000)/Rate;
            sideDc+=(st-sideDc)*175/Rate;sideLow+=(st-sideDc-sideLow)*.36;
            var a=ir[3];double t=rev*a.Length/36;int j=(int)t;
            double body=a[j]+(a[(j+1)%a.Length]-a[j])*(t-j);
            pipeGain+=.003*(mix-pipeGain);
            bodyGain+=.002*(Body-bodyGain);
            turboGain+=.002*(TurboLevel-turboGain);
            popGain+=.002*(PopLevel-popGain);
            double burst=bursts[0].Next(n)+bursts[1].Next(n)+bursts[2].Next(n);
            double exhaust=low*1.37+bodyGain*body*(.075+.162*load)*active+popGain*burst;
            hiss+=(n-hiss)*.27;air+=(hiss-air)*.08;chamber*=1-500/Rate;
            double induction=(Math.Sin(f-.8)+.41*Math.Sin(f*2+.7)+.26*Math.Sin(f*3.5))*(.03+.069*load)*active+
                air*(open*.34+.03+chamber)*motion;
            double crank=Tau*rotation;
            // Resonant motor braking follows falling crank speed and fades
            // through idle. This path is independent of afterfire volume.
            coastAir+=.044*(hiss-coastAir);
            if(coastGain>.0001){
                exhaust+=coastGain*(.135*bodyGain*body+.056*Math.Sin(f-.32)+.028*Math.Sin(2*f+.51));
                induction+=coastGain*(.14*coastAir+.024*speed*Math.Sin(crank*16));
            }
            double mech=(Math.Sin(crank)*.017+Math.Sin(crank*12)*.007+Math.Sin(crank*22)*.004+.03*hiss*speed)*motion+(n-hiss)*tick;
            bell+=Tau*6380/Rate;if(bell>=Tau)bell-=Tau;
            mech+=Math.Sin(bell)*hit;
            if(e.State==1)mech+=.046*Math.Sin(crank*50)*motion+.055*hiss;
            hit*=1-180/Rate;tick*=1-1450/Rate;
            double turbo=turboGain*compressor.Sample(Noise());
            fan+=(blower-fan)*.00004;noiseLP+=(Noise()-noiseLP)*.063;
            whir+=Tau*(47+fan*59)/Rate;if(whir>=Tau)whir-=Tau;
            double wind=fan*(noiseLP*.078+.007*Math.Sin(whir));
            // Open runner reflection, round-trip delay follows air temperature.
            double returned=intakeWave[(waveIndex-echo)&255];
            intakeWave[waveIndex]=induction-.38*returned;
            waveIndex=(waveIndex+1)&255;
            induction-=returned*(.08+.23*open);
            double source=tailpipe.Pass(exhaust)*pipeGain*restriction,engine=induction*(2-pipeGain)+turbo+mech;

            bay+=(engine-bay)*.48;tail+=(source-tail)*.21;
            double l,r;
            space.Mix(source+.72*engine+wind,room,out l,out r);
            listenerRear+=.002*((Mic==1?1.08:Mic==2?.35:.87)-listenerRear);
            listenerFront+=.002*((Mic==1?.42:Mic==2?1.6:1)-listenerFront);
            smoothedDistance+=.001*(Distance-smoothedDistance);
            double direct=listenerRear*source+listenerFront*engine+wind;
            double width=sideLow*pipeGain*listenerRear+bay*.15-tail*.054;
            double absorb=.82-.68*smoothedDistance;
            airLoss+=absorb*(direct-airLoss);airSide+=absorb*(width-airSide);
            direct=airLoss*(1.11-.48*smoothedDistance);
            width=airSide*(1-.35*smoothedDistance);
            pcm[i]=(short)(Math.Tanh((direct+l+width)*1.23)*28800*volume);
            pcm[i+1]=(short)(Math.Tanh((direct+r-width)*1.23)*28800*volume);
            index=(index+1)&32767;
        }
    }
}


}
