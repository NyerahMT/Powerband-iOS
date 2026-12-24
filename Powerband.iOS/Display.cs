using System;
using System.Drawing;


using System.Reflection;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Linq;


namespace Powerband {
partial class Garage {
    static Color Hex(int c){return Color.FromArgb(255,(c>>16)&255,(c>>8)&255,c&255);}
    static readonly Color Bg=Hex(0x14171b),Surface=Hex(0x1c2025),LineColor=Hex(0x343a42),White=Hex(0xf3f6fa),
        Muted=Hex(0x99a6b6),Red=Hex(0xe58a55),Gold=Hex(0xffc367),Teal=Hex(0x5bdfc4),Blue=Hex(0x85bcff),
        Ink=Hex(0x11161c),ButtonColor=Hex(0x252c35);
    class Zone {public RectangleF Area;public Action Click;public bool Slider;}
    readonly List<Zone> zones=new List<Zone>();
    Graphics g;
    float W,L,R,sx,sy,mx=-1,my=-1;
    RectangleF grid;
    void Box(float x,float y,float w,float h,Color col,float radius=0)=>g.Box(x,y,w,h,col,radius);
    void Line(float x,float y,float u,float v,Color color,float width=1)=>g.Line(x,y,u,v,color,width);
    void Circle(float x,float y,float r,Color color)=>g.Box(x-r,y-r,2*r,2*r,color,0,true);
    void TextAt(string s,float x,float y,int size,Color color,int type=0,int align=0)=>g.Text(s,x,y,size,color,type,align);
    void Card(float x,float y,float w,float h){Box(x,y,w,h,LineColor,2);Box(x+1,y+1,w-2,h-2,Surface,1);}
    void Hit(float x,float y,float w,float h,Action a,bool slider=false){
        zones.Add(new Zone{Area=new RectangleF(x,y,w,h),Click=a,Slider=slider});
    }
    void Btn(string text,float x,float y,float w,float h,Action action,int style=0,bool enabled=true){
        var hit=new RectangleF(x,y,w,h);
        bool over=enabled&&hit.Contains(mx,my);
        Color bg=style==1?Red:style==2?Surface:style==3?Hex(0x21463f):style==4?Hex(0x432722):ButtonColor;
        if(!enabled)bg=Hex(0x1b2027);
        if(over)bg=style==1?Hex(0xff835f):Hex(0x36404d);
        if(style!=2||over)Box(x,y,w,h,bg,2);
        Color fg=!enabled?Hex(0x606b7a):style==1?Ink:style==3?Teal:style==4?Hex(0xff947a):style==2?Muted:White;
        TextAt(text,x+w/2,y+h/2,h>=42?15:13,fg,style==1||h>=42?1:0,1);
        if(enabled)Hit(x,y,w,h,action);
    }
    void Tab(string text,float x,float y,float w,float h,bool selected,Action fn){
        if(selected){Box(x,y,w,h,Hex(0x24262b));Box(x,y+h-3,w,3,Red);}
        else if(new RectangleF(x,y,w,h).Contains(mx,my))Box(x,y,w,h,ButtonColor);
        TextAt(text,x+w/2,y+h/2,15,selected?White:Muted,selected?1:0,1);Hit(x,y,w,h,fn);
    }
    void Slider(string text,string value,float x,float y,float w,double fraction,Action<double> apply){
        TextAt(text,x,y,14,White);TextAt(value,x+w,y,18,White,2,2);
        float d=w*(float)Tune.Clip(fraction,0,1);
        Box(x,y+19,w,5,LineColor,2);Box(x,y+19,d,5,Red,2);Circle(x+d,y+21,7,Red);
        Hit(x-5,y+9,w+10,27,delegate{slide=px=>apply(Tune.Clip((px-x)/w,0,1));slide(mx);},true);
    }
    void SelectAt(float x,float y,bool begin){
        bx=(int)Tune.Clip((x-grid.X)/grid.Width*17,0,16);by=9-(int)Tune.Clip((y-grid.Y)/grid.Height*10,0,9);
        if(begin){ax=bx;ay=by;}follow=false;
    }
    void Down(float x,float y,bool twice=false){
        mx=x;my=y;
        lock(gate){
            if(tab==0&&panel==""&&studio==null&&grid.Contains(mx,my)){
                dragGrid=true;SelectAt(mx,my,true);if(twice){dragGrid=false;SetCells();}
            }else zones.LastOrDefault(z=>z.Area.Contains(mx,my))?.Click();
        }
    }
    void Move(float x,float y){mx=x;my=y;lock(gate){slide?.Invoke(x);if(dragGrid)SelectAt(x,y,false);}}
    void Up(){slide=null;dragGrid=false;}
    void Draw(Graphics canvas,int width,int height){
        lock(gate){
            q=engine.Snapshot();trace=samples.ToArray();
            points=q.Run==null?null:q.Run.Points.ToArray();
        }
        W=(float)Tune.Clip(width*900.0/height,1390,1880);L=W-374;R=W-344;
        sx=width/W;sy=height/900f;g=canvas;g.ScaleTransform(sx,sy);
        Box(0,0,W,900,Bg);zones.Clear();
        if(studio!=null){DrawStudio();return;}
        Header();Gauges();
        if(WorkspacePanel()){Overlay();Footer();return;}
        if(tab==13)SystemsPage();else{
        Card(16,204,L,451);Card(16,669,L,195);Card(R,204,328,660);
        if(tab==0)Calibration();else if(tab==1)Dyno();else Logger();
        if(tab==0&&mapInspector&&!showErrors&&!showKnock)Inspector();else Trace();ConsolePanel();}
        Footer();
        if(panel!=""){zones.Clear();Overlay();}
        if(banner!=""&&DateTime.UtcNow<hide){
            Box(W/2-285,806,570,44,Hex(0x354353),8);
            TextAt(banner.Length>78?banner.Substring(0,78):banner,W/2,828,14,White,1,1);
        }
    }
    bool WorkspacePanel(){return panel=="setup"||panel=="dfco"||panel=="rolling"||panel=="boost"||panel=="hardware"||panel=="files"||panel=="audio";}
    void Navigate(int n){
        if(n>=6&&n<=8){
            if(studio==null)OpenStudio();
            if(studio!=null)workspace=n;
            return;
        }
        if(studio!=null){Notice("Apply or discard the preview before leaving.");return;}
        if(n==12){Navigate(1);return;}
        workspace=n;panel="";
        if(n<3||n==13)tab=n;
        else if(n==3&&Editable())panel="setup";
        else if(n==4&&Editable())panel="dfco";
        else if(n==5&&Editable())panel="rolling";
        else if(n==9)Configure();
        else if(n==10)panel="files";
        else if(n==11&&Editable())panel="boost";
    }
    int workspace=0;
    void Header(){
        Box(0,0,W,60,Surface);Line(0,59,W,59,LineColor);
        TextAt("POWERBAND",16,15,19,White,1);
        TextAt("0.5  /  QUICK GUIDE",16,40,10,Muted,1);
        if(studio==null)Hit(0,0,180,59,()=>{panel="help";slide=null;});
        string[] names={"Calibration","Dyno","Logger","ECU setup","DFCO","Anti-lag","Engine","Camshaft","Audio","Hardware","Library","Boost","Systems"};
        float start=186,wide=(W-start-12)/names.Length;
        int active=studio!=null?(workspace==12?8:workspace):panel=="setup"?3:panel=="dfco"?4:panel=="rolling"?5:panel=="hardware"?9:panel=="files"?10:panel=="boost"?11:tab;
        for(int i=0;i<names.Length;i++){int n=i==12?13:i;Tab(names[i],start+i*wide,0,wide,60,active==n,()=>Navigate(n));}
    }
    void Gauges(){
        Card(16,74,W-32,116);
        bool off=q.State==0;
        string state=paused?"PAUSED":off?"ENGINE OFF":q.State==1?"CRANKING":q.Over?"BOOST CUT":q.Limit?"LIMITER":q.CutFraction>.001?"SOFT LIMIT":q.Cut?"DFCO":q.Rolling?"ROLLING ALS":q.Inhibited?"RELEASE L":q.RollKey?"ALS ARMED":q.Decel>.2?"DECEL":q.Miss>.16?"MISFIRE":q.Run!=null?(q.Run.Staging?"STAGING":"SWEEP"):q.Holding?"CELL HOLD":q.Closed?"CLOSED LOOP":"OPEN LOOP";
        TextAt(q.Rpm.ToString("N0"),36,113,53,White,2);TextAt("RPM",169,124,13,Muted,1);
        TextAt(state,359,115,12,off?Muted:q.Over||q.Limit||paused?Gold:Teal,1,2);
        for(int i=0;i<64;i++){
            bool red=(i+1)*125>=q.T.Limit-125;float x=37+i*5.1f;
            Line(x,159,x+3,147,(i+1)*125<=q.Rpm?(red?Red:i>50?Gold:Teal):red?Hex(0x8a352b):LineColor,3.5f);
        }
        for(int i=0;i<9;i++)TextAt(i.ToString(),37+40.5f*i,173,12,Muted,3,1);
        var latest=q.Run??session.Runs.FirstOrDefault(run=>run.Tune.Id==q.T.Id);
        string[] names={"MAP   kPa","WIDEBAND   AFR","IGNITION   °BTDC","KNOCK   °RETARD","POWER   hp","TORQUE   lb-ft"};
        string[] values={q.Map.ToString("F1"),off?"—":q.Cut||q.Over||q.Limit&&q.T.FuelCut?"CUT":(q.Wb*14.7).ToString("F2"),off?"—":q.Spark.ToString("F1"),q.Kr.ToString("F1"),Math.Max(0,q.Power).ToString("F1"),Math.Max(0,q.Torque*.737562).ToString("F1")};
        string[] subs={"TPS  "+q.Tps.ToString("F0")+"%",off?"λ  —":"λ  "+q.Wb.ToString("F3"),off?"Base  —":"Base  "+q.BaseSpark.ToString("F1")+"°",q.Knocks+" events","Peak  "+(latest==null?"—":latest.HP.ToString("F1")),"Peak  "+(latest==null?"—":latest.TQ.ToString("F1"))};
        for(int i=0;i<6;i++){
            if(q.T.Turbo>0)subs[0]=q.Boost.ToString("F1")+" psi   /   "+q.Tps.ToString("F0")+"% TPS";
            float x=383+i*(W-399)/6;
            Line(x,92,x,172,LineColor);TextAt(names[i],x+20,101,12,Muted,1);
            TextAt(values[i],x+20,132,40,i==3?(q.Knock||q.Kr>.01?Red:Teal):i==1&&!off&&q.Map>85&&q.Wb>1.02?Gold:White,2);
            TextAt(subs[i],x+20,165,13,Muted);
        }
    }
    void Footer(){
        string status=paused?"Paused":q.Over?"Overboost cut":q.Knock?"Knock detected":q.Rolling?"ALS  "+q.RollSpeed.ToString("F0")+" rpm    "+q.RollTime.ToString("F1")+" s":q.Cut?"DFCO    /    Injectors off":q.Inhibited?q.RollStop+"    /    Release LT":q.Holding&&q.State==2&&q.Rpm<q.Hold-120?"Below target speed":q.Message!=""?q.Message:q.State==0?"Ready to start":"ECU live";
        Circle(23,882,4,q.State==0?Muted:Teal);TextAt(status,36,882,13,q.State==0?Muted:Teal);
        string s=q.State==0?"LB   Start      RT   Rev      X   Pull      B   Lift      Tap POWERBAND for help":
            string.Format("Target  {0:F2} AFR      STFT  {1:F1}%      Pulse  {2:F2} ms      Duty  {3:F1}%      Air  {4:F1} g/s",q.Target*14.7,q.Trim,q.Pw,q.Duty,q.Air);
        if(q.State!=0&&q.T.Turbo>0)s=string.Format("Boost  {0:F1} / {1:F1} psi      WGDC  {2:F0}%      Shaft  {3:F0}k      Injector  {4:F1}%      EGT  {5:F0} °C",q.Boost,q.Aim,q.WG,q.Spool,q.Duty,q.Exhaust);
        TextAt(s,273,882,13,Muted);
        TextAt(skipLoad?"Autosave off":dirty?"Saving…":"Local autosave",W-235,882,12,Muted,0,2);
        TextAt("NYERAH WORKS   /   NATIVE  0.5",W-17,882,12,Muted,1,2);
    }
}
}
