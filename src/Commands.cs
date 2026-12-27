using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;
internal static class Commands {
    const string token=@"Local\BlueprintFleet.RainRally.Wallpaper.";
    public static readonly string[] Names={"stop","live","offline","check","render","compare","mesh","showbar","hidebar","left","fold","resetbar","right","center","status","slow","speed075","normal","speed125","fast","double","mute","unmute"};
    public static readonly EventWaitHandle[] Signals=new EventWaitHandle[Names.Length];
    static Mutex lease;
    public static int Command;
    public static bool Dispatch(string[] args){
        bool first;
        lease=new Mutex(true,token+"instance",out first);
        int cmd=args.Length>0?Array.IndexOf(Names,args[0].TrimStart('-')):1;
        if(!first){
            // A second double click exits, explicit commands never toggle by accident.
            if(args.Length==0)cmd=0;
            if(cmd<0)return true;
            try{using(var signal=EventWaitHandle.OpenExisting(token+Names[cmd]))signal.Set();}
            catch(WaitHandleCannotBeOpenedException){}
            return true;
        }
        if(cmd==0||cmd==3||cmd==14||cmd==21||cmd==22)return true;
        Command=cmd<0?1:cmd;
        for(int i=0;i<Signals.Length;i++)Signals[i]=new EventWaitHandle(false,EventResetMode.AutoReset,token+Names[i]);
        return false;
    }
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Run(){
        try{Rain.StartPlayer();}
        finally{foreach(var s in Signals)if(s!=null)s.Dispose();GC.KeepAlive(lease);}
    }
}