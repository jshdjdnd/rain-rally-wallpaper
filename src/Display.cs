using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed partial class Rain {
    static readonly int[] rates={50,75,100,125,150,200};
    int rate=100;
    readonly ContextMenuStrip ratePopup=new ContextMenuStrip();
    readonly ToolStripMenuItem speedMenu=new ToolStripMenuItem("速度");
    string SpeedName(int pct){return (pct/100.0).ToString("0.##",CultureInfo.InvariantCulture)+"×";}
    void AddRates(){
        foreach(int n in rates){
            int pct=n;
            string caption=SpeedName(pct)+(pct==100?"   原速":"");
            ratePopup.Items.Add(caption,null,delegate{SetRate(pct);});
            speedMenu.DropDownItems.Add(caption,null,delegate{SetRate(pct);});
        }
        options.Items.Add(speedMenu);PaintRate();
    }
    void PaintRate(){
        panel.RateText=SpeedName(rate);
        speedMenu.Text="播放速度    "+panel.RateText;
        for(int i=0;i<rates.Length;i++){
            ((ToolStripMenuItem)ratePopup.Items[i]).Checked=rate==rates[i];
            ((ToolStripMenuItem)speedMenu.DropDownItems[i]).Checked=rate==rates[i];
        }
        panel.Invalidate();
    }
    void SetRate(int pct){
        if(Array.IndexOf(rates,pct)<0)return;
        rate=pct;PaintRate();SaveChoice();ApplyRate();
    }
    async void ApplyRate(){
        if(exiting)return;
        string value=(rate/100d).ToString(CultureInfo.InvariantCulture);
        try{
            if(back!=null)await back.CoreWebView2.ExecuteScriptAsync("(()=>{const v=document.querySelector('video');if(v)v.playbackRate="+value+";})()");
            if(online&&ready&&core!=null)await core.ExecuteScriptAsync("window.__rainRate?.("+value+")");
        }catch(Exception e){if(!exiting)Log("Playback setting "+e.Message);}
    }
    // Scale only this player's animation clock. The launcher and retry timers use system time.
    const string clockJS=@"(()=>{
        if(window.top!==window||location.origin!=='https://nathanlamb.dev')return;
        const now=performance.now.bind(performance);
        const frame=window.requestAnimationFrame.bind(window);
        let source=now(), target=source, rate=1;
        const time=x=>target+(x-source)*rate;
        window.__rainRate=x=>{
            if(![.5,.75,1,1.25,1.5,2].includes(x))return rate;
            let t=now();target=time(t);source=t;rate=x;return rate;
        };
        window.requestAnimationFrame=fn=>frame(t=>fn(time(t)));
        Object.defineProperty(performance,'now',{configurable:true,value:()=>time(now())});
    })()";
    // Keep the Windows mixer untouched. A fresh launch is always quiet.
    bool muted=true;
    readonly ToolStripMenuItem soundOption=new ToolStripMenuItem("静音");
    void ToggleSound(){SetMuted(!muted);}
    void SetMuted(bool value){
        if(exiting)return;
        muted=value;
        SyncSound();
    }
    string PlaybackLabel(){
        string v=online&&ready?"实时自动驾驶":online?"40 秒本地循环 · 正在载入游戏":
            preferLive?"40 秒本地循环 · 等待重试":"40 秒本地循环";
        return v+(muted?" · 静音":" · 有声");
    }
    const string audioJS=@"(enabled=>{
        if(location.origin!=='https://nathanlamb.dev')return 'loading';
        const s=document.getElementById('sound');
        if(!s||s.type!=='checkbox')return 'missing';
        if(s.checked!==enabled)s.click();
        return s.checked?'on':'off';
    })";
    async void SyncSound(){
        if(exiting||panel==null||panel.IsDisposed)return;
        panel.Muted=muted;panel.Invalidate();
        soundOption.Checked=muted;
        bool local=backRunning&&back!=null;
        bool game=online&&ready&&!local&&core!=null;
        if(tray.Visible&&core!=null)LabelNow(PlaybackLabel());
        try{
            // The hidden WebView always stays muted. Set both gates before any await.
            if(!game&&core!=null)core.IsMuted=true;
            if(!local&&back!=null)back.CoreWebView2.IsMuted=true;
            if(local){
                var player=back.CoreWebView2;
                player.IsMuted=muted;
                await player.ExecuteScriptAsync("(()=>{const v=document.querySelector('video');if(!v)return;v.muted="+(muted?"true":"false")+";if(v.paused)v.play().catch(()=>{});})()");
            }else if(game){
                core.IsMuted=muted;
                var current=core;
                string stateResult=await current.ExecuteScriptAsync(audioJS+(muted?"(false)":"(true)"));
                if(!exiting&&current==core&&game&&stateResult=="\"missing\"")Log("Game sound unavailable");
            }
        }catch(Exception e){if(!exiting)Log("Audio setting "+e.Message);}
    }
    readonly ToolStripMenuItem panelOption=new ToolStripMenuItem("在桌面显示开关");
    readonly ToolStripMenuItem resetOption=new ToolStripMenuItem("把开关放回右下角");
    readonly ToolStripMenuItem displayNote=new ToolStripMenuItem("连接游戏后可切换画面");
    DesktopSwitch panel;
    bool panelEnabled=true,available,writing;
    int desired,splitValue=50,rev;
    DateTime nextSave=DateTime.MaxValue;
    string preference{get{return Path.Combine(state,"display.txt");}}
    void AddDisplays(){
        panel=new DesktopSwitch(SelectView,SaveChoice,delegate{options.Show(Control.MousePosition);},StopNow,delegate{ratePopup.Show(Control.MousePosition);},ToggleSound);
        bool collapsed=false;
        try{
            if(File.Exists(preference)){
                var parts=Array.ConvertAll(File.ReadAllText(preference).Split(','),Int32.Parse);
                if(parts.Length>=6){
                    if(parts.Length>6&&Array.IndexOf(rates,parts[6])>=0)rate=parts[6];
                    desired=Math.Min(100,Math.Max(0,parts[0]));splitValue=Math.Min(99,Math.Max(1,parts[1]));
                    panelEnabled=parts[2]!=0;collapsed=parts[3]!=0;panel.XPos=parts[4];panel.YPos=parts[5];
                }
            }
        }catch{desired=0;splitValue=50;}
        panel.SetState(desired,splitValue,collapsed);
        soundOption.Click+=delegate{ToggleSound();};soundOption.Checked=muted;options.Items.Add(soundOption);
        AddRates();displayNote.Enabled=false;
        options.Items.Add(displayNote);
        panelOption.Click+=delegate{ShowPanel(!panelEnabled);};
        resetOption.Click+=delegate{panelEnabled=true;panel.HomePosition();UpdatePanel();};
        options.Items.Add(new ToolStripSeparator());options.Items.Add(panelOption);options.Items.Add(resetOption);
        UpdatePanel();
    }
    void SaveChoice(){
        nextSave=DateTime.MaxValue;
        if(panel==null)return;
        try{
            File.WriteAllText(preference,String.Join(",",new int[]{desired,splitValue,panelEnabled?1:0,panel.Compact?1:0,panel.XPos,panel.YPos,rate}));
        }catch(Exception e){Log("Display preference "+e.Message);}
    }
    void ShowPanel(bool value){
        panelEnabled=value;if(value&&panel.Compact)panel.Fold(false);
        UpdatePanel();SaveChoice();
    }
    void SelectView(int amount){
        if(amount<0||amount>100)return;
        desired=amount;
        if(amount>0&&amount<100)splitValue=amount;
        panel.SetState(desired,splitValue,panel.Compact);
        UpdatePanel();nextSave=DateTime.UtcNow.AddMilliseconds(420);
        ApplyView();
    }
    void HandleView(int cmd){
        switch(cmd){
           case 4:SelectView(0);break;
           case 5:SelectView(splitValue);break;
           case 6:SelectView(100);break;
           case 7:ShowPanel(true);break;
           case 8:ShowPanel(false);break;
           case 9:SelectView(25);break;
           case 10:panel.Fold(!panel.Compact);break;
           case 11:panelEnabled=true;panel.HomePosition();UpdatePanel();break;
           case 12:SelectView(75);break;
           case 13:SelectView(50);break;
           case 14:WriteStatus();break;
           case 21:SetMuted(true);break;
           case 22:SetMuted(false);break;
           default:if(cmd>=15&&cmd-15<rates.Length)SetRate(rates[cmd-15]);break;
        }
    }
    void UpdatePanel(){
        if(panel==null||panel.IsDisposed||exiting)return;
        bool active=online&&ready&&available;
        displayNote.Text=active?("网格占比  "+desired+"%"):(online&&ready?"当前网页暂不支持网格":"实时驾驶时可调网格比例");
        panelOption.Checked=panelEnabled;
        resetOption.Enabled=true;
        panel.SetLimited(!active,online?(ready?"实时驾驶 · 点击查看菜单":"加载中 · 暂播本地循环"):(preferLive?"本地循环 · 正在等候重试":"本地循环 · 点击查看菜单"));
        panel.Display(panelEnabled);
    }
    // Use the game's own Wireframe comparison switch and its native 0–100 slider.
    const string chooseJS=@"(amount=>{
        if(location.origin!=='https://nathanlamb.dev'||!window.__moving)return 'waiting';
        const toggle=document.getElementById('comparison');
        const slider=document.getElementById('split'), overlay=document.getElementById('compare');
        if(!toggle||!slider||toggle.type!=='checkbox'||slider.type!=='range')return 'unavailable';
        if(toggle.checked!==(amount>0))toggle.click();
        if(amount>0){
            slider.value=String(amount);
            slider.dispatchEvent(new Event('input',{bubbles:true}));
            slider.dispatchEvent(new Event('change',{bubbles:true}));
        }
        if(overlay){overlay.style.setProperty('opacity','0','important');overlay.style.setProperty('pointer-events','none','important');}
        let line=document.getElementById('rain-divider');
        if(!line){
            line=document.createElement('div');line.id='rain-divider';
            line.style.cssText='position:fixed;top:0;bottom:0;width:1px;background:rgba(245,253,255,.75);box-shadow:0 0 4px rgba(0,0,0,.4);pointer-events:none;z-index:25';
            document.body.appendChild(line);
        }
        line.style.display=amount>0&&amount<100?'block':'none';line.style.left=amount+'%';
        return toggle.checked===Boolean(amount)&&(!amount||Number(slider.value)===amount)?'ok':'unavailable';
    })";
    async void ApplyView(){
        int ticket=++rev;
        if(writing||!online||!ready||core==null||exiting)return;
        writing=true;
        try{
            do{
                ticket=rev;
                int id=bootId,p=desired;
                var applied=await core.ExecuteScriptAsync(chooseJS+"("+p.ToString(CultureInfo.InvariantCulture)+")");
                if(exiting||id!=bootId||!online||!ready)return;
                if(ticket==rev){
                    bool works=applied=="\"ok\"";
                    bool before=available;available=works;
                    if(before!=works)UpdatePanel();
                    if(!works)Log("Display choice "+applied);
                }
                if(ticket!=rev)await Task.Delay(22);
            }while(ticket!=rev&&online&&ready&&!exiting);
        }catch(Exception e){if(!exiting)Log("Display choice "+e.Message);}
        finally{writing=false;}
    }
    void UpdateDisplayTick(){
        for(int i=4;i<signals.Length;i++)if(signals[i].WaitOne(0))HandleView(i);
        if(DateTime.UtcNow>=nextSave)SaveChoice();
    }
    async void WriteStatus(){
        try{
            int session=bootId;
            string mode=online?(ready?"live":"loading"):preferLive?"retrying":"offline";
            string material="none";
            if(online&&ready&&core!=null){
                var value=await core.ExecuteScriptAsync(@"(()=>{const c=document.getElementById('comparison'),r=document.getElementById('split');return c&&r?(c.checked?r.value:'0'):'none';})()");
                int p;if(int.TryParse(value.Trim('"'),out p))material=p.ToString();
            }
            if(exiting||bootId!=session)return;
            var playing=backRunning&&back!=null?back.CoreWebView2:core;
            string[] rows={"utc="+DateTime.UtcNow.ToString("o"),"mode="+mode,"mesh="+material,
                "speed="+SpeedName(rate),"frame="+last,"desktop="+Desk.IsWindowVisible(Handle),"muted="+(playing==null||playing.IsMuted),
                "playingAudio="+(playing!=null&&playing.IsDocumentPlayingAudio),"backgroundMuted="+(backRunning?(core==null||core.IsMuted):(back==null||back.CoreWebView2.IsMuted)),panel.Inspect()};
            File.WriteAllLines(Path.Combine(state,"status.txt"),rows);
        }catch(Exception e){Log("Status unavailable "+e.Message);}
    }
    async Task ReportDisplay(){
        if(!online||!ready||core==null||exiting)return;
        string values=await core.ExecuteScriptAsync(@"(()=>{const c=document.getElementById('comparison'),r=document.getElementById('split');return c&&r?(c.checked?r.value:'0'):'none';})()");
        Log("Actual mesh percent "+values+" "+panel.Inspect()+" rate="+SpeedName(rate));
        panel.SaveSample(Path.Combine(state,"panel.png"));
    }
}