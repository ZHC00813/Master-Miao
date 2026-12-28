using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

class CaptureRegression {
    [DllImport("user32")] static extern IntPtr SendMessage(IntPtr window,int message,IntPtr w,IntPtr l);
    static int passed;
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);passed++;}
    static object Field(object o,string name){return o.GetType().GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).GetValue(o);}
    static object Invoke(object o,string name,params object[] args){return o.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(o,args);}
    static void Mouse(Editor d,int message,int x,int y){SendMessage(d.Handle,message,new IntPtr(message==0x202?0:1),new IntPtr((y<<16)|(ushort)x));}
    static void Drag(Editor d,int x,int y,int endX,int endY){Mouse(d,0x201,x,y);Mouse(d,0x200,endX,endY);Mouse(d,0x202,endX,endY);}
    static void Tool(Editor d,string name){((Dictionary<string,Button>)Field(d,"buttons"))[name].PerformClick();}
    static void Key(Editor d,Keys key){object[] args={new Message(),key};Invoke(d,"ProcessCmdKey",args);}
    static Bitmap White(int w,int h){var img=new Bitmap(w,h);using(var g=Graphics.FromImage(img))g.Clear(Color.White);return img;}
    static int RedCount(Bitmap img){int n=0;for(int y=0;y<img.Height;y+=2)for(int x=0;x<img.Width;x+=2){Color c=img.GetPixel(x,y);if(c.R>100&&c.G<c.R/2)n++;}return n;}
    static Bitmap Render(Editor d){var screen=new Bitmap(d.Width,d.Height);d.DrawToBitmap(screen,d.ClientRectangle);return screen;}
    static Point Anchor(object m){return ((List<Point>)Field(m,"P"))[0];}
    static async Task Run(Form root){
        var bounds=new Rectangle(40,40,1200,700);var d=new Editor(White(1200,700),bounds);d.Show(root);await Task.Delay(100);
        byte[] saved=null;d.Saved+=b=>saved=b;
        try{
            Drag(d,850,500,100,100);var sel=(Rectangle)Field(d,"selection");Check(sel==new Rectangle(100,100,751,401),"reverse drag selection");
            using(var img=Render(d)){Check(img.GetPixel(20,200).R<160&&img.GetPixel(600,330).R==255,"dim only outside selection");}
            var bar=(Control)Field(d,"bar");Check(bar.Top>=sel.Bottom && bar.Visible,"toolbar anchored below");
            Drag(d,100,100,110,110);Drag(d,420,260,430,270);sel=(Rectangle)Field(d,"selection");Check(sel.Left==120&&sel.Top==120,"resize and move selection");
            Tool(d,"文字");Mouse(d,0x201,250,260);Mouse(d,0x202,250,260);
            var input=(TextBox)Field(d,"words");Check(input.Visible,"inline text input");input.Text="示教 A";Key(d,Keys.Enter);
            object text=Field(d,"activeText");Check(text!=null&&!input.Visible,"commit editable text");
            Drag(d,258,267,328,307);text=Field(d,"activeText");var p=Anchor(text);Check(p==new Point(320,300),"move committed text via pointer");
            var size=(SizeF)Invoke(d,"TextSize",text);
            Drag(d,p.X+(int)size.Width,p.Y+(int)size.Height,p.X+(int)(1.6*size.Width),p.Y+(int)(1.6*size.Height));
            text=Field(d,"activeText");Check((int)Field(text,"Size")>42,"scale committed text via handle");size=(SizeF)Invoke(d,"TextSize",text);
            Drag(d,p.X+(int)(size.Width/2),p.Y-18,p.X+(int)(size.Width/2+size.Height/2)+18,p.Y+(int)(size.Height/2));
            text=Field(d,"activeText");Check(Math.Abs((float)Field(text,"Angle")-90)<3,"rotate committed text via handle");
            using(var img=(Bitmap)Invoke(d,"RenderSelection"))Check(RedCount(img)>10,"transformed text rendered into PNG surface");
            Key(d,Keys.Control|Keys.Z);var h=(IList)Field(d,"history");Check((float)Field(h[0],"Angle")==0,"undo rotation");
            Key(d,Keys.Control|Keys.Y);Check(Math.Abs((float)Field(h[0],"Angle")-90)<3,"redo rotation");
            Tool(d,"矩形");Drag(d,200,180,990,230);var ink=(Bitmap)Field(d,"ink");Check(ink.GetPixel(930,180).A==0&&ink.GetPixel(202,180).A>0,"annotation clipped at boundary");
            Tool(d,"马赛克");Drag(d,250,400,290,400);Check(h.Count==3,"mosaic stroke recorded");
            Tool(d,"橡皮擦");Drag(d,205,180,250,180);Check(ink.GetPixel(225,180).A==0,"eraser removes ink");
            Tool(d,"表情");Drag(d,570,280,570,280);Check(h.Count==5,"sticker placed");
            int masked=(int)Invoke(d,"ApplyBoxes",(object)new int[][]{new[]{10,10,100,100},new[]{300,0,-1,0}});
            Check(masked==1,"validated privacy regions");Key(d,Keys.Control|Keys.Z);
            Key(d,Keys.Enter);Check(saved!=null,"complete returns PNG");
            using(var stream=new MemoryStream(saved))using(var img=new Bitmap(stream)){Check(img.Size==sel.Size&&img.GetPixel(10,10).R==255,"export contains neither mask nor selection handles");}
        }finally{d.Dispose();}
        using(var second=new Editor(White(800,500),new Rectangle(60,60,800,500))){
            bool emitted=false;second.Saved+=b=>emitted=true;second.Show(root);Drag(second,10,10,300,200);Key(second,Keys.Escape);
            Check(!emitted&&second.IsDisposed,"Escape discards overlay");
        }
        var rand=new Random(4);using(var full=new Bitmap(200,230)){
            for(int y=0;y<230;y++)for(int x=0;x<200;x++)full.SetPixel(x,y,Color.FromArgb(rand.Next(256),rand.Next(256),rand.Next(256)));
            using(var head=full.Clone(new Rectangle(0,0,200,150),PixelFormat.Format32bppArgb))
            using(var tail=full.Clone(new Rectangle(0,80,200,150),PixelFormat.Format32bppArgb)){
                Check(Editor.ScrollShift(head,tail)==80,"scroll overlap detects exact offset");
                Check(Editor.ScrollShift(head,head)==0,"identical scroll frame ignored");
                using(var capture=new Editor(new Bitmap(head),new Rectangle(40,40,400,300))){
                    byte[] png=null;capture.Saved+=b=>png=b;capture.Show(root);
                    Drag(capture,0,0,399,299);
                    Check((Rectangle)Field(capture,"selection")==new Rectangle(0,0,200,150),"crop maps display coordinates to source pixels at 2x");
                    Invoke(capture,"BeginScroll");
                    var panel=(Form)Field(capture,"scrollBar");((Button)Field(capture,"append")).PerformClick();
                    if(!capture.NextFrameRequested)await Task.Delay(450);
                    capture.AppendFrame(tail);
                    var done=panel.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>().Single(b=>b.Text=="完成长图");
                    done.PerformClick();
                    using(var stream=new MemoryStream(png))using(var actual=new Bitmap(stream)){
                        Check(actual.Size==full.Size,"long capture returns a single PNG with exact stitched height");
                        bool equal=true;
                        for(int y=0;y<full.Height&&equal;y++)for(int x=0;x<full.Width;x++)if(full.GetPixel(x,y)!=actual.GetPixel(x,y)){equal=false;break;}
                        Check(equal,"stitched PNG matches every source pixel across seam and bottom row");
                    }
                }
            }
        }
        using(var img=White(900,170)){using(var g=Graphics.FromImage(img))using(var font=new Font("Arial",44))g.DrawString("CAPTURE 12345",font,Brushes.Black,30,30);
            string ocr=await Editor.ExtractText(img);Check(ocr.Replace(" ","").Contains("12345"),"real Windows OCR recognizes test image");}
        await CheckHost(root);
        if(Array.IndexOf(Environment.GetCommandLineArgs(),"--online")>=0){
            using(var image=White(700,110)){using(var g=Graphics.FromImage(image))using(var f=new Font("Arial",30))g.DrawString("Open the blue door",f,Brushes.Black,16,20);
                string text=await Editor.RecognizeOnline(image,"翻译成中文");Check(text.Contains("门"),"DeepSeek translated synthetic fixture");}
            using(var image=White(700,110)){using(var g=Graphics.FromImage(image))using(var f=new Font("Arial",30))g.DrawString("demo@example.com",f,Brushes.Black,16,20);
                string text=await Editor.RecognizeOnline(image,"隐私遮盖");var left=text.IndexOf('{');var right=text.LastIndexOf('}');var boxes=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Editor.Boxes>(text.Substring(left,right-left+1));
                Check(boxes.boxes!=null&&boxes.boxes.Length>0,"DeepSeek returned a synthetic email region");}
        }
    }
    static async Task CheckHost(Form root){
        var host=new Desktop();
        try{
            var unused=host.Handle;var url=new Uri(host.WorkbenchUrl);using(var http=new HttpClient(new HttpClientHandler{UseProxy=false})){
                http.BaseAddress=new Uri(url,".");
                Check((await http.GetStringAsync("bind/window/"+Uri.EscapeDataString(root.Text)))=="ok","bind first");
                Check(await http.GetStringAsync("track-start")=="ok","tracking before pause");
                await http.GetStringAsync("arm");Check((await http.GetStringAsync("poll"))=="idle","enter teaching without capture");
                var meter=(Form)Field(host,"meter");
                Console.WriteLine("meter {0} visible {1} root {2}",meter.Bounds,meter.Visible,root.Bounds);Check(meter.Visible && root.Bounds.Contains(meter.Bounds),"meter on shared window");
                var clock=(System.Diagnostics.Stopwatch)Field(host,"teachingClock");
                SendMessage(meter.Handle,0x201,new IntPtr(1),new IntPtr(0x00590024));
                SendMessage(meter.Handle,0x202,IntPtr.Zero,new IntPtr(0x00590024));
                Check(await http.GetStringAsync("poll")=="pause","floating pause command");
                Check(await http.GetStringAsync("pause")=="ok" && (bool)Field(meter,"Paused"),"meter pauses");
                long frozen=clock.ElapsedTicks;var events=(IList)Field(host,"actions");int count=events.Count;
                await http.GetStringAsync("request");await Task.Delay(500);Invoke(host,"ObserveDocument");
                Check(frozen==clock.ElapsedTicks && events.Count==count && !(bool)Field(host,"requested") && meter.Visible,"pause freezes clock, document tracking and screenshot requests");
                SendMessage(meter.Handle,0x201,new IntPtr(1),new IntPtr(0x00590024));
                SendMessage(meter.Handle,0x202,IntPtr.Zero,new IntPtr(0x00590024));
                Check(await http.GetStringAsync("poll")=="resume","floating resume command");
                Check(await http.GetStringAsync("resume")=="ok" && clock.IsRunning && !(bool)Field(meter,"Paused"),"meter resumes");
                await http.GetStringAsync("request");Check(!meter.Visible,"capture hides meter");
                Check(await http.GetStringAsync("pause")!="ok" && clock.IsRunning,"refuse pause during pending capture");
                await http.GetStringAsync("cancel-capture");Check(meter.Visible,"cancel restores meter");
                await http.GetStringAsync("request");Check((await http.GetStringAsync("poll"))=="capture","capture on request only");
                Check((await http.GetStringAsync("bind/window/"+Uri.EscapeDataString(root.Text)))=="cancel","reject shared target changes during recording");
                using(var source=White(root.ClientSize.Width,root.ClientSize.Height))using(var buffer=new MemoryStream()){source.Save(buffer,ImageFormat.Png);
                    using(var reply=await http.PostAsync("frame-window",new ByteArrayContent(buffer.ToArray())))reply.EnsureSuccessStatusCode();}
                var d=(Editor)Field(host,"editor");Check(d!=null&&d.Visible,"live capture endpoint opens editor");
                Check(d.Bounds==root.RectangleToScreen(root.ClientRectangle),"overlay matches shared client bounds");
                Drag(d,40,40,280,190);Key(d,Keys.Enter);
                Check(meter.Visible,"save restores meter");
                using(var r=await http.GetAsync("poll")){Check(r.Content.Headers.ContentType.MediaType=="image/png","annotated screenshot returned to teaching");}
                await http.GetStringAsync("ack");Check((await http.GetStringAsync("poll"))=="idle","save clears pending capture");
                await http.GetStringAsync("pause");
                await http.GetStringAsync("track-stop");await http.GetStringAsync("end");
                Check(!host.TeachingActive && !(bool)Field(host,"paused"),"end while paused resets host");
                host.Workspace=root;
                foreach(var screen in Screen.AllScreens){
                    int videoWidth=(int)Math.Round(screen.Bounds.Width*1080.0/screen.Bounds.Height);
                    if(Screen.AllScreens.Count(x=>Desktop.MatchesScreen(x.Bounds,videoWidth,1080))==1){
                        Check(await http.GetStringAsync("bind/monitor/"+videoWidth+"x1080")=="ok" && (string)Field(host,"sharedScreen")==screen.DeviceName,"bind reduced 1080p stream to correct monitor");
                    }else{
                        typeof(Desktop).GetField("sharedScreen",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(host,screen.DeviceName);
                        typeof(Desktop).GetField("sharedWindow",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(host,IntPtr.Zero);
                    }
                    using(var fixture=new Form{FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,Bounds=screen.Bounds,BackColor=Color.White,TopMost=true}){
                    fixture.Paint+=(sender,args)=>{for(int x=300;x<500;x+=2)args.Graphics.DrawLine(Pens.Black,x,300,x,550);};
                    fixture.Show();fixture.Bounds=screen.Bounds;fixture.Refresh();await Task.Delay(180);
                    await http.GetStringAsync("arm-trial");
                    var ball=(Form)Field(host,"meter");
                    Check(screen.Bounds.Contains(ball.Bounds),"ball on selected screen");
                    var watch=System.Diagnostics.Stopwatch.StartNew();
                    SendMessage(ball.Handle,0x201,new IntPtr(1),new IntPtr(0x200020));
                    SendMessage(ball.Handle,0x202,IntPtr.Zero,new IntPtr(0x200020));
                    Check(!ball.Visible && await http.GetStringAsync("poll")=="editing","ball requests native frame");
                    for(int n=0;n<100 && Field(host,"editor")==null;n++)await Task.Delay(10);
                    var overlay=(Editor)Field(host,"editor");
                    Check(overlay!=null && overlay.Bounds==screen.Bounds,"overlay exactly covers "+screen.DeviceName+" "+screen.Bounds);
                    overlay.Update();Console.WriteLine("Native capture to first paint ms "+watch.ElapsedMilliseconds);
                    var frame=(Bitmap)Field(overlay,"frame");
                    Check(frame.Size==screen.Bounds.Size,"native size");
                    for(int i=300;i<500;i++)if(frame.GetPixel(i,400).R!=(i%2)*255)throw new Exception("line pattern failed at "+i);
                    Check(true,"200 alternating one-pixel lines captured exactly");
                    watch.Restart();
                    for(int i=0;i<100;i++){Mouse(overlay,0x200,310+i*4,440+i*3);overlay.Update();}
                    Console.WriteLine("100 hover updates ms "+watch.ElapsedMilliseconds);
                    Mouse(overlay,0x201,200,200);overlay.Update();watch.Restart();
                    for(int i=0;i<100;i++){Mouse(overlay,0x200,600+i*5,600+i*6);overlay.Update();}
                    Console.WriteLine("100 drag updates ms "+watch.ElapsedMilliseconds);
                    Mouse(overlay,0x202,1099,1199);
                    using(var preview=Render(overlay)){
                        for(int i=300;i<500;i++)if(preview.GetPixel(i,400).R!=(i%2)*255)throw new Exception("preview failed at "+i);
                        Check(true,"displayed selection retains every line");
                    }
                    byte[] exported=null;overlay.Saved+=bytes=>exported=bytes;
                    Key(overlay,Keys.Enter);
                    using(var input=new MemoryStream(exported))using(var crop=new Bitmap(input)){
                        Check(crop.Size==new Size(900,1000),"native crop dimensions");
                        for(int i=100;i<300;i++)if(crop.GetPixel(i,200).R!=(i%2)*255 || crop.GetPixel(i,200).A!=255)throw new Exception("crop failed at "+i);
                        Check(true,"PNG preserves each line and opacity");
                    }
                    Check((await http.GetStringAsync("metrics")).Contains("拖框重绘"),"local recording metrics");
                    await http.GetStringAsync("ack");
                    await http.GetStringAsync("request");
                    for(int n=0;n<100 && Field(host,"editor")==null;n++)await Task.Delay(10);
                    Key((Editor)Field(host,"editor"),Keys.Escape);
                    Check(ball.Visible && await http.GetStringAsync("poll")=="idle","escape restores ball without saving");
                    await http.GetStringAsync("end");
                    }
                }
            }
        }finally{((System.Net.Sockets.TcpListener)Field(host,"server")).Stop();host.Dispose();}
    }
    [STAThread]static int Main(){
        Desktop.EnableCaptureDpi();Application.EnableVisualStyles();int code=1;
        using(var root=new Form{Text="喵师傅截图自动回归画布",StartPosition=FormStartPosition.Manual,Bounds=new Rectangle(30,30,1100,640),BackColor=Color.White}){
            root.Shown+=async(s,e)=>{try{await Run(root);Console.WriteLine("TOTAL "+passed);code=0;}catch(Exception ex){Console.WriteLine(ex);}finally{root.Close();}};
            Application.Run(root);
        }return code;
    }
}


