using System;
namespace Powerband {
// At 20 Hz allow for exhaust transport and transient fuel film before accumulating error.
// Include short-term correction: closed-loop lambda can look perfect on a miscalibrated VE cell.
public sealed class CellStats {
    public readonly int[] Knock=new int[170];
    public readonly double[] Hits=new double[170];
    public readonly double[] Sum=new double[170];
    int last=-1,dwell,events;
    double lastRpm,lastMap;
    public double Error(int n){return Hits[n]>0?Sum[n]/Hits[n]:0;}
    public void Sample(Engine e){
        int n=(int)Math.Round(e.Y)*17+(int)Math.Round(e.X);
        if(e.Knocks>events)Knock[n]+=e.Knocks-events;
        events=e.Knocks;
        bool steady=e.State==2&&!e.Rolling&&!e.Limit&&!e.Cut&&!e.Over&&e.Kr<.1&&e.Miss<.01&&
            e.Ect>=80&&e.Time>5&&e.Duty<95&&e.PumpUse<98&&e.CutFraction==0&&e.Decel<.01&&Math.Abs(e.Trim)<19.5&&Math.Abs(e.Map-lastMap)<1.5&&Math.Abs(e.Rpm-lastRpm)<50;
        dwell=n==last&&steady?dwell+1:0;
        last=n;lastMap=e.Map;lastRpm=e.Rpm;
        if(dwell<18)return;
        double pct=100*((e.Wb/e.Target)*(1+e.Trim/100)-1);
        if(Math.Abs(pct)>25)return;
        // Apportion each sample to the same four cells the ECU interpolated.
        int col=Math.Min(15,(int)e.X),row=Math.Min(8,(int)e.Y);
        for(int i=col;i<=col+1;i++)for(int j=row;j<=row+1;j++){
            double w=(1-Math.Abs(e.X-i))*(1-Math.Abs(e.Y-j));
            int k=j*17+i;
            Hits[k]+=w;Sum[k]+=pct*w;
        }
    }
    public void Clear(int currentKnocks){
        Array.Clear(Hits,0,170);Array.Clear(Sum,0,170);Array.Clear(Knock,0,170);
        last=-1;events=currentKnocks;dwell=0;
    }
}
partial class Garage {
    readonly CellStats cells=new CellStats();
    bool showErrors,showKnock;
    int nextModel,nextTurbo;
    void ClearCells(){cells.Clear(engine.Knocks);}
    void FitSelection(){
        if(!Editable())return;
        var t=engine.T.Copy();int updated=0;
        for(int i=LeftCell;i<=RightCell;i++)for(int j=BottomCell;j<=TopCell;j++){
            int n=17*j+i;
            if(cells.Hits[n]<10||cells.Knock[n]>0)continue;
            double pct=Tune.Clip(cells.Error(n)*.7,-8,8);
            t.Set(0,i,j,t.Get(0,i,j)*(1+pct/100));updated++;
        }
        if(updated==0){Notice("Need 10 weighted samples. Hold a warm, knock-free cell with fuel headroom.");return;}
        Snapshot();Change(t);showErrors=false;map=0;
        Notice("Updated "+updated+" VE cell(s). Tap Undo to revert.");
    }
    void Configure(){
        if(!Editable())return;
        nextModel=engine.T.Model;nextTurbo=engine.T.Turbo;panel="hardware";
    }
    void Install(int model,int turbo,Tune wanted=null){
        if(!Editable())return;
        if(engine.T.Id!=(wanted==null?model*3+turbo:wanted.Id)){
            session.Switch(model,turbo,wanted);undo.Clear();redo.Clear();Lift();
            engine=new Engine(session.Banks[session.Bank]);stock=engine.T.Baseline();
            samples.Clear();frozen=null;ClearCells();motor=new Motor();paused=false;map=0;tab=0;
            follow=showErrors=showKnock=false;ax=bx=10;ay=by=turbo==0?8:5;
            Dirty();Notice(engine.T.Spec.Name+"  /  "+engine.T.Kit+" installed. Tap Start engine.");
        }
        panel="";
    }
}
}
