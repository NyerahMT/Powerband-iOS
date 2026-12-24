using System;
using System.Drawing;
namespace Powerband {
partial class Garage {
    bool mapInspector=true;
    int compareMap;
    static readonly double[] DeltaRange={10,.08,8,12,15,5,4,15};
    static Color DifferenceColor(double amount){
        double f=Math.Sqrt(Math.Abs(Tune.Clip(amount,-1,1)));
        Color end=amount<0?Hex(0x255499):Hex(0xa64923);
        return Color.FromArgb((int)Tune.Mix(39,end.R,f),(int)Tune.Mix(46,end.G,f),(int)Tune.Mix(55,end.B,f));
    }
    string CellValue(double v){return v.ToString(map==1?"F3":"0.#");}
    string CellDelta(double v){return v.ToString(map==1?"+.000;-.000;0":"+0.#;-0.#;0");}
    void Inspector(){
        var t=q.T;var other=session.Banks[1-session.Bank];
        string otherName=session.Bank==0?"B":"A";
        string unit=map==5?" °C":map>=4?"%":" kPa";
        string row=t.Rows(map)[by]+unit;
        double v=t.Get(map,bx,by),refValue=other.Get(map,bx,by);
        TextAt("Map tools",33,694,16,White,1);
        Options(new[]{"Values","Δ bank "+otherName,"Δ stock"},compareMap,144,679,266,k=>compareMap=k);
        Btn("Live trace",L-99,679,99,31,()=>{compareMap=0;mapInspector=false;},2);
        TextAt("Cursor    /    "+Tune.R[bx]+" rpm    /    "+row,34,739,14,Muted);
        TextAt(CellValue(v),34,770,31,White,2);
        TextAt("Stock   "+CellValue(stock.Get(map,bx,by)),130,760,14,Gold,1);
        TextAt("Bank "+otherName+"   "+CellValue(refValue),130,781,14,Blue,1);
        Btn("−",273,733,38,34,()=>Edit("fine",-1));
        TextAt(map==1?"0.001":"0.1",339,750,13,Teal,3,1);
        Btn("+",367,733,38,34,()=>Edit("fine",1));
        TextAt(padOnline?"Right stick  ↑ ↓":"Shift + wheel",339,783,13,Muted,0,1);
        Btn("Add offset",33,807,109,36,()=>Input("Add signed offset",value=>Edit("offset",value),-200,200));
        Btn("Blend 2D",151,807,110,36,()=>Edit("surface"),0,RightCell>LeftCell&&TopCell>BottomCell&&(RightCell-LeftCell>1||TopCell-BottomCell>1));
        Btn("Copy from "+otherName,270,807,135,36,()=>Edit("other"));
        Line(425,684,425,846,LineColor);
        TextAt(row+"   /   RPM slice",445,695,15,White,1);
        TextAt("Current",L-354,695,13,Teal,1);TextAt("Bank "+otherName,L-267,695,13,Blue,1);TextAt("Stock",L-187,695,13,Gold,1);
        float left=496,right=L-15,top=730,bottom=823;
        double min=Tune.Max[map],max=Tune.Min[map];
        Tune[] curves={stock,other,t};
        foreach(var tune in curves)for(int i=0;i<17;i++){
            double n=tune.Get(map,i,by);
            min=Math.Min(min,n);max=Math.Max(max,n);
        }
        double pad=Math.Max((max-min)*.12,map==1?.005:.5);min-=pad;max+=pad;
        Func<double,float> px=r=>left+(right-left)*(float)Tune.Clip((r-600)/7400,0,1);
        Func<double,float> py=n=>bottom-(bottom-top)*(float)((n-min)/(max-min));
        Box(left,top,right-left,bottom-top,Ink,3);
        Box(px(Tune.R[LeftCell])-3,top,px(Tune.R[RightCell])-px(Tune.R[LeftCell])+6,bottom-top,Color.FromArgb(40,Teal));
        for(int i=0;i<=2;i++){
            double n=Tune.Mix(min,max,i*.5);
            Line(left,py(n),right,py(n),LineColor);
            TextAt(CellValue(n),left-8,py(n),12,Muted,3,2);
        }
        foreach(int r in new[]{600,2000,4000,6000,8000}){
            Line(px(r),top,px(r),bottom,LineColor);
            TextAt(r.ToString(),px(r),841,12,Muted,3,1);
        }
        if(q.State==2)Line(px(q.Rpm),top,px(q.Rpm),bottom,Red,1.6f);
        for(int k=0;k<curves.Length;k++){
            var curve=curves[k];var color=k==0?Gold:k==1?Blue:Teal;
            for(int i=0;i<17;i++){
                float a=px(Tune.R[i]),b=py(curve.Get(map,i,by));
                if(i>0)Line(px(Tune.R[i-1]),py(curve.Get(map,i-1,by)),a,b,color,k==2?2.2f:1.4f);
                if(k==2)Circle(a,b,i==bx?4.5f:2.3f,i==bx?White:color);
            }
        }
        Hit(left,top,right-left,bottom-top,delegate{
            follow=false;ax=bx=(int)Math.Round(Tune.Axis(Tune.R,600+7400*(mx-left)/(right-left)));ay=by;
        });
    }
}
}
