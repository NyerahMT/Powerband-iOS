using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

using System.Collections.Generic;

namespace Powerband {
[JsonSourceGenerationOptions(IncludeFields=true,IgnoreReadOnlyProperties=true)]
[JsonSerializable(typeof(Session))]
[JsonSerializable(typeof(Tune))]
internal partial class GarageJson:JsonSerializerContext{}
public class MixPreset {
    public int Pipe,Mic,Valve=1;
    public double TailOffset;
    public double TailLength{get{return 2.15+TailOffset;}}
    public double? DecelVolume;
    public double DecelLevel{get{return DecelVolume??1;}}
    public double Mix=1,Room=.65,TurboLevel=.88,Distance=.35,Body=1,Decay=.58,PopLevel=1;
    public MixPreset Copy(){return (MixPreset)MemberwiseClone();}
    public bool Valid(){
        return TailOffset>=-1.15&&TailOffset<=1.45&&Pipe>=0&&Pipe<3&&Mic>=0&&Mic<3&&Valve>=0&&Valve<3&&Mix>=.25&&Mix<=1.6&&
            Room>=0&&Room<=1&&TurboLevel>=0&&TurboLevel<=1.5&&Body>=0&&Body<=2&&Distance>=0&&Distance<=1&&
            DecelLevel>=0&&DecelLevel<=2&&PopLevel>=0&&PopLevel<=1.5&&Decay>=0&&Decay<=1;
    }
    public void Render(Motor m,Engine e,short[] block,double volume,bool paused){
        m.TailLength=TailLength;m.Mic=Mic;m.Valve=Valve;m.Room=Room;m.TurboLevel=TurboLevel;m.PopLevel=PopLevel;
        m.DecelLevel=DecelLevel;m.Body=Body;m.Distance=Distance;m.Decay=Decay;
        m.Block(e,block,Pipe,Mix,volume,paused);
    }
}
public class Shelf {
    public MixPreset Sound;
    public Tune[] Banks;
    public int Bank;
    public double Best;
    public bool Valid(){
        return Banks!=null&&Banks.Length==2&&Banks.All(t=>t!=null&&t.Valid())&&Bank>=0&&Bank<=1&&Banks[0].Matches(Banks[1])&&(Sound==null||Sound.Valid())&&Best>=0&&Best<5000;
    }
}
public class Session {
    public Tune[] Banks={new Tune(),new Tune()};
    public List<Shelf> Stored=new List<Shelf>();
    public List<Pull> Runs=new List<Pull>();
    public int Reference;
    public int Bank,Seq,Version=4;
    public MixPreset Sound=new MixPreset();
    public double Volume=.55;
    // v2 contract, read only during migration.
    public int Pipe,Mic;
    public bool Mute;
    public double Best,Mix=1,Room=.58,TurboLevel=.72;
    public static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NyerahWorks","Powerband");
    public static readonly string Legacy=Path.Combine(Root,"garage.json");
    public static readonly string Previous=Path.Combine(Root,"garage-v2.json");
    public static readonly string Third=Path.Combine(Root,"garage-v3.json");
    public static readonly string FileName=Path.Combine(Root,"garage-v4.json");
    public static T Read<T>(string path){
        using(var f=File.OpenRead(path)){
            if(f.Length>8000000)throw new InvalidDataException("File too large");
            return (T)JsonSerializer.Deserialize(f,typeof(T),GarageJson.Default);
        }
    }
    public static void Write<T>(string path,T item){
        string temp=path+".tmp";
        using(var f=File.Create(temp))JsonSerializer.Serialize(f,item,typeof(T),GarageJson.Default);
        if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
    }
    Shelf Current(){return new Shelf{Banks=Banks,Bank=Bank,Best=Best,Sound=Sound};}
    public Shelf Find(int id){
        return id==Banks[0].Id?Current():Stored.Find(s=>s.Banks[0].Id==id);
    }
    public int NextSerial(){return 1+Math.Max(Banks[0].Serial,Stored.Select(s=>s.Banks[0].Serial).DefaultIfEmpty(0).Max());}
    public void Switch(int model,int turbo,Tune wanted=null){
        int id=wanted==null?model*3+turbo:wanted.Id;
        if(Banks[0].Id==id)return;
        Stored.Add(Current());
        var slot=Stored.Find(s=>s.Banks[0].Id==id);
        if(slot==null){
            var first=wanted==null?new Tune(model,turbo):wanted.Copy();
            Bank=0;Best=0;Banks=new[]{first,first.Copy()};Sound=Sound.Copy();return;
        }
        if(slot.Sound!=null)Sound=slot.Sound;
        Stored.Remove(slot);Banks=slot.Banks;Bank=slot.Bank;Best=slot.Best;
    }
    public bool Valid(){
        if(Version==0||(Banks!=null&&Banks.Length>0&&Banks[0]!=null&&Banks[0].Table!=null&&Banks[0].Table.Length==680)){Version=2;Stored=new List<Shelf>();Room=.58;TurboLevel=.72;Pipe=0;}
        if(Version==2){
            Sound=new MixPreset{Pipe=Pipe,Mic=Mic,Mix=Mix,Room=Room,TurboLevel=TurboLevel};Version=3;
        }
        if(Version==3)Version=4;
        if(Version!=4||!Current().Valid()||Stored==null||Stored.Count>139||Stored.Any(s=>s==null||!s.Valid()))return false;
        if(Stored.Select(s=>s.Banks[0].Id).Concat(new[]{Banks[0].Id}).Distinct().Count()!=Stored.Count+1)return false;
        if(Runs==null||Runs.Count>20)return false;
        foreach(var u in Runs){
            if(u==null||u.Tune==null||!u.Tune.Valid()||u.Points==null)return false;
            for(int i=0;i<u.Points.Count;i++){
                var p=u.Points[i];if(p==null)return false;
                if(u.RecordedWidth==0)u.RecordedWidth=p.Length;
                if(p.Length==20||p.Length==29||p.Length==38){Array.Resize(ref p,Engine.FrameWidth);u.Points[i]=p;}
                if(p.Length!=Engine.FrameWidth)return false;
            }
        }
        return Sound!=null&&Sound.Valid()&&Volume>=0&&Volume<=1;
    }
}
}
