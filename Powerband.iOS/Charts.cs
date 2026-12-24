using System;
using System.Drawing;

using System.Linq;
using System.Collections.Generic;
namespace Powerband {
partial class Garage {
    static readonly int[][] Groups={new[]{1,4,7,2},new[]{4,5,12,13,11},new[]{1,7,8,17,18},new[]{3,2,16,14,15},new[]{1,9,10,6},new[]{20,21,22,23,28},new[]{26,3,24,25,27},new[]{1,3,12,20,19},new[]{29,30,11,6,5},new[]{1,31,32,33,37},new[]{1,34,35,36,18},new[]{38,39,40,41,14},new[]{1,43,44,7,25},new[]{16,37,42,45,12}};
    static readonly string[] GroupNames={"Main","Fuel","Knock","Temps","Power","Boost","Controls","Overrun","Delivery","Gas path","Stress","Cooling","Cut & lift","Flow"};
    static readonly string[] Labels={"s","RPM","MAP","TPS","AFR","Target","Lambda","Spark","KR","hp","lb-ft","Duty","PW","STFT","IAT","ECT","g/s","Knocks","Damage","Cut","psi","Aim psi","WGDC","krpm","Charge psi","EGT","Pedal","IAT °","Gate %","ΔP kPa","Pump %","Inlet Δ","Pipe Δ","VVT °","m/s","Oil °C","Margin °","Core kPa","Air °C","Turbo °C","Core °C","Out °C","Cool kW","Skip %","Lift °","Dead ms"};
    static readonly double[] Minima={0,0,0,0,9,9,.6,-65,0,-50,-50,0,0,-20,-15,-15,0,0,0,0,0,0,0,0,0,0,0,-20,0,0,0,-8,-18,-20,0,0,-12,0,-15,-15,-15,-15,-40,0,0,0};
    static readonly double[] Maxima={60,8200,105,100,21,21,1.4,55,12,240,210,100,25,20,80,130,800,30,100,4,20,20,100,180,22,1100,100,10,100,500,150,35,90,20,35,160,24,40,70,250,130,180,140,100,60,3};
    static readonly Color[] Penset={Hex(0xff754d),Hex(0x5bdfc4),Hex(0xffc367),Hex(0x85bcff),Hex(0xc6a3ff)};
    double[] Chart(double[][] rows,int[] keys,RectangleF rect,int seconds,bool dyn=false,double[][] ghost=null){
        float x=rect.Left,y=rect.Top,w=rect.Width,h=rect.Height;
        bool hover=rect.Contains(mx,my);
        double time=rows.Length>0?rows[rows.Length-1][0]:0;
        double ceiling=250;
        if(dyn){
            foreach(var data in new[]{ghost,rows})if(data!=null)foreach(var row in data)
                ceiling=Math.Max(ceiling,Math.Ceiling(Math.Max(row[9],row[10])/125)*125);
        }
        Maxima[2]=q.T.Turbo>0?230:105;Maxima[9]=Maxima[10]=q.T.Goal*1.25;
        if(!dyn&&keys.Contains(9))foreach(var row in rows)
            Maxima[9]=Maxima[10]=Math.Max(Maxima[9],Math.Ceiling(Math.Max(row[9],row[10])/100)*100);
        Func<double[],float> fx=p=>x+w*(float)(dyn?(p[1]-1500)/7000:1+(p[0]-time)/seconds);
        Func<double[],int,float> fy=(p,k)=>y+h*(1-(float)Tune.Clip(dyn?p[k]/ceiling:(p[k]-Minima[k])/(Maxima[k]-Minima[k]),0,1));
        int div=dyn?5:4,columns=dyn?14:10;
        for(int i=0;i<=div;i++){
            float yy=y+h-h*i/div;
            Line(x,yy,x+w,yy,LineColor);
            string value=dyn?(i*ceiling/5).ToString():keys[0]==1?(2.05*i).ToString("0.##")+"k":(Minima[keys[0]]+(Maxima[keys[0]]-Minima[keys[0]])*i/div).ToString("0.#");
            TextAt(value,x-9,yy,12,Muted,3,2);
        }
        for(int i=0;i<=columns;i++){
            float xx=x+w*i/columns;Line(xx,y,xx,y+h,Hex(0x252b33));
            if(i%2==0||dyn)TextAt(dyn?(1500+i*500).ToString():((i-columns)*seconds/(double)columns).ToString("0.#")+"s",xx,y+h+16,12,Muted,3,1);
        }
        var state=g.Save();g.SetClip(new RectangleF(x-2,y-2,w+4,h+4));
        double[] closest=null;double distance=double.MaxValue;
        foreach(var data in new[]{ghost,rows}){
            if(data==null||data.Length==0)continue;
            bool dashed=data==ghost&&data!=rows;int first=0;
            while(first<data.Length-1&&fx(data[first+1])<x)first++;
            for(int j=0;j<keys.Length;j++){
                var path=new PointF[data.Length-first];
                for(int i=first;i<data.Length;i++){
                    float xx=fx(data[i]);path[i-first]=new PointF(xx,fy(data[i],keys[j]));
                    if(!dashed&&j==0&&Math.Abs(xx-(hover?mx:rect.Right))<distance){
                        closest=data[i];distance=Math.Abs(xx-(hover?mx:rect.Right));
                    }
                }
                using(var pen=new Pen(dashed?Color.FromArgb(130,Penset[j]):Penset[j],dashed?1.5f:dyn?2.6f:1.7f)){
                    if(dashed)pen.Dashed=true;
                    if(path.Length>1)g.DrawLines(pen,path);
                }
            }
        }
        g.Restore(state);
        if(closest!=null){
            if(hover)Line(fx(closest),y,fx(closest),y+h,Muted);
            for(int j=0;j<keys.Length;j++)Circle(fx(closest),fy(closest,keys[j]),3.5f,Penset[j]);
        }
        return closest;
    }
    void Legend(int[] keys,double[] pt,float x,float y,float gap){
        for(int i=0;i<keys.Length;i++){
            int k=keys[i];Circle(x,y,4,Penset[i]);
            string val=pt==null?"—":pt[k].ToString(k==1?"0":k==6||k==45?"F3":k==4||k==5?"F2":"0.#");
            TextAt(Labels[k]+"  "+val,x+10,y,14,Penset[i],1);
            x+=gap;
        }
    }
    void Trace(){
        TextAt("Live trace",34,695,16,White,1);
        var group=q.T.Turbo>0?new[]{1,4,20,21}:Groups[0];
        var pt=Chart(trace,group,new RectangleF(76,720,L-90,112),span);
        Legend(group,pt,160,695,135);
        if(tab==0&&!showErrors&&!showKnock)Btn("Map tools",L-177,680,101,30,()=>mapInspector=true,3);
        Btn(span+" s",L-67,680,67,30,()=>span=span==15?30:span==30?60:span==60?6:15);
    }
    void Dyno(){
        var runs=session.Runs;bool active=q.Run!=null;
        var u=active?q.Run:runs.Count==0?null:runs[bankRun];
        var reference=compare<0||compare>=runs.Count?null:runs[compare];
        TextAt("Dyno runs",34,231,18,White,1);
        Btn(active?"Live":u==null?"No runs":"Run #"+u.Number+"   ›",188,214,127,34,()=>bankRun=(bankRun+1)%runs.Count,0,!active&&runs.Count>1);
        Btn(reference==null?"Compare   +":"vs #"+reference.Number+"   ›",328,214,142,34,()=>compare=compare+1>=runs.Count?-1:compare+1,0,runs.Count>0);
        Btn("Load tune",L-220,214,115,34,delegate{var chosen=session.Runs[bankRun].Tune;Install(chosen.Model,chosen.Turbo,chosen);Snapshot();Change(chosen.Copy());tab=0;Notice("Run tune loaded");},0,!active&&u!=null);
        Btn("Save CSV",L-96,214,96,34,()=>Files(false,true),0,!active&&u!=null);
        bool pinned=u!=null&&session.Reference==u.Number&&!active;
        Btn(pinned?"Unpin":"Pin run",482,214,94,34,delegate{
            session.Reference=pinned?0:u.Number;compare=pinned?-1:bankRun;Dirty();
        },pinned?3:0,!active&&u!=null);
        if(u!=null)TextAt(u.Tune.Spec.Name+"   /   "+u.Tune.Kit,590,231,13,Teal,1);
        Line(16,258,16+L,258,LineColor);
        var rows=active?points:u==null?new double[0][]:u.Points.ToArray();
        var pt=Chart(rows,new[]{9,10},new RectangleF(76,354,L-102,219),15,true,reference==null?null:reference.Points.ToArray());
        if(u==null||u.Staging){
            TextAt(u==null?"Start the engine and run a pull for a baseline":"Staging at 1,900 rpm",L/2,459,21,White,1,1);return;
        }
        string[] name={"Peak power","Peak torque","Knock events","Max retard","vs reference","Result"};
        string[] val={u.HP.ToString("F1")+" hp",u.TQ.ToString("F1")+" lb-ft",u.Knocks.ToString(),u.MaxKR.ToString("F1")+"°",reference==null?"—":(u.HP-reference.HP).ToString("+0.0;-0.0;0.0")+" hp",active?"Live":u.Tripped?"Boost cut":u.Clean?"Clean":"Review"};
        for(int i=0;i<6;i++){
            float x=40+i*(L-30)/6;TextAt(name[i],x,284,14,Muted);
            TextAt(val[i],x,312,25,i==5?(u.Clean?Teal:Gold):White,2);
        }
        if(pt!=null){
            if(u.PeakDuty>0)TextAt(string.Format("Duty {0:F1}%     Min ΔP {1:F0} kPa     Piston {2:F1} m/s     Oil {3:F0} °C     Boost {4:F1} psi",u.PeakDuty,u.MinRail,u.PeakSpeed,u.PeakOil,u.PeakBoost),42,598,13,Muted);
            if(reference!=null){
                var data=reference.Points;
                int idx=data.FindIndex(row=>row[1]>=pt[1]);
                if(idx>0){
                    var prev=data[idx-1];var next=data[idx];
                    double diff=pt[9]-Tune.Mix(prev[9],next[9],(pt[1]-prev[1])/(next[1]-prev[1]));
                    TextAt("Δ at cursor   "+diff.ToString("+0.0;-0.0;0.0")+" hp",L-2,598,14,diff>=0?Teal:Gold,1,2);
                }
            }
            Legend(new[]{9,10},pt,42,624,131);
            TextAt(string.Format("{0:F0} rpm   /   {1:F2} AFR   /   {2:F1}° spark   /   {3:F1}° KR   /   {4:F1} psi",pt[1],pt[4],pt[7],pt[8],pt[20]),302,624,14,White);
            TextAt(u.Lean.ToString("F2")+" s lean     "+u.Damage.ToString("F2")+"% damage",L-2,624,13,Muted,0,2);
        }
    }
    bool viewingRun;
    void Logger(){
        bool history=viewingRun&&session.Runs.Count>0;
        var rows=history?session.Runs[bankRun].Points.ToArray():frozen??trace;var keys=Groups[channelSet];
        TextAt("Data logger",34,232,18,White,1);
        TextAt(rows.Length+(history?" sweep points":" samples   /   20 Hz"),176,232,14,Muted);
        Btn(history?"Run #"+session.Runs[bankRun].Number+"   ›":"History",365,215,108,34,delegate{
            if(viewingRun)bankRun=(bankRun+1)%session.Runs.Count;
            viewingRun=true;
        },history?3:0,session.Runs.Count>0);
        Btn("Live",481,215,70,34,delegate{viewingRun=false;frozen=null;},!history&&frozen==null?3:0);
        Btn(frozen==null?"Freeze":"Resume",L-208,215,96,34,()=>frozen=frozen==null?samples.ToArray():null,frozen==null?0:3,!history);
        Btn("Save CSV",L-100,215,100,34,()=>Files(false,true),0,rows.Length>0);
        for(int i=0;i<Groups.Length;i++){int k=i;Tab(GroupNames[i],28+i*(L-28)/Groups.Length,262,(L-28)/Groups.Length,42,channelSet==i,()=>channelSet=k);}
        if(history&&keys.Max()>=session.Runs[bankRun].RecordedWidth&&rows.Length>0){
            TextAt("This run predates these channels. Select another group.",44,410,18,Muted);return;
        }
        if(channelSet==7)TextAt("0 Run   1 DFCO   2 Limit   3 Boost   4 ALS",L-220,232,11,Muted,0,2);
        var pt=Chart(rows,keys,new RectangleF(77,333,L-96,233),history&&rows.Length>1?Math.Max(1,(int)Math.Ceiling(rows[rows.Length-1][0]-rows[0][0])):60);
        Legend(keys,pt,42,621,152);
        TextAt(pt==null?"Waiting for samples":pt[0].ToString("F2")+" s",L,621,14,White,3,2);
    }
}
}
