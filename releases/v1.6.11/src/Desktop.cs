using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

// The browser owns the recording. The desktop window only hosts a frozen frame.
partial class Desktop : Form {
    [DllImport("user32",SetLastError=true)] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
    [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h,int a,out RECT r,int n);
    [DllImport("user32")] static extern bool SetProcessDPIAware();
    struct RECT { public int L,T,R,B; }
    TcpListener server;
    readonly string token=Guid.NewGuid().ToString("N");
    volatile bool requested, armed;
    bool paused;
    string meterCommand;
    IntPtr sharedWindow; string sharedScreen;
    string captureError;
    [DllImport("user32")] static extern bool IsWindow(IntPtr h);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h,uint kind);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr h,out RECT r);
    [DllImport("user32")] static extern bool GetClientRect(IntPtr h,out RECT r);
    [DllImport("user32")] static extern bool ClientToScreen(IntPtr h,ref Point p);
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] static extern bool ShowWindow(IntPtr h,int cmd);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string cls,string title);
    public static void EnableCaptureDpi(){try{SetProcessDpiAwarenessContext(new IntPtr(-4));}catch(EntryPointNotFoundException){SetProcessDPIAware();}}
    [DllImport("user32")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    static Rectangle Rect(RECT r){return Rectangle.FromLTRB(r.L,r.T,r.R,r.B);}
    internal static bool MatchesScreen(Rectangle area,int width,int height){
        return width>0 && height>0 && Math.Abs((double)area.Width*height/(area.Height*(double)width)-1)<.015;
    }
    bool BindSurface(bool monitor,string label){
        sharedScreen=null;sharedWindow=IntPtr.Zero;
        if(monitor){
            var size=label.Split('x');int w,h;
            if(size.Length==2 && int.TryParse(size[0],out w) && int.TryParse(size[1],out h) && w>0 && h>0){
                var matches=Array.FindAll(Screen.AllScreens,screen=>MatchesScreen(screen.Bounds,w,h));
                if(matches.Length==1){sharedScreen=matches[0].DeviceName;return true;}
                // The first WebView frame may be padded or not yet oriented. Fall through to explicit selection.
            }
        }
        if(monitor && Screen.AllScreens.Length==1){sharedScreen=Screen.PrimaryScreen.DeviceName;return true;}
        if(!monitor && label.Length>0){
            IntPtr h=FindWindow(null,label);
            if(h!=IntPtr.Zero && IsWindowVisible(h)){sharedWindow=h;return true;}
        }
        // Some capture providers expose an opaque label. Bind once on the actual desktop.
        using(var picker=new Form())
        using(var outline=new CaptureOutline())
        using(var timer=new System.Windows.Forms.Timer{Interval=60}){
            picker.AutoScaleMode=AutoScaleMode.None;picker.FormBorderStyle=FormBorderStyle.None;picker.StartPosition=FormStartPosition.Manual;
            picker.Bounds=SystemInformation.VirtualScreen;picker.TopMost=true;picker.ShowInTaskbar=false;picker.BackColor=Color.Black;
            picker.Opacity=1.0/255;picker.Cursor=Cursors.Default;picker.KeyPreview=true;
            outline.FormBorderStyle=FormBorderStyle.None;outline.ShowInTaskbar=false;outline.StartPosition=FormStartPosition.Manual;
            outline.BackColor=Color.DodgerBlue;outline.TopMost=true;
            string hint=monitor?"请点击刚才共享的屏幕，允许在此屏原分辨率截图 · Esc 取消":"请点击刚才共享的窗口，确认截图位置 · Esc 取消";
            var banner=TextRenderer.MeasureText(hint,SystemFonts.MessageBoxFont);
            banner.Width+=28;banner.Height+=16;
            outline.Paint+=(sender,args)=>TextRenderer.DrawText(args.Graphics,hint,SystemFonts.MessageBoxFont,
                new Rectangle(Math.Max(0,(outline.Width-banner.Width)/2),0,banner.Width,banner.Height),
                Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            IntPtr chosen=IntPtr.Zero;Screen monitorChoice=null;
            Action locate=()=>{
                Point pt=Cursor.Position;Rectangle box=Rectangle.Empty;chosen=IntPtr.Zero;monitorChoice=Screen.FromPoint(pt);
                if(monitor)box=monitorChoice.Bounds;
                else EnumWindows((h,arg)=>{
                    if(h==picker.Handle||h==outline.Handle||!IsWindowVisible(h)||IsIconic(h))return true;
                    RECT r;if(DwmGetWindowAttribute(h,9,out r,16)!=0)return true;
                    var bounds=Rect(r);if(!bounds.Contains(pt)||bounds.Width<80||bounds.Height<60)return true;
                    chosen=h;box=bounds;return false;
                },IntPtr.Zero);
                if(box.IsEmpty){outline.Hide();return;}
                if(!outline.Visible||outline.Bounds!=box){
                    outline.Bounds=box;var region=new Region(new Rectangle(Point.Empty,box.Size));
                    region.Exclude(new Rectangle(2,2,box.Width-4,box.Height-4));region.Union(new Rectangle(Math.Max(0,(box.Width-banner.Width)/2),0,banner.Width,banner.Height));
                    var old=outline.Region;outline.Region=region;if(old!=null)old.Dispose();
                    if(!outline.Visible)outline.Show(picker);
                }
            };
            timer.Tick+=(s,e)=>locate();
            picker.Shown+=(s,e)=>{locate();timer.Start();};
            picker.MouseUp+=(s,e)=>{locate();if(monitor||chosen!=IntPtr.Zero)picker.DialogResult=DialogResult.OK;};
            picker.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)picker.DialogResult=DialogResult.Cancel;};
            if(picker.ShowDialog()!=DialogResult.OK)return false;
            if(monitor)sharedScreen=monitorChoice.DeviceName;else sharedWindow=chosen;
            return true;
        }
    }
    sealed class CaptureOutline : Form {
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x08000000;return p;}}
        protected override void WndProc(ref Message msg){
            if(msg.Msg==0x84){msg.Result=new IntPtr(-1);return;}
            base.WndProc(ref msg);
        }
    }
    delegate bool EnumProc(IntPtr h,IntPtr arg);
    [DllImport("user32")] static extern bool EnumWindows(EnumProc callback,IntPtr arg);
    Rectangle CaptureBounds(Bitmap frame){
        if(!IsWindow(sharedWindow))return Rectangle.Empty;
        if(IsIconic(sharedWindow))ShowWindow(sharedWindow,9);
        SetForegroundWindow(sharedWindow);
        var candidates=new List<Rectangle>();RECT r;
        if(DwmGetWindowAttribute(sharedWindow,9,out r,16)==0)candidates.Add(Rect(r));
        if(GetWindowRect(sharedWindow,out r))candidates.Add(Rect(r));
        if(GetClientRect(sharedWindow,out r)){var p=Point.Empty;ClientToScreen(sharedWindow,ref p);candidates.Add(new Rectangle(p,new Size(r.R,r.B)));}
        Rectangle best=Rectangle.Empty;double error=double.MaxValue;
        foreach(var box in candidates){if(box.Width<=0||box.Height<=0)continue;
            double diff=Math.Abs(Math.Log(((double)box.Width/box.Height)/((double)frame.Width/frame.Height)));
            if(diff<error){error=diff;best=box;}}
        return error<.025?best:Rectangle.Empty;
    }
    byte[] result;
    Editor editor;
    Meter meter;
    class Meter : Form {
        public int Level; public bool Paused;Point down;bool moving;Point origin;
        public Meter(Action capture,Action toggle){
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;ClientSize=new Size(84,112);
            DoubleBuffered=true;BackColor=Color.FromArgb(32,39,47);Cursor=Cursors.SizeAll;
            using(var path=new GraphicsPath()){path.AddArc(0,0,83,83,180,180);path.AddArc(55,83,28,28,0,90);path.AddArc(0,83,28,28,90,90);path.CloseFigure();Region=new Region(path);}
            MouseDown+=(s,e)=>{origin=Cursor.Position;down=e.Location;moving=true;Capture=true;};
            MouseMove+=(s,e)=>{if(moving)Location=new Point(Left+e.X-down.X,Top+e.Y-down.Y);};
            MouseUp+=(s,e)=>{
                if(!moving)return;
                moving=false;Capture=false;
                if(e.Button==MouseButtons.Left && Math.Abs(Cursor.Position.X-origin.X)<4 && Math.Abs(Cursor.Position.Y-origin.Y)<4){
                    if(down.Y>=78)toggle();else if(!Paused)capture();
                }
            };
        }
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x08000000;return cp;}}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            TextRenderer.DrawText(g,Paused?"已暂停":"示教中",SystemFonts.MessageBoxFont,new Rectangle(0,8,84,20),Color.White,TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g,Paused?"等待继续":"点击截图",SystemFonts.MessageBoxFont,new Rectangle(0,27,84,19),Color.LightCyan,TextFormatFlags.HorizontalCenter);
            using(var bg=new SolidBrush(Paused?Color.FromArgb(23,100,72):Color.FromArgb(66,75,86)))g.FillRectangle(bg,0,78,84,34);
            TextRenderer.DrawText(g,Paused?"▶ 继续":"Ⅱ 暂停",SystemFonts.MessageBoxFont,new Rectangle(0,78,84,32),Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            for(int i=0;i<8;i++){int h=5+2*i;using(var b=new SolidBrush(Level>i*12?(i>5?Color.Gold:Color.MediumSpringGreen):Color.DimGray))g.FillRectangle(b,15+7*i,69-h,4,h);}
        }
    }
    int port;
    [STAThread] static void Main(){SetProcessDPIAware();Application.EnableVisualStyles();Application.Run(new Desktop());}
    public Desktop(){
        Text="人在回路 · 快捷键设置";ClientSize=new Size(486,220);Font=SystemFonts.MessageBoxFont;
        var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(16),FlowDirection=FlowDirection.TopDown,WrapContents=false};
        Controls.Add(panel);
        panel.Controls.Add(new Label{AutoSize=true,Text="全局快捷键",Font=new Font(Font.FontFamily,13,FontStyle.Bold)});
        panel.Controls.Add(new Label{AutoSize=true,Text="点选要修改的操作，然后直接按下组合键。"});
        for(int n=0;n<2;n++){
            int slot=n;
            var row=new FlowLayoutPanel{AutoSize=true,WrapContents=false};
            panel.Controls.Add(row);row.Controls.Add(new Label{Text=n==0?"开始示教":"框选截图",AutoSize=true,Margin=new Padding(2,8,8,2)});

            var record=new Button{Width=170,Height=30,Text="按下新的组合键"};
            row.Controls.Add(record);
            record.Click+=(s,e)=>{captureSlot=slot;record.Text="请按组合键 · Esc 取消";record.Focus();};
            record.PreviewKeyDown+=(s,e)=>{if(captureSlot==slot)e.IsInputKey=true;};record.KeyDown+=(s,e)=>{if(captureSlot==slot&&CaptureBinding(e.KeyData)){e.Handled=true;e.SuppressKeyPress=true;}};record.Leave+=(s,e)=>{if(captureSlot==slot)captureSlot=-1;record.Text="按下新的组合键";};
            recordButtons[n]=record;

        }
        feedback.AutoSize=true;feedback.MaximumSize=new Size(450,0);panel.Controls.Add(feedback);
        server=new TcpListener(IPAddress.Loopback,0);server.Start();port=((IPEndPoint)server.LocalEndpoint).Port;
        new Thread(Listen){IsBackground=true}.Start();
        WorkspaceTheme.Apply(this);
        FormClosed+=(s,e)=>{foreach(int id in ids)if(id!=0)UnregisterHotKey(Handle,id);server.Stop();};
    }
    int captureSlot=-1;
    readonly Button[] recordButtons=new Button[2];
    DateTime readyHeartbeat;bool startPending;
    public void Settings(){Initialize();Show();WindowState=FormWindowState.Normal;Activate();}
    public void Initialize(){
        // Register against the persistent handle, even before settings are first shown.
        for(int slot=0;slot<2;slot++)if(ids[slot]==0){
            Keys preferred=ReadKey(slot);ApplyKey(slot,preferred,false);
            if(ids[slot]!=0)continue;
            foreach(Keys extra in new[]{Keys.Control|Keys.Shift,Keys.Control|Keys.Alt|Keys.Shift}){
                ApplyKey(slot,extra|(preferred&Keys.KeyCode),false);
                if(ids[slot]!=0){notices[slot]+="（原组合不可用，本次临时使用）";break;}
            }
            feedback.Text=string.Join(Environment.NewLine,notices);
        }
    }
    protected override void OnFormClosing(FormClosingEventArgs e){if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}base.OnFormClosing(e);}
    bool CaptureBinding(Keys keys){
        if(captureSlot<0)return false;
        var code=keys&Keys.KeyCode;
        if(code==Keys.ControlKey||code==Keys.Menu||code==Keys.ShiftKey)return true;
        if(code!=Keys.Escape){
            if(Array.IndexOf(modValues,keys&Keys.Modifiers)<0 || !((code>=Keys.A&&code<=Keys.Z)||(code>=Keys.D0&&code<=Keys.D9)||(code>=Keys.F1&&code<=Keys.F24))){
                feedback.Text="请使用 Ctrl、Alt 或 Shift 搭配字母、数字或功能键。";return true;
            }
            ApplyKey(captureSlot,keys,true);
        }
        recordButtons[captureSlot].Text="按下新的组合键";captureSlot=-1;return true;
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys keys){return CaptureBinding(keys)||base.ProcessCmdKey(ref msg,keys);}
    readonly Label feedback=new Label();
    readonly int[] ids=new int[2];readonly Keys[] bindings=new Keys[2];readonly string[] notices=new string[2];
    int nextId=10;DateTime lastLaunch;
    static readonly string[] modNames={"Ctrl + Alt","Ctrl + Shift","Alt + Shift","Ctrl + Alt + Shift","Ctrl","Alt","Shift"};
    static readonly Keys[] modValues={Keys.Control|Keys.Alt,Keys.Control|Keys.Shift,Keys.Alt|Keys.Shift,Keys.Control|Keys.Alt|Keys.Shift,Keys.Control,Keys.Alt,Keys.Shift};
    static Keys ReadKey(int slot){
        string saved=Convert.ToString(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\MasterMiao\Preview164\Teaching","Hotkey"+slot,""));
        int v;if(int.TryParse(saved,out v)){Keys k=(Keys)v,code=k&Keys.KeyCode;
            if(Array.IndexOf(modValues,k&Keys.Modifiers)>=0&&((code>=Keys.F1&&code<=Keys.F24)||(code>=Keys.A&&code<=Keys.Z)||(code>=Keys.D0&&code<=Keys.D9)))return k;}
        return Keys.Control|Keys.Alt|(slot==0?Keys.F7:Keys.F8);
    }
    string Describe(int slot){if(ids[slot]==0)return "未启用";Keys v=bindings[slot];return modNames[Array.IndexOf(modValues,v&Keys.Modifiers)]+" + "+(v&Keys.KeyCode);}
    void ApplyKey(int slot,Keys value,bool persist){
        string msg;Keys code=value&Keys.KeyCode;
        if(ids[1-slot]!=0&&bindings[1-slot]==value)msg="与另一项快捷键重复";
        else if(code==Keys.F12||value==(Keys.Alt|Keys.F4)||value==(Keys.Control|Keys.F4))msg="系统或窗口常用快捷键，请更换";
        else if(ids[slot]!=0&&bindings[slot]==value)msg="已启用";
        else{
            uint mods=0x4000;if((value&Keys.Control)!=0)mods|=2;if((value&Keys.Alt)!=0)mods|=1;if((value&Keys.Shift)!=0)mods|=4;
            int id=nextId++;
            if(!RegisterHotKey(Handle,id,mods,(uint)code)){int err=Marshal.GetLastWin32Error();msg=err==1409?"已被系统或其他程序占用":"Windows 拒绝注册（"+err+"）";}
            else{if(ids[slot]!=0)UnregisterHotKey(Handle,ids[slot]);ids[slot]=id;bindings[slot]=value;msg="已启用";
                if(persist)try{Microsoft.Win32.Registry.SetValue(@"HKEY_CURRENT_USER\Software\MasterMiao\Preview164\Teaching","Hotkey"+slot,(int)value);}catch(Exception){msg="本次已启用，保存失败";}}
        }
        notices[slot]=(slot==0?"示教":"截图")+" · "+Describe(slot)+"　"+msg;
        feedback.Text=string.Join(Environment.NewLine,notices);
    }
    public event Action<bool> WorkbenchRequested;
    public string WorkbenchUrl {get{return "http://127.0.0.1:"+port+"/"+token+"/workbench-v2";}}
    public bool TeachingActive {get{return armed;}}
    public void OpenWorkbench(bool start){if(WorkbenchRequested!=null)WorkbenchRequested(start);}
    internal Form Workspace;
    void Request(){
        if(!armed||paused||requested||editor!=null||result!=null)return;
        requested=true;if(trial)captureTime.Restart();
        if(meter!=null)meter.Hide();
        if(sharedWindow!=IntPtr.Zero && IsWindow(sharedWindow)){
            if(IsIconic(sharedWindow))ShowWindow(sharedWindow,9);
            SetForegroundWindow(sharedWindow);
        }
        // Leave WebView running so a minimized renderer cannot stall the capture loop.
        if(Workspace!=null && Workspace.Visible && Workspace.WindowState!=FormWindowState.Minimized
            && Workspace.Handle!=sharedWindow && Workspace.Bounds.IntersectsWith(SharedArea()))
            Workspace.SendToBack();
        if(sharedScreen!=null)StartMonitorShot();
    }
    int captureGeneration;
    bool trial;
    string metrics="";
    readonly Stopwatch captureTime=new Stopwatch();
    async void StartMonitorShot(){
        int generation=++captureGeneration;
        var area=SharedArea();
        // Wait for the desktop compositor to remove the floating controls.
        await System.Threading.Tasks.Task.Delay(55);
        if(IsDisposed||!armed||!requested||generation!=captureGeneration||sharedScreen==null)return;
        requested=false;
        if(area.IsEmpty||SharedArea()!=area){RestoreMeter();captureError="共享屏幕已变化，请重新共享。";return;}
        var bitmap=ReadMonitor(area);
        if(bitmap==null){RestoreMeter();return;}
        OpenEditor(bitmap,area);
    }
    Bitmap ReadMonitor(Rectangle area){
        Bitmap bitmap=null;
        try{
            bitmap=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppRgb);
            using(var g=Graphics.FromImage(bitmap))
                g.CopyFromScreen(area.Location,Point.Empty,area.Size,CopyPixelOperation.SourceCopy);
            return bitmap;
        }catch(Exception ex){
            if(bitmap!=null)bitmap.Dispose();
            captureError="读取共享屏幕失败："+ex.Message;
            return null;
        }
    }
    void OpenEditor(Bitmap bitmap,Rectangle bounds){
        editor=new Editor(bitmap,bounds);
        if(trial){
            editor.Text="喵师傅 · 本地试录框选";editor.ShowInTaskbar=true;
            editor.MeasureCapture=captureTime;
            editor.FormClosed+=(s,e)=>metrics+=editor.PerformanceSummary();
        }
        editor.Saved+=data=>result=data;
        editor.FormClosed+=(s,e)=>{editor=null;RestoreMeter();};
        editor.Show();editor.Bounds=bounds;editor.Activate();
    }
    string SetTeachingPause(bool value){
        meterCommand=null;
        if(!armed||documentTimer==null)return "示教尚未就绪，请重试";
        if(value && (requested||editor!=null||result!=null))return "请先保存或取消当前截图，再暂停示教";
        if(paused==value)return "ok";
        paused=value;
        if(paused){teachingClock.Stop();documentTimer.Stop();}
        else{teachingClock.Start();documentTimer.Start();}
        if(meter!=null){meter.Paused=value;meter.Level=0;meter.Invalidate();}
        return "ok";
    }
    string CaptureState(){
        if(meterCommand!=null){var command=meterCommand;meterCommand=null;return command;}
        if(paused)return "idle";
        if(requested)return sharedScreen==null?"capture":"editing";
        if(editor==null)return "idle";
        if(!editor.NextFrameRequested)return "editing";
        if(sharedScreen==null)return "scroll-frame";
        var area=SharedArea();
        if(!area.IsEmpty && area==editor.Bounds){
            using(var bitmap=ReadMonitor(area))if(bitmap!=null)editor.AppendFrame(bitmap);
        }else captureError="共享屏幕已变化，请重新共享。";
        return "editing";
    }
    void RestoreMeter(){
        if(armed && meter!=null && !meter.Visible)meter.Show();
    }
    protected override void WndProc(ref Message m){if(m.Msg==0x312){int id=m.WParam.ToInt32();if(captureSlot>=0&&(id==ids[0]||id==ids[1]))CaptureBinding(bindings[id==ids[0]?0:1]);else if(id==ids[1])Request();else if(id==ids[0]&&!armed&&(DateTime.UtcNow-lastLaunch).TotalSeconds>2){lastLaunch=DateTime.UtcNow;if((DateTime.UtcNow-readyHeartbeat).TotalSeconds<10)startPending=true;else OpenWorkbench(true);}}base.WndProc(ref m);}
    void Listen(){
        while(true){TcpClient c;try{c=server.AcceptTcpClient();}catch(SocketException){return;}
            ThreadPool.QueueUserWorkItem(client=>{using(var connection=(TcpClient)client){try{connection.ReceiveTimeout=8000;connection.SendTimeout=8000;Serve(connection.GetStream());}catch(IOException){}catch(ObjectDisposedException){}catch(InvalidOperationException){}}},c);
        }
    }
    void Serve(NetworkStream net){
        var raw=new List<byte>();int ch;
        while(raw.Count<8192&&(ch=net.ReadByte())>=0){raw.Add((byte)ch);int n=raw.Count;if(n>=4&&raw[n-4]==13&&raw[n-3]==10&&raw[n-2]==13&&raw[n-1]==10)break;}
        var lines=Encoding.ASCII.GetString(raw.ToArray()).Split(new[]{"\r\n"},StringSplitOptions.None);
        var req=lines[0].Split(' ');if(req.Length<2||!req[1].StartsWith("/"+token+"/"))return;
        int len=0;foreach(var line in lines)if(line.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase))int.TryParse(line.Substring(15),out len);
        if(len<0||len>64000000)return;
        string action=req[1].Substring(token.Length+2);byte[] body=new byte[0];string type="text/plain";
        if(req[0]!="OPTIONS"){
            if(action=="jszip.min.js"){body=File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"jszip.min.js"));type="application/javascript";}
            if(action=="workbench-v2"){body=File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"开始示教.html"));type="text/html; charset=utf-8";}
            if(action=="keys")Invoke((Action)(()=>body=Encoding.UTF8.GetBytes("开始示教："+Describe(0)+"　｜　截图："+Describe(1))));
            if(action=="settings")Invoke((Action)Settings);
            if(action=="track-start")Invoke((Action)(()=>body=Encoding.UTF8.GetBytes(StartTracking())));
            if(action=="pause"||action=="resume")Invoke((Action)(()=>body=Encoding.UTF8.GetBytes(SetTeachingPause(action=="pause"))));
            if(action=="track-stop")Invoke((Action)(()=>body=Encoding.UTF8.GetBytes(StopTracking())));
            if(action.StartsWith("teaching-file/")){
                string file=null;
                Invoke((Action)(()=>teachingFiles.TryGetValue(action.Substring("teaching-file/".Length),out file)));
                if(file==null)return;
                try{using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                    var head=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nCache-Control: no-store\r\nContent-Length: "+input.Length+"\r\nConnection: close\r\n\r\n");
                    net.Write(head,0,head.Length);input.CopyTo(net);return;
                }}catch(UnauthorizedAccessException){return;}
            }
            if(action=="ready")Invoke((Action)(()=>{readyHeartbeat=DateTime.UtcNow;body=Encoding.ASCII.GetBytes(startPending?"start":"wait");if(startPending){startPending=false;readyHeartbeat=DateTime.MinValue;}}));
            if(action.StartsWith("bind/")){
                var parts=action.Split(new[]{'/'},3);bool ok=false;
                if(parts.Length==3)Invoke((Action)(()=>{if(!armed)ok=BindSurface(parts[1]=="monitor",Uri.UnescapeDataString(parts[2]));}));
                body=Encoding.ASCII.GetBytes(ok?"ok":"cancel");
            }
            if(action=="metrics")Invoke((Action)(()=>body=Encoding.UTF8.GetBytes(metrics)));
            if(action=="arm"||action=="arm-trial"){Invoke((Action)(()=>{trial=action=="arm-trial";metrics="";meterCommand=null;armed=true;readyHeartbeat=DateTime.MinValue;startPending=false;if(meter==null){meter=new Meter(Request,()=>meterCommand=paused?"resume":"pause");var area=SharedArea();if(area.IsEmpty)area=Screen.FromPoint(Cursor.Position).WorkingArea;meter.Location=new Point(area.Right-meter.Width-20,area.Top+44);meter.Show();meter.Size=new Size(84,112);meter.Location=new Point(area.Right-meter.Width-20,area.Top+44);}}));}
            if(action=="end"){Invoke((Action)(()=>{armed=false;paused=false;meterCommand=null;captureGeneration++;requested=false;if(meter!=null){meter.Close();meter=null;}if(editor!=null)editor.Close();result=null;}));}
            if(action=="cancel-capture")Invoke((Action)(()=>{captureGeneration++;requested=false;RestoreMeter();}));
            if(action=="request")Invoke((Action)Request);
            if(action=="poll"||action.StartsWith("poll?level=")){Invoke((Action)(()=>{int level;if(meter!=null && int.TryParse(action.Substring(Math.Min(11,action.Length)),out level)){meter.Level=paused?0:level;meter.Invalidate();}if(captureError!=null){body=Encoding.UTF8.GetBytes("error:"+captureError);captureError=null;}else if(result!=null){body=result;type="image/png";}else body=Encoding.ASCII.GetBytes(CaptureState());}));}
            if(action=="ack")Invoke((Action)(()=>result=null));
            if((action=="frame-window"||action=="frame-scroll")&&sharedScreen==null&&armed&&(requested||action=="frame-scroll")){
                byte[] bytes=new byte[len];int n=0;while(n<len){int read=net.Read(bytes,n,len-n);if(read==0)return;n+=read;}
                using(var stream=new MemoryStream(bytes))using(var img=Image.FromStream(stream)){
                    var bmp=new Bitmap(img);Invoke((Action)(()=>{
                        if(action=="frame-scroll"){using(bmp){if(editor!=null)editor.AppendFrame(bmp);}return;}if(!armed||!requested||editor!=null){bmp.Dispose();return;}requested=false;var bounds=CaptureBounds(bmp);
                        if(bounds.IsEmpty){RestoreMeter();bmp.Dispose();captureError="共享窗口尺寸或位置已改变，请恢复原窗口后重新截图。";return;}
                        if(action=="frame-window"){
                        double scale=Math.Min((double)bounds.Width/bmp.Width,(double)bounds.Height/bmp.Height);
                        var fit=new Size((int)Math.Round(scale*bmp.Width),(int)Math.Round(scale*bmp.Height));
                        bounds=new Rectangle(bounds.Left+(bounds.Width-fit.Width)/2,bounds.Top+(bounds.Height-fit.Height)/2,fit.Width,fit.Height);
                        }
                        OpenEditor(bmp,bounds);
                    }));
                }
            }
        }
        var header=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nAccess-Control-Allow-Origin: null\r\nAccess-Control-Allow-Private-Network: true\r\nAccess-Control-Allow-Methods: GET, POST, OPTIONS\r\nAccess-Control-Allow-Headers: content-type\r\nCache-Control: no-store\r\nContent-Type: "+type+"\r\nContent-Length: "+body.Length+"\r\nConnection: close\r\n\r\n");
        net.Write(header,0,header.Length);net.Write(body,0,body.Length);
    }
}



