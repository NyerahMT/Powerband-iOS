using System;
using System.Drawing;
using System.Linq;
using System.IO;

namespace Powerband {
partial class Garage {
    void Setting(string label,double val,double min,double max,double delta,float x,float y,Action<double> update){
        TextAt(label,x,y,15,White);
        Action<double> set=v=>{
            if(!Editable())return;
            double next=Math.Round(Tune.Clip(v,min,max),2);
            if(Math.Abs(next-val)<.00001)return;
            Snapshot();update(next);Dirty();
        };
        Btn("−",x+304,y-15,38,31,()=>set(val-delta));
        Btn(val.ToString("0.##"),x+349,y-15,107,31,()=>Input(label,set,min,max),3);
        Btn("+",x+463,y-15,38,31,()=>set(val+delta));
    }
    void Toggle(string label,bool value,float x,float y,Action fn){
        TextAt(label,x,y,15,White);
        Btn(value?"On":"Off",x+401,y-15,100,31,()=>{if(!Editable())return;Snapshot();fn();Dirty();},value?3:0);
    }
    void Overlay(){
        bool page=WorkspacePanel();
        if(!page)Box(0,0,W,900,Color.FromArgb(190,Bg));
        bool drive=panel=="dfco"||panel=="rolling";
        float h=drive?685:panel=="hardware"?544:panel=="boost"?476:panel=="audio"?646:panel=="setup"?714:panel=="help"?669:panel=="input"?235:panel=="files"?327:381;
        float x=page?48:W/2-250,y=page?204:450-h/2;
        if(page){h=Math.Min(h,660);Card(16,204,W-32,660);}
        if(!page)Card(x-26,y,552,h);
        string title=drive?"ECU   /   DFCO and rolling anti-lag":panel=="hardware"?"Hardware":panel=="boost"?"Boost control":panel=="input"?inputName:panel=="help"?"Quick guide":panel=="audio"?"Audio mixer":panel=="setup"?"ECU setup":"Tune files";
        TextAt(title,x,y+33,21,White,1);
        if(!page)Btn("Close",x+428,y+15,74,36,CancelPanel,2);Line(x-26,y+64,page?W-32:x+526,y+64,LineColor);y+=page?82:98;
        if(page&&panel!="files"&&panel!="hardware"&&panel!="audio"){
            Btn(session.Bank==0?"Bank A":"Bank B",W-344,218,91,34,Bank);
            Btn("Undo",W-243,218,86,34,()=>Back(false),2,undo.Count>0);
            Btn("Redo",W-150,218,86,34,()=>Back(true),2,redo.Count>0);
        }
        if(drive){DriveOverlay(x,y);return;}
        if(panel=="input"){
            Box(x,y-8,500,48,Ink,5);
            TextAt(typed==""?numberHint:typed,x+14,y+16,19,typed==""?Muted:White,3);
            Btn("Apply     Enter",x,y+65,500,43,ApplyNumber,1);return;
        }
        if(panel=="hardware"){
            TextAt("Engine",x,y,15,White,1);
            for(int i=0;i<4;i++){
                int k=i;var spec=Hardware.All[k];
                Btn(spec.Label,x+(k%2)*255,y+21+(k/2)*49,244,42,()=>nextModel=k,nextModel==k?3:0);
            }
            TextAt("Induction",x,y+141,15,White,1);
            for(int i=0;i<3;i++){
                int k=i;
                string label=k==0?"NA":(nextModel==3?"Twin ":"")+Hardware.Packages[k];
                Btn(label,x+k*170,y+162,159,41,()=>nextTurbo=k,nextTurbo==k?3:0);
            }
            var hwd=Hardware.All[nextModel];
            TextAt(nextTurbo==0?"Direct response and no compressor restriction.":nextTurbo==1?"S48    /    Early spool, more restriction at high flow.":"R68    /    More inertia, greater top-end flow.",x,y+232,15,Teal);
            TextAt(hwd.Limit+" rpm   •   firing order  "+string.Join(" – ",hwd.Order),x,y+265,14,White);
            TextAt("Each setup keeps its own A/B tunes and best clean pull.",x,y+308,14,Muted);
            TextAt("Changing hardware stops the engine and clears live data.",x,y+331,14,Muted);
            Btn("Engine builder",x,y+371,243,44,delegate{OpenStudio();if(studio!=null&&(nextModel!=engine.T.Model||nextTurbo!=engine.T.Turbo))SetBase(nextModel,nextTurbo);},3);
            Btn("Install setup",x+253,y+371,247,44,()=>Install(nextModel,nextTurbo),1);return;
        }
        if(panel=="boost"){BoostPage(x,y);return;}
        if(panel=="audio"){
            TextAt(output==null||output.Online?"48 kHz    /    Stereo    /    Windows PCM":"Audio device offline. Restart after connecting output.",x,y,14,output==null||output.Online?Teal:Gold);
            string[] names={"Street","Track","Open"},positions={"Dyno room","Tailpipe","Engine bay"};
            for(int i=0;i<3;i++){
                int n=i;
                Btn(names[i],x+i*170,y+26,160,36,()=>{session.Sound.Pipe=n;Dirty();},session.Sound.Pipe==i?3:0);
                Btn(positions[i],x+i*170,y+102,160,36,()=>{session.Sound.Mic=n;Dirty();},session.Sound.Mic==i?3:0);
            }
            TextAt("Microphone position",x,y+83,14,Muted);
            Slider("Room reflections",(session.Sound.Room*100).ToString("F0")+"%",x,y+175,500,session.Sound.Room,v=>{session.Sound.Room=v;Dirty();});
            Slider("Turbo and bypass",(session.Sound.TurboLevel*100).ToString("F0")+"%",x,y+237,500,session.Sound.TurboLevel/1.5,v=>{session.Sound.TurboLevel=v*1.5;Dirty();});
            Slider("Intake to exhaust balance",session.Sound.Mix.ToString("F2"),x,y+299,500,(session.Sound.Mix-.25)/1.35,v=>{session.Sound.Mix=.25+1.35*v;Dirty();});
            Slider("Master volume",(session.Volume*100).ToString("F0")+"%",x,y+361,500,session.Volume,v=>{session.Volume=v;Dirty();});
            Fader("Decel volume",session.Sound.DecelLevel,2,x,y+420,500,v=>{session.Sound.DecelVolume=v;Dirty();});
            Btn(session.Mute?"Unmute     M":"Mute     M",x,y+477,240,39,()=>{session.Mute=!session.Mute;Dirty();});
            Btn("Sound Studio    S",x+251,y+477,249,39,OpenStudio,3,engine.Run==null);return;
        }

        if(panel=="files"){
            int bank=session.Bank;
            TextAt("Bank "+(bank==0?"A":"B")+" is active. Both banks save on this PC.",x,y,15,Muted);
            Btn("Copy to "+(bank==0?"B":"A"),x,y+31,154,38,delegate{
                session.Banks[1-bank]=engine.T.Copy();Dirty();Notice("Copied current tune");panel="";
            });
            Btn("Swap banks",x+164,y+31,152,38,()=>{Bank();panel="";});
            Btn("Restore stock",x+326,y+31,174,38,delegate{if(Editable()){Snapshot();Change(stock.Copy());panel="";}});
            Btn("Import tune",x,y+92,244,39,()=>Files(true,false));
            Btn("Export tune",x+256,y+92,244,39,()=>Files(false,false));
            TextAt("Export a JSON backup before overwriting a bank.",x,y+174,14,Muted);return;
        }
        if(panel=="setup"){
            var t=engine.T;
            Setting("Idle speed    /    rpm",t.Idle,650,1600,50,x,y,v=>t.Idle=v);
            Setting("Rev limit    /    rpm",t.Limit,4000,8200,100,x,y+42,v=>t.Limit=v);
            Setting("Injector calibration    /    cc per min",t.Flow,150,4000,50,x,y+84,v=>t.Flow=v);
            Setting("Injector dead time    /    ms",t.Dead,.3,2,.01,x,y+126,v=>t.Dead=v);
            Setting("Acceleration enrichment    /    %",t.Accel,0,180,5,x,y+168,v=>t.Accel=v);
            Setting("Fuel octane    /    AKI",t.Octane,87,100,1,x,y+210,v=>t.Octane=v);
            Setting("Fan activation    /    °C",t.Fan,75,115,1,x,y+252,v=>t.Fan=v);
            Toggle("Closed-loop fuel control",t.Closed,x,y+294,()=>t.Closed=!t.Closed);
            Toggle("Knock retard",t.Guard,x,y+336,()=>t.Guard=!t.Guard);
            Btn("DFCO    /    "+(t.DFCO?"On":"Off")+"    ›",x,y+361,243,35,()=>panel="dfco",3);
            Btn("Rolling anti-lag    /    "+(t.Turbo==0?"Turbo only":t.Drive.Enabled?"On":"Off")+"    ›",x+253,y+361,247,35,()=>panel="rolling",3);
            Toggle("Cold engine on reset",t.Cold,x,y+420,()=>t.Cold=!t.Cold);
            Setting("Fitted injectors    /    cc per min",t.Injector,150,4000,100,x,y+462,v=>{t.FittedFlow=v;t.Flow=v;});
            Setting("Voltage compensation    %",t.Drive.DeadComp,0,150,5,x,y+504,v=>t.Drive.DeadComp=v);
            float b=x+Math.Min(726,(W-96)/2);
            Line(b-48,y,b-48,y+550,LineColor);
            LimitControls(null,q,b,y-4,501);
            TextAt("Dead time at "+(14+t.VoltageDelta).ToString("0.##")+" V    /    "+q.DeadCommand.ToString("F3")+" ms",b,y+434,15,Teal,1);
            TextAt("100% follows battery voltage. Set base dead time at 14 V.",b,y+462,14,Muted);
            Btn("Preview limiter",b,y+513,241,41,()=>OpenProgram(7),3);
            Btn("Log cut and lift",b+251,y+513,250,41,()=>FlowLog(12));
            if(t.Turbo>0)Btn("Boost control   /   Gains and protection",x,y+537,500,36,()=>panel="boost",3);
            else TextAt("Select a turbo in Hardware to enable boost control.",x,y+561,14,Muted);return;
        }
        string[] help={
            "I   Start or stop      W   Rev      Space   Lift      D   Pull or abort",
            "P   Pause      R   Reset health and temperature      M   Mute",
            "Drag to select. Shift + wheel or right stick for fine steps.",
            "Double-click or Enter sets a value. Shift + arrows extends a range.",
            "Ctrl C / V copies or pastes. Ctrl Z / Y undoes or redoes edits.",
            "Blend fills between end cells. A white corner marks an edit.",
            "More VE commands more fuel. Watch target and delayed AFR.",
            "Cell hold applies the brake. A weak engine may fall below target.",
            "Follow selects the nearest cell. The ring shows interpolation.",
            "B switches tune banks. Dyno stores 20 runs and their tunes.",
            "Dashed lines show your reference. Freeze the logger and hover.",
            "ECU setup   DFCO and rolling anti-lag. Free rev   Hold L + W.",
            "H   Hardware      S   Audio studio",
            "Boost and WGDC use pedal position. IAT ° adds spark correction.",
            "Use VE error after warm steady holds. Red marks indicate knock.",
            "Hit your power target with no knock, boost cuts, or lean events",
            "over 0.1 s, and less than 0.05% damage during the sweep.",
            "Fictional engine. Never transfer these maps to a vehicle."};
        for(int i=0;i<help.Length;i++)TextAt(help[i],x,y+i*30,15,i<2?Teal:i==help.Length-1?Gold:White);
    }
    }
}
