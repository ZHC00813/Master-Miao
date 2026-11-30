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
class Desktop : Form {
    [DllImport("user32",SetLastError=true)] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
    [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h,int a,out RECT r,int n);
    [DllImport("user32")] static extern bool SetProcessDPIAware();
    struct RECT { public int L,T,R,B; }
    TcpListener server;
    readonly string token=Guid.NewGuid().ToString("N");
    volatile bool requested, armed;
    Rectangle target;
    byte[] result;
    Editor editor;
    Meter meter;
    class Meter : Form {
        public int Level;Point down;bool moving;
        public Meter(){
            FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;ClientSize=new Size(84,84);
            DoubleBuffered=true;BackColor=Color.FromArgb(32,39,47);Cursor=Cursors.SizeAll;
            using(var path=new GraphicsPath()){path.AddEllipse(0,0,83,83);Region=new Region(path);}
            MouseDown+=(s,e)=>{down=e.Location;moving=true;Capture=true;};
            MouseMove+=(s,e)=>{if(moving)Location=new Point(Left+e.X-down.X,Top+e.Y-down.Y);};
            MouseUp+=(s,e)=>{moving=false;Capture=false;};
        }
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x08000000;return cp;}}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            TextRenderer.DrawText(g,"示教中",SystemFonts.MessageBoxFont,new Rectangle(0,15,84,23),Color.White,TextFormatFlags.HorizontalCenter);
            for(int i=0;i<8;i++){int h=5+2*i;using(var b=new SolidBrush(Level>i*12?(i>5?Color.Gold:Color.MediumSpringGreen):Color.DimGray))g.FillRectangle(b,15+7*i,60-h,4,h);}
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
        for(int slot=0;slot<2;slot++)if(ids[slot]==0)ApplyKey(slot,ReadKey(slot),false);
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
    void Request(){
        if(!armed||editor!=null||requested||result!=null)return;
        var h=GetForegroundWindow(); RECT r;
        target=DwmGetWindowAttribute(h,9,out r,16)==0?Rectangle.FromLTRB(r.L,r.T,r.R,r.B):Screen.FromHandle(h).Bounds;
        requested=true;
    }
    protected override void WndProc(ref Message m){if(m.Msg==0x312){int id=m.WParam.ToInt32();if(captureSlot>=0&&(id==ids[0]||id==ids[1]))CaptureBinding(bindings[id==ids[0]?0:1]);else if(id==ids[1])Request();else if(id==ids[0]&&!armed&&(DateTime.UtcNow-lastLaunch).TotalSeconds>2){lastLaunch=DateTime.UtcNow;if((DateTime.UtcNow-readyHeartbeat).TotalSeconds<10)startPending=true;else OpenWorkbench(true);}}base.WndProc(ref m);}
    void Listen(){
        while(true){TcpClient c;try{c=server.AcceptTcpClient();}catch(SocketException){return;}
            using(c){try{c.ReceiveTimeout=8000;c.SendTimeout=8000;Serve(c.GetStream());}catch(IOException){}catch(ObjectDisposedException){}}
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
            if(action=="workbench-v2"){body=File.ReadAllBytes(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"开始示教.html"));type="text/html; charset=utf-8";}
            if(action=="keys")Invoke((Action)(()=>body=Encoding.UTF8.GetBytes("开始示教："+Describe(0)+"　｜　截图："+Describe(1))));
            if(action=="settings")Invoke((Action)Settings);
            if(action=="ready")Invoke((Action)(()=>{readyHeartbeat=DateTime.UtcNow;body=Encoding.ASCII.GetBytes(startPending?"start":"wait");if(startPending){startPending=false;readyHeartbeat=DateTime.MinValue;}}));
            if(action=="arm"){Invoke((Action)(()=>{armed=true;readyHeartbeat=DateTime.MinValue;startPending=false;if(meter==null){meter=new Meter();var area=Screen.FromPoint(Cursor.Position).WorkingArea;meter.Location=new Point(area.Right-104,area.Top+44);meter.Show();}}));}
            if(action=="end"){Invoke((Action)(()=>{armed=false;requested=false;if(meter!=null){meter.Close();meter=null;}if(editor!=null)editor.Close();result=null;}));}
            if(action=="request")Invoke((Action)Request);
            if(action=="poll"||action.StartsWith("poll?level=")){Invoke((Action)(()=>{int level;if(meter!=null && int.TryParse(action.Substring(Math.Min(11,action.Length)),out level)){meter.Level=level;meter.Invalidate();}if(result!=null){body=result;type="image/png";}else body=Encoding.ASCII.GetBytes(requested?"capture":editor!=null?"editing":"idle");}));}
            if(action=="ack")Invoke((Action)(()=>result=null));
            if(action.StartsWith("frame")&&armed&&requested){
                byte[] bytes=new byte[len];int n=0;while(n<len){int read=net.Read(bytes,n,len-n);if(read==0)return;n+=read;}
                using(var stream=new MemoryStream(bytes))using(var img=Image.FromStream(stream)){
                    var bmp=new Bitmap(img);Invoke((Action)(()=>{
                        requested=false;var screen=Screen.FromRectangle(target).Bounds;
                        var bounds=action=="frame-monitor"?screen:Rectangle.Intersect(screen,target);
                        if(bounds.Width<120||bounds.Height<100)bounds=screen;
                        editor=new Editor(bmp,bounds);editor.Saved+=data=>result=data;
                        editor.FormClosed+=(s,e)=>editor=null;editor.Show();editor.Activate();
                    }));
                }
            }
        }
        var header=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nAccess-Control-Allow-Origin: null\r\nAccess-Control-Allow-Private-Network: true\r\nAccess-Control-Allow-Methods: GET, POST, OPTIONS\r\nAccess-Control-Allow-Headers: content-type\r\nCache-Control: no-store\r\nContent-Type: "+type+"\r\nContent-Length: "+body.Length+"\r\nConnection: close\r\n\r\n");
        net.Write(header,0,header.Length);net.Write(body,0,body.Length);
    }
}

class Editor : Form {
    readonly Bitmap frame;
    Bitmap ink;
    readonly Stack<Mark> history=new Stack<Mark>();
    readonly FlowLayoutPanel bar=new FlowLayoutPanel();
    readonly ComboBox tool=new ComboBox(),style=new ComboBox(),font=new ComboBox();
    readonly NumericUpDown width=new NumericUpDown(),size=new NumericUpDown(),eraser=new NumericUpDown();
    readonly TextBox words=new TextBox();
    Color color=Color.Red;
    Rectangle selection; Point anchor; bool selecting=true,drag;
    Mark current;
    public event Action<byte[]> Saved;
    class Mark{public string Tool,Style,Font,Text;public Color Color;public int Width,Size;public List<Point> P=new List<Point>();}
    public Editor(Bitmap image,Rectangle bounds){
        frame=image;ink=new Bitmap(image.Width,image.Height);
        FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;Bounds=bounds;TopMost=true;DoubleBuffered=true;KeyPreview=true;Cursor=Cursors.Cross;
        Font=SystemFonts.MessageBoxFont;
        bar.FlowDirection=FlowDirection.TopDown;bar.WrapContents=false;bar.AutoSize=true;
        bar.AutoSizeMode=AutoSizeMode.GrowAndShrink;bar.Padding=new Padding(7);
        bar.BackColor=Color.FromArgb(35,39,45);bar.ForeColor=Color.White;bar.Cursor=Cursors.Default;
        bar.Visible=false;Controls.Add(bar);
        foreach(var row in new[]{tools,settings}){
            row.MaximumSize=new Size(Math.Max(100,bounds.Width-24),0);
            row.AutoSize=true;row.AutoSizeMode=AutoSizeMode.GrowAndShrink;row.Margin=Padding.Empty;
            bar.Controls.Add(row);
        }
        string[] names={"涂画","箭头","矩形","圆形／椭圆","打点","文字","橡皮擦"};
        string[] icons={"✎","↗","▭","○","●","T","清擦"};
        tool.Items.AddRange(names);
        for(int i=0;i<names.Length;i++){
            string name=names[i];
            var button=ButtonFor(tools,icons[i],name,()=>{tool.SelectedItem=name;RefreshSettings();});
            button.Font=new Font("Segoe UI Symbol",i==6?10:15); buttons.Add(name,button);
        }
        ButtonFor(tools,"↶","撤销",()=>{if(history.Count>0){history.Pop();Rebuild();Invalidate();}});
        ButtonFor(tools,"⇅","移到另一侧",()=>{bottom=!bottom;PlaceBar();});
        ButtonFor(tools,"×","取消截图",Close);
        var save=ButtonFor(tools,"保存截图","保存截图",SaveImage);save.Width=78;save.BackColor=Color.FromArgb(45,108,170);
        style.Items.AddRange(new[]{"实线","虚线","点线"});style.SelectedIndex=0;style.Width=72;
        foreach(var f in FontFamily.Families)font.Items.Add(f.Name);
        font.SelectedItem="Microsoft YaHei";if(font.SelectedIndex<0)font.SelectedIndex=0;font.Width=140;
        foreach(var combo in new[]{font,style})combo.DropDownStyle=ComboBoxStyle.DropDownList;
        Configure(width,4,80);Configure(eraser,32,300);Configure(size,32,200);
        words.Width=150;words.AccessibleName="标注文字";
        tool.SelectedIndex=0;RefreshSettings();
        FormClosed+=(s,e)=>{tips.Dispose();frame.Dispose();ink.Dispose();};
    }
    readonly FlowLayoutPanel tools=new FlowLayoutPanel(),settings=new FlowLayoutPanel();
    readonly ToolTip tips=new ToolTip();
    readonly Dictionary<string,Button> buttons=new Dictionary<string,Button>();
    bool bottom;
    Button ButtonFor(FlowLayoutPanel row,string caption,string title,Action action){
        var b=new Button{Text=caption,AccessibleName=title,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(49,54,61),ForeColor=Color.White,Size=new Size(39,34),Margin=new Padding(2),Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>action();tips.SetToolTip(b,title);row.Controls.Add(b);return b;
    }
    void Configure(NumericUpDown c,int value,int max){c.Minimum=1;c.Maximum=max;c.Value=value;c.Width=52;}
    void Field(string title,Control c){
        settings.Controls.Add(new Label{Text=title,AutoSize=true,Margin=new Padding(6,8,2,2)});
        c.Margin=new Padding(2,5,4,2);settings.Controls.Add(c);
    }
    void RefreshSettings(){
        settings.SuspendLayout();
        foreach(Control c in new List<Control>(ToControls(settings))){settings.Controls.Remove(c);if(c is Label||c is Button)c.Dispose();}
        string name=tool.Text;
        foreach(var item in buttons)item.Value.BackColor=item.Key==name?Color.FromArgb(45,108,170):Color.FromArgb(49,54,61);
        if(name=="橡皮擦")Field("橡皮直径",eraser);
        else{
            var swatch=ButtonFor(settings,"●","选择标注颜色",()=>{using(var d=new ColorDialog{Color=color,FullOpen=true})if(d.ShowDialog(this)==DialogResult.OK){color=d.Color;RefreshSettings();}});
            swatch.ForeColor=color;
            if(name=="文字"){Field("字体",font);Field("字号",size);Field("内容",words);}
            else{Field(name=="打点"?"点径":"线宽",width);if(name!="打点")Field("线型",style);}
        }
        settings.ResumeLayout(true);PlaceBar();
    }
    static Control[] ToControls(Control c){var list=new Control[c.Controls.Count];c.Controls.CopyTo(list,0);return list;}
    void PlaceBar(){bar.PerformLayout();bar.Left=Math.Max(0,(ClientSize.Width-bar.Width)/2);bar.Top=bottom?Math.Max(0,ClientSize.Height-bar.Height-12):12;}
    Point Pixel(Point p){return new Point(Math.Max(0,Math.Min(frame.Width-1,(int)((long)p.X*frame.Width/ClientSize.Width))),Math.Max(0,Math.Min(frame.Height-1,(int)((long)p.Y*frame.Height/ClientSize.Height))));}
    static Rectangle Box(Point a,Point b){return Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X)+1,Math.Max(a.Y,b.Y)+1);}
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left)return;Point p=Pixel(e.Location);if(!selecting&&!selection.Contains(p))return;
        if(!selecting&&tool.Text=="文字"&&words.Text.Trim().Length==0){words.Focus();return;}
        drag=true;Capture=true;anchor=p;
        if(selecting)selection=Box(p,p);else{current=new Mark{Tool=tool.Text,Style=style.Text,Font=font.Text,Text=words.Text,Color=color,Width=(int)(tool.Text=="橡皮擦"?eraser.Value:width.Value),Size=(int)size.Value};current.P.Add(p);}Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e){if(!drag)return;Point p=Pixel(e.Location);if(selecting)selection=Box(anchor,p);else current.P.Add(p);Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){if(!drag)return;OnMouseMove(e);drag=false;Capture=false;
        if(selecting){if(selection.Width<4||selection.Height<4)selection=new Rectangle(Point.Empty,frame.Size);selecting=false;bottom=selection.Top*ClientSize.Height/frame.Height<ClientSize.Height/2;bar.Visible=true;PlaceBar();}
        else{history.Push(current);using(var g=Graphics.FromImage(ink))PaintMark(g,current);current=null;}Invalidate();}
    void PaintMark(Graphics g,Mark m){
        Point a=m.P[0],b=m.P[m.P.Count-1];Rectangle r=Box(a,b);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.CompositingMode=m.Tool=="橡皮擦"?CompositingMode.SourceCopy:CompositingMode.SourceOver;
        using(var pen=new Pen(m.Tool=="橡皮擦"?Color.Transparent:m.Color,m.Width))
        using(var brush=new SolidBrush(pen.Color)){
            pen.StartCap=pen.EndCap=LineCap.Round;pen.LineJoin=LineJoin.Round;
            if(m.Tool!="橡皮擦")pen.DashStyle=m.Style=="虚线"?DashStyle.Dash:m.Style=="点线"?DashStyle.Dot:DashStyle.Solid;
            if(m.Tool=="矩形")g.DrawRectangle(pen,r);
            else if(m.Tool=="圆形／椭圆")g.DrawEllipse(pen,r);
            else if(m.Tool=="文字"){using(var f=new Font(m.Font,m.Size,GraphicsUnit.Pixel))g.DrawString(m.Text,f,brush,a);}
            else if(m.Tool=="箭头"){pen.EndCap=LineCap.ArrowAnchor;g.DrawLine(pen,a,b);}
            else if(m.Tool=="打点"||m.P.Count==1||a==b&&m.P.Count==2)g.FillEllipse(brush,a.X-m.Width/2f,a.Y-m.Width/2f,m.Width,m.Width);
            else g.DrawLines(pen,m.P.ToArray());
        }
    }
    void Rebuild(){using(var g=Graphics.FromImage(ink)){g.Clear(Color.Transparent);var marks=history.ToArray();for(int i=marks.Length-1;i>=0;i--)PaintMark(g,marks[i]);}}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.ScaleTransform((float)ClientSize.Width/frame.Width,(float)ClientSize.Height/frame.Height);g.DrawImageUnscaled(frame,0,0);
        if(current==null)g.DrawImageUnscaled(ink,0,0);else using(var tmp=(Bitmap)ink.Clone()){using(var layer=Graphics.FromImage(tmp))PaintMark(layer,current);g.DrawImageUnscaled(tmp,0,0);}
        Rectangle border=selection.IsEmpty?new Rectangle(1,1,frame.Width-3,frame.Height-3):selection;
        if(!selection.IsEmpty){using(var shade=new Region(new Rectangle(Point.Empty,frame.Size)))using(var dim=new SolidBrush(Color.FromArgb(92,12,18,25))){shade.Exclude(selection);g.FillRegion(dim,shade);}} using(var p=new Pen(Color.FromArgb(85,174,255),2))g.DrawRectangle(p,border);
        if(selecting){g.ResetTransform();TextRenderer.DrawText(g,"截图模式　拖动框选，单击选全图，Esc 取消",SystemFonts.MessageBoxFont,new Point(12,12),Color.White,Color.FromArgb(35,39,45));}
    }
    void SaveImage(){using(var outBmp=frame.Clone(selection,PixelFormat.Format32bppArgb)){
        using(var g=Graphics.FromImage(outBmp))g.DrawImageUnscaled(ink,-selection.X,-selection.Y);
        using(var ms=new MemoryStream()){outBmp.Save(ms,ImageFormat.Png);if(Saved!=null)Saved(ms.ToArray());}
    }Close();}
    protected override bool ProcessCmdKey(ref Message msg,Keys key){if(key==Keys.Escape&&!words.Focused){Close();return true;}return base.ProcessCmdKey(ref msg,key);}
}
