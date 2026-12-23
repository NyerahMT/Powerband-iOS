using System.Runtime.InteropServices;
using ObjCRuntime;
using AVFoundation;

namespace Powerband;
// Four original 200-frame synthesis blocks per queue buffer. Only this clock
// advances the simulator while audio is active. UI reads/writes use Gate.
public sealed class Audio : IDisposable {
    public readonly object Gate = new();
    public Engine Engine = new(new Tune(0,0));
    private Motor motor = new();
    public int Pipe = 1;
    public double Volume = .65;
    private readonly short[] block = new short[400], output = new short[1600];
    private IntPtr queue;
    private GCHandle self;
    private volatile bool active;
    private long blocks;
    public long Blocks => System.Threading.Interlocked.Read(ref blocks);
    public bool Online => active;
    public string Error { get; private set; } = "";
    const string Lib = "/System/Library/Frameworks/AudioToolbox.framework/AudioToolbox";
    [StructLayout(LayoutKind.Sequential)]
    struct Format { public double Rate; public uint Id, Flags, BytesPacket, FramesPacket, BytesFrame, Channels, Bits, Reserved; }
    [StructLayout(LayoutKind.Sequential)]
    struct Buffer { public uint Capacity; public IntPtr Data; public uint Size; }
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate void Callback(IntPtr user, IntPtr aq, IntPtr buffer);
    static readonly Callback Handler = OnBuffer;
    [DllImport(Lib)] static extern int AudioQueueNewOutput(ref Format format, Callback callback, IntPtr user, IntPtr loop, IntPtr mode, uint flags, out IntPtr aq);
    [DllImport(Lib)] static extern int AudioQueueAllocateBuffer(IntPtr aq, uint size, out IntPtr buffer);
    [DllImport(Lib)] static extern int AudioQueueEnqueueBuffer(IntPtr aq, IntPtr buffer, uint count, IntPtr descriptions);
    [DllImport(Lib)] static extern int AudioQueueStart(IntPtr aq, IntPtr time);
    [DllImport(Lib)] static extern int AudioQueueStop(IntPtr aq, byte immediate);
    [DllImport(Lib)] static extern int AudioQueueDispose(IntPtr aq, byte immediate);
    [MonoPInvokeCallback(typeof(Callback))]
    static void OnBuffer(IntPtr user, IntPtr aq, IntPtr buffer) {
        Audio instance=null;
        try { instance = (Audio)GCHandle.FromIntPtr(user).Target; if (instance.active) instance.Fill(aq,buffer); }
        catch(Exception e) { if(instance!=null){instance.Error=e.Message;instance.active=false;} /* never throw across a native audio callback */ }
    }
    void Fill(IntPtr aq, IntPtr buffer) {
        lock(Gate) {
            for(int k=0;k<4;k++) {
                motor.Block(Engine,block,Pipe,1,Volume,false);
                Array.Copy(block,0,output,k*400,400);
            }
        }
        var b = Marshal.PtrToStructure<Buffer>(buffer);
        Marshal.Copy(output,0,b.Data,output.Length);
        Marshal.WriteInt32(buffer, (int)Marshal.OffsetOf<Buffer>(nameof(Buffer.Size)), output.Length*2);
        Check(AudioQueueEnqueueBuffer(aq,buffer,0,IntPtr.Zero));
        System.Threading.Interlocked.Increment(ref blocks);
    }
    static void Check(int result) { if(result!=0) throw new InvalidOperationException("AudioQueue OSStatus "+result); }
    public void Start() {
        if(active) return;
        if(queue!=IntPtr.Zero)Stop();
        try {
            var session=AVAudioSession.SharedInstance();
            var categoryError=session.SetCategory(AVAudioSessionCategory.Playback);
            if(categoryError!=null)throw new InvalidOperationException(categoryError.LocalizedDescription);
            var activationError=session.SetActive(true);
            if(activationError!=null)throw new InvalidOperationException(activationError.LocalizedDescription);
            var format = new Format {Rate=48000,Id=0x6c70636d,Flags=12,BytesPacket=4,FramesPacket=1,BytesFrame=4,Channels=2,Bits=16};
            self=GCHandle.Alloc(this);
            Check(AudioQueueNewOutput(ref format,Handler,GCHandle.ToIntPtr(self),IntPtr.Zero,IntPtr.Zero,0,out queue));
            active=true;
            for(int i=0;i<4;i++){Check(AudioQueueAllocateBuffer(queue,3200,out var b));Fill(queue,b);}
            Check(AudioQueueStart(queue,IntPtr.Zero));
            Error="";
        } catch(Exception e) { Error=e.Message; Stop(); }
    }
    public void Configure(Action<Motor> change){lock(Gate)change(motor);}
    public void Replace(Tune tune) { lock(Gate) { Engine=new Engine(tune); var old=motor;motor=new Motor {Room=old.Room,TurboLevel=old.TurboLevel,DecelLevel=old.DecelLevel,PopLevel=old.PopLevel,Distance=old.Distance,Decay=old.Decay,Body=old.Body,Mic=old.Mic,Valve=old.Valve}; } }
    public void Fault(string reason){Error=reason;Stop();}
    public void Stop() {
        active=false;
        if(queue!=IntPtr.Zero) { AudioQueueStop(queue,1); AudioQueueDispose(queue,1); queue=IntPtr.Zero; }
        if(self.IsAllocated) self.Free();
    }
    public void Dispose()=>Stop();
}
