using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Small child of the desktop's icon view. No topmost window, global mouse or keyboard hooks.
internal sealed class DesktopSwitch:Form {
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int n);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd,int n,int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr z,int x,int y,int w,int h,uint flags);
    [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr hwnd,ref Point pt);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr ChildWindowFromPointEx(IntPtr parent,Point pt,uint flags);
    readonly Color amber=Color.FromArgb(255,199,75),ink=Color.FromArgb(17,28,31),bright=Color.FromArgb(232,242,241);
    readonly Action<int> change;
    readonly Action save;
    readonly Action menu,quit,rates,toggleSound;
    public bool Muted=true;
    readonly ToolTip audioTip=new ToolTip{ShowAlways=true,InitialDelay=360,ReshowDelay=120,AutoPopDelay=2200};
    public string RateText="1×";
    bool limited;
    string note="正在载入";
    float scale=1;
    int active,hover=-1,down=-1;
    public int Amount {get;private set;}
    public int Split {get;private set;}
    public bool Compact {get;private set;}
    public int XPos=-1,YPos=-1;
    bool onDesk;
    Point anchor,centerInParent;
    const int gutter=16,body=486,bar=46,mini=46,railL=103,railR=247;
    int WidthDip{get{return Compact?mini:body;}}
    int HeightDip{get{return bar;}}
    public DesktopSwitch(Action<int> pick,Action changed,Action context,Action exit,Action rateMenu,Action audio){
        change=pick;save=changed;menu=context;quit=exit;rates=rateMenu;toggleSound=audio;
        Disposed+=delegate{audioTip.Dispose();};
        SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
        Text="雨林拉力 · 显示方式";AccessibleName="桌面壁纸显示方式";
        BackColor=ink;AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
        Bounds=new Rectangle(-16000,-16000,1,1);Cursor=Cursors.Hand;
        Split=50;
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000000|0x80;return p;}}
    protected override void WndProc(ref Message m){if(m.Msg==0x21){m.Result=new IntPtr(3);return;}base.WndProc(ref m);}
    public void SetLimited(bool value,string caption){
        if(limited==value&&note==caption)return;
        limited=value;note=caption;
        if(onDesk)Reposition();
        Invalidate();
    }
    public void SetState(int pct,int mid,bool collapsed){
        bool folded=Compact;
        Amount=Clamp(pct,0,100);Split=Clamp(mid,1,99);Compact=collapsed;
        active=Amount==0?0:Amount==100?2:1;
        if(folded!=Compact){hover=-1;if(onDesk)Reposition();}
        Invalidate();
    }
    public void Fold(bool compact){SetState(Amount,Split,compact);save();}
    public void HomePosition(){XPos=YPos=-1;SetState(Amount,Split,false);if(onDesk)Reposition();save();}
    static int Clamp(int v,int min,int max){return Math.Min(max,Math.Max(v,min));}
    int Px(int x){return (int)Math.Round(x*scale);}
    int Unit(int x){return (int)(x/scale);}
    public void Display(bool show){
        if(IsDisposed)return;
        if(!show){if(onDesk){onDesk=false;Hide();}return;}
        if(Desk.icons==IntPtr.Zero||!Desk.IsWindow(Desk.icons))return;
        if(onDesk&&Desk.GetParent(Handle)==Desk.icons)return;
        var h=Handle;int style=GetWindowLong(h,-16);
        SetWindowLong(h,-16,(style & ~unchecked((int)0x80000000))|0x40000000|0x04000000|0x02000000);
        Desk.SetParent(h,Desk.icons);
        if(Desk.GetParent(h)!=Desk.icons){Hide();onDesk=false;return;}
        onDesk=true;Reposition();if(!Visible)Show();Reposition();
    }
    public void Reposition(){
        if(!onDesk||IsDisposed)return;
        try{scale=Math.Max(1,Math.Min(4,GetDpiForWindow(Desk.icons)/96f));}catch{scale=1;}
        Rectangle work=Screen.PrimaryScreen.WorkingArea;
        int w=Px(WidthDip),h=Px(HeightDip);
        int right=XPos<0?work.Right-Px(20):work.Left+(int)(work.Width*(XPos/10000d));
        int bottom=YPos<0?work.Bottom-Px(18):work.Top+(int)(work.Height*(YPos/10000d));
        right=Clamp(right,work.Left+w+2,work.Right-2);
        bottom=Clamp(bottom,work.Top+h+2,work.Bottom-2);
        Point p=new Point(right-w,bottom-h);
        ScreenToClient(Desk.icons,ref p);
        centerInParent=new Point(p.X+w/2,p.Y+h/2);
        SetWindowPos(Handle,IntPtr.Zero,p.X,p.Y,w,h,0x10|0x20|0x40);
        using(var curve=RoundRect(0,0,w,h,Px(16))){
            var old=Region;Region=new Region(curve);if(old!=null)old.Dispose();
        }
        Invalidate();
    }
    public string Inspect(){
        if(!onDesk||IsDisposed)return "switch hidden";
        return "switch "+(Desk.GetParent(Handle)==Desk.icons)+" shown="+Desk.IsWindowVisible(Handle)+
            " hit="+(ChildWindowFromPointEx(Desk.icons,centerInParent,1|2|4)==Handle)+" scale="+scale.ToString("0.##")+" size="+ClientSize.Width+"x"+ClientSize.Height;
    }
    int Hit(int x,int y){
        if(x<0||y<0||x>=WidthDip||y>=HeightDip)return -1;
        if(Compact)return 3;
        if(x<gutter+2)return 4;
        if(x>=414)return 6;
        if(x>=375)return 3;
        if(x>=304)return 8;
        if(x>=262)return 9;
        if(limited)return 7;
        if(x>=railL-10)return 5;
        return 4;
    }
    void Slide(int x){
        int value=Clamp((int)Math.Round((x-railL)*100d/(railR-railL)),0,100);
        if(value!=Amount)change(value);
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        int x=Unit(e.X),y=Unit(e.Y),hit=Hit(x,y);
        if(down==4&&Capture){
            var p=Control.MousePosition;var r=Screen.PrimaryScreen.WorkingArea;
            XPos=Clamp((int)Math.Round((p.X+anchor.X-r.Left)*10000d/r.Width),0,10000);
            YPos=Clamp((int)Math.Round((p.Y+anchor.Y-r.Top)*10000d/r.Height),0,10000);
            Reposition();return;
        }
        if(down==5&&Capture){Slide(x);return;}
        if(hit!=hover){hover=hit;
            audioTip.SetToolTip(this,hit==9?(Muted?"打开引擎声":"静音"):null);
            Cursor=hit==4?Cursors.SizeAll:hit==5?Cursors.SizeWE:Cursors.Hand;Invalidate();}
    }
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);if(down<0){hover=-1;Invalidate();}}
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left)return;
        down=Hit(Unit(e.X),Unit(e.Y));Capture=true;
        if(down==4)anchor=new Point(ClientSize.Width-e.X,ClientSize.Height-e.Y);
        if(down==5){if(e.Clicks==2)change(50);else Slide(Unit(e.X));}
        Invalidate();
    }
    protected override void OnMouseUp(MouseEventArgs e){
        base.OnMouseUp(e);
        if(e.Button==MouseButtons.Right){menu();return;}
        int prior=down;down=-1;Capture=false;
        if(prior==Hit(Unit(e.X),Unit(e.Y))){
            if(prior==9){audioTip.Hide(this);audioTip.SetToolTip(this,null);toggleSound();return;}
            if(prior==8){rates();return;}
            if(prior==6){BeginInvoke(quit);return;}
            if(prior==7){menu();return;}
            if(prior==3)Fold(!Compact);
        }
        if(prior==4||prior==5)save();
        Invalidate();
    }
    static GraphicsPath RoundRect(float x,float y,float w,float h,float r){
        GraphicsPath p=new GraphicsPath();float d=r*2;
        p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
        p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);
        p.CloseFigure();return p;
    }
    static void TextAt(Graphics g,string s,float x,float y,float w,float h,float size,Color col){
        using(var face=new Font("Microsoft YaHei UI",size,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(col))
        using(var f=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap}){
            g.DrawString(s,face,b,new RectangleF(x,y,w,h),f);
        }
    }
    static void Glyph(Graphics g,int index,float x,float y,Color col){
        var state=g.Save();g.TranslateTransform(x,y);
        using(var p=new Pen(col,1.54f))
        using(var fill=new SolidBrush(col)){
            p.LineJoin=LineJoin.Round;p.StartCap=p.EndCap=LineCap.Round;
            if(index==0){
                g.FillEllipse(fill,10.5f,1.6f,4.4f,4.4f);
                g.DrawLines(p,new[]{new Point(1,15),new Point(6,5),new Point(10,12),new Point(13,9),new Point(17,15),new Point(1,15)});
            }else if(index==1){
                g.DrawEllipse(p,1,1,16,16);g.FillPie(fill,2,2,14,14,90,180);g.DrawLine(p,9,1,9,17);
            }else{
                g.DrawPolygon(p,new[]{new Point(9,0),new Point(17,4),new Point(17,13),new Point(9,17),new Point(1,13),new Point(1,4)});
                g.DrawLines(p,new[]{new Point(1,4),new Point(9,8),new Point(17,4)});
                g.DrawLine(p,9,8,9,17);p.Width=1f;g.DrawLine(p,5,2,13,6);g.DrawLine(p,13,2,5,6);
                g.DrawLines(p,new[]{new Point(1,8),new Point(9,12),new Point(17,8)});
            }
        }g.Restore(state);
    }
    void DrawSpeaker(Graphics g){
        // A permanent target even while the webpage loads or the local loop is active.
        using(var slot=RoundRect(265,7,36,32,9))
        using(var bg=new SolidBrush(hover==9||down==9?Color.FromArgb(67,92,95):Color.FromArgb(44,64,69)))g.FillPath(bg,slot);
        var hue=Muted?bright:Color.FromArgb(142,234,207);
        using(var icon=new SolidBrush(hue))
            g.FillPolygon(icon,new[]{new Point(273,20),new Point(277,20),new Point(282,16),
                new Point(282,30),new Point(277,26),new Point(273,26)});
        using(var line=new Pen(Muted?Color.FromArgb(255,184,158):hue,1.85f)){
            line.StartCap=line.EndCap=LineCap.Round;
            if(Muted){g.DrawLine(line,286,20.7f,291,25.7f);g.DrawLine(line,286,25.7f,291,20.7f);}
            else{g.DrawArc(line,279,19,8,8,-48,96);g.DrawArc(line,275,15,16,16,-48,96);}
        }
    }
    protected override void OnPaint(PaintEventArgs e){Draw(e.Graphics,scale);}
    void Draw(Graphics g,float zoom){
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(zoom,zoom);
        float w=WidthDip,h=HeightDip;
        using(var shape=RoundRect(.55f,.55f,w-1.1f,h-1.1f,15.45f))
        using(var bg=new LinearGradientBrush(new RectangleF(0,0,w,h),Color.FromArgb(32,47,50),Color.FromArgb(15,25,28),90f))
        using(var outline=new Pen(Color.FromArgb(95,135,142),.9f)){
            g.FillPath(bg,shape);g.DrawPath(outline,shape);
        }
        if(Compact){Glyph(g,active,14,14,hover==3?bright:amber);return;}
        using(var dots=new SolidBrush(hover==4?amber:Color.FromArgb(120,152,158)))
            for(int k=0;k<3;k++)for(int j=0;j<2;j++)g.FillEllipse(dots,6.5f+j*4,17+k*5,2,2);
        if(limited){
            using(var dot=new SolidBrush(amber))g.FillEllipse(dot,29,19,8,8);
            TextAt(g,note,38,1,219,bar-2,13,bright);
        }
        if(!limited){
            TextAt(g,"网格 "+Amount+"%",18,1,76,bar-2,13.2f,bright);
            float pos=railL+(railR-railL)*Amount/100f;
            using(var rail=new Pen(Color.FromArgb(94,120,127),4.4f))
            using(var picked=new Pen(amber,4.4f))
            using(var thumb=new SolidBrush(amber)){
                rail.StartCap=rail.EndCap=picked.StartCap=picked.EndCap=LineCap.Round;
                g.DrawLine(rail,railL,23,railR,23);
                if(Amount>0)g.DrawLine(picked,railL,23,pos,23);
                int r=hover==5||down==5?8:7;
                g.FillEllipse(thumb,pos-r,23-r,r*2,r*2);
                using(var hole=new SolidBrush(ink))g.FillEllipse(hole,pos-2.2f,20.8f,4.4f,4.4f);
            }
        }
        DrawSpeaker(g);
        var group=g.Save();g.TranslateTransform(42,0);
        using(var line=new Pen(hover==3?amber:bright,1.9f)){
            line.StartCap=line.EndCap=LineCap.Round;line.LineJoin=LineJoin.Round;
            g.DrawLines(line,new[]{new Point(347,18),new Point(352,23),new Point(347,28)});
        }
        using(var slot=RoundRect(266,7,64,32,9))
        using(var inner=new SolidBrush(hover==8?Color.FromArgb(61,84,88):Color.FromArgb(44,64,69)))g.FillPath(inner,slot);
        TextAt(g,RateText,266,1,49,bar-2,13,RateText=="1×"?bright:amber);
        using(var downMark=new Pen(bright,1.4f))g.DrawLines(downMark,new[]{new Point(315,21),new Point(319,25),new Point(323,21)});
        using(var separator=new Pen(Color.FromArgb(85,115,120),1))g.DrawLine(separator,369,12,369,34);
        if(hover==6){
            using(var cut=RoundRect(374,6,64,34,10))
            using(var tint=new SolidBrush(Color.FromArgb(102,49,46)))g.FillPath(tint,cut);
        }
        var quitColor=hover==6?Color.White:Color.FromArgb(255,189,163);
        using(var power=new Pen(quitColor,1.8f)){
            power.StartCap=power.EndCap=LineCap.Round;
            g.DrawArc(power,381,16.5f,14,14,-52,284);
            g.DrawLine(power,388,14.6f,388,22);
        }
        TextAt(g,"退出",396,1,39,bar-2,13,quitColor);
        g.Restore(group);
    }
    public void SaveSample(string path){
        using(var img=new Bitmap(WidthDip*3,HeightDip*3))
        using(var g=Graphics.FromImage(img)){
            g.Clear(Color.Transparent);Draw(g,3);img.Save(path,System.Drawing.Imaging.ImageFormat.Png);
        }
    }
}
