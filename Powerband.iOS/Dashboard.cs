using UIKit;
using Foundation;
using CoreGraphics;
using System.Diagnostics;
using System.Globalization;

namespace Powerband;
public sealed partial class Dashboard : UIViewController {
    readonly Audio audio=new();
    readonly UIColor surface=UIColor.FromRGB(28,31,37), ink=UIColor.FromRGB(232,235,240), dim=UIColor.FromRGB(156,166,181), accent=UIColor.FromRGB(87,217,180);
    readonly string[] maps={"VE %","Target lambda","Ignition °","Fuel trim %","Throttle %","IAT spark °","Boost psi","Wastegate %"};
    UILabel live,detail,selected,result,audioState,throttleLabel,holdLabel,loadLabel;
    UIButton engineButton,kitButton,mapButton,start,holdButton,dfco,als,guard;
    UISlider pedal,holdRpm,holdLoad;
    UIStackView grid;
    UIView tableHost;
    readonly UIButton[,] cells=new UIButton[17,10];
    int map,col=4,row=5,activeCol=-1,activeRow=-1;
    readonly Stack<double[]>[] undoMaps={new(),new()},redoMaps={new(),new()};
    Tune alternate;
    int bank;
    bool fine;
    UIButton bankButton,stepButton;
    void SwitchBank(){
        lock(audio.Gate){
            var e=audio.Engine;if(e.Run!=null)return;
            alternate??=e.T.Copy();
            (e.T,alternate)=(alternate,e.T);bank=1-bank;
            e.RollKey=false;e.ReleaseRoll();
        }
        SyncConfig();Paint();Refresh();
    }
    void EditMap(Action<Tune> edit){
        Change(e=>{
            if(e.Run!=null)return;
            var prior=(double[])e.T.Table.Clone();edit(e.T);
            if(prior.SequenceEqual(e.T.Table))return;
            var stack=undoMaps[bank];
            if(stack.Count>=64)undoMaps[bank]=stack=new Stack<double[]>(stack.Take(63).Reverse());
            stack.Push(prior);redoMaps[bank].Clear();
        });Paint();
    }
    void HistoryStep(bool redo){
        Change(e=>{
            var src=(redo?redoMaps:undoMaps)[bank];
            if(e.Run!=null||src.Count==0)return;
            (redo?undoMaps:redoMaps)[bank].Push(e.T.Table);e.T.Table=src.Pop();
        });Paint();
    }
    void SmoothCell()=>EditMap(t=>{
        double sum=0;int count=0;
        for(int i=Math.Max(0,col-1);i<=Math.Min(16,col+1);i++)
            for(int j=Math.Max(0,row-1);j<=Math.Min(9,row+1);j++){sum+=t.Get(map,i,j);count++;}
        t.Set(map,col,row,sum/count);
    });
    NSTimer timer;
    bool foreground;
    readonly Stopwatch clock=new();
    double last,accumulator;
    DynoPlot plot;
    Pull previous;
    readonly string[] stations={"Dyno","ECU","Engine","Setup","Audio","Logs"};
    readonly UIView[] pages=new UIView[6];
    readonly NSLayoutConstraint[][] pageConstraints=new NSLayoutConstraint[6][];
    readonly UIButton[] tabs=new UIButton[6];
    UIView pageHost;
    UIStackView dynoBody,footer,ecuActions,logBody,holdControls;
    NSLayoutConstraint portraitPlot,portraitLog;
    UILabel hardwareInfo,logSummary,loggerTitle,compareLabel;
    UIButton logFreeze,logChannel,compareButton;
    DynoPlot logPlot;
    readonly List<Pull> runs=new();
    readonly Queue<double[]> history=new();
    int station,logMode,comparison=-1;
    bool frozen,landscape;
    double lastSample=-1,lastAdvance;
    long lastAudioBlocks;
    double[][] frozenFrames;
    Blueprint recipe;
    readonly List<Action<Tune>> setupSync=new();
    readonly List<Action<Blueprint>> recipeSync=new();
    public override void ViewDidLoad() {
        base.ViewDidLoad();
        View.BackgroundColor=UIColor.FromRGB(13,15,19);
        var shell=Stack(UILayoutConstraintAxis.Vertical,6);
        shell.TranslatesAutoresizingMaskIntoConstraints=false;View.AddSubview(shell);
        var safe=View.SafeAreaLayoutGuide;
        NSLayoutConstraint.ActivateConstraints(new[]{
            shell.TopAnchor.ConstraintEqualTo(safe.TopAnchor,4),shell.BottomAnchor.ConstraintEqualTo(safe.BottomAnchor,-4),
            shell.LeadingAnchor.ConstraintEqualTo(safe.LeadingAnchor,10),shell.TrailingAnchor.ConstraintEqualTo(safe.TrailingAnchor,-10)
        });
        live=Label("POWERBAND   •   0 RPM",22,true);live.TextColor=accent;live.HeightAnchor.ConstraintEqualTo(30).Active=true;shell.AddArrangedSubview(live);
        var nav=Row();for(int i=0;i<stations.Length;i++){int index=i;tabs[i]=Button(stations[i],()=>Show(index));nav.AddArrangedSubview(tabs[i]);}shell.AddArrangedSubview(nav);
        pageHost=new UIView();pageHost.ClipsToBounds=true;shell.AddArrangedSubview(pageHost);
        BuildDyno();BuildEcu();BuildHardware();BuildSetup();BuildAudio();BuildLogger();
        footer=Stack(UILayoutConstraintAxis.Horizontal,6);
        var controls=Row();start=Button("Start",()=>Change(e=>{if(e.State==0)e.Start();else e.Stop();}));
        controls.AddArrangedSubview(start);controls.AddArrangedSubview(Button("Pull",()=>Change(e=>e.Begin())));
        controls.AddArrangedSubview(Button("Abort",()=>{Change(e=>e.Abort());pedal.Value=0;}));footer.AddArrangedSubview(controls);
        var throttle=Stack(UILayoutConstraintAxis.Vertical,0);throttleLabel=Label("Throttle 0%",13,true);throttle.AddArrangedSubview(throttleLabel);
        pedal=Slider(0,100,0,v=>Change(e=>{if(e.Run==null)e.Pedal=v/100;}));throttle.AddArrangedSubview(pedal);footer.AddArrangedSubview(throttle);
        footer.Distribution=UIStackViewDistribution.FillEqually;
        shell.AddArrangedSubview(footer);
        BuildGrid();SyncConfig();Show(0);Refresh();
        timer=NSTimer.CreateRepeatingScheduledTimer(TimeSpan.FromMilliseconds(100),_=>Refresh());
    }
    UIStackView FixedPage(int index){
        var s=Stack(UILayoutConstraintAxis.Vertical,6);s.TranslatesAutoresizingMaskIntoConstraints=false;
        Mount(index,s);
        return s;
    }
    void Mount(int index,UIView v){
        pages[index]=v;v.Hidden=true;v.TranslatesAutoresizingMaskIntoConstraints=false;pageHost.AddSubview(v);
        pageConstraints[index]=new[]{v.TopAnchor.ConstraintEqualTo(pageHost.TopAnchor),v.BottomAnchor.ConstraintEqualTo(pageHost.BottomAnchor),v.LeadingAnchor.ConstraintEqualTo(pageHost.LeadingAnchor),v.TrailingAnchor.ConstraintEqualTo(pageHost.TrailingAnchor)};
    }
    UIStackView SettingsPage(int index){
        var sc=new UIScrollView{AlwaysBounceVertical=true};Mount(index,sc);
        var v=Stack(UILayoutConstraintAxis.Vertical,8);v.TranslatesAutoresizingMaskIntoConstraints=false;sc.AddSubview(v);
        NSLayoutConstraint.ActivateConstraints(new[]{v.TopAnchor.ConstraintEqualTo(sc.ContentLayoutGuide.TopAnchor,4),v.BottomAnchor.ConstraintEqualTo(sc.ContentLayoutGuide.BottomAnchor,-12),v.LeadingAnchor.ConstraintEqualTo(sc.ContentLayoutGuide.LeadingAnchor,2),v.TrailingAnchor.ConstraintEqualTo(sc.ContentLayoutGuide.TrailingAnchor,-2),v.WidthAnchor.ConstraintEqualTo(sc.FrameLayoutGuide.WidthAnchor,1,-4)});
        return v;
    }
    void Show(int index){
        ClearFocus();
        if(station==3&&index!=3)Change(e=>e.ReleaseRoll());
        for(int i=0;i<pages.Length;i++)NSLayoutConstraint.DeactivateConstraints(pageConstraints[i]);
        station=index;
        NSLayoutConstraint.ActivateConstraints(pageConstraints[index]);
        for(int i=0;i<pages.Length;i++){pages[i].Hidden=i!=index;tabs[i].BackgroundColor=i==index?UIColor.FromRGB(34,100,91):surface;}
        if(index==1)Paint();
        if(index==5)UpdateLogger();
    }
    public override void ViewDidLayoutSubviews(){
        base.ViewDidLayoutSubviews();
        if(footer==null)return;
        bool wide=View.Bounds.Width>View.Bounds.Height;
        if(wide==landscape && portraitPlot.Active==!wide)return;
        landscape=wide;
        portraitPlot.Active=!wide;portraitLog.Active=!wide;
        dynoBody.Axis=wide?UILayoutConstraintAxis.Horizontal:UILayoutConstraintAxis.Vertical;
        dynoBody.Distribution=wide?UIStackViewDistribution.FillEqually:UIStackViewDistribution.Fill;
        footer.Axis=wide?UILayoutConstraintAxis.Horizontal:UILayoutConstraintAxis.Vertical;
        footer.Distribution=wide?UIStackViewDistribution.FillEqually:UIStackViewDistribution.Fill;
        ecuActions.Axis=wide?UILayoutConstraintAxis.Horizontal:UILayoutConstraintAxis.Vertical;
        holdControls.Axis=wide?UILayoutConstraintAxis.Horizontal:UILayoutConstraintAxis.Vertical;
        holdControls.Distribution=wide?UIStackViewDistribution.FillEqually:UIStackViewDistribution.Fill;
        logBody.Axis=wide?UILayoutConstraintAxis.Horizontal:UILayoutConstraintAxis.Vertical;
        logBody.Distribution=wide?UIStackViewDistribution.FillEqually:UIStackViewDistribution.Fill;
    }
    void BuildDyno(){
        var page=FixedPage(0);
        dynoBody=Stack(UILayoutConstraintAxis.Vertical,6);page.AddArrangedSubview(dynoBody);
        var instrumentation=Stack(UILayoutConstraintAxis.Vertical,5);dynoBody.AddArrangedSubview(instrumentation);
        detail=Label("",14);detail.Lines=0;instrumentation.AddArrangedSubview(detail);
        result=Label("No completed pull",15,true);result.Lines=0;instrumentation.AddArrangedSubview(result);
        holdButton=Button("Cell hold: OFF",()=>Change(e=>{if(e.Run==null)e.Holding=!e.Holding;}));instrumentation.AddArrangedSubview(holdButton);
        holdControls=Stack(UILayoutConstraintAxis.Vertical,5);instrumentation.AddArrangedSubview(holdControls);
        var rpmControls=Stack(UILayoutConstraintAxis.Vertical,0);holdControls.AddArrangedSubview(rpmControls);
        holdLabel=Label("Hold RPM",12);rpmControls.AddArrangedSubview(holdLabel);
        holdRpm=Slider(800,8000,3000,v=>Change(e=>e.Hold=Math.Min(v,e.T.Limit-100)));rpmControls.AddArrangedSubview(holdRpm);
        var loadControls=Stack(UILayoutConstraintAxis.Vertical,0);holdControls.AddArrangedSubview(loadControls);
        loadLabel=Label("Hold load",12);loadControls.AddArrangedSubview(loadLabel);
        holdLoad=Slider(15,100,65,v=>Change(e=>e.Pressure=Math.Min(v,e.T.Turbo==0?100:220)));loadControls.AddArrangedSubview(holdLoad);
        var graph=Stack(UILayoutConstraintAxis.Vertical,4);dynoBody.AddArrangedSubview(graph);
        compareLabel=Label("HP (teal)  •  lb-ft (amber)",13,true);graph.AddArrangedSubview(compareLabel);
        plot=new DynoPlot {BackgroundColor=surface};portraitPlot=plot.HeightAnchor.ConstraintGreaterThanOrEqualTo(100);graph.AddArrangedSubview(plot);
        compareButton=Button("Compare pull",ChooseComparison);graph.AddArrangedSubview(compareButton);
    }
    void BuildEcu(){
        var page=FixedPage(1);
        ecuActions=Stack(UILayoutConstraintAxis.Horizontal,5);page.AddArrangedSubview(ecuActions);
        mapButton=Button(maps[0],()=>Choose("ECU map",maps,i=>{map=i;BuildGrid();}));var tools=Row();tools.AddArrangedSubview(mapButton);
        bankButton=Button("Bank A",SwitchBank);tools.AddArrangedSubview(bankButton);
        stepButton=Button("Normal",()=>{fine=!fine;Paint();});tools.AddArrangedSubview(stepButton);ecuActions.AddArrangedSubview(tools);
        var edits=Row();foreach(var delta in new[]{-5,-1,1,5}){int step=delta;edits.AddArrangedSubview(Button(delta>0?"+"+delta:delta.ToString(),()=>Adjust(step)));}
        edits.AddArrangedSubview(Button("Set",EditValue));ecuActions.AddArrangedSubview(edits);
        var actions=Row();selected=Label("",13,true);actions.AddArrangedSubview(selected);actions.AddArrangedSubview(Button("Undo",()=>HistoryStep(false)));actions.AddArrangedSubview(Button("Redo",()=>HistoryStep(true)));actions.AddArrangedSubview(Button("More",()=>Choose("Map tools",new[]{"Smooth cell","Copy tune to other bank","Reset map"},i=>{if(i==0)SmoothCell();else if(i==1)Change(e=>{if(e.Run==null){alternate=e.T.Copy();undoMaps[1-bank].Clear();redoMaps[1-bank].Clear();}});else ResetMap();})));page.AddArrangedSubview(actions);
        tableHost=new UIView();tableHost.ClipsToBounds=true;page.AddArrangedSubview(tableHost);
    }
    void BuildHardware(){
        var page=SettingsPage(2);
        var config=Row();engineButton=Button("Engine",SelectEngine);kitButton=Button("Turbo",SelectKit);config.AddArrangedSubview(engineButton);config.AddArrangedSubview(kitButton);page.AddArrangedSubview(config);
        hardwareInfo=Label("",15);hardwareInfo.Lines=0;page.AddArrangedSubview(hardwareInfo);
        page.AddArrangedSubview(Button("Reset engine (retain tune)",()=>{Tune t;lock(audio.Gate)t=audio.Engine.T.Copy();Replace(t);}));
        page.AddArrangedSubview(Label("Fuel & airflow",19,true));
        TuneSlider(page,"Fitted injectors",150,4000,t=>t.Injector,(t,v)=>t.FittedFlow=v," cc/min");
        TuneSlider(page,"Fuel pump",0,600,t=>t.PumpLph,(t,v)=>t.PumpLph=v," L/h");
        TuneSlider(page,"Runner offset",-160,200,t=>t.RunnerDelta,(t,v)=>t.RunnerDelta=v," mm");
        TuneSlider(page,"Throttle offset",-30,30,t=>t.ThrottleDelta,(t,v)=>t.ThrottleDelta=v," mm");
        TuneSlider(page,"Exhaust offset",-25,35,t=>t.PipeDelta,(t,v)=>t.PipeDelta=v," mm");
        page.AddArrangedSubview(Label("Engine blueprint & camshaft",19,true));
        RecipeSlider(page,"Bore",70,116,b=>b.Bore,(b,v)=>b.Bore=v," mm");
        RecipeSlider(page,"Stroke",60,120,b=>b.Stroke,(b,v)=>b.Stroke=v," mm");
        RecipeSlider(page,"Compression",8,14,b=>b.Compression,(b,v)=>b.Compression=v,":1");
        RecipeSlider(page,"Intake duration",184,272,b=>b.Intake,(b,v)=>b.Intake=v,"°");
        RecipeSlider(page,"Exhaust duration",184,280,b=>b.Exhaust,(b,v)=>b.Exhaust=v,"°");
        RecipeSlider(page,"Intake lift",7,17,b=>b.InLift,(b,v)=>b.InLift=v," mm");
        RecipeSlider(page,"Exhaust lift",7,17,b=>b.ExLift,(b,v)=>b.ExLift=v," mm");
        RecipeSlider(page,"Lobe separation",102,122,b=>b.Separation,(b,v)=>b.Separation=v,"°");
        RecipeSlider(page,"Cam advance",-10,12,b=>b.Advance,(b,v)=>b.Advance=v,"°");
        page.AddArrangedSubview(Button("Install blueprint (rescale VE)",()=>{Tune t;lock(audio.Gate){t=audio.Engine.T.Copy();}if(recipe==null||!recipe.Valid())return;var reference=t.Copy();t.Rebuild(recipe,Math.Min(1000000,Math.Max(1,t.Serial+1)));t.ScaleVE(reference);Replace(t);}));
    }
    void BuildSetup(){
        var page=SettingsPage(3);
        var help=Label("Xbox   A start/stop (ECU: bank) • X pull • B abort • RT throttle • LT anti-lag\nLB/RB stations • Y ECU/dyno • D-pad select • left stick map • right stick edit\nSettings: up/down focus • left/right adjust • stop engine to swap hardware",13);help.Lines=0;page.AddArrangedSubview(help);
        var mods=Row();dfco=Button("DFCO",()=>Change(e=>e.T.DFCO=!e.T.DFCO));als=Button("ALS",()=>Change(e=>e.T.Drive.Enabled=!e.T.Drive.Enabled));guard=Button("Knock guard",()=>Change(e=>e.T.Guard=!e.T.Guard));mods.AddArrangedSubview(dfco);mods.AddArrangedSubview(als);mods.AddArrangedSubview(guard);page.AddArrangedSubview(mods);
        page.AddArrangedSubview(Label("ECU setup",19,true));
        TuneSlider(page,"Idle speed",650,1600,t=>t.Idle,(t,v)=>t.Idle=v," rpm");
        TuneSlider(page,"Rev limit",4000,8200,t=>t.Limit,(t,v)=>t.Limit=v," rpm");
        TuneSlider(page,"Injector calibration",150,4000,t=>t.Flow,(t,v)=>t.Flow=v," cc/min");
        TuneSlider(page,"Fuel octane",87,100,t=>t.Octane,(t,v)=>t.Octane=v,"");
        TuneSlider(page,"Boost limit",5,18,t=>t.BoostLimit,(t,v)=>t.BoostLimit=v," psi");
        TuneSlider(page,"Intercooler",0,95,t=>t.Intercooler,(t,v)=>t.Intercooler=v,"%");
        var fan=Button("Toggle dyno fan",()=>Change(e=>e.CellFan=!e.CellFan));page.AddArrangedSubview(fan);
        TuneSlider(page,"Ambient air",-10f,50f,t=>t.Ambient,(t,v)=>t.AmbientDelta=v-24," °C");
        TuneSlider(page,"Core mass",2f,22f,t=>t.CoreKg,(t,v)=>t.MassDelta=v-6," kg");
        TuneSlider(page,"Duct airflow",20f,180f,t=>t.FaceFlow,(t,v)=>t.DuctDelta=v-100,"%");
        TuneSlider(page,"Soft limit band",0f,900f,t=>t.Drive.SoftBand,(t,v)=>t.Drive.SoftBand=v," rpm");
        TuneSlider(page,"Limiter retard",0f,40f,t=>t.Drive.LimitRetard,(t,v)=>t.Drive.LimitRetard=v,"°");
        TuneSlider(page,"Resume drop",40f,600f,t=>t.Drive.ResumeDrop,(t,v)=>t.Drive.DropDelta=v-155," rpm");
        TuneSlider(page,"Lift retard",0f,60f,t=>t.Drive.LiftDegrees,(t,v)=>t.Drive.LiftDegrees=v,"°");
        TuneSlider(page,"Lift fuel",0f,30f,t=>t.Drive.LiftFuel,(t,v)=>t.Drive.LiftFuel=v,"%");
        TuneSlider(page,"Lift duration",150f,3500f,t=>t.Drive.LiftDuration,(t,v)=>t.Drive.DurationDelta=v-950," ms");
        TuneSlider(page,"Battery voltage",10f,15f,t=>14+t.VoltageDelta,(t,v)=>t.VoltageDelta=v-14," V");
        TuneSlider(page,"Dead time",0.3f,2f,t=>t.Dead,(t,v)=>t.Dead=v," ms");
        TuneSlider(page,"Voltage compensation",0f,150f,t=>t.Drive.DeadComp,(t,v)=>t.Drive.DeadComp=v,"%");
        TuneSlider(page,"DFCO delay",0f,2000f,t=>t.Drive.DelayMs,(t,v)=>t.Drive.DelayMs=v," ms");
        TuneSlider(page,"Minimum pedal for ALS",40f,100f,t=>t.Drive.MinPedal,(t,v)=>t.Drive.MinPedal=v,"%");
        var roll=Button("Hold for rolling anti-lag",()=>{});roll.TouchDown+=(_,_)=>Change(e=>e.RollKey=true);
        roll.TouchUpInside+=(_,_)=>Change(e=>{e.RollKey=false;e.ReleaseRoll();});roll.TouchUpOutside+=(_,_)=>Change(e=>{e.RollKey=false;e.ReleaseRoll();});roll.TouchCancel+=(_,_)=>Change(e=>{e.RollKey=false;e.ReleaseRoll();});page.AddArrangedSubview(roll);
        TuneSlider(page,"ALS minimum RPM",2000,5500,t=>t.Drive.MinSpeed,(t,v)=>t.Drive.MinSpeed=v," rpm");
        TuneSlider(page,"ALS pressure",2,15,t=>t.Drive.Boost,(t,v)=>t.Drive.Boost=v," psi");
        TuneSlider(page,"ALS retard",5,40,t=>t.Drive.Retard,(t,v)=>t.Drive.Retard=v,"°");
    }
    void BuildAudio(){
        var page=SettingsPage(4);
        page.AddArrangedSubview(Label("Exhaust & acoustic mix",20,true));
        page.AddArrangedSubview(Button("Exhaust profile",()=>Choose("Exhaust",new[]{"Mild","Street","Open"},i=>{lock(audio.Gate)audio.Pipe=i;})));
        audioState=Label("",14);audioState.Lines=0;page.AddArrangedSubview(audioState);
        AddSlider(page,"Master volume",0,100,65,v=>{lock(audio.Gate)audio.Volume=v/100;},"%");
        AddSlider(page,"Room reflections",0,100,58,v=>audio.Configure(m=>m.Room=v/100),"%");
        AddSlider(page,"Turbo",0,150,72,v=>audio.Configure(m=>m.TurboLevel=v/100),"%");
        AddSlider(page,"Decel",0,150,100,v=>audio.Configure(m=>m.DecelLevel=v/100),"%");
        AddSlider(page,"Afterfire",0,150,100,v=>audio.Configure(m=>m.PopLevel=v/100),"%");
        AddSlider(page,"Mic distance",0,100,35,v=>audio.Configure(m=>m.Distance=v/100),"%");
        AddSlider(page,"Room decay",0,100,58,v=>audio.Configure(m=>m.Decay=v/100),"%");
        AddSlider(page,"Recorded texture",0,150,100,v=>audio.Configure(m=>m.Body=v/100),"%");
        page.AddArrangedSubview(Button("Microphone position",()=>Choose("Microphone",new[]{"Room","Exhaust","Engine bay"},i=>audio.Configure(m=>m.Mic=i))));
    }
    void BuildLogger(){
        var page=FixedPage(5);var tools=Row();
        logChannel=Button("Engine",()=>Choose("Logger channels",new[]{"Engine","Fuel / lambda","Boost","Ignition / knock","Temperatures","Charge air","Cooling","Cut / lift"},i=>{logMode=i;UpdateLogger();}));tools.AddArrangedSubview(logChannel);
        logFreeze=Button("Freeze",()=>{frozen=!frozen;if(frozen)frozenFrames=history.ToArray();UpdateLogger();});tools.AddArrangedSubview(logFreeze);
        tools.AddArrangedSubview(Button("Clear",()=>{history.Clear();frozen=false;frozenFrames=null;UpdateLogger();}));page.AddArrangedSubview(tools);
        logBody=Stack(UILayoutConstraintAxis.Vertical,5);page.AddArrangedSubview(logBody);
        var info=Stack(UILayoutConstraintAxis.Vertical,5);logBody.AddArrangedSubview(info);
        loggerTitle=Label("",15,true);loggerTitle.Lines=0;info.AddArrangedSubview(loggerTitle);
        logSummary=Label("",14);logSummary.Lines=0;info.AddArrangedSubview(logSummary);
        logPlot=new DynoPlot {BackgroundColor=surface};portraitLog=logPlot.HeightAnchor.ConstraintGreaterThanOrEqualTo(100);logBody.AddArrangedSubview(logPlot);
    }
    void AddSlider(UIStackView page,string name,float min,float max,double value,Action<double> change,string unit){
        var label=Label(name+"  "+value.ToString("0.0")+unit,14,true);page.AddArrangedSubview(label);
        var s=Slider(min,max,(float)Math.Clamp(value,min,max),v=>{label.Text=name+"  "+v.ToString("0.0")+unit;change(v);});page.AddArrangedSubview(s);
    }
    void TuneSlider(UIStackView page,string name,float min,float max,Func<Tune,double> get,Action<Tune,double> set,string unit){
        var label=Label(name,14,true);page.AddArrangedSubview(label);
        var s=Slider(min,max,min,v=>Change(e=>{if(e.Run!=null)return;set(e.T,v);label.Text=name+"  "+get(e.T).ToString("0.0")+unit;}));page.AddArrangedSubview(s);
        setupSync.Add(t=>{double value=get(t);s.Value=(float)Math.Clamp(value,min,max);label.Text=name+"  "+value.ToString("0.0")+unit;});
    }
    void RecipeSlider(UIStackView page,string name,float min,float max,Func<Blueprint,double> get,Action<Blueprint,double> set,string unit){
        var label=Label(name,14,true);page.AddArrangedSubview(label);
        var s=Slider(min,max,min,v=>{if(recipe==null)return;set(recipe,v);label.Text=name+"  "+v.ToString("0.0")+unit;});page.AddArrangedSubview(s);
        recipeSync.Add(b=>{double v=get(b);s.Value=(float)v;label.Text=name+"  "+v.ToString("0.0")+unit;});
    }
    void SyncConfig(){
        Tune t;lock(audio.Gate)t=audio.Engine.T.Copy();
        recipe=t.Build?.Copy()??Blueprint.Base(t.Model);
        foreach(var sync in setupSync)sync(t);foreach(var sync in recipeSync)sync(recipe);
        hardwareInfo.Text=$"{t.Spec.Label}   •   {t.Kit}\n{t.Spec.Count} cylinders  ·  {t.Injector:0} cc/min injectors  ·  Target {t.Goal} hp";
    }
    void ChooseComparison(){
        if(runs.Count==0)return;
        var names=new List<string>{"None"};names.AddRange(runs.Select((p,i)=>$"Pull {i+1}   {p.HP:0} hp  /  {p.TQ:0} lb-ft"));
        Choose("Reference pull",names.ToArray(),i=>{comparison=i-1;compareLabel.Text=i==0?"HP (teal)  •  lb-ft (amber)":$"HP / lb-ft   •   Ref #{i}";UpdateDynoPlot();});
    }
    void UpdateDynoPlot(){
        double[][] current;lock(audio.Gate){var e=audio.Engine;current=(e.Run??e.Result)?.Points.ToArray()??Array.Empty<double[]>();}
        var reference=comparison>=0&&comparison<runs.Count?runs[comparison].Points.ToArray():null;
        plot.SetPull(current,reference);
    }
    void UpdateLogger(){
        if(logPlot==null)return;
        var data=frozen?frozenFrames??Array.Empty<double[]>():history.ToArray();
        var names=new[]{"RPM / MAP / throttle","AFR / target / injector duty","Boost / target / WG duty","Spark / correction / knock","Coolant / oil / charge","Ambient / compressor / outlet °C","Core °C / heat kW / pressure loss","Cut % / lift retard ° / dead time ms"};
        int[][] channels={new[]{1,2,3},new[]{4,5,11},new[]{20,21,22},new[]{7,8,17},new[]{15,35,24},new[]{38,39,41},new[]{40,42,37},new[]{43,44,45}};
        double[][] scales={new[]{8200.0,220,100},new[]{25.0,25,100},new[]{20.0,20,100},new[]{60.0,15,30},new[]{130.0,150,120},new[]{60.0,250,150},new[]{160.0,120,30},new[]{100.0,60,3}};
        loggerTitle.Text=names[logMode];logChannel.SetTitle(new[]{"Engine","Fuel","Boost","Ignition","Temperatures","Charge air","Cooling","Cut / lift"}[logMode],UIControlState.Normal);logFreeze.SetTitle(frozen?"Resume":"Freeze",UIControlState.Normal);
        if(data.Length>0){var d=data[^1];logSummary.Text=$"{d[1]:0} RPM   •   {d[9]:0} hp\n{d[6]:0.00} λ   •   {d[20]:0.0} psi\n{d[7]:0.0}° spark   •   {d[17]:0} knock\n{data.Length/10.0:0.0} s buffer";}
        else logSummary.Text="Waiting for samples";
        logPlot.SetLog(data,channels[logMode],scales[logMode]);
    }
    public void Resume(){ if(foreground)return;foreground=true;padTimer=NSTimer.CreateRepeatingScheduledTimer(TimeSpan.FromSeconds(1.0/60),_=>ReadPad());clock.Restart();last=accumulator=lastAdvance=0;audio.Start();lastAudioBlocks=audio.Blocks; }
    public void Suspend(){foreground=false;padTimer?.Invalidate();padTimer=null;DropPad();Change(e=>{e.Abort();e.ReleaseRoll();e.RollKey=false;});if(pedal!=null)pedal.Value=0;audio.Stop();}
    UIStackView Stack(UILayoutConstraintAxis axis,nfloat spacing)=>new(){Axis=axis,Spacing=spacing,Alignment=UIStackViewAlignment.Fill};
    UIStackView Row(){var v=Stack(UILayoutConstraintAxis.Horizontal,6);v.Distribution=UIStackViewDistribution.FillEqually;return v;}
    UILabel Label(string text,nfloat size,bool bold=false)=>new(){Text=text,TextColor=ink,Font=bold?UIFont.BoldSystemFontOfSize(size):UIFont.SystemFontOfSize(size),Lines=1,AdjustsFontSizeToFitWidth=true,MinimumScaleFactor=.65f};
    UIButton Button(string text,Action action){var b=UIButton.FromType(UIButtonType.System); b.SetTitle(text,UIControlState.Normal);b.SetTitleColor(ink,UIControlState.Normal);b.BackgroundColor=surface;b.Layer.CornerRadius=8;b.TitleLabel.Font=UIFont.BoldSystemFontOfSize(13);b.TitleLabel.AdjustsFontSizeToFitWidth=true;b.HeightAnchor.ConstraintEqualTo(42).Active=true;b.TouchUpInside+=(_,_)=>action();return b;}
    UISlider Slider(float min,float max,float value,Action<double> change){var s=new UISlider{MinValue=min,MaxValue=max,Value=value,Continuous=true,MinimumTrackTintColor=accent};s.ValueChanged+=(_,_)=>change(s.Value);return s;}
    void Change(Action<Engine> action){lock(audio.Gate)action(audio.Engine);}
    void Replace(Tune tune){audio.Replace(tune);pedal.Value=0;holdLoad.MaxValue=tune.Turbo==0?100:220;holdLoad.Value=65;holdRpm.Value=3000;if(alternate!=null&&!tune.Matches(alternate)){alternate=null;bank=0;}
        foreach(var s in undoMaps.Concat(redoMaps))s.Clear();previous=null;comparison=-1;compareLabel.Text="HP (teal)  •  lb-ft (amber)";history.Clear();frozen=false;frozenFrames=null;lastSample=-1;plot.SetPull(Array.Empty<double[]>(),null);BuildGrid();SyncConfig();Refresh();}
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
    string Format(double d)=>d.ToString(map==1?"0.000":"0.0",CultureInfo.InvariantCulture);
    void Paint(){if(grid==null)return;
        bankButton.SetTitle(bank==0?"Bank A":"Bank B",UIControlState.Normal);
        stepButton.SetTitle(fine?"Fine":"Normal",UIControlState.Normal);double[] values,rows;lock(audio.Gate){values=(double[])audio.Engine.T.Table.Clone();rows=audio.Engine.T.Rows(map);}mapButton.SetTitle(maps[map],UIControlState.Normal);
        for(int i=0;i<17;i++)for(int j=0;j<10;j++){var b=cells[i,j];var v=values[map*170+j*17+i];b.SetTitle(Format(v),UIControlState.Normal);b.BackgroundColor=i==col&&j==row?UIColor.FromRGB(34,100,91):i==activeCol&&j==activeRow?UIColor.FromRGB(90,67,28):surface;}
        selected.Text=$"{Tune.R[col]:0} RPM  •  {rows[row]:0} {(map==5?"°C":map>=4?"%":"kPa")}  •  {Format(values[map*170+row*17+col])}";
    }
    void Adjust(int steps)=>EditMap(t=>t.Set(map,col,row,t.Get(map,col,row)+steps*(map==1?(fine?.001:.01):(fine?.1:1))));
    void EditValue(){var dialog=UIAlertController.Create("Set "+maps[map],$"Range {Tune.Min[map]} – {Tune.Max[map]}",UIAlertControllerStyle.Alert);double old;lock(audio.Gate)old=audio.Engine.T.Get(map,col,row);dialog.AddTextField(t=>{t.Text=Format(old);t.KeyboardType=UIKeyboardType.NumbersAndPunctuation;});dialog.AddAction(UIAlertAction.Create("Cancel",UIAlertActionStyle.Cancel,null));dialog.AddAction(UIAlertAction.Create("Apply",UIAlertActionStyle.Default,_=>{if(double.TryParse(dialog.TextFields[0].Text,NumberStyles.Float,CultureInfo.InvariantCulture,out var v)&&double.IsFinite(v)){EditMap(t=>t.Set(map,col,row,v));}}));PresentViewController(dialog,true,null);}
    void ResetMap()=>EditMap(t=>Array.Copy(t.Baseline().Table,map*170,t.Table,map*170,170));
    void Refresh(){
        if(live==null)return;
        if(foreground&&audio.Online){
            double now=clock.Elapsed.TotalSeconds;long blocks=audio.Blocks;
            if(blocks!=lastAudioBlocks){lastAudioBlocks=blocks;lastAdvance=now;}
            else if(now-lastAdvance>1.5)audio.Fault("Audio callback stalled; simulation continues");
        }
        Engine e;Pull completed;int x,y;
        lock(audio.Gate){
            if(foreground&&!audio.Online){double now=clock.Elapsed.TotalSeconds;accumulator+=Math.Min(.25,now-last);while(accumulator>=Engine.Dt){audio.Engine.Tick();accumulator-=Engine.Dt;}}
            last=clock.Elapsed.TotalSeconds;
            e=audio.Engine.Snapshot();completed=e.Result;x=Math.Clamp((int)Math.Round(e.X),0,16);y=Math.Clamp((int)Math.Round(e.MapY(map)),0,9);
        }
        live.Text=$"{(bank==0?"A":"B")} • {e.T.Spec.Name}  •  {e.Rpm:0} RPM   {e.Power:0} hp   {(e.State==0?"OFF":e.State==1?"CRANK":e.Run!=null?"DYNO":e.Holding?"HOLD":e.Cut?"DFCO":"LIVE")}";
        detail.Text=$"{e.Torque*.737562:0} lb-ft   •   MAP {e.Map:0} kPa   •   TPS {e.Tps:0}%\nλ {e.Wb:0.00} / {e.Target:0.00}   •   AFR {e.Wb*14.7:0.0}   •   Spark {e.Spark:0.0}°\nBoost {e.Boost:0.0} psi   •   Duty {e.Duty:0}%   •   Knock {e.Knocks}   •   KR {e.Kr:0.0}°\nFan {(e.CellFan?"ON":"OFF")} • {e.Ect:0}°C   •   Rail {e.RailKpa:0} kPa   •   Damage {e.Damage:0.0}%";
        engineButton.SetTitle(e.T.Spec.Label,UIControlState.Normal);kitButton.SetTitle(e.T.Kit,UIControlState.Normal);
        start.SetTitle(e.State==0?"Start engine":"Stop engine",UIControlState.Normal);
        holdButton.SetTitle(e.Holding?"Cell hold: ON":"Cell hold: OFF",UIControlState.Normal);
        throttleLabel.Text=$"{(pad!=null?"RT":"Throttle")} {e.Pedal*100:0}%";holdLabel.Text=$"Hold RPM {e.Hold:0}";loadLabel.Text=$"Hold load {e.Pressure:0} kPa";
        dfco.SetTitle(e.T.DFCO?"DFCO ON":"DFCO OFF",UIControlState.Normal);als.SetTitle(e.T.Drive.Enabled?"ALS ON":"ALS OFF",UIControlState.Normal);guard.SetTitle(e.T.Guard?"Guard ON":"Guard OFF",UIControlState.Normal);
        result.Text=e.Run!=null?(e.Run.Staging?"Staging dyno pull…":"Pull in progress…"):completed!=null?$"{completed.HP:0.0} hp  /  {completed.TQ:0.0} lb-ft\n{completed.Knocks} knock events · {(completed.Clean?"Clean pull":"Review pull")}":string.IsNullOrEmpty(e.Message)?"No completed pull":e.Message;
        if(completed!=previous){previous=completed;if(completed!=null){runs.Add(completed);if(runs.Count>10){runs.RemoveAt(0);comparison--;}}}
        if(station==0)UpdateDynoPlot();
        if(e.Time>=lastSample+.099||e.Time<lastSample){history.Enqueue(e.Frame());while(history.Count>600)history.Dequeue();lastSample=e.Time;}
        if(station==5&&!frozen)UpdateLogger();
        if(!pedal.Tracking)pedal.Value=(float)(e.Pedal*100);
        if(x!=activeCol||y!=activeRow){activeCol=x;activeRow=y;if(station==1)Paint();}
        audioState.Text=audio.Online?"48 kHz native audio · 240 Hz simulation":"Audio unavailable · simulation clock fallback "+audio.Error;
    }
}
sealed class DynoPlot : UIView {
    double[][] points=Array.Empty<double[]>(), reference;
    int[] channels={9,10};
    double[] scales;
    bool log;
    public void SetPull(double[][] data,double[][] compare){points=data;reference=compare;channels=new[]{9,10};scales=null;log=false;SetNeedsDisplay();}
    public void SetLog(double[][] data,int[] values,double[] ranges){points=data;reference=null;channels=values;scales=ranges;log=true;SetNeedsDisplay();}
    public override void Draw(CGRect rect){
        base.Draw(rect);var c=UIGraphics.GetCurrentContext();if(c==null)return;
        nfloat left=12,top=12,width=Bounds.Width-24,height=Bounds.Height-24;if(width<=0||height<=0)return;
        c.SetStrokeColor(UIColor.FromRGB(65,72,82).CGColor);c.SetLineWidth(1);
        for(int i=0;i<=4;i++){nfloat y=top+height*i/4;c.MoveTo(left,y);c.AddLineToPoint(left+width,y);}c.StrokePath();
        var colors=new[]{UIColor.FromRGB(87,217,180),UIColor.FromRGB(255,179,83),UIColor.FromRGB(119,168,255)};
        double max=100;foreach(var data in new[]{points,reference})if(data!=null)foreach(var p in data)foreach(int ch in channels)max=Math.Max(max,p[ch]);
        double begin=log?(points.Length>0?points[0][0]:0):1000;
        double end=log?Math.Max(begin+1,points.Length>0?points[^1][0]:0):8000;
        void Trace(double[][] data,bool isRef){
            if(data==null||data.Length<2)return;
            for(int ch=0;ch<channels.Length;ch++){
                c.SetStrokeColor(colors[ch].ColorWithAlpha(isRef?.35f:1).CGColor);c.SetLineWidth(isRef?1:2);
                double scale=log?scales[ch]:max;
                for(int i=0;i<data.Length;i++){var d=data[i];nfloat x=left+(nfloat)Math.Clamp(((log?d[0]:d[1])-begin)/(end-begin),0,1)*width,y=top+height-(nfloat)Math.Clamp(d[channels[ch]]/scale,0,1)*height;if(i==0)c.MoveTo(x,y);else c.AddLineToPoint(x,y);}c.StrokePath();
            }
        }Trace(reference,true);Trace(points,false);
    }
}
