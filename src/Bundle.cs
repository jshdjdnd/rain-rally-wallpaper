using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;

[assembly: AssemblyTitle("雨林拉力 · 桌面壁纸")]
[assembly: AssemblyDescription("雨林拉力动态壁纸 / 大鹅")]
[assembly: AssemblyProduct("雨林拉力")]
[assembly: AssemblyCompany("大鹅")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

internal static class Bundle {
    static readonly string root=Array.IndexOf(Environment.GetCommandLineArgs(),"--portable")>=0?
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"RainRallyData"):
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BlueprintFleet","RainRally");
    public static readonly string State=Path.Combine(root,"state");
    public static string Home;
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern IntPtr LoadLibraryEx(string lpFileName,IntPtr file, uint flags);
    static readonly Assembly self=Assembly.GetExecutingAssembly();
    static string Digest(string path){
        using(var stream=File.OpenRead(path))
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
    }
    static void Extract(string item,string checksum){
        string path=Path.Combine(Home,item.Replace('/',Path.DirectorySeparatorChar));
        if(File.Exists(path)&&Digest(path)==checksum)return;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var source=self.GetManifestResourceStream("data/"+item))
            using(var destination=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                if(source==null)throw new InvalidDataException(item);
                source.CopyTo(destination);
            }
            if(Digest(tmp)!=checksum)throw new InvalidDataException("内容校验未通过 "+item);
            if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    static Assembly Resolve(object sender,ResolveEventArgs args){
        if(new AssemblyName(args.Name).Name!="Microsoft.Web.WebView2.Core")return null;
        return Assembly.LoadFrom(Path.Combine(Home,"Microsoft.Web.WebView2.Core.dll"));
    }
    static void Prepare(){
        Directory.CreateDirectory(root);
        using(var manifest=self.GetManifestResourceStream("package.txt"))
        using(var reader=new StreamReader(manifest,Encoding.UTF8)){
            var key=reader.ReadLine();
            if(key==null||key.Length<12)throw new InvalidDataException("package.txt");
            Home=Path.Combine(root,"player-"+key.Substring(0,12));
            string line;
            while((line=reader.ReadLine())!=null){
                if(line.Length==0)continue;
                var parts=line.Split('|');Extract(parts[0],parts[1]);
            }
        }
        Directory.CreateDirectory(State);
        AppDomain.CurrentDomain.AssemblyResolve+=Resolve;
        if(LoadLibraryEx(Path.Combine(Home,"WebView2Loader.dll"),IntPtr.Zero,0x00000100|0x00000800)==IntPtr.Zero)
            throw new InvalidOperationException("无法启动 WebView2 加载器。");
    }
    [STAThread]
    static void Main(string[] args){
        try{
            // Secondary commands only signal an existing player. No unpacking or extra views.
            if(Commands.Dispatch(args))return;
            using(var guard=new Mutex(false,@"Local\BlueprintFleet.RainRally.PackageLock")){
                bool held=false;
                try{try{held=guard.WaitOne(45000);}catch(AbandonedMutexException){held=true;}
                    if(!held)throw new TimeoutException("上一次初始化还在进行，请稍后重试。");
                    Prepare();
                }finally{if(held)guard.ReleaseMutex();}
            }
            Commands.Run();
        }catch(Exception ex){
            MessageBox.Show("暂时无法打开壁纸。请检查磁盘空间、文件完整性和 WebView2 运行时。\n\n"+ex.Message,"雨林拉力",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
    }
}
