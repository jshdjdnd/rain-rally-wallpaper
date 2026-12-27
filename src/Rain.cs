using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;

// Local, single-user wallpaper host. No hooks, no keyboard injection, no wallpaper registry writes.
internal static class Desk {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string type,string title);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string type,string title);
    [DllImport("user32.dll")] static extern bool EnumWindows(WinCallback cb,IntPtr arg);
    delegate bool WinCallback(IntPtr window,IntPtr arg);
    [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h,uint n,IntPtr wp,IntPtr lp,uint flags,uint timeout,out IntPtr result);
    [DllImport("user32.dll")] public static extern IntPtr SetParent(IntPtr h,IntPtr p);
    [DllImport("user32.dll")] public static extern IntPtr GetParent(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int i);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int i,int style);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr h,ref Point pt);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out RECT rect);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [StructLayout(LayoutKind.Sequential)] struct RECT{public int l,t,r,b;}
    public static IntPtr host,icons, root;
    public static bool modern;
    public static bool Find(){
        host=icons=IntPtr.Zero;modern=false;root=FindWindow("Progman",null);
        if(root==IntPtr.Zero)return false;
        IntPtr raised=FindWindowEx(root,IntPtr.Zero,"WorkerW",null);
        IntPtr def=FindWindowEx(root,IntPtr.Zero,"SHELLDLL_DefView",null);
        if(raised!=IntPtr.Zero&&def!=IntPtr.Zero&&(GetWindowLong(root,-20)&0x200000)!=0){icons=def;host=root;modern=true;return true;}
        EnumWindows(delegate(IntPtr win,IntPtr l){
            IntPtr view=FindWindowEx(win,IntPtr.Zero,"SHELLDLL_DefView",null);
            if(view==IntPtr.Zero)return true;
            IntPtr next=FindWindowEx(IntPtr.Zero,win,"WorkerW",null);
            if(next==IntPtr.Zero)return true;
            RECT bounds;GetWindowRect(next,out bounds);
            if(bounds.r-bounds.l<200||bounds.b-bounds.t<180||!IsWindowVisible(next))return true;
            icons=view;host=next;return false;
        },IntPtr.Zero);
        return host!=IntPtr.Zero;
    }
    public static bool Bind(IntPtr win){
        if(!Find()){
            if(root==IntPtr.Zero)return false;
            IntPtr result;
            SendMessageTimeout(root,0x52c,new IntPtr(13),IntPtr.Zero,2,900,out result);
            SendMessageTimeout(root,0x52c,new IntPtr(13),new IntPtr(1),2,900,out result);
            if(!Find()){
                SendMessageTimeout(root,0x52c,IntPtr.Zero,IntPtr.Zero,2,900,out result);
                if(!Find())return false;
            }
        }
        int style=GetWindowLong(win,-16);
        SetWindowLong(win,-16,(style & ~unchecked((int)0x80000000))|0x40000000|0x04000000|0x02000000);
        SetParent(win,host);
        if(GetParent(win)!=host)return false;
        return Fit(win,true);
    }
    public static bool Fit(IntPtr win,bool show){
        Rectangle r=Screen.PrimaryScreen.Bounds;Point pt=r.Location;
        ScreenToClient(host,ref pt);
        return SetWindowPos(win,modern?icons:IntPtr.Zero,pt.X,pt.Y,r.Width,r.Height,(uint)(0x10|0x20|(show?0x40:0)));
    }
    public static string Info(IntPtr h){
        RECT b;GetWindowRect(h,out b);return "layer="+(modern?"raised":"worker")+" host="+host+" parent="+GetParent(h)+" icons="+icons+" shown="+IsWindowVisible(h)+" bounds="+b.l+","+b.t+" "+(b.r-b.l)+"x"+(b.b-b.t);
    }
}

internal sealed partial class Rain : Form {
    const string site="https://nathanlamb.dev/rally/";
    static readonly string home=Bundle.Home;
    static readonly string state=Bundle.State;
    static readonly EventWaitHandle[] signals=Commands.Signals;
    public static void StartPlayer(){
        int cmd=Commands.Command;
        try{
            Desk.SetProcessDpiAwarenessContext(new IntPtr(-4));
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException+=delegate(object sender,ThreadExceptionEventArgs e){Log("thread "+e.Exception.Message);};
            var win=new Rain(cmd!=2);
            if(!Desk.Bind(win.Handle)){Log("No safe shell wallpaper layer.");win.Dispose();MessageBox.Show("暂时无法连接桌面。请在 Windows 桌面加载完成后重试。","雨林拉力");return;}
            Log(Desk.Info(win.Handle));
            if(cmd>3)win.HandleView(cmd);
            win.UpdatePanel();win.Launch();
            Application.Run();
            win.Dispose();
        }catch(Exception ex){Log("fatal "+ex.ToString());}
    }
    static void Log(string text){try{string p=Path.Combine(state,"wallpaper.log");if(File.Exists(p)&&new FileInfo(p).Length>130000)File.WriteAllText(p,"");File.AppendAllText(p,DateTime.Now.ToString("MM-dd HH:mm:ss")+"  "+text+Environment.NewLine);}catch{}}
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{get{var c=base.CreateParams;c.ExStyle|=0x08000000|0x80|0x20;return c;}}
    protected override void WndProc(ref Message m){if(m.Msg==0x84){m.Result=new IntPtr(-1);return;} if(m.Msg==0x21){m.Result=new IntPtr(3);return;}base.WndProc(ref m);}
    readonly System.Windows.Forms.Timer clock=new System.Windows.Forms.Timer();
    CoreWebView2Controller ctl,back;
    bool backRunning;
    void RunBackup(bool show){
        if(back==null||show==backRunning)return;
        backRunning=show;
        if(show){
            back.Bounds=ClientRectangle;back.IsVisible=true;
            back.CoreWebView2.ExecuteScriptAsync(offlineJS);
        }else{
            back.CoreWebView2.ExecuteScriptAsync("document.querySelector('video')?.pause()");
            back.IsVisible=false;
        }
        SyncSound();
    }
    CoreWebView2 core;
    CoreWebView2Environment env;
    readonly NotifyIcon tray=new NotifyIcon();
    readonly ContextMenuStrip options=new ContextMenuStrip();
    readonly ToolStripMenuItem lamp=new ToolStripMenuItem("雨林拉力 · 正在准备");
    readonly ToolStripMenuItem realtime=new ToolStripMenuItem("实时自动驾驶");
    readonly ToolStripMenuItem quiet=new ToolStripMenuItem("离线循环  ·  省显卡");
    bool preferLive,online,ready,exiting,busy,checkNext,booting;
    int interval,bootId,failCount,frozenCount,backupTicks;
    ulong? navigationId;
    string previousLocal="";
    async Task KeepLocalPlaying(){
        if(!backRunning||back==null||exiting||booting||++backupTicks%25!=0)return;
        var player=back.CoreWebView2;
        var read=player.ExecuteScriptAsync(offlineJS);
        if(await Task.WhenAny(read,Task.Delay(1500))!=read||!backRunning||exiting)return;
        var result=(await read).Trim('"');
        if(result.StartsWith("play:")&&previousLocal==result){Log("Restarting local player");player.Reload();}
        previousLocal=result;
    }
    string last="", modeName="";
    DateTime started,nextRetry,review;
    Rectangle lastArea,lastWork;
    public Rain(bool live){
        preferLive=live;Text="雨林拉力 · 动态壁纸";FormBorderStyle=FormBorderStyle.None;
        AutoScaleMode=AutoScaleMode.None;ShowInTaskbar=false;
        StartPosition=FormStartPosition.Manual;Bounds=Screen.PrimaryScreen.Bounds;lastArea=Bounds;BackColor=Color.FromArgb(18,27,29);
        string poster=Path.Combine(home,"assets","day.jpg");
        if(File.Exists(poster)){using(Image src=Image.FromFile(poster))BackgroundImage=new Bitmap(src);BackgroundImageLayout=ImageLayout.Stretch;}
        lamp.Enabled=false;
        options.Items.Add(lamp);options.Items.Add(new ToolStripSeparator());
        realtime.Click+=delegate{Switch(true);};quiet.Click+=delegate{Switch(false);};
        options.Items.Add(realtime);options.Items.Add(quiet);
        options.Items.Add(new ToolStripSeparator());
        AddDisplays();options.Items.Add(new ToolStripSeparator());
        options.Items.Add("Wet Forest Rally  /  Nathan Lamb").Enabled=false;
        options.Items.Add("退出并恢复桌面",null,delegate{StopNow();});
        tray.ContextMenuStrip=options;tray.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        tray.Text="雨林拉力 · 右键切换或退出";tray.MouseDoubleClick+=delegate(object s,MouseEventArgs e){if(e.Button==MouseButtons.Left)Switch(!online);};
        clock.Interval=500;clock.Tick+=Step;
        FormClosing+=delegate{if(!exiting)StopNow();};
    }
    public void Launch(){tray.Visible=true;clock.Start();BeginInvoke((Action)(async delegate { await Setup(); }));}
    void LabelNow(string msg){lamp.Text=msg;tray.Text="雨林拉力 · "+msg;modeName=msg;realtime.Checked=ready&&online;quiet.Checked=!online||!ready;}
    string LocalPage {get{return new Uri(Path.Combine(home,"assets","offline.html")).AbsoluteUri;}}
    async Task Setup(){
        if(booting||exiting)return;booting=true;
        try{
            if(back!=null){back.Close();back=null;backRunning=false;}if(ctl!=null){ctl.Close();core=null;ctl=null;}
            var conf=new CoreWebView2EnvironmentOptions();
            conf.AdditionalBrowserArguments="--disable-quic --disable-backgrounding-occluded-windows --disable-renderer-backgrounding --disable-features=CalculateNativeWinOcclusion";
            env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(state,"webLive"),conf);
            if(exiting)return;
            back=await env.CreateCoreWebView2ControllerAsync(Handle);
            if(exiting)return;
            back.Bounds=ClientRectangle;back.DefaultBackgroundColor=BackColor;
            var player=back.CoreWebView2;player.IsMuted=true;player.Settings.AreDevToolsEnabled=false;
            player.Settings.AreDefaultContextMenusEnabled=false;player.Settings.AreHostObjectsAllowed=false;player.Settings.IsWebMessageEnabled=false;
            player.NavigationStarting+=delegate(object x,CoreWebView2NavigationStartingEventArgs a){if(!a.Uri.Equals(LocalPage,StringComparison.OrdinalIgnoreCase))a.Cancel=true;};
            player.ProcessFailed+=delegate(object o,CoreWebView2ProcessFailedEventArgs e){
                if(exiting||booting||e.ProcessFailedKind!=CoreWebView2ProcessFailedKind.RenderProcessExited)return;
                Log("Local video renderer stopped, reloading.");try{player.Reload();}catch{}
            };
            player.NavigationCompleted+=delegate(object o,CoreWebView2NavigationCompletedEventArgs e){
                if(e.IsSuccess&&!exiting){ApplyRate();if(backRunning)SyncSound();}
                if(!backRunning&&e.IsSuccess&&!exiting)player.ExecuteScriptAsync("document.querySelector('video')?.pause()");
            };
            player.Navigate(LocalPage);back.IsVisible=true;backRunning=true;
            ctl=await env.CreateCoreWebView2ControllerAsync(Handle);
            if(exiting)return;
            ctl.Bounds=new Rectangle(-ClientSize.Width+1,0,ClientSize.Width,ClientSize.Height);ctl.IsVisible=true;ctl.DefaultBackgroundColor=BackColor;
            core=ctl.CoreWebView2;core.IsMuted=true;
            core.Settings.AreDevToolsEnabled=false;core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.AreDefaultScriptDialogsEnabled=false;core.Settings.IsStatusBarEnabled=false;
            core.Settings.AreHostObjectsAllowed=false;core.Settings.IsWebMessageEnabled=false;
            core.Settings.IsGeneralAutofillEnabled=false;core.Settings.IsPasswordAutosaveEnabled=false;
            core.Settings.AreBrowserAcceleratorKeysEnabled=false;core.Settings.IsZoomControlEnabled=false;
            core.NewWindowRequested+=delegate(object o,CoreWebView2NewWindowRequestedEventArgs e){e.Handled=true;};
            core.PermissionRequested+=delegate(object o,CoreWebView2PermissionRequestedEventArgs e){e.State=CoreWebView2PermissionState.Deny;};
            core.DownloadStarting+=delegate(object o,CoreWebView2DownloadStartingEventArgs e){e.Cancel=true;};
            core.NavigationStarting+=delegate(object o,CoreWebView2NavigationStartingEventArgs e){
                if(!e.Uri.Equals(online?site:"about:blank",StringComparison.OrdinalIgnoreCase)){e.Cancel=true;return;}
                navigationId=e.NavigationId;
            };
            core.NavigationCompleted+=delegate(object o,CoreWebView2NavigationCompletedEventArgs e){
                if(exiting||!navigationId.HasValue||navigationId.Value!=e.NavigationId)return;
                Log("Navigation "+e.IsSuccess+" "+e.WebErrorStatus);
                if(!e.IsSuccess&&e.WebErrorStatus!=CoreWebView2WebErrorStatus.OperationCanceled&&online)Fallback();
            };
            core.ProcessFailed+=delegate(object o,CoreWebView2ProcessFailedEventArgs e){
                if(exiting||booting)return;Log("webview "+e.ProcessFailedKind);
                if(e.ProcessFailedKind==CoreWebView2ProcessFailedKind.BrowserProcessExited||e.ProcessFailedKind==CoreWebView2ProcessFailedKind.RenderProcessExited)
                BeginInvoke((Action)(async delegate{await Setup();}));
            };
            await core.AddScriptToExecuteOnDocumentCreatedAsync(clockJS);
            if(exiting)return;
            Log("WebView "+env.BrowserVersionString+" bounds="+ctl.Bounds);
            LoadMode(preferLive);
        }catch(Exception ex){Log("init "+ex.Message);LabelNow("加载失败，右键退出");
            if(ex is WebView2RuntimeNotFoundException)MessageBox.Show("此电脑需要 Microsoft Edge WebView2 运行时。请从微软官网安装后重新打开壁纸。","雨林拉力");
        }
        finally{booting=false;}
    }
    void StopNow(){
        if(exiting)return;exiting=true;clock.Stop();SaveChoice();
        if(panel!=null){panel.Hide();panel.Dispose();}
        ratePopup.Dispose();tray.Visible=false;tray.Dispose();
        try{if(back!=null)back.Close();if(ctl!=null)ctl.Close();}catch{}core=null;ctl=null;
        Log("Exited, layer detached.");Application.ExitThread();
    }
    void Switch(bool live){
        if(exiting||booting)return;
        if(core!=null&&live==online&&live==preferLive)return;preferLive=live;failCount=0;
        if(core==null){BeginInvoke((Action)(async delegate {await Setup();}));return;}
        LoadMode(live);
    }
    void LoadMode(bool live){
        
        online=live;ready=false;available=false;UpdatePanel();started=DateTime.UtcNow;frozenCount=0;last="";previousLocal="";bootId++;
        core.IsMuted=true;RunBackup(true);SyncSound();LabelNow(PlaybackLabel());
        ctl.Bounds=new Rectangle(-ClientSize.Width+1,0,ClientSize.Width,ClientSize.Height);
        navigationId=null;
        core.Navigate(online?site:"about:blank");
    }
    void Fallback(){
        if(!online||exiting)return;
        failCount++;nextRetry=DateTime.UtcNow.AddMinutes(Math.Min(30,2*failCount));
        Log("Local fallback, reconnect at "+nextRetry.ToLocalTime().ToString("HH:mm:ss"));
        LoadMode(false);
    }
    // Only our own noninteractive WebView uses the original site's 'Watch it drive' choice.
    const string liveJS=@"(()=>{
        if(location.origin!=='https://nathanlamb.dev'||!document.body)return 'opening';
        const visible=e=>e&&e.getClientRects().length>0&&getComputedStyle(e).visibility!=='hidden'&&getComputedStyle(e).opacity!=='0';
        const label=document.body.innerText||'';
        if(/could not start|failed to fetch|network error|could not load|unable to load/i.test(label))return 'site failed';
        const btn=document.getElementById('watch')||[...document.querySelectorAll('button')].find(e=>e.textContent.trim()==='Watch it drive');
        const menu=document.getElementById('menu'),inMenu=(!menu||visible(menu))&&visible(btn)&&!btn.disabled;
        const c=document.querySelector('canvas');
        if(inMenu && (!window.__lastWatch || Date.now()-window.__lastWatch>2300)){
            window.__lastWatch=Date.now();
            const s=document.getElementById('sound');
            if(s&&(s.checked===true||s.getAttribute('aria-checked')==='true'))s.click();
            window.__onRoad=true;
            window.__seenLap='';window.__moving=false;
            btn.click();return 'go';
        }
        if(!c||c.width<360||!window.__onRoad&&!/driving itself/i.test(label)||inMenu||menu&&visible(menu)&&!/driving itself/i.test(label)){
           const p=document.querySelector('progress');
           return p?'loading '+Math.round(100*p.value/Math.max(.001,p.max)):'loading';
        }
        // The game can have a full-size canvas even on its loading screen.
        // Stay on the local clip until the site's own lap clock has advanced.
        const clock=(label.match(/Lap\s*:?\s*[\d]+:[\d]+(?:\.\d+)?/i)||[''])[0].replace(/\s+/g,' ');
        if(!clock)return 'waiting for lap';
        if(window.__seenLap&&window.__seenLap!==clock)window.__moving=true;
        window.__seenLap=clock;
        if(!window.__moving)return 'waiting for motion '+clock;
        if(!document.getElementById('rainStyle')){
            const style=document.createElement('style');style.id='rainStyle';
            style.textContent='body,html{overflow:hidden!important;cursor:none!important;background:#111a1b!important}button,[role=button],#hud,#controls,#pause,#mute,#watchHud,#watchStatus,#lap,#status,#sound,#mobileControls,#pedals,.hud,.controls,.watch-hud,.watch-status{opacity:0!important;pointer-events:none!important}#menu button{opacity:1!important}';
            document.head.appendChild(style);
        }
        for(const el of document.querySelectorAll('body *')){
            if(el.contains(c)||el.matches('canvas,script,style,link')||el.closest('#menu')||el.querySelector('canvas'))continue;
            const bounds=el.getBoundingClientRect();
            if(bounds.width>0&&bounds.height>0&&bounds.left>innerWidth*.55&&bounds.top<innerHeight*.24&&bounds.height<innerHeight*.28){
                el.style.setProperty('opacity','0','important');el.style.setProperty('visibility','hidden','important');
            }
        }
        for(const el of document.querySelectorAll('span,aside,section,output,div,p,nav,header,label,strong,footer')){
            if(el.contains(c)||el.contains(btn)||el.closest('#menu')||el.querySelector('canvas'))continue;
            const copy=(el.textContent||'').trim();
            if(copy.length<200&&/driving itself|take over|lap\s*[:\d]|back to the road/i.test(copy))el.style.setProperty('opacity','0','important');
        }

        return 'drive:'+c.width+'x'+c.height+':'+clock;
    })()";
    const string offlineJS=@"(()=>{const v=document.querySelector('video');if(!v)return 'waiting';
        if(v.error)return 'error'+v.error.code;if(v.paused)v.play().catch(()=>{});
        return v.readyState>=2?'play:'+v.currentTime.toFixed(2):'wait';})()";
    async Task SavePreview(string tag,CoreWebView2 which=null){
        if(core==null||exiting)return;
        try{
            using(var ms=new MemoryStream()){
                await (which??core).CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg,ms);ms.Position=0;
                using(Image origin=Image.FromStream(ms))using(Bitmap b=new Bitmap(960,540)){
                    using(Graphics g=Graphics.FromImage(b)){g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(origin,0,0,960,540);}
                    b.Save(Path.Combine(state,tag+".jpg"),System.Drawing.Imaging.ImageFormat.Jpeg);
                }
            }
        }catch(Exception ex){Log("capture "+ex.Message);}
    }
    async void Step(object sender,EventArgs e){
        if(exiting)return;
        try{
            if(signals[0].WaitOne(0)){StopNow();return;}
            if(signals[1].WaitOne(0))Switch(true);
            if(signals[2].WaitOne(0))Switch(false);
            UpdateDisplayTick();
            if(signals[3].WaitOne(0)){
                checkNext=true;
                if(backRunning&&back!=null&&online){
                    var frame=back.CoreWebView2;Log("Standby "+(await frame.ExecuteScriptAsync(offlineJS))+" "+Desk.Info(Handle));await SavePreview("standby",frame);
                }
            }
            if(!Desk.IsWindow(Desk.host)||Desk.GetParent(Handle)!=Desk.host){
                if(!Desk.Bind(Handle)){Log("Shell detached safely.");StopNow();return;}Log(Desk.Info(Handle));
            }
            if(panelEnabled)panel.Display(true);
            if(Screen.PrimaryScreen.Bounds!=lastArea||Screen.PrimaryScreen.WorkingArea!=lastWork){
                lastArea=Screen.PrimaryScreen.Bounds;lastWork=Screen.PrimaryScreen.WorkingArea;panel.Reposition();Desk.Fit(Handle,true);if(back!=null)back.Bounds=ClientRectangle;if(ctl!=null)ctl.Bounds=ready&&online?ClientRectangle:new Rectangle(-ClientSize.Width+1,0,ClientSize.Width,ClientSize.Height);
            }
            if(core==null||busy||booting)return;
            if(!online&&preferLive&&DateTime.UtcNow>nextRetry&&System.Net.NetworkInformation.NetworkInterface.GetIsNetworkAvailable()){LoadMode(true);return;}
            if(++interval%12!=0&&ready&&!checkNext)return;
            busy=true;int id=bootId;
            try{
                if(online&&!ready)await KeepLocalPlaying();
                if(exiting||id!=bootId)return;
                if((muted||backRunning)&&!core.IsMuted)core.IsMuted=true;
                var target=online?core:back.CoreWebView2;
                var read=target.ExecuteScriptAsync(online?liveJS:offlineJS);
                while(await Task.WhenAny(read,Task.Delay(1750))!=read){
                    if(id!=bootId||exiting)return;
                    if(online&&(DateTime.UtcNow-started).TotalSeconds>360){Log("Page load stalled");Fallback();return;}
                }
                string status=(await read).Trim('"');
                if(exiting||id!=bootId)return;
                if(online&&status=="site failed"){Log("The game reported a loading error. Retrying later.");Fallback();return;}
                bool ok=status.StartsWith(online?"drive:":"play:");
                if(!ok&&(!ready||status!="go")&&(interval%120==0||checkNext)){Log("Waiting "+status);if(checkNext){checkNext=false;await SavePreview("loading",target);}}
                if(ok&&!ready){
                    ready=true;
                    if(online){failCount=0;ctl.Bounds=ClientRectangle;RunBackup(false);ApplyView();}
                    LabelNow(PlaybackLabel());if(!online)SyncSound();
                    Log(modeName+" "+status+" muted="+target.IsMuted+" "+Desk.Info(Handle));
                    ApplyRate();UpdatePanel();last="";frozenCount=0;review=DateTime.UtcNow;
                }else if(!ok){
                    if(online&&ready){
                        if(status=="go"){started=DateTime.UtcNow;ready=false;available=false;UpdatePanel();RunBackup(true);ctl.Bounds=new Rectangle(-ClientSize.Width+1,0,ClientSize.Width,ClientSize.Height);LabelNow("本地循环 · 恢复自动驾驶");return;}
                        if(++frozenCount>=3){Log("Watch mode paused");Fallback();return;}
                    }
                    if(online&&!ready&&(DateTime.UtcNow-started).TotalHours>5){Log("Timeout "+status);Fallback();return;}
                    if(!online&&status.StartsWith("error")){Log(status);LabelNow("离线文件无法播放");}
                }
                if(ok){
                    if(status==last&&(DateTime.UtcNow-review).TotalSeconds>6)frozenCount++;
                    else if(last!=status)frozenCount=0;
                    last=status;
                    if(frozenCount>=4){Log("Playback stalled. "+status);if(online)Fallback();else {back.CoreWebView2.Reload();frozenCount=0;}return;}
                    if(checkNext){
                        checkNext=false;Log("Verified "+status+" muted="+target.IsMuted+" "+Desk.Info(Handle));
                        await SavePreview(online?"live":"offline",target);if(online)await ReportDisplay();
                    }
                }
            }finally{busy=false;}
        }catch(Exception ex){Log("step "+ex.Message);}
    }
}
