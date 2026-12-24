using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using SWBodyOrganizer;

partial class Editor {
    bool processing;
    void AddImageTools(ContextMenuStrip menu){
        menu.Items.Add("滚动长截图…",null,(s,e)=>BeginScroll());
        menu.Items.Add("识别选区文字…",null,async(s,e)=>await ReadText());
        menu.Items.Add("系统分享…",null,async(s,e)=>await Share());
        menu.Items.Add("翻译选区文字…",null,async(s,e)=>await Analyze("翻译成中文"));
        menu.Items.Add("识别并遮盖隐私…",null,async(s,e)=>await Analyze("隐私遮盖"));
    }
    async Task Analyze(string action){
        if(processing)return;
        if(MessageBox.Show(this,"将当前选区发送给喵师傅已配置的 DeepSeek，用于"+action+"。继续？",action,MessageBoxButtons.OKCancel)!=DialogResult.OK)return;
        processing=true;bar.Enabled=false;
        try{
            string text;using(var b=RenderSelection())text=await RecognizeOnline(b,action);if(IsDisposed)return;
                    if(action=="隐私遮盖"){int left=text.IndexOf('{'),right=text.LastIndexOf('}');if(left<0||right<left)throw new FormatException("未能读取识别区域");
                        int count=ApplyBoxes((new JavaScriptSerializer()).Deserialize<Boxes>(text.Substring(left,right-left+1)).boxes);
                        MessageBox.Show(this,count==0?"没有识别出区域，请检查选区。":"已遮盖 "+count+" 处。请检查遗漏，可用撤销或马赛克修正。");
                    }else ShowText(action,text);
        }catch(Exception ex){if(!IsDisposed)MessageBox.Show(this,action+"失败："+ex.GetBaseException().Message);}
        finally{processing=false;if(!IsDisposed)bar.Enabled=true;}
    }
    internal static async Task<string> RecognizeOnline(Bitmap image,string action){
            string url;
            using(var ms=new MemoryStream()){image.Save(ms,ImageFormat.Png);url="data:image/png;base64,"+Convert.ToBase64String(ms.ToArray());}
            var json=new JavaScriptSerializer{MaxJsonLength=int.MaxValue};
            string prompt=action=="隐私遮盖"?"识别图中的头像、姓名、电话、邮箱、证件号等隐私区域。返回严格 JSON 对象，boxes 为数组，每项为 [左,上,右,下] 四个 0 到 1000 的相对坐标。没有则返回空数组。":
                action=="翻译成中文"?"识别图中可见文字，并按原顺序提供原文及简体中文翻译。":"提取图中全部可见文字，按阅读顺序输出，保留换行。";
            var payload=new{model="deepseek-flash",messages=new[]{new{role="user",content=new object[]{new{type="text",text=prompt},new{type="image_url",image_url=new{url=url}}}}}};
            var provider=typeof(ModuleRegistry).Assembly.GetType("SWBodyOrganizer.AssistantKeys",true);
            string key=(string)provider.GetMethod("Current").Invoke(null,null);
            using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,SslProtocols=System.Security.Authentication.SslProtocols.Tls12})){
                client.DefaultRequestHeaders.Authorization=new AuthenticationHeaderValue("Bearer",key.Trim());
                using(var data=new StringContent(json.Serialize(payload),Encoding.UTF8,"application/json"))
                using(var response=await client.PostAsync("https://api.deepseek.com/v1/chat/completions",data)){
                    response.EnsureSuccessStatusCode();var reply=json.Deserialize<ModelReply>(await response.Content.ReadAsStringAsync());
                    return reply.choices[0].message.content;
                }
            }
    }
    public class Boxes{public int[][] boxes{get;set;}}
    public class ModelMessage{public string content{get;set;}}
    public class ModelChoice{public ModelMessage message{get;set;}}
    public class ModelReply{public ModelChoice[] choices{get;set;}}
    int ApplyBoxes(int[][] boxes){
        var marks=new List<Mark>();
        if(boxes!=null)foreach(var b in boxes){
            if(b==null||b.Length!=4||b[0]<0||b[1]<0||b[2]>1000||b[3]>1000||b[2]<=b[0]||b[3]<=b[1])continue;
            var m=new Mark{Tool="遮盖",Width=1,Color=Color.Black};
            m.P.Add(new Point(selection.X+b[0]*selection.Width/1000,selection.Y+b[1]*selection.Height/1000));
            m.P.Add(new Point(selection.X+b[2]*selection.Width/1000,selection.Y+b[3]*selection.Height/1000));marks.Add(m);
        }
        if(marks.Count>0){Snapshot();history.AddRange(marks);Rebuild();Invalidate();}return marks.Count;
    }
    Form scrollBar;Label scrollStatus;Button append;Bitmap previous,joined;
    System.Windows.Forms.Timer scrollTimer;bool finishingScroll;
    [System.Runtime.InteropServices.DllImport("user32")]static extern bool SetWindowDisplayAffinity(IntPtr h,uint affinity);
    public bool NextFrameRequested{get;private set;}
    void BeginScroll(){
        CommitText();if(scrollBar!=null)return;
        joined=RenderSelection();previous=frame.Clone(selection,PixelFormat.Format32bppArgb);
        scrollBar=new Form{TopMost=true,ShowInTaskbar=false,Text="滚动长截图",FormBorderStyle=FormBorderStyle.FixedToolWindow,StartPosition=FormStartPosition.Manual,ClientSize=new Size(420,70)};
        scrollStatus=new Label{Text="在原窗口向下滚动，保留一部分重叠，自动拼接。",Dock=DockStyle.Top,Height=24};
        var row=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=40};
        append=new Button{Text="追加当前画面",AutoSize=true};var done=new Button{Text="完成长图"};var back=new Button{Text="返回编辑"};
        row.Controls.AddRange(new Control[]{append,done,back});scrollBar.Controls.Add(row);scrollBar.Controls.Add(scrollStatus);
        scrollBar.Location=Screen.FromControl(this).WorkingArea.Location;
                var screen=Screen.FromControl(this).WorkingArea;
        var area=RectangleToScreen(new Rectangle(selection.Left*ClientSize.Width/frame.Width,selection.Top*ClientSize.Height/frame.Height,selection.Width*ClientSize.Width/frame.Width,selection.Height*ClientSize.Height/frame.Height));
        int barY=area.Bottom+scrollBar.Height<=screen.Bottom?area.Bottom:Math.Max(screen.Top,area.Top-scrollBar.Height);
        scrollBar.Location=new Point(Math.Max(screen.Left,Math.Min(area.Right-scrollBar.Width,screen.Right-scrollBar.Width)),barY);
        scrollTimer=new System.Windows.Forms.Timer{Interval=600};
        scrollTimer.Tick+=(s,e)=>{if(scrollBar!=null&&!NextFrameRequested)NextFrameRequested=true;};
        append.Click+=(s,e)=>NextFrameRequested=true;
        done.Click+=(s,e)=>{using(var ms=new MemoryStream()){joined.Save(ms,ImageFormat.Png);if(Saved!=null)Saved(ms.ToArray());}finishingScroll=true;Close();};
        back.Click+=(s,e)=>scrollBar.Close();
        scrollBar.FormClosed+=(s,e)=>{NextFrameRequested=false;scrollTimer.Dispose();scrollBar=null;previous.Dispose();joined.Dispose();if(!finishingScroll&&!Disposing&&!IsDisposed)Show();};
        FormClosed+=(s,e)=>{finishingScroll=true;if(scrollBar!=null)scrollBar.Close();};
        Hide();scrollBar.Show();if(SetWindowDisplayAffinity(scrollBar.Handle,0x11)||!scrollBar.Bounds.IntersectsWith(area))scrollTimer.Start();else{scrollStatus.Text="滚动后点击追加；取帧时自动隐藏此工具栏。";append.Click+=async(s,e)=>{NextFrameRequested=false;scrollBar.Hide();await Task.Delay(350);if(scrollBar!=null)NextFrameRequested=true;};}
    }
    public void AppendFrame(Bitmap whole){
        if(!NextFrameRequested||scrollBar==null)return;NextFrameRequested=false;
        try{
            if(whole.Size!=frame.Size){scrollStatus.Text="共享画面尺寸已改变，请恢复后重试。";return;}
            using(var next=whole.Clone(selection,PixelFormat.Format32bppArgb)){
                int shift=ScrollShift(previous,next);
                if(shift<=0){scrollStatus.Text=shift==0?"画面没有变化。":"未找到可靠重叠，请少滚动一些再试。";return;}
                if((long)joined.Width*(joined.Height+shift)>40000000L){scrollStatus.Text="长图达到像素上限，请完成保存。";return;}
                var result=new Bitmap(joined.Width,joined.Height+shift);using(var g=Graphics.FromImage(result)){
                    g.DrawImageUnscaled(joined,0,0);g.DrawImage(next,new Rectangle(0,joined.Height,next.Width,shift),new Rectangle(0,next.Height-shift,next.Width,shift),GraphicsUnit.Pixel);}
                joined.Dispose();joined=result;previous.Dispose();previous=new Bitmap(next);scrollStatus.Text="已拼接，当前高度 "+joined.Height+" 像素";
            }
        }finally{if(scrollBar!=null&&!scrollBar.Visible)scrollBar.Show();}
    }
    internal static int ScrollShift(Bitmap oldFrame,Bitmap next){
        int height=next.Height,width=next.Width,max=Math.Min(height-12,height*4/5);
        int best=-1;double score=double.MaxValue,second=double.MaxValue;
        for(int shift=0;shift<=max;shift++){
            long sum=0;int n=0;
            for(int row=1;row<=10;row++){int y=(height-shift-1)*row/12;
                for(int col=1;col<=12;col++){int x=(width-1)*col/13;Color a=oldFrame.GetPixel(x,y+shift),b=next.GetPixel(x,y);
                    sum+=Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B);n++;}}
            double cur=(double)sum/(3*n);if(shift==0&&cur<.5)return 0;
            if(cur<score){second=score;score=cur;best=shift;}else if(cur<second)second=cur;
        }
        return score<=4&&second-score>.5?best:-1;
    }
}
