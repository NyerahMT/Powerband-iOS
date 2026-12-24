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

// A short pressure front excites a longer turbulent tail. No scheduled
// secondary bangs. Different bores, pipe lengths and gas temperatures shift
// the resonances. All coefficients are prepared outside the sample loop.
sealed class Afterfire {
    readonly Duct bass=new Duct(),shell=new Duct(),edge=new Duct();
    int age=19200;
    double amp,pressure,jet,decay,edgeDecay,low,hardness;
    public void Start(double energy,double random,int pipe,double length,double bore,double temp,int kind){
        double velocity=Math.Sqrt(401*(273.15+Math.Max(0,temp)*.38));
        double note=Tune.Clip(velocity/(4*length),46,138)*(1+.045*random);
        bass.Set(note,26+7*pipe);
        shell.Set(3.1*note,96+26*pipe);
        edge.Set((860+500*pipe+125*random)*65/bore,720+150*pipe);
        hardness=(kind==0?.50:kind==1?1:.77)*(.8+.24*pipe);
        amp=energy*(.88+.13*random);
        decay=Math.Exp(-1/(48000*(.067+.02*energy-.011*hardness)));
        edgeDecay=Math.Exp(-1/(48000*(.007+.007*(1-hardness*.55))));
        age=0;pressure=jet=1;low=0;
    }
    public double Next(double n){
        if(age>=19200)return 0;
        double window=Math.Min(1,age/42.0)*Math.Min(1,(19200-age)/1350.0);
        age++;
        low+=.24*(n-low);
        double body=.68*bass.Pass(n)+.34*shell.Pass(n)+.27*low;
        double bark=hardness*(.69*edge.Pass(n)+.49*(n-low));
        double sample=amp*window*(pressure*body+jet*bark);
        jet*=edgeDecay;pressure*=decay;
        return sample;
    }
}

// Fractional round-trip delay in the tail section. Smooth the read head so a
// live length edit does not click. Open-end reflections invert pressure.
sealed class Tailpipe {
    readonly double[] line=new double[2048];
    int pos;
    double lag=440,target=440,returning,color,feedback,amount;
    public void Update(double length,double bore,double temp,int pipe,bool turbo){
        target=96000*length/Math.Sqrt(401*(273.15+.36*Math.Max(0,temp)));
        color=Tune.Clip((.12+.054*pipe)*bore/65,.07,.42);
        feedback=.25+pipe*.07;
        amount=(turbo?.16:.21)+pipe*.039;
    }
    public double Pass(double source){
        lag+=.00041*(target-lag);
        int whole=(int)lag;
        double reflection=Tune.Mix(line[(pos-whole)&2047],line[(pos-whole-1)&2047],lag-whole);
        returning+=color*(reflection-returning);
        line[pos]=source-feedback*returning;pos=(pos+1)&2047;
        return source-amount*returning;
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
        double centre=Math.Max(240,e.Spool*1000/60);
        rotor.Set(centre,31+speed*66);
        blade.Set(Math.Min(10900,centre*(e.T.Turbo==1?4.1:3.6)),290+320*speed);
        port.Set(800+force*1190+speed*460,style==0?720:440);
        target=Math.Pow(speed,1.55)*(.21+.46*flow+.33*Tune.Clip(e.Charge/10,0,1));
        gate=e.Gate*speed*(.37+.63*flow);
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
    readonly Tailpipe tailpipe=new Tailpipe();
    public double TailLength=2.15;
    readonly Compressor compressor=new Compressor();
    readonly Afterfire[] bursts={new Afterfire(),new Afterfire(),new Afterfire()};
    int nextBurst;
    public int Valve;
    public double PopLevel=1,Distance=.35,Decay=.58,Body=1;
    double airLoss,airSide,smoothedDistance=.35,pipeGain=1,bodyGain=1,turboGain=.85,popGain=1,listenerRear=.87,listenerFront=1;
    public void Pop(double amp,int pipe,double bore=65,double temp=610,int kind=0){
        bursts[nextBurst].Start(amp,Noise(),pipe,TailLength,bore,temp,kind);
        nextBurst=(nextBurst+1)%bursts.Length;
    }
    public void VentNow(double amp){compressor.Open(amp);Releases++;}
}
}
