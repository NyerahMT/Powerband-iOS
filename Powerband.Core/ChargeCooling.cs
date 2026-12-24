using System;
namespace Powerband {
public partial class Tune {
    // Zero offsets preserve the reference conditions of older tune files.
    public double AmbientDelta,MassDelta,DuctDelta;
    public double Ambient { get { return 24+AmbientDelta; } }
    public double CoreKg { get { return 6+MassDelta; } }
    public double FaceFlow { get { return 100+DuctDelta; } }
    public bool CoolingValid(){
        return Ambient>=-10&&Ambient<=50&&CoreKg>=2&&CoreKg<=22&&FaceFlow>=20&&FaceFlow<=180;
    }
}
public partial class Engine {
    public double CompressorTemp,CoreTemp,OutletTemp,CoreKW;
    void ChargeCooling(double efficiency){
        double ambient=T.Ambient;
        double flow=Air*.001; // total mass through the shared cooler, kg/s
        double bay=Math.Max(0,Ect-ambient);
        bool turbo=T.Turbo!=0;
        double ratio=turbo?1+Charge/14.5:1;
        double rise=(ambient+273.15)*(Math.Pow(ratio,.286)-1)/efficiency;
        CompressorTemp=ambient+rise;
        // Reference effectiveness is measured against cold metal. Increasing mass
        // flow shortens residence time. Heat rejected into the fins stays there
        // until cooling air removes it, including between consecutive pulls.
        double reference=T.Model==3?.50:.25;
        double capacity=1005*flow;
        double transfer=turbo?1-Math.Pow(1-T.Intercooler*.01,
            C(Math.Pow(reference/Math.Max(.01,flow),.24),.68,1.42)):0;
        OutletTemp=Tune.Mix(CompressorTemp,CoreTemp,transfer);
        CoreKW=capacity*(CompressorTemp-OutletTemp)/1000;
        double size=Math.Pow(T.CoreKg/6,.66);
        double speed=(CellFan?1.0:State==2?.36:.025)*T.FaceFlow*.01;
        double rejection=size*(32+3100*Math.Pow(speed,.78));
        double soak=5*(ambient+.38*bay-CoreTemp);
        CoreTemp+=Dt*(1000*CoreKW+soak-rejection*(CoreTemp-ambient))/(900*T.CoreKg);
        // The manifold warms a slow stream more than a full-load charge. Model
        // transport and sensor response separately from the core's heat storage.
        double wall=ambient+bay*(CellFan?.42:.62);
        double port=Tune.Mix(OutletTemp,wall,.36/(1+flow*52));
        Iat+=Dt*(port-Iat)/(State==0?8:.18+.85/(1+flow*36));
    }
}
}
