using System;
using System.IO;
using System.Drawing;


using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;


namespace Powerband {
partial class Garage {
    readonly object gate=new object();
    Session session=new Session();
    Motor motor=new Motor();
    Engine engine,q;

    readonly List<double[]> samples=new List<double[]>();
    double[][] trace,points,frozen;

    readonly Stack<Tune> undo=new Stack<Tune>(),redo=new Stack<Tune>();
    Tune stock=new Tune();
    bool checking,paused,wHeld,dragGrid,follow,dirty,quitting,skipLoad;
    int step,tab,map,bankRun,compare=-1,channelSet,span=15;
    int ax=10,ay=8,bx=10,by=8;
    double blip;
    string banner="",panel="",typed="",inputName="";
    DateTime hide,saveAt;
    Action<double> commit;
    string returnPanel="",numberHint="Type a number";
    double numberMin,numberMax;
    Action<float> slide;
    public Garage(bool test){
        checking=test;
        var savePath=File.Exists(Session.FileName)?Session.FileName:File.Exists(Session.Third)?Session.Third:File.Exists(Session.Previous)?Session.Previous:Session.Legacy;
        if(!test&&File.Exists(savePath)){
            try{var v=Session.Read<Session>(savePath);if(!v.Valid())throw new InvalidDataException();session=v;}
            catch{skipLoad=true;Notice("Save unreadable. Export tunes manually. Original file preserved.");}
        }
        engine=new Engine(session.Banks[session.Bank]);stock=engine.T.Baseline();
        compare=ReferenceIndex(-1);
    }
    object previousPath;
    int previousTransition;
    short lastLeft,lastRight;
    // Bridge the first four milliseconds of a pause, replacement engine or
    // transport jump. Ordinary blocks and A/B fades pass through untouched.
    void Bridge(short[] pcm,object path,int transition){
        if(previousPath!=path||previousTransition!=transition){
            for(int i=0;i<pcm.Length;i+=2){
                double t=(double)i/(pcm.Length-2);t=t*t*(3-2*t);
                pcm[i]=(short)Tune.Mix(lastLeft,pcm[i],t);
                pcm[i+1]=(short)Tune.Mix(lastRight,pcm[i+1],t);
            }
            previousPath=path;previousTransition=transition;
        }
        lastLeft=pcm[pcm.Length-2];lastRight=pcm[pcm.Length-1];
    }
    void Fill(short[] pcm){
        lock(gate){
            if(studio!=null){
                studio.Fill(pcm);Bridge(pcm,studio,studio.Paused?-1:studio.Transition);return;
            }
            bool active=engine.State>0||engine.Rpm>0;
            session.Sound.Render(motor,engine,pcm,session.Mute?0:session.Volume,paused);
            
            Bridge(pcm,motor,paused?-1:0);
            if(!paused&&active&&++step%12==0){
                cells.Sample(engine);samples.Add(engine.Frame());if(samples.Count>1200)samples.RemoveAt(0);
            }
        }
    }
    void Notice(string s){banner=s;hide=DateTime.UtcNow.AddSeconds(3.2);}
    void Dirty(){dirty=true;saveAt=DateTime.UtcNow.AddMilliseconds(600);}
    void Save(){
        if(checking||skipLoad)return;
        try{Directory.CreateDirectory(Session.Root);Session.Write(Session.FileName,session);dirty=false;}
        catch(Exception e){Notice("Save failed: "+e.Message);saveAt=DateTime.UtcNow.AddSeconds(15);}
    }
    void Finish(){
        viewingRun=false;
        var u=engine.Result;engine.Result=null;u.Number=++session.Seq;
        session.Runs.Insert(0,u);if(session.Runs.Count>20)session.Runs.RemoveAt(ReferenceIndex(-1)==20?19:20);
        if(u.Clean)session.Best=Math.Max(session.Best,u.HP);
        bankRun=0;compare=ReferenceIndex(session.Runs.Count>1?1:-1);Dirty();
        Notice("Run "+u.Number+"   /   "+u.HP.ToString("0.0")+" hp   /   "+(u.Clean?"Clean":u.Knocks+" knock events"));
    }
    int ReferenceIndex(int fallback){
        int found=session.Runs.FindIndex(p=>p.Number==session.Reference&&session.Reference>0);
        return found>=0?found:fallback;
    }
    void Lift(){engine.ReleaseRoll();wHeld=false;blip=0;engine.Pedal=0;}
    void Ignite(){
        paused=false;Lift();
        if(engine.State==0){if(engine.Damage>=100)Notice("Reset the engine first");else engine.Start();}
        else engine.Stop();
    }
    void Sweep(){
        if(engine.Run!=null){engine.Abort();return;}
        if(engine.State!=2){Notice("Start the engine first");return;}
        paused=false;Lift();panel="";slide=null;engine.Begin();tab=1;compare=ReferenceIndex(session.Runs.Count>0?0:-1);
    }
    void Reset(){Lift();ClearCells();viewingRun=false;motor=new Motor();engine=new Engine(engine.T){CellFan=engine.CellFan};samples.Clear();frozen=null;Notice("Engine reset. Tune retained.");}
    void Pause(){paused=!paused;Lift();}
    bool Editable(){
        if(engine.Run==null)return true;Notice("Finish or abort this pull before editing");return false;
    }
    void Bank(){
        if(!Editable())return;
        engine.ReleaseRoll();ClearCells();session.Bank=1-session.Bank;engine.T=session.Banks[session.Bank];undo.Clear();redo.Clear();Dirty();
    }
    void Change(Tune t){
        engine.ReleaseRoll();ClearCells();engine.T=session.Banks[session.Bank]=t;Dirty();
    }
    void Snapshot(){
        if(undo.Count>=100){var keep=undo.Take(80).Reverse().ToArray();undo.Clear();foreach(var t in keep)undo.Push(t);}
        undo.Push(engine.T.Copy());redo.Clear();ClearCells();
    }
    void Back(bool forward){
        var src=forward?redo:undo;var dst=forward?undo:redo;
        if(Editable()&&src.Count>0){dst.Push(engine.T.Copy());Change(src.Pop());}
    }
    int LeftCell{get{return Math.Min(ax,bx);}}int RightCell{get{return Math.Max(ax,bx);}}
    int BottomCell{get{return Math.Min(ay,by);}}int TopCell{get{return Math.Max(ay,by);}}
    void Edit(string op,double arg=0){
        if(showErrors||showKnock||!Editable())return;
        if(op=="surface"&&(RightCell==LeftCell||TopCell==BottomCell))return;
        var a=engine.T;var t=a.Copy();int clipped=0,changes=0;
        var other=session.Banks[1-session.Bank];
        for(int i=LeftCell;i<=RightCell;i++)for(int j=BottomCell;j<=TopCell;j++){
            double v=a.Get(map,i,j);
            if(op=="set")v=arg;
            if(op=="offset")v+=arg;
            if(op=="fine")v+=arg*(map==1?.001:.1);
            if(op=="other")v=other.Get(map,i,j);
            if(op=="stock")v=stock.Get(map,i,j);
            if(op=="surface"){
                double u=(Tune.R[i]-Tune.R[LeftCell])/(Tune.R[RightCell]-Tune.R[LeftCell]);
                double w=(a.Rows(map)[j]-a.Rows(map)[BottomCell])/(a.Rows(map)[TopCell]-a.Rows(map)[BottomCell]);
                double bottom=Tune.Mix(a.Get(map,LeftCell,BottomCell),a.Get(map,RightCell,BottomCell),u);
                double top=Tune.Mix(a.Get(map,LeftCell,TopCell),a.Get(map,RightCell,TopCell),u);
                v=Tune.Mix(bottom,top,w);
            }
            if(op=="step")v+=arg*(map==1?.01:1);
            if(op=="scale")v*=1+arg/100;
            if(op=="smooth"){
                double s=0;int n=0;
                if(i>0){s+=a.Get(map,i-1,j);n++;}if(i<16){s+=a.Get(map,i+1,j);n++;}
                if(j>0){s+=a.Get(map,i,j-1);n++;}if(j<9){s+=a.Get(map,i,j+1);n++;}
                v=Tune.Mix(v,s/n,.6);
            }
            if(op=="rpm"&&RightCell>LeftCell)v=Tune.Mix(a.Get(map,LeftCell,j),a.Get(map,RightCell,j),(Tune.R[i]-Tune.R[LeftCell])/(Tune.R[RightCell]-Tune.R[LeftCell]));
            if(op=="map"&&TopCell>BottomCell)v=Tune.Mix(a.Get(map,i,BottomCell),a.Get(map,i,TopCell),(t.Rows(map)[j]-t.Rows(map)[BottomCell])/(t.Rows(map)[TopCell]-t.Rows(map)[BottomCell]));
            if(v<Tune.Min[map]-.00001||v>Tune.Max[map]+.00001)clipped++;
            t.Set(map,i,j,v);
            if(t.Get(map,i,j)!=a.Get(map,i,j))changes++;
        }
        if(changes>0){Snapshot();Change(t);}
        if(clipped>0)Notice(clipped+" cell(s) reached the map limit.");
    }
    void ClipboardMap(bool paste){
        if(showErrors||showKnock)return;
        try{
            if(!paste){
                var rows=new List<string>();
                for(int j=TopCell;j>=BottomCell;j--)rows.Add(string.Join("\t",Enumerable.Range(LeftCell,RightCell-LeftCell+1).Select(i=>engine.T.Get(map,i,j).ToString())));
                UIKit.UIPasteboard.General.String=string.Join(Environment.NewLine,rows);Notice("Selection copied");return;
            }
            if(!Editable())return;
            var lines=(UIKit.UIPasteboard.General.String??"").Trim().Split('\n');
            var t=engine.T.Copy();
            for(int j=0;j<lines.Length;j++){
                var cols=lines[j].Trim().Split('\t',',');
                if(TopCell-j<0||LeftCell+cols.Length>17)throw new Exception();
                for(int i=0;i<cols.Length;i++){
                    double v=double.Parse(cols[i],CultureInfo.InvariantCulture);
                    if(!(v>=Tune.Min[map]&&v<=Tune.Max[map]))throw new Exception();
                    t.Set(map,i+LeftCell,TopCell-j,v);
                }
            }
            Snapshot();Change(t);Notice("Pasted from top left of selection");
        }catch{Notice("Copy or paste failed. Check table size and range.");}
    }
    void SetCells(){
        if(showErrors||showKnock)return;
        Input("Set selection",v=>Edit("set",v),Tune.Min[map],Tune.Max[map]);
    }
    void Input(string title,Action<double> fn,double min=-10000,double max=10000){
        if(!Editable()||panel=="input")return;
        follow=false;inputName=title;typed="";commit=fn;returnPanel=panel;
        numberMin=min;numberMax=max;numberHint="Enter a value from "+min+" to "+max;
        slide=null;dragGrid=false;panel="input";
    }
    void CancelPanel(){
        panel=panel=="input"?returnPanel:"";commit=null;
    }
    void ApplyNumber(){
        double v;
        if(!double.TryParse(typed,NumberStyles.Float,CultureInfo.InvariantCulture,out v)||!(v>=numberMin&&v<=numberMax)){
            Notice(numberHint);return;
        }
        var apply=commit;CancelPanel();
        if(apply!=null&&Editable())apply(v);
    }
    void Files(bool load,bool csv){
        try{
            var folder=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var path=Path.Combine(folder,csv?"Powerband-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".csv":"Tune-"+engine.T.Id+"-"+(session.Bank==0?"A":"B")+".json");
            if(load){
                var t=Session.Read<Tune>(path);if(!t.Valid()||!engine.T.Matches(t))throw new InvalidDataException("Hardware mismatch");
                if(!Editable())return;Snapshot();Change(t);Notice("Loaded "+Path.GetFileName(path));
            }else if(csv){
                        double[][] rows;
                        lock(gate){rows=(tab==1||tab==2&&viewingRun)&&session.Runs.Count>0?session.Runs[bankRun].Points.ToArray():frozen??samples.ToArray();}
                        using(var file=new StreamWriter(path)){
                            file.WriteLine("time_s,rpm,map_kpa,tps_pct,afr,target_afr,lambda,spark_deg,retard_deg,hp,lb_ft,duty_pct,pulse_ms,stft_pct,iat_c,coolant_c,air_g_s,knocks,damage_pct,cut,boost_psi,target_psi,wgdc_pct,shaft_krpm,charge_psi,egt_c,pedal_pct,iat_spark_deg,gate_pct,injector_dp_kpa,pump_pct,inlet_delta_kpa,exhaust_delta_kpa,cam_deg,piston_m_s,oil_c,knock_margin_deg,core_drop_kpa,ambient_c,compressor_c,core_c,outlet_c,cooling_kw,limiter_cut_pct,lift_retard_deg,dead_command_ms");
                            foreach(var row in rows)file.WriteLine(string.Join(",",row.Select(d=>d.ToString("0.000",CultureInfo.InvariantCulture))));
                        }
                        Notice("Saved "+rows.Length+" samples");
                    }else{Session.Write(path,engine.T);Notice("Files / Powerband / "+Path.GetFileName(path));}
            panel="";
        }catch(Exception e){Notice(e.Message);}
    }
}
}