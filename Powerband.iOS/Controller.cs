using System;
using System.Runtime.InteropServices;
using System.Drawing;

namespace Powerband {
partial class Garage {
    [StructLayout(LayoutKind.Sequential)]
    struct PadState {public uint Packet;public ushort Buttons;public byte LT,RT;public short LX,LY,RX,RY;}
    ushort lastPad;
    bool waitPadRelease;
    int digit;
    bool padNudge;
    const string digitsPad="123456789-0.";
    void PadNumber(PadState p){
        if(Press(p,1))digit=(digit+9)%12;
        if(Press(p,2))digit=(digit+3)%12;
        if(Press(p,4))digit=(digit+11)%12;
        if(Press(p,8))digit=(digit+1)%12;
        if(Press(p,0x1000)&&typed.Length<9)typed+=digitsPad[digit];
        if(Press(p,0x4000)&&typed.Length>0)typed=typed.Substring(0,typed.Length-1);
        if(Press(p,0x2000))CancelPanel();
        if(Press(p,0x10))ApplyNumber();
    }
    bool padOnline,padThrottle,padRoll,padClick;
    float cursorX=300,cursorY=300;
    double Axis(short v){return Math.Abs((int)v)<6500?0:v/32768.0;}
    bool Press(PadState p,int mask){return (p.Buttons&mask)!=0&&(lastPad&mask)==0;}
    void ReleasePad(){
        if(padThrottle){engine.Pedal=0;padThrottle=false;}
        if(padRoll){engine.ReleaseRoll();padRoll=false;}
        if(padClick){slide=null;dragGrid=false;padClick=false;}
        lastPad=0;padOnline=false;
    }
    void PollPad(){
        if(checking)return;
        var device=GameController.GCController.Controllers.FirstOrDefault(c=>c.ExtendedGamepad!=null);
        if(device==null){ReleasePad();waitPadRelease=true;return;}
        var v=device.ExtendedGamepad;var d=v.DPad;
        PadState p=new(){Buttons=(ushort)((d.Up.Value>.5?1:0)|(d.Down.Value>.5?2:0)|(d.Left.Value>.5?4:0)|(d.Right.Value>.5?8:0)|
            (v.ButtonMenu?.Value>.5?16:0)|(v.LeftShoulder.Value>.5?256:0)|(v.RightShoulder.Value>.5?512:0)|
            (v.ButtonA.Value>.5?4096:0)|(v.ButtonB.Value>.5?8192:0)|(v.ButtonX.Value>.5?16384:0)|(v.ButtonY.Value>.5?32768:0)),
            LT=(byte)(v.LeftTrigger.Value*255),RT=(byte)(v.RightTrigger.Value*255),
            LX=(short)(v.LeftThumbstick.XAxis.Value*32767),LY=(short)(v.LeftThumbstick.YAxis.Value*32767),RY=(short)(v.RightThumbstick.YAxis.Value*32767)};
        padOnline=true;
        if(waitPadRelease){
            lastPad=p.Buttons;
            waitPadRelease=p.Buttons!=0||p.RT>8||p.LT>40;
            return;
        }
        if(Math.Abs((int)p.RY)<9000)padNudge=false;
        if(panel=="input"){
            if(padThrottle&&p.RT<=8){engine.Pedal=0;padThrottle=false;}
            if(padRoll&&p.LT<=40){engine.ReleaseRoll();padRoll=false;}
            PadNumber(p);lastPad=p.Buttons;return;
        }
        if(Press(p,0x8000)&&studio==null&&panel!="input"){Bank();lastPad=p.Buttons;return;}
        if(studio==null&&panel!="input"){
            if(Press(p,0x2000)){if(engine.Run!=null)engine.Abort();Lift();engine.Holding=false;}
            if(Press(p,0x0010))Pause();
            if(panel==""){
                if(tab==0&&!padNudge&&Math.Abs((int)p.RY)>23000){
                    padNudge=true;Edit("fine",Math.Sign(p.RY));
                }
                if(Press(p,0x100))Ignite();
                if(Press(p,0x4000))Sweep();
                if(Press(p,1))Navigate(13);
                if(Press(p,2))Navigate(2);
                if(Press(p,4))Navigate(0);
                if(Press(p,8))Navigate(1);
            }
            bool roll=p.LT>40&&engine.T.Drive.Enabled&&engine.T.Turbo>0&&engine.State==2&&engine.Run==null&&!engine.Holding&&!paused;
            if(roll&&!padRoll){engine.RollKey=true;padRoll=true;}
            if(!roll&&padRoll){engine.ReleaseRoll();padRoll=false;}
            if(engine.State==2&&engine.Run==null&&!engine.Holding&&!paused&&p.RT>8){
                engine.Pedal=(p.RT-8)/247.0;padThrottle=true;
            }else if(padThrottle){engine.Pedal=0;padThrottle=false;}
        }else{if(padThrottle){engine.Pedal=0;padThrottle=false;}if(padRoll){engine.ReleaseRoll();padRoll=false;}}
        if(!touching&&W>0&&sx>0&&sy>0){
            cursorX=(float)Tune.Clip(cursorX+Axis(p.LX)*14,0,W-1);
            cursorY=(float)Tune.Clip(cursorY-Axis(p.LY)*14,0,899);
            if(Math.Abs(Axis(p.LX))+Math.Abs(Axis(p.LY))>0||padClick||Press(p,0x0200)||Press(p,0x1000)){
                mx=cursorX;my=cursorY;
                if(Press(p,0x0200)||Press(p,0x1000)){Down(mx,my);padClick=true;}
                else if(padClick)Move(mx,my);
            }
            if(padClick&&(p.Buttons&0x1200)==0){Up();padClick=false;}
        }
        lastPad=p.Buttons;
    }
    void DrawPadCursor(){
        if((!padOnline||touching)&&panel!="input")return;
        if(panel=="input"){
            Card(W-326,270,304,350);
            for(int i=0;i<12;i++){
                float x=W-268+i%3*94,y=300+i/3*53;
                int k=i;Hit(x-44,y-23,88,48,()=>{if(typed.Length<9)typed+=digitsPad[k];});
                TextAt(digitsPad[i].ToString(),x,y,21,i==digit?Teal:White,1,1);
            }
            Btn("Delete   X",W-302,509,250,36,()=>{if(typed.Length>0)typed=typed[..^1];});
            TextAt("Start   Apply     B   Cancel",W-298,561,16,White);
            return;
        }
        Circle(cursorX,cursorY,7,Ink);Circle(cursorX,cursorY,4,Teal);
    }
}
}
