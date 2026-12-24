using System;
using System.Drawing;


namespace Powerband {
partial class Garage {
    static readonly Color[] ramp={Hex(0x2c4a8d),Hex(0x1c7d98),Hex(0x68baa5),Hex(0xefbe5b),Hex(0xee6b3e)};
    static readonly double[] low={63,.81,-25,-18,0,-9,0,0,-12,0},high={114,1.04,45,18,100,1,16,85,12,8};
    static Color Heat(double v){
        double a=Tune.Clip(v*4,0,4);int i=Math.Min(3,(int)a);
        var l=ramp[i];var h=ramp[i+1];
        return Color.FromArgb((int)Tune.Mix(l.R,h.R,a-i),(int)Tune.Mix(l.G,h.G,a-i),(int)Tune.Mix(l.B,h.B,a-i));
    }
    void Calibration(){
        string[] names={"Volumetric efficiency   %","Target lambda   λ","Ignition advance   ° BTDC","Fuel trim   %","Pedal to throttle   %","IAT spark correction   °","Boost target   psi","Base wastegate duty   %"};
        string[] shortNames={"VE","Target λ","Ignition","Trim","Throttle","IAT °","Boost","WGDC","VE error","Knock"};
        float[] widths={50,85,83,59,83,60,66,74,86,73};
        int view=showErrors?8:showKnock?9:map;
        bool delta=compareMap!=0&&view<8;
        var reference=compareMap==1?session.Banks[1-session.Bank]:stock;
        double lo=delta?-DeltaRange[map]:low[view],hi=delta?DeltaRange[map]:high[view];
        float start=20;
        for(int k=0;k<10;k++){
            if(q.T.Turbo==0&&(k==6||k==7))continue;
            int slot=k;
            Tab(shortNames[k],start,205,widths[k],47,view==k,delegate{
                showErrors=slot==8;showKnock=slot==9;map=slot>=8?0:slot;
            });
            start+=widths[k];
        }
        Btn("Undo",L-239,212,70,33,()=>Back(false),2,undo.Count>0);Btn("Redo",L-168,212,70,33,()=>Back(true),2,redo.Count>0);
        Btn(session.Bank==0?"Bank A":"Bank B",L-85,212,85,33,Bank);
        var axis=q.T.Rows(map);double liveY=q.MapY(map);
        string unit=map==5?" °C":map>=4?"%":" kPa";
        Line(16,253,L+16,253,LineColor);
        TextAt(showErrors?"VE correction   %":showKnock?"Knock events":delta?"Δ  "+names[map]:names[map],33,277,16,White,1);
        if(follow&&q.State!=0){ax=bx=(int)Math.Round(q.X);ay=by=(int)Math.Round(liveY);}
        string info=ax==bx&&ay==by?Tune.R[bx]+" rpm    /    "+axis[by]+unit:(RightCell-LeftCell+1)+" × "+(TopCell-BottomCell+1)+" cells";
        if(showErrors)info=cells.Hits[by*17+bx].ToString("F1")+" weighted     "+info;
        if(q.State!=0&&view<8){
            string live="Live  "+q.T.Read(map,q.X,liveY).ToString(map==1?"F3":"F1");
            if(map==1)live+="   /   WB "+q.Wb.ToString("F3");
            if(map==2)live+="   /   Final "+q.Spark.ToString("F1")+"°";
            if(map==6)live+="   /   Actual "+q.Boost.ToString("F1")+" psi";
            if(map==7)live+="   /   Out "+q.WG.ToString("F0")+"%";
            TextAt(live,308,277,14,Teal,3);
        }
        TextAt(info,L-185,277,14,Muted,0,2);
        TextAt(lo.ToString(),L-121,277,13,Muted,3,2);TextAt(hi.ToString(),L,277,13,Muted,3,2);
        for(int i=0;i<72;i++)Box(L-113+i,274,1.4f,7,delta?DifferenceColor(2*i/71.0-1):Heat(i/71.0));
        grid=new RectangleF(93,302,L-93,252);
        float dx=grid.Width/17,dy=grid.Height/10;
        var state=g.Save();g.TranslateTransform(37,429);g.RotateTransform(-90);
        TextAt(map==5?"IAT    /    °C":map>=4?"PEDAL    /    %":"MAP    /    kPa",0,0,12,Muted,1,1);g.Restore(state);
        for(int i=0;i<17;i++){
            float x=grid.X+dx*i;
            TextAt(Tune.R[i].ToString(),x+dx/2,567,13,i==Math.Round(q.X)&&q.State!=0?White:Muted,3,1);
            for(int j=0;j<10;j++){
                float y=grid.Y+dy*(9-j);
                if(i==0)TextAt(axis[j].ToString(),82,y+dy/2,13,j==Math.Round(liveY)&&q.State!=0?White:Muted,3,2);
                int n=j*17+i;
                double v=showErrors?cells.Error(n):showKnock?cells.Knock[n]:q.T.Get(map,i,j);
                if(delta)v=Math.Round(v-reference.Get(map,i,j),3);
                double d=(v-lo)/(hi-lo);
                bool empty=showErrors&&cells.Hits[n]==0||showKnock&&v==0;
                Box(x,y,dx-1,dy-1,empty?ButtonColor:delta?DifferenceColor(v/hi):Heat(d));
                double weight=Math.Max(0,1-Math.Abs(q.X-i))*Math.Max(0,1-Math.Abs(liveY-j));
                if(q.State==2&&weight>0)Box(x,y+dy-4,(dx-1)*(float)weight,3,Teal);
                if(view<8&&v!=stock.Get(map,i,j))Box(x+dx-7,y,6,4,White);
                if(showErrors&&cells.Knock[n]>0)Box(x,y,dx-1,3,Red);
                string label=empty?"·":delta?CellDelta(v):showErrors?v.ToString("+0.0;-0.0;0.0"):CellValue(v);
                TextAt(label,x+dx*.5f,y+dy*.5f,map==1?13:14,empty?Muted:delta||d<.35?White:Ink,1,1);
            }
        }

        float selX=grid.X+dx*LeftCell,selY=grid.Y+dy*(9-TopCell),selW=dx*(RightCell-LeftCell+1)-1,selH=dy*(TopCell-BottomCell+1)-1;
        using(var pen=new Pen(Ink,4))g.DrawRectangle(pen,selX+1,selY+1,selW-2,selH-2);
        using(var pen=new Pen(White,2))g.DrawRectangle(pen,selX+1,selY+1,selW-2,selH-2);
        if(q.State!=0){
            float x=grid.X+dx*((float)q.X+.5f),y=grid.Y+dy*(9.5f-(float)liveY);
            Circle(x,y,8,Ink);Circle(x,y,6,White);Circle(x,y,3,Ink);
        }
        TextAt("ENGINE SPEED    /    RPM",grid.X+grid.Width/2,588,11,Muted,1,1);
        if(showErrors||showKnock){
            TextAt(showErrors?"10 weighted samples. Applies 70% of error up to ±8%.":"Event counts since the last map change or reset.",33,624,14,Muted);
            if(showErrors)Btn("Correct selection",L-385,606,157,34,FitSelection,3);
            Btn("Clear log",L-214,606,110,34,ClearCells);
            Btn("Follow",L-90,606,90,34,()=>follow=!follow,follow?3:0);return;
        }
        Btn("−",32,606,38,34,()=>Edit("step",-1));
        Btn(CellValue(q.T.Get(map,bx,by)),76,606,76,34,SetCells,3);
        Btn("+",158,606,38,34,()=>Edit("step",1));
        Btn("Scale %",215,606,92,34,()=>Input("Scale selection by signed %",v=>Edit("scale",v)));
        Btn("Smooth",315,606,90,34,()=>Edit("smooth"));
        Btn("Blend RPM",413,606,108,34,()=>Edit("rpm"),0,RightCell-LeftCell>=2);
        Btn(map==5?"Blend IAT":map>=4?"Blend %":"Blend MAP",529,606,108,34,()=>Edit("map"),0,TopCell-BottomCell>=2);
        Btn("Stock cells",645,606,100,34,()=>Edit("stock"));
        if(map<4)Btn("Hold cell",L-207,606,106,34,delegate{
            Lift();follow=false;engine.Hold=Tune.R[bx];engine.Pressure=axis[by];engine.Holding=true;paused=false;
        },0,q.State==2&&q.Run==null&&Tune.R[bx]>=1000&&Tune.R[bx]<q.T.Limit&&axis[by]>=30);
        Btn("Follow",L-90,606,90,34,()=>follow=!follow,follow?3:0);
    }
    void Metal(float x,float y,float w,float h){
        using(var brush=new LinearGradientBrush(new RectangleF(x,y,w,h),Color.Black,Color.White,0f)){
            brush.InterpolationColors=new ColorBlend{
                Colors=new[]{Hex(0x47525f),Hex(0xc6d2d9),Hex(0x839099),Hex(0x394352),Hex(0x9faeb9)},
                Positions=new[]{0f,.26f,.52f,.86f,1f}};
            g.FillRectangle(brush,x,y,w,h);
        }
    }
    void Cutaway(float x0,float y0){
        var state=g.Save();g.TranslateTransform(x0,y0);g.ScaleTransform(1.065f,1.065f);
        for(int i=0;i<280;i+=14)Line(i,0,i,152,Hex(0x202731));
        for(int i=0;i<155;i+=14)Line(0,i,280,i,Hex(0x202731));
        Box(6,13,264,123,Hex(0x303a47),12);Box(11,20,254,110,Bg,6);
        Box(4,14,268,7,Muted,2);Box(3,16,270,4,Hex(0x56616d));
        Box(9,3,258,11,Hex(0x9c3928),4);Box(14,3,248,6,Red,2);
        Box(7,90,262,38,Ink,8);Box(8,106,260,14,LineColor,6);Box(14,108,250,3,Muted);
        int count=q.T.Spec.Count;
        for(int i=0;i<count;i++){
            var saved=g.Save();
            int offset=Array.IndexOf(q.T.Spec.Order,i+1);
            float pitch=248f/count;
            g.TranslateTransform(14+pitch*(i+.5f),0);
            g.ScaleTransform(pitch/62,1);
            float x=0;
            double theta=((q.Cylinder+q.Phase+count-offset)%count)*4*Math.PI/count;
            float cx=x+18*(float)Math.Sin(theta),cy=113-18*(float)Math.Cos(theta);
            float py=cy-(float)Math.Sqrt(49*49-(cx-x)*(cx-x));
            Box(x-31,21,62,70,LineColor);Box(x-25,21,50,69,Bg);
            for(int sign=-1;sign<=1;sign+=2){
                Box(x+sign*27-1,21,2,68,Hex(0x647181));Metal(x+sign*14-1.5f,8,3,14);
                float lift=sign<0&&theta>Math.PI*2&&theta<Math.PI*3||sign>0&&theta>Math.PI&&theta<Math.PI*2?Math.Abs((float)Math.Sin(theta))*4:0;
                Box(x+sign*14-7,21+lift,14,3,Muted);
            }
            Metal(x-4,6,8,19);Box(x-1,21,2,5,White);
            bool hot=q.State==2&&!q.Cut&&!q.Limit&&!q.Over&&q.Pulse>-.9&&theta<Math.PI;
            if(hot||theta>Math.PI*2){
                int alpha=hot?(int)Math.Min(255,90+1.6*q.Map):38;
                var area=new RectangleF(x-24,24,48,py-34);
                using(var b=new LinearGradientBrush(area,Color.FromArgb(alpha,hot?Gold:Blue),Color.FromArgb(alpha,hot?Hex(0xba3219):Surface),90f))g.FillRectangle(b,area);
            }
            Circle(x,113,19,LineColor);Circle(x,113,11,Muted);Circle(x,113,6,Ink);
            Line(x,py,cx,cy,LineColor,12);Line(x-1,py,cx-1,cy,Muted,8);Line(x,py,cx,cy,Hex(0x4c5967),4);
            Circle(cx,cy,9,Muted);Circle(cx,cy,5,Hex(0x35414b));Metal(x-23,py-12,46,24);
            for(int j=2;j<9;j+=3)Box(x-23,py-12+j,46,1.5f,Ink);
            Box(x-23,py-12,46,1.5f,White);Circle(x,py+4,5,Hex(0x495663));Circle(x,py+4,3,Ink);
            if(q.T.Spec.Split)Box(x-20,3,40,4,i%2==0?Red:Gold);
            g.Restore(saved);
        }
        Box(16,136,244,4,Hex(0x596778),2);g.Restore(state);
    }
    void ConsolePanel(){
        float x=R+16;bool run=q.Run!=null;
        TextAt(q.T.Spec.Label,x,232,24,White,2);
        TextAt(q.T.Kit+"   •   "+q.T.Octane+" AKI   •   "+q.T.Injector+" cc/min",x,256,12,Muted,1);
        Btn("Reset",x+224,219,72,34,Reset,2);
        if(q.T.Turbo==0)Cutaway(x,272);
        else{
            var tr=g.Save();g.TranslateTransform(x+38,267);g.ScaleTransform(.75f,.75f);Cutaway(0,0);g.Restore(tr);
            TextAt("BOOST   "+q.Boost.ToString("F1")+" psi",x,402,14,Teal,1);
            TextAt("TARGET   "+q.Aim.ToString("F1")+" psi",x+296,402,14,Muted,1,2);
            Box(x,418,296,5,LineColor);Box(x,418,(float)(296*Tune.Clip(q.Boost/18,0,1)),5,q.Over?Red:Teal);
            float a=x+296*(float)q.Aim/18;Line(a,414,a,427,White,2);
        }
        TextAt("Coolant",x,448,13,Muted);TextAt("IAT",x+117,448,13,Muted);TextAt("Health",x+229,448,13,Muted);
        TextAt(q.Ect.ToString("F0")+" °C",x,471,22,White,2);TextAt(q.Iat.ToString("F0")+" °C",x+117,471,22,White,2);
        TextAt((100-q.Damage).ToString("0.#")+"%",x+229,471,22,q.Damage>.1?Gold:Teal,2);
        Line(R,493,R+328,493,LineColor);
        Btn(q.State==0?"Start engine     [ LB ]":"Stop engine     [ LB ]",x,508,296,44,Ignite,q.State==0?1:4);
        Btn("Free rev",x,567,145,35,()=>{Lift();engine.Holding=false;},q.Holding?2:0,!run);
        Btn("Cell hold",x+151,567,145,35,()=>{Lift();engine.Holding=true;},q.Holding?0:2,!run);
        if(q.Holding){
            Slider("Engine speed",q.Hold+" rpm",x,622,296,(q.Hold-1000)/6500,v=>engine.Hold=1000+Math.Round(v*130)*50);
            double range=q.T.Turbo==0?70:180;
            Slider("MAP target",q.Pressure+" kPa",x,674,296,(q.Pressure-30)/range,v=>engine.Pressure=30+Math.Round(v*range));
        }else if(run){
            TextAt(q.Run.Staging?"Staging at 1,900 rpm":"Wide-open sweep",x,636,16,White,1);
            Box(x,661,296,6,LineColor);Box(x,661,(float)(296*Tune.Clip((q.Rpm-1900)/(q.T.Limit-1900),0,1)),6,Red);
            TextAt("B to abort",x,692,14,Muted);
        }else{
            Slider("Throttle",(q.Pedal*100).ToString("F0")+"%",x,630,296,q.Pedal,v=>engine.Pedal=v);
            Btn("Lift",x,671,91,32,Lift);
            if(q.T.Turbo>0&&q.T.Drive.Enabled)Btn(q.RollKey?"Release ALS":"Arm ALS",x+99,671,115,32,()=>{if(engine.RollKey)engine.ReleaseRoll();else engine.RollKey=true;},q.RollKey?3:0);
            Btn("Blip",x+223,671,73,32,delegate{engine.Pedal=1;blip=engine.Time+.19;});
        }
        int goal=q.T.Goal;
        TextAt("Clean "+goal+(session.Best>=goal?"   ✓":""),x,742,15,White,1);
        TextAt((session.Best==0?"—":session.Best.ToString("F1"))+" / "+goal+" hp",x+296,742,14,Teal,3,2);
        Box(x,762,296,4,LineColor);Box(x,762,(float)Math.Min(296,session.Best*296/goal),4,Teal);
        TextAt(session.Best>=goal?"Complete. Beat your best clean pull.":"Make "+goal+" hp with no knock or damage.",x,784,13,Muted);
        Btn(run?"Abort pull     [ X ]":"Run pull     [ X ]",x,803,296,44,Sweep,run?4:1,q.State==2);
    }
}
}
