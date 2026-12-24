using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;
class RecordingSmoke {
 [STAThread] static int Main(){
  Desktop.EnableCaptureDpi();Application.EnableVisualStyles();
  int result=1;
  using(var host=new Desktop())using(var form=new Form{Text="喵师傅 · 离线启动自检",Width=900,Height=550})using(var web=new WebView2{Dock=DockStyle.Fill}){
   var h=host.Handle;
   form.Controls.Add(web);
   form.Shown+=async(s,e)=>{
    try{
     var env=await CoreWebView2Environment.CreateAsync(null,Path.Combine(Path.GetTempPath(),"MiaoOfflineSmoke169"));
     await web.EnsureCoreWebView2Async(env);
     var core=web.CoreWebView2;
     var ready=new TaskCompletionSource<bool>();
     core.NavigationCompleted+=(o,a)=>ready.TrySetResult(a.IsSuccess);
     core.Navigate(host.WorkbenchUrl);
     if(!await ready.Task)throw new Exception("navigation");
     await web.ExecuteScriptAsync(@"window.doneTest='';(async()=>{
      try{
       const c=document.createElement('canvas');c.width=608;c.height=1080;
       let i=0;const g=c.getContext('2d');const tick=setInterval(()=>{g.fillStyle=i++%2?'#1188aa':'#fff';g.fillRect(0,0,608,1080)},45);
       const src=c.captureStream(20),track=src.getVideoTracks()[0];
       track.getSettings=()=>({displaySurface:'monitor',width:0,height:0});
       navigator.mediaDevices.getDisplayMedia=async()=>src;
       el('silent').checked=el('localTrial').checked=true;
       window.fetch=(f=>async (url,...args)=>{if(String(url).startsWith('http')||String(url).startsWith('teaching-file/'))throw Error('offline');return f(url,...args)})(fetch);
       const style=getComputedStyle(el('end'));const idle=style.backgroundColor;if(!el('end').disabled)throw Error('initial button');
       await el('start').onclick();
       if(el('end').disabled||style.backgroundColor!=='rgb(63, 63, 63)'||style.color!=='rgb(255, 255, 255)'||style.fontWeight!=='700')throw Error('active button style');
       if(rec?.state!=='recording')throw Error(el('notice').textContent);
       await pause(1350);
       const state=el('status').textContent;
       finish();clearInterval(tick);if(!el('end').disabled||style.backgroundColor!==idle)throw Error('disabled style');
       for(let n=0;n<60 && !el('aiState').textContent;n++)await pause(50);
       if(!el('aiState').textContent.includes('未上传'))throw Error('local finish failed');
       window.doneTest=state+' '+recordInfo.width+'x'+recordInfo.height+' bytes='+blob.size;
      }catch(e){window.doneTest='FAIL '+e.message+' '+el('notice').textContent}
     })()");
     for(int i=0;i<110;i++){
      await Task.Delay(120);string msg=await web.ExecuteScriptAsync("window.doneTest");
      if(msg!="\"\""){Console.WriteLine(msg);if(msg.Contains("示教中 608x1080 bytes=")&&!msg.Contains("bytes=0"))result=0;break;}
     }
    }catch(Exception err){Console.WriteLine(err);}finally{host.CancelTracking();form.Close();}
   };
   Application.Run(form);
  }
  return result;
 }
}
