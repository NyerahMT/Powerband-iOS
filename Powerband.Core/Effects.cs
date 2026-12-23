using System;
namespace Powerband {
// Two-pole bandpass, driven by independent turbulent noise. Coefficients are
// calculated once per PCM block; the filter state survives shaft-speed changes.
sealed class Duct {
    double a,b,g,y,z;
    public void Set(double hz,double width){
        double radius=Math.Exp(-Math.PI*width/48000);
        a=2*radius*Math.Cos(Math.PI*hz/24000);
        b=-radius*radius;
        g=Math.Sqrt(1-radius*radius)*Math.Sin(Math.PI*hz/24000);
    }
    public double Pass(double x){
        double r=g*x+a*y+b*z;z=y;y=r;return r;
    }
}

// Separate from the normal cylinder IR. A pressure wave excites the exhaust,
// followed by a slower low-frequency decay and small pockets of burning fuel.
sealed class Afterfire {
    int age=48000,second,third;
    double amp,body,pressure,crack,boom,metal,low,high,pitch,drop,scatter;
    public void Start(double energy,double random,int pipe){
        age=0;second=(int)(1900+510*random);third=(int)(4320-850*random);
        amp=energy;pitch=(74+11*random+pipe*5)*Math.PI/24000;
        scatter=.26+.12*random;
        drop=1.45;pressure=1;crack=1;
    }
    public double Next(double n){
        if(age>=19200)return 0;
        if(age==second||age==third){
            pressure+=scatter;crack+=scatter*1.4;scatter*=.44;
        }
        double attack=Math.Min(1,age/53.0);
        double envelope=attack*Math.Min(1,(19200-age)/800.0);
        age++;
        body+=(pressure-body)*.022;
        boom+=pitch*(1+drop);
        metal+=pitch*(2.7+drop*1.7);
        high+=.39*(n-high);low+=.029*(high-low);
        double thud=body*(.74*Math.Sin(boom)+.26*Math.Sin(metal)+1.57*low);
        double bark=crack*(.72*high+1.65*low);
        pressure*=.999713;crack*=.99892;drop*=.9989;
        return envelope*amp*(thud+bark);
    }
}
sealed class Compressor {
    readonly Duct rotor=new Duct(),blade=new Duct(),port=new Duct();
    double level,target,gate,breath,hp,lp,phase,vent,force,releaseRate,bladeLevel;
    int type;
    public void Open(double energy){
        force=Math.Max(force,energy);
        if(vent<.04)phase=0;
    }
    public void Update(Engine e,int style){
        type=style;
        double speed=Tune.Clip(e.Spool/165,0,1);
        double flow=Tune.Clip(e.Air/(e.T.Model==3?390:200),0,1);
        // Shaft order and housing resonance have different bandwidths. The
        // narrow peak recedes as the throttle closes while the rotor coasts.
        double centre=390+e.Spool*14.6;
        rotor.Set(centre,31+speed*66);
        blade.Set(1100+e.Spool*24,220+140*speed);
        port.Set(800+force*1190+speed*460,style==0?720:440);
        target=Math.Pow(speed,1.55)*(.21+.46*flow+.33*Tune.Clip(e.Charge/10,0,1));
        gate=e.Gate*speed;
        releaseRate=2*Math.PI*(6+force*12)/48000;
        bladeLevel=e.T.Turbo==2?.047:.063;
    }
    public double Sample(double n){
        if(target<.00001&&level<.00001&&force<.00001&&vent<.00001)return 0;
        level+=.0011*(target-level);
        lp+=.49*(n-lp);hp+=.095*(lp-hp);
        breath+=.025*(lp-breath);
        double whoosh=lp-breath;
        double compressor=level*(rotor.Pass(n)*bladeLevel+blade.Pass(n)*.057+.158*whoosh);
        double bypass=port.Pass(n);
        vent+=.006*(force-vent);
        force*=type==0?.99984:type==1?.999897:.99991;
        phase+=releaseRate;
        double pulse=type==2?.16+.84*Math.Pow(.5+.5*Math.Cos(phase),2):1;
        double valve=type==0?.57*hp+.21*bypass:.48*whoosh+.24*bypass;
        return compressor+gate*(.17*hp+.056*whoosh)+valve*vent*pulse;
    }
}
public partial class Motor {
    readonly Compressor compressor=new Compressor();
    readonly Afterfire[] bursts={new Afterfire(),new Afterfire(),new Afterfire()};
    int nextBurst;
    public int Valve;
    public double PopLevel=1,Distance=.35,Decay=.58,Body=1;
    double airLoss,airSide,smoothedDistance=.35,pipeGain=1,bodyGain=1,turboGain=.85,popGain=1,listenerRear=.87,listenerFront=1;
    public void Pop(double amp,int pipe){
        bursts[nextBurst].Start(amp,Noise(),pipe);
        nextBurst=(nextBurst+1)%bursts.Length;
    }
    public void VentNow(double amp){compressor.Open(amp);Releases++;}
}
}
