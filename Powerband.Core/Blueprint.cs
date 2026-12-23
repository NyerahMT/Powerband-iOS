using System;

namespace Powerband {
// Dimensions in mm, cam events in crank degrees at 0.050" valve lift.
// A blueprint is stored with the tune so a logged run keeps its own valve events.
public sealed class Blueprint {
    public bool Alternate;
    public double Bore,Stroke,Compression,Rotating,Intake,Exhaust,InLift,ExLift,Separation,Advance;
    public Blueprint Copy(){return (Blueprint)MemberwiseClone();}
    public double Overlap{get{return (Intake+Exhaust)*.5-2*Separation;}}
    public double ICL{get{return Separation-Advance;}}
    public double ECL{get{return Separation+Advance;}}
    public double Lope{get{return Tune.Clip((Overlap+6)/37,0,1);}}
    public double Litres(int count){return Math.PI*Bore*Bore*.25*Stroke*count/1e6;}
    internal static readonly double[] FactoryCompression={10.6,10.2,11.5,10.7};
    public static Blueprint Base(int model){
        double bore=new double[]{86,86,95,103.25}[model];
        return new Blueprint{Bore=bore,Stroke=Hardware.All[model].Litres*4e6/(Math.PI*bore*bore*Hardware.All[model].Count),
            Compression=FactoryCompression[model],Rotating=100,
            Intake=model==3?204:212,Exhaust=model==3?212:218,InLift=model==3?12:10.5,ExLift=model==3?12:10,
            Separation=115,Advance=2};
    }
    public bool Valid(){
        return Bore>=70&&Bore<=116&&Stroke>=60&&Stroke<=120&&Compression>=8&&Compression<=14&&
            Rotating>=55&&Rotating<=160&&Intake>=184&&Intake<=272&&Exhaust>=184&&Exhaust<=280&&
            InLift>=7&&InLift<=17&&ExLift>=7&&ExLift<=17&&Separation>=102&&Separation<=122&&Advance>=-10&&Advance<=12;
    }
    public bool Same(Blueprint other){
        return other!=null&&Alternate==other.Alternate&&Bore==other.Bore&&Stroke==other.Stroke&&Compression==other.Compression&&Rotating==other.Rotating&&
            Intake==other.Intake&&Exhaust==other.Exhaust&&InLift==other.InLift&&ExLift==other.ExLift&&Separation==other.Separation&&Advance==other.Advance;
    }
    // Raised-cosine lobe with exactly 1.27 mm at the specified open/close events.
    public double Lift(double angle,bool intake){
        double peak=intake?InLift:ExLift,duration=intake?Intake:Exhaust;
        double offset=Math.Abs(angle-(intake?ICL:-ECL));
        double theta=2*offset/duration*Math.Acos(2*1.27/peak-1);
        return theta>=Math.PI?0:.5*peak*(1+Math.Cos(theta));
    }
    internal Hardware Make(int model,int serial){
        var h=Hardware.All[model];var b=Base(model);
        double litres=Litres(h.Count),scale=litres/h.Litres,cr=Compression-b.Compression;
        double duration=.68*(Intake-b.Intake)+.32*(Exhaust-b.Exhaust);
        double flow=.68*(InLift-b.InLift)+.32*(ExLift-b.ExLift);
        double shift=Tune.Clip(19*duration-54*(Advance-b.Advance)+1800*(b.Stroke/Stroke-1),-1500,1600);
        double[] curve=new double[17];
        for(int i=0;i<curve.Length;i++){
            double r=Tune.R[i],high=Tune.Clip((r-1900)/4700,0,1);
            double x=Tune.Axis(Tune.R,r-shift);int j=Math.Min(15,(int)x);
            double baseline=Tune.Mix(h.VE[j],h.VE[j+1],x-j);
            // Later closing gives up low-speed trapping for high-speed filling.
            double top=duration*.16+flow*1.95+12*(b.Stroke/Stroke-1);
            double bottom=-.10*duration-11*Lope+(Advance-2)*.39;
            curve[i]=Tune.Clip(baseline+Tune.Mix(bottom,top,high),50,132);
        }
        var order=(int[])h.Order.Clone();
        if(Alternate)Array.Reverse(order,1,order.Length-1);
        double efficiency=(1-Math.Pow(Compression,-.32))/(1-Math.Pow(b.Compression,-.32));
        return new Hardware("C"+serial.ToString("00"),h.Layout,litres,h.Idle,h.Limit,
            h.Inertia*Math.Pow(scale,.72)*Rotating/100,h.Injector,h.Timing-1.1*cr,h.Eff*efficiency,curve,order);
    }
}
public partial class Tune {
    public Blueprint Build;
    public int Serial;
    Hardware custom;
    public Hardware Spec{get{return Build==null?Hardware.All[Model]:custom??(custom=Build.Make(Model,Serial));}}
    public int Id{get{return Build==null?Model*3+Turbo:11+Serial;}}
    public bool Matches(Tune t){
        return t.Model==Model&&t.Turbo==Turbo&&t.Id==Id&&(Build==null?t.Build==null:Build.Same(t.Build));
    }
    public void Rebuild(Blueprint recipe,int serial){
        Build=recipe.Copy();Serial=serial;custom=Build.Make(Model,serial);
    }
    public Tune Baseline(){
        var t=new Tune(Model,Turbo);
        if(Build!=null){var basis=t.Copy();t.Rebuild(Build,Serial);t.ScaleVE(basis);}
        return t;
    }
}
}
