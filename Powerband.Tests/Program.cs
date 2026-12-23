using Powerband;
int count=0;
for(int m=0;m<4;m++)for(int t=0;t<3;t++){
    var tune=new Tune(m,t); if(!tune.Valid())throw new Exception("Invalid factory tune");
    var e=new Engine(tune);var motor=new Motor();var pcm=new short[400];e.Start();
    long energy=0;
    for(int i=0;i<720;i++){motor.Block(e,pcm,1,1,.65,false);foreach(var s in pcm)energy+=Math.Abs((int)s);}
    if(e.State!=2||energy==0||motor.Fires==0)throw new Exception($"Startup/audio failed {m}/{t}: state {e.State}");
    e.Begin();
    for(int i=0;i<6000&&e.Run!=null;i++){e.Tick();if(e.Frame().Any(x=>!double.IsFinite(x)))throw new Exception("Nonfinite telemetry");}
    if(e.Result==null||e.Result.HP<=0||e.Result.Points.Count<2)throw new Exception($"Pull failed {m}/{t}: {e.Message}");
    tune.Set(1,4,5,.91);if(tune.Get(1,4,5)!=.91)throw new Exception("Calibration failed");
    Console.WriteLine($"{tune.Spec.Label} {tune.Kit}: {e.Result.HP:F1} hp; audio {energy}; {e.Result.Points.Count} points");count++;
}
Console.WriteLine($"PASS {count} engine/audio/dyno combinations");
