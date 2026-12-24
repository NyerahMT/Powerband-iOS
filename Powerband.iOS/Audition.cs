using System;
namespace Powerband {
// Each side owns an ECU copy, crank state, filters and delay lines. The only
// shared inputs are the script clock, hold targets and playback gain.
sealed class Audition {
    public Tune Source,Live;
    public Blueprint Recipe,Original;
    public MixPreset Mix;
    public Engine Sim;
    public readonly Motor Voice=new Motor();
    public readonly short[] Block=new short[400];
    public Motor Effect;
    readonly Engine silent=new Engine(new Tune());
    public bool Adapt=true,DriveEdited;
    public bool Edited{get{return !Original.Same(Recipe);}}
    public void Load(Tune t,MixPreset mix){
        Source=t.Copy();Live=Source.Copy();Mix=mix.Copy();
        Original=t.Build==null?Blueprint.Base(t.Model):t.Build.Copy();
        Recipe=Original.Copy();Adapt=true;DriveEdited=false;
        Restart();
    }
    public void Restart(){
        Sim=new Engine(Live);Sim.Ect=87;Sim.Start();
        for(int n=0;n<840;n++)Sim.Tick();
    }
    public void Refresh(){
        // Always rescale from the source, never from the last slider position.
        Live=Source.Copy();
        if(Edited){
            Live.Rebuild(Recipe,Source.Serial>0?Source.Serial:1);
            if(Adapt)Live.ScaleVE(Source);
        }
        Sim.T=Live;
    }
    public void CopyFrom(Audition a){
        Source=a.Source.Copy();Original=a.Original.Copy();Recipe=a.Recipe.Copy();
        Mix=a.Mix.Copy();Adapt=a.Adapt;DriveEdited=a.DriveEdited;Live=a.Live.Copy();Sim=a.Sim.Fork(Live);
    }
    public void Play(int mode,int frame,double hold,double pressure,double volume){
        if(mode==3||mode==4){
            // Dedicated effects path keeps engine pulses and their room tails out.
            if(frame%360==0){
                if(mode==3){
                    Effect.TailLength=Mix.TailLength;
                    Effect.Pop(.95,Mix.Pipe,65+Live.PipeDelta,620);
                }
                else Effect.VentNow(1);
            }
            Mix.Render(Effect,silent,Block,volume,false);return;
        }
        if((frame==0&&(mode==0||mode>=5))||(Sim.State==0&&frame%240==0))Restart();
        Sim.Pedal=0;Sim.RollKey=false;
        Sim.Holding=mode==2||mode==0&&frame>=336&&frame<1248;
        Sim.Hold=mode==2?Math.Min(hold,Live.Limit-100):Tune.Mix(1650,Live.Limit-220,Tune.Clip((frame-336)/850.0,0,1));
        Sim.Pressure=mode==2?Math.Min(pressure,Live.Turbo==0?100:210):Live.Turbo==0?100:190;
        if(mode==5){
            Sim.Holding=frame<420;
            Sim.Hold=Math.Min(5400,Live.Limit-350);Sim.Pressure=100;
        }
        if(mode==7){
            Sim.Holding=frame<300;
            Sim.Hold=Math.Min(3800,Live.Limit-600);Sim.Pressure=94;
            Sim.Pedal=frame>=300&&frame<1080?1:0;
        }
        if(mode==6){
            // Both sides approach the same virtual rolling start. An unarmed
            // side stays at cruise until both accelerate at 4.2 seconds.
            bool armed=Live.Turbo!=0&&Live.Drive.Enabled;
            Sim.Holding=frame<432||(!armed&&frame<1008);
            Sim.Hold=Math.Min(Live.Limit-350,Math.Max(3600,Live.Drive.MinSpeed+100));
            Sim.Pressure=80;
            Sim.RollKey=armed&&frame>=432&&frame<1008;
            Sim.Pedal=!Sim.Holding&&frame<1092?1:0;
        }
        Mix.Render(Voice,Sim,Block,volume,false);
    }
}
sealed class ListeningRoom {
    public readonly Audition[] Pair={new Audition(),new Audition()};
    public int Side=1,Mode,Frame;
    public bool Paused,Muted,MatchLevel;
    double energyA,energyB;
    public double GainA=1,GainB=1;
    public int Transition;
    public double Hold=3600,Pressure=150,Volume,Peak;
    public readonly double[] Scope=new double[240];
    public int Cursor;
    double blend=1;
    public bool Solo{get{return Mode==3||Mode==4;}}
    public Audition Current{get{return Pair[Side];}}
    public ListeningRoom(Session s){
        foreach(var a in Pair)a.Load(s.Banks[s.Bank],s.Sound);
        Volume=s.Volume;Muted=s.Mute;
    }
    public void Select(int mode){
        if(mode==3||mode==4)foreach(var a in Pair)a.Effect=new Motor();
        Transition++;Mode=mode;Frame=0;Paused=false;
        energyA=energyB=0;GainA=GainB=1;
    }
    public void Fill(short[] pcm){
        if(Paused){Array.Clear(pcm,0,pcm.Length);return;}
        foreach(var a in Pair)a.Play(Mode,Frame,Hold,Pressure,Muted?0:Volume);
        // A short moving RMS window for level-matched listening. Trim only
        // the louder side, never amplify a quiet tail, muted effect or noise.
        double left=0,right=0;
        for(int i=0;i<pcm.Length;i++){
            double x=Pair[0].Block[i],y=Pair[1].Block[i];
            left+=x*x;right+=y*y;
        }
        energyA+=.014*(left/pcm.Length-energyA);
        energyB+=.014*(right/pcm.Length-energyB);
        bool match=MatchLevel&&Math.Min(energyA,energyB)>3600;
        double ratio=match?Tune.Clip(Math.Sqrt(energyB/energyA),.4,2.5):1;
        GainA+=.044*(Math.Min(1,ratio)-GainA);
        GainB+=.044*(Math.Min(1,1/ratio)-GainB);
        double peak=0;
        for(int i=0;i<pcm.Length;i+=2){
            blend+=.0026*(Side-blend);
            for(int j=i;j<i+2;j++){
                pcm[j]=(short)Tune.Mix(GainA*Pair[0].Block[j],GainB*Pair[1].Block[j],blend);
                peak=Math.Max(peak,Math.Abs((int)pcm[j])/32768.0);
            }
        }
        Peak=Math.Max(peak,Peak*.973);
        Scope[Cursor]=peak;Cursor=(Cursor+1)%Scope.Length;
        Frame=(Frame+1)%(Solo?360:1800);
    }
}
public partial class Engine {
    internal Engine Fork(Tune t){
        var result=Snapshot();result.T=t;result.Firings=(Firing[])Firings.Clone();result.delay=(double[])delay.Clone();return result;
    }
}
}
