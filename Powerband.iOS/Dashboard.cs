using UIKit;
using Foundation;
using CoreGraphics;
using System.Diagnostics;
using System.Globalization;

namespace Powerband;
public sealed class Dashboard : UIViewController {
    readonly Audio audio=new();
    readonly UIColor surface=UIColor.FromRGB(28,31,37), ink=UIColor.FromRGB(232,235,240), dim=UIColor.FromRGB(156,166,181), accent=UIColor.FromRGB(87,217,180);
    readonly string[] maps={"VE %","Target lambda","Ignition °","Fuel trim %","Throttle %","IAT spark °","Boost psi","Wastegate %"};
    UILabel title,live,detail,selected,result,audioState,throttleLabel,holdLabel,loadLabel;
    UIButton engineButton,kitButton,mapButton,start,holdButton,dfco,als,guard;
    UISlider pedal,holdRpm,holdLoad;
    UIStackView root,grid;
    UIView tableHost;
    readonly UIButton[,] cells=new UIButton[17,10];
    int map,col=4,row=5,activeCol=-1,activeRow=-1;
    double[] before;
    NSTimer timer;
    bool foreground;
    readonly Stopwatch clock=new();
    double last,accumulator;
    DynoPlot plot;
    Pull previous;
    public override void ViewDidLoad() {
        base.ViewDidLoad();
        View.BackgroundColor=UIColor.FromRGB(13,15,19);
        var scroll=new UIScrollView {TranslatesAutoresizingMaskIntoConstraints=false,AlwaysBounceVertical=true};
        View.AddSubview(scroll);
        root=Stack(UILayoutConstraintAxis.Vertical,10);
        root.TranslatesAutoresizingMaskIntoConstraints=false;
        scroll.AddSubview(root);
        var safe=View.SafeAreaLayoutGuide;
        NSLayoutConstraint.ActivateConstraints(new[]{
            scroll.TopAnchor.ConstraintEqualTo(safe.TopAnchor),scroll.BottomAnchor.ConstraintEqualTo(safe.BottomAnchor),
            scroll.LeadingAnchor.ConstraintEqualTo(safe.LeadingAnchor),scroll.TrailingAnchor.ConstraintEqualTo(safe.TrailingAnchor),
            root.TopAnchor.ConstraintEqualTo(scroll.ContentLayoutGuide.TopAnchor,12),
            root.BottomAnchor.ConstraintEqualTo(scroll.ContentLayoutGuide.BottomAnchor,-20),
            root.LeadingAnchor.ConstraintEqualTo(scroll.ContentLayoutGuide.LeadingAnchor,14),
            root.TrailingAnchor.ConstraintEqualTo(scroll.ContentLayoutGuide.TrailingAnchor,-14),
            // NSLayoutDimension's two-argument overload interprets the value as a multiplier.
            root.WidthAnchor.ConstraintEqualTo(scroll.FrameLayoutGuide.WidthAnchor,1,-28)
        });
        title=Label("POWERBAND",28,true); root.AddArrangedSubview(title);
        var config=Row(); engineButton=Button("Engine",()=>SelectEngine());kitButton=Button("Turbo",()=>SelectKit());config.AddArrangedSubview(engineButton);config.AddArrangedSubview(kitButton);root.AddArrangedSubview(config);
        live=Label("",27,true); live.TextColor=accent; root.AddArrangedSubview(live);
        detail=Label("",15);detail.Lines=0;root.AddArrangedSubview(detail);
        var controls=Row();start=Button("Start",()=>Change(e=>{if(e.State==0)e.Start();else e.Stop();}));
        controls.AddArrangedSubview(start);controls.AddArrangedSubview(Button("Dyno pull",()=>Change(e=>e.Begin())));controls.AddArrangedSubview(Button("Abort",()=>{Change(e=>e.Abort());pedal.Value=0;}));root.AddArrangedSubview(controls);
        throttleLabel=Label("Throttle 0%",15);root.AddArrangedSubview(throttleLabel);
        pedal=Slider(0,100,0,v=>Change(e=>{if(e.Run==null)e.Pedal=v/100;})); root.AddArrangedSubview(pedal);
        holdButton=Button("Cell hold: OFF",()=>Change(e=>{if(e.Run==null)e.Holding=!e.Holding;}));root.AddArrangedSubview(holdButton);
        holdLabel=Label("Hold RPM",14);root.AddArrangedSubview(holdLabel);holdRpm=Slider(800,8000,3000,v=>Change(e=>e.Hold=Math.Min(v,e.T.Limit-100)));root.AddArrangedSubview(holdRpm);
        loadLabel=Label("Hold load",14);root.AddArrangedSubview(loadLabel);holdLoad=Slider(15,100,65,v=>Change(e=>e.Pressure=Math.Min(v,e.T.Turbo==0?100:220)));root.AddArrangedSubview(holdLoad);
        result=Label("No completed pull",17,true);result.Lines=0;root.AddArrangedSubview(result);
        plot=new DynoPlot {BackgroundColor=surface};plot.HeightAnchor.ConstraintEqualTo(185).Active=true;root.AddArrangedSubview(plot);
        root.AddArrangedSubview(Label("ECU calibration",21,true));
        mapButton=Button(maps[0],()=>Choose("ECU map",maps,i=>{map=i;BuildGrid();}));root.AddArrangedSubview(mapButton);
        selected=Label("",15,true);selected.Lines=0;root.AddArrangedSubview(selected);
        var edits=Row(); foreach(var delta in new[]{-5,-1,1,5}) {int step=delta; edits.AddArrangedSubview(Button(delta>0?"+"+delta:delta.ToString(),()=>Adjust(step)));} edits.AddArrangedSubview(Button("Set",EditValue));root.AddArrangedSubview(edits);
        var actions=Row();actions.AddArrangedSubview(Button("Undo",Undo));actions.AddArrangedSubview(Button("Reset map",ResetMap));root.AddArrangedSubview(actions);
        tableHost=new UIView();tableHost.HeightAnchor.ConstraintEqualTo(420).Active=true;root.AddArrangedSubview(tableHost);
        root.AddArrangedSubview(Label("Engine & audio controls",20,true));
        var mods=Row();dfco=Button("DFCO",()=>Change(e=>e.T.DFCO=!e.T.DFCO));als=Button("ALS",()=>Change(e=>e.T.Drive.Enabled=!e.T.Drive.Enabled));guard=Button("Knock guard",()=>Change(e=>e.T.Guard=!e.T.Guard));mods.AddArrangedSubview(dfco);mods.AddArrangedSubview(als);mods.AddArrangedSubview(guard);root.AddArrangedSubview(mods);
        var roll=Button("Hold for rolling anti-lag",()=>{});roll.TouchDown+=(_,_)=>Change(e=>e.RollKey=true);
        roll.TouchUpInside+=(_,_)=>Change(e=>{e.RollKey=false;e.ReleaseRoll();});
        roll.TouchUpOutside+=(_,_)=>Change(e=>{e.RollKey=false;e.ReleaseRoll();});
        roll.TouchCancel+=(_,_)=>Change(e=>{e.RollKey=false;e.ReleaseRoll();});root.AddArrangedSubview(roll);
        var sound=Row();sound.AddArrangedSubview(Button("Exhaust",()=>Choose("Exhaust",new[]{"Mild","Street","Open"},i=>{lock(audio.Gate)audio.Pipe=i;})));sound.AddArrangedSubview(Button("Reset engine",()=>{Tune t;lock(audio.Gate)t=audio.Engine.T.Copy();Replace(t);}));root.AddArrangedSubview(sound);
        root.AddArrangedSubview(Label("Audio volume",14));root.AddArrangedSubview(Slider(0,100,65,v=>{lock(audio.Gate)audio.Volume=v/100;}));
        audioState=Label("",13);audioState.Lines=0;root.AddArrangedSubview(audioState);
        root.AddArrangedSubview(Label("Simulation only — not real engine calibration guidance.",12));
        BuildGrid();Refresh();
        timer=NSTimer.CreateRepeatingScheduledTimer(TimeSpan.FromMilliseconds(100),_=>Refresh());
    }
    public void Resume(){ if(foreground)return;foreground=true;clock.Restart();last=accumulator=0;audio.Start(); }
    public void Suspend(){foreground=false;Change(e=>{e.Abort();e.ReleaseRoll();e.RollKey=false;});if(pedal!=null)pedal.Value=0;audio.Stop();}
    UIStackView Stack(UILayoutConstraintAxis axis,nfloat spacing)=>new(){Axis=axis,Spacing=spacing,Alignment=UIStackViewAlignment.Fill};
    UIStackView Row(){var v=Stack(UILayoutConstraintAxis.Horizontal,6);v.Distribution=UIStackViewDistribution.FillEqually;return v;}
    UILabel Label(string text,nfloat size,bool bold=false)=>new(){Text=text,TextColor=ink,Font=bold?UIFont.BoldSystemFontOfSize(size):UIFont.SystemFontOfSize(size),Lines=1,AdjustsFontSizeToFitWidth=true,MinimumScaleFactor=.65f};
    UIButton Button(string text,Action action){var b=UIButton.FromType(UIButtonType.System); b.SetTitle(text,UIControlState.Normal);b.SetTitleColor(ink,UIControlState.Normal);b.BackgroundColor=surface;b.Layer.CornerRadius=8;b.TitleLabel.Font=UIFont.BoldSystemFontOfSize(13);b.TitleLabel.AdjustsFontSizeToFitWidth=true;b.HeightAnchor.ConstraintEqualTo(42).Active=true;b.TouchUpInside+=(_,_)=>action();return b;}
    UISlider Slider(float min,float max,float value,Action<double> change){var s=new UISlider{MinValue=min,MaxValue=max,Value=value,Continuous=true,MinimumTrackTintColor=accent};s.ValueChanged+=(_,_)=>change(s.Value);return s;}
    void Change(Action<Engine> action){lock(audio.Gate)action(audio.Engine);}
    void Replace(Tune tune){audio.Replace(tune);pedal.Value=0;holdLoad.MaxValue=tune.Turbo==0?100:220;holdLoad.Value=65;holdRpm.Value=3000;before=null;previous=null;plot.Update(null);BuildGrid();Refresh();}
    void SelectEngine()=>Choose("Engine",Hardware.All.Select(x=>x.Label).ToArray(),i=>{int turbo;lock(audio.Gate)turbo=audio.Engine.T.Turbo;Replace(new Tune(i,turbo));});
    void SelectKit()=>Choose("Induction",Hardware.Packages,i=>{int model;lock(audio.Gate)model=audio.Engine.T.Model;Replace(new Tune(model,i));});
    void Choose(string name,string[] choices,Action<int> select){var sheet=UIAlertController.Create(name,null,UIAlertControllerStyle.Alert);for(int i=0;i<choices.Length;i++){int index=i;sheet.AddAction(UIAlertAction.Create(choices[i],UIAlertActionStyle.Default,_=>select(index)));}sheet.AddAction(UIAlertAction.Create("Cancel",UIAlertActionStyle.Cancel,null));PresentViewController(sheet,true,null);}
    void BuildGrid(){
        foreach(var child in tableHost.Subviews)child.RemoveFromSuperview();
        var sc=new UIScrollView{TranslatesAutoresizingMaskIntoConstraints=false,ShowsHorizontalScrollIndicator=true,ShowsVerticalScrollIndicator=true};
        tableHost.AddSubview(sc);grid=Stack(UILayoutConstraintAxis.Vertical,2);grid.TranslatesAutoresizingMaskIntoConstraints=false;sc.AddSubview(grid);
        NSLayoutConstraint.ActivateConstraints(new[]{sc.TopAnchor.ConstraintEqualTo(tableHost.TopAnchor),sc.BottomAnchor.ConstraintEqualTo(tableHost.BottomAnchor),sc.LeadingAnchor.ConstraintEqualTo(tableHost.LeadingAnchor),sc.TrailingAnchor.ConstraintEqualTo(tableHost.TrailingAnchor),grid.TopAnchor.ConstraintEqualTo(sc.ContentLayoutGuide.TopAnchor),grid.BottomAnchor.ConstraintEqualTo(sc.ContentLayoutGuide.BottomAnchor),grid.LeadingAnchor.ConstraintEqualTo(sc.ContentLayoutGuide.LeadingAnchor),grid.TrailingAnchor.ConstraintEqualTo(sc.ContentLayoutGuide.TrailingAnchor)});
        double[] rows;lock(audio.Gate)rows=audio.Engine.T.Rows(map);
        for(int j=10;j>=0;j--){
            var line=Stack(UILayoutConstraintAxis.Horizontal,2);
            for(int i=-1;i<17;i++){
                if(j==10||i==-1){var h=Label(i==-1?(j==10?"RPM":rows[j].ToString("0")):Tune.R[i].ToString("0"),11,true);h.TextAlignment=UITextAlignment.Center;h.TextColor=dim;h.WidthAnchor.ConstraintEqualTo(53).Active=true;h.HeightAnchor.ConstraintEqualTo(32).Active=true;line.AddArrangedSubview(h);}
                else {int x=i,y=j;var b=Button("",()=>{col=x;row=y;Paint();});b.WidthAnchor.ConstraintEqualTo(53).Active=true;cells[i,j]=b;line.AddArrangedSubview(b);}
            }grid.AddArrangedSubview(line);
        }
        activeCol=activeRow=-1;Paint();
    }
    string Format(double d)=>d.ToString(map==1?"0.00":"0.0",CultureInfo.InvariantCulture);
    void Paint(){if(grid==null)return;double[] values,rows;lock(audio.Gate){values=(double[])audio.Engine.T.Table.Clone();rows=audio.Engine.T.Rows(map);}mapButton.SetTitle(maps[map],UIControlState.Normal);
        for(int i=0;i<17;i++)for(int j=0;j<10;j++){var b=cells[i,j];var v=values[map*170+j*17+i];b.SetTitle(Format(v),UIControlState.Normal);b.BackgroundColor=i==col&&j==row?UIColor.FromRGB(34,100,91):i==activeCol&&j==activeRow?UIColor.FromRGB(90,67,28):surface;}
        selected.Text=$"{Tune.R[col]:0} RPM  •  {rows[row]:0} {(map==5?"°C":map>=4?"%":"kPa")}  •  {Format(values[map*170+row*17+col])}";
    }
    void Adjust(int steps){Change(e=>{before=(double[])e.T.Table.Clone();e.T.Set(map,col,row,e.T.Get(map,col,row)+steps*(map==1?.01:1));});Paint();}
    void EditValue(){var dialog=UIAlertController.Create("Set "+maps[map],$"Range {Tune.Min[map]} – {Tune.Max[map]}",UIAlertControllerStyle.Alert);double old;lock(audio.Gate)old=audio.Engine.T.Get(map,col,row);dialog.AddTextField(t=>{t.Text=Format(old);t.KeyboardType=UIKeyboardType.NumbersAndPunctuation;});dialog.AddAction(UIAlertAction.Create("Cancel",UIAlertActionStyle.Cancel,null));dialog.AddAction(UIAlertAction.Create("Apply",UIAlertActionStyle.Default,_=>{if(double.TryParse(dialog.TextFields[0].Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var v)&&double.IsFinite(v)){Change(e=>{before=(double[])e.T.Table.Clone();e.T.Set(map,col,row,v);});Paint();}}));PresentViewController(dialog,true,null);}
    void Undo(){Change(e=>{if(before!=null){var current=e.T.Table;e.T.Table=before;before=current;}});Paint();}
    void ResetMap(){Change(e=>{before=(double[])e.T.Table.Clone();Array.Copy(e.T.Baseline().Table,map*170,e.T.Table,map*170,170);});Paint();}
    void Refresh(){
        if(live==null)return;
        Engine e;Pull completed;int x,y;
        lock(audio.Gate){
            if(foreground&&!audio.Online){double now=clock.Elapsed.TotalSeconds;accumulator+=Math.Min(.25,now-last);while(accumulator>=Engine.Dt){audio.Engine.Tick();accumulator-=Engine.Dt;}}
            last=clock.Elapsed.TotalSeconds;
            e=audio.Engine.Snapshot();completed=e.Result;x=Math.Clamp((int)Math.Round(e.X),0,16);y=Math.Clamp((int)Math.Round(e.MapY(map)),0,9);
        }
        live.Text=$"{e.Rpm:0} RPM   {e.Power:0} hp";
        detail.Text=$"{e.Torque*.737562:0} lb-ft   •   MAP {e.Map:0} kPa   •   TPS {e.Tps:0}%\nλ {e.Wb:0.00} / {e.Target:0.00}   •   AFR {e.Wb*14.7:0.0}   •   Spark {e.Spark:0.0}°\nBoost {e.Boost:0.0} psi   •   Duty {e.Duty:0}%   •   Knock {e.Knocks}   •   KR {e.Kr:0.0}°\nCoolant {e.Ect:0}°C   •   Rail {e.RailKpa:0} kPa   •   Damage {e.Damage:0.0}%";
        engineButton.SetTitle(e.T.Spec.Label,UIControlState.Normal);kitButton.SetTitle(e.T.Kit,UIControlState.Normal);
        start.SetTitle(e.State==0?"Start engine":"Stop engine",UIControlState.Normal);
        holdButton.SetTitle(e.Holding?"Cell hold: ON":"Cell hold: OFF",UIControlState.Normal);
        throttleLabel.Text=$"Throttle {e.Pedal*100:0}%";holdLabel.Text=$"Hold RPM {e.Hold:0}";loadLabel.Text=$"Hold load {e.Pressure:0} kPa";
        dfco.SetTitle(e.T.DFCO?"DFCO ON":"DFCO OFF",UIControlState.Normal);als.SetTitle(e.T.Drive.Enabled?"ALS ON":"ALS OFF",UIControlState.Normal);guard.SetTitle(e.T.Guard?"Guard ON":"Guard OFF",UIControlState.Normal);
        result.Text=e.Run!=null?(e.Run.Staging?"Staging dyno pull…":"Pull in progress…"):completed!=null?$"{completed.HP:0.0} hp  /  {completed.TQ:0.0} lb-ft\n{completed.Knocks} knock events · {(completed.Clean?"Clean pull":"Review pull")}":string.IsNullOrEmpty(e.Message)?"No completed pull":e.Message;
        if(completed!=previous){previous=completed;plot.Update(completed);}
        if(x!=activeCol||y!=activeRow){activeCol=x;activeRow=y;Paint();}
        audioState.Text=audio.Online?"48 kHz native audio · 240 Hz simulation":"Audio unavailable · simulation clock fallback "+audio.Error;
    }
}
sealed class DynoPlot : UIView {
    double[][] points=Array.Empty<double[]>();
    public void Update(Pull pull){points=pull==null?Array.Empty<double[]>():pull.Points.ToArray();SetNeedsDisplay();}
    public override void Draw(CGRect rect){
        base.Draw(rect);
        var c=UIGraphics.GetCurrentContext();if(c==null)return;
        nfloat left=12,top=15,width=Bounds.Width-24,height=Bounds.Height-30;
        c.SetStrokeColor(UIColor.FromRGB(65,72,82).CGColor);c.SetLineWidth(1);
        for(int i=0;i<=4;i++){nfloat y=top+height*i/4;c.MoveTo(left,y);c.AddLineToPoint(left+width,y);}c.StrokePath();
        if(points.Length<2)return;
        double max=Math.Max(100,points.Max(p=>Math.Max(p[9],p[10]))),end=Math.Max(8000,points[^1][1]);
        foreach(int channel in new[]{9,10}){
            c.SetStrokeColor((channel==9?UIColor.FromRGB(87,217,180):UIColor.FromRGB(255,179,83)).CGColor);c.SetLineWidth(2);
            for(int i=0;i<points.Length;i++){nfloat x=left+(nfloat)((points[i][1]-1000)/(end-1000))*width,y=top+height-(nfloat)(Math.Max(0,points[i][channel])/max)*height;if(i==0)c.MoveTo(x,y);else c.AddLineToPoint(x,y);}c.StrokePath();
        }
    }
}
