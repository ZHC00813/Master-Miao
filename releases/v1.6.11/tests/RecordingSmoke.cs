using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Web.WebView2.Core;
class RecordingSmoke {
 [STAThread] static int Main(string[] args){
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
     await web.ExecuteScriptAsync("window.testAudio="+(Array.IndexOf(args,"--audio")>=0?"true":"false"));
     await web.ExecuteScriptAsync(@"window.doneTest='';(async()=>{
      try{
       const c=document.createElement('canvas');c.width=608;c.height=1080;
       let i=0,privateFrame=false,second=false;const g=c.getContext('2d');const tick=setInterval(()=>{g.fillStyle=privateFrame?'#ff0000':second?(i++%2?'#00aa00':'#00ff00'):i++%2?'#1188aa':'#fff';g.fillRect(0,0,608,1080);track.requestFrame()},45);
       const src=c.captureStream(20),track=src.getVideoTracks()[0];
       track.getSettings=()=>({displaySurface:'monitor',width:0,height:0});
       navigator.mediaDevices.getDisplayMedia=async()=>src;
       el('silent').checked=!testAudio;el('localTrial').checked=true;
       let sound,signal;
       if(testAudio){
        sound=new AudioContext();
        const dest=sound.createMediaStreamDestination();signal=sound.createConstantSource();
        signal.offset.value=0;signal.connect(dest);signal.start();await sound.resume();
        navigator.mediaDevices.getUserMedia=async()=>dest.stream;
       }
       window.fetch=(f=>async (url,...args)=>{if(String(url).startsWith('http')||String(url).startsWith('teaching-file/'))throw Error('offline');return f(url,...args)})(fetch);
       const style=getComputedStyle(el('end'));const idle=style.backgroundColor;if(!el('end').disabled)throw Error('initial button');
       await el('start').onclick();
       if(el('end').disabled||style.backgroundColor!=='rgb(63, 63, 63)'||style.color!=='rgb(255, 255, 255)'||style.fontWeight!=='700')throw Error('active button style');
       if(rec?.state!=='recording')throw Error(el('notice').textContent);
       await pause(750);

       if(pauseButton.disabled)throw Error('pause disabled');
       await pauseButton.onclick();
       const frozen=elapsedMs(),count=frames.length;
       if(rec.state!=='paused'||pauseButton.textContent!=='继续示教'||!el('snap').disabled||el('end').disabled)throw Error('pause state');
       if(testAudio&&speechRec?.state!=='paused')throw Error('audio not paused');
       await pause(150);privateFrame=true;if(signal)signal.offset.value=0.8;
       await pause(850);privateFrame=false;if(signal)signal.offset.value=0;
       await pause(200);sampleFrame();
       if(elapsedMs()!==frozen||frames.length!==count)throw Error('pause leaked frames/time');
       second=true;await pauseButton.onclick();await pause(750);
       if(rec.state!=='recording'||el('snap').disabled||pauseButton.textContent!=='暂停示教')throw Error('resume');
       if(testAudio&&speechRec.state!=='recording')throw Error('audio not resumed');
       if(elapsedMs()-frozen>1150)throw Error('timeline drift');
       el('memo').value='继续后';el('add').click();if(items[0].t!==elapsed())throw Error('memo time');
       const state=el('status').textContent;
       await pauseButton.onclick();
       if(rec.state!=='paused')throw Error('second pause');
       await pause(250);
       const expected=elapsed(), seconds=elapsedMs()/1000;
       el('end').click();
       for(let n=0;n<40 && rec.state!=='inactive';n++)await pause(50);
       if(finished!==expected||!pauseButton.disabled)throw Error('end while paused');
       clearInterval(tick);if(!el('end').disabled||style.backgroundColor!==idle)throw Error('disabled style');
       for(let n=0;n<60 && !el('aiState').textContent;n++)await pause(50);
       if(!el('aiState').textContent.includes('未上传'))throw Error('local finish failed');
       if(testAudio){
        if(!speechBlob?.size)throw Error('missing audio');
        const a=await sound.decodeAudioData(await speechBlob.arrayBuffer());
        const peak=a.getChannelData(0).reduce((m,x)=>Math.max(m,Math.abs(x)),0);
        if(peak>0.05||Math.abs(a.duration-seconds)>0.35)throw Error('audio peak='+peak+' seconds='+a.duration);
        await sound.close();
       }
       const player=document.createElement('video');player.style.cssText='position:fixed;top:0;left:0;width:160px;height:220px;display:block;z-index:99';document.body.append(player);player.muted=true;player.src=URL.createObjectURL(blob);
       const probe=document.createElement('canvas').getContext('2d',{willReadFrequently:true});
       let red=false,seen=0,green=0;
       function check(){
        probe.drawImage(player,0,0,1,1);
        const p=probe.getImageData(0,0,1,1).data;seen++;
        if(p[1]>120&&p[0]<50&&p[2]<60)green++;
        if(p[0]>190&&p[1]<60)red=true;
        if(!player.ended)player.requestVideoFrameCallback(check);
       }
       player.requestVideoFrameCallback(check);await player.play();
       for(let n=0;n<100&&!player.ended;n++)await pause(50);
       if(!player.ended||seen<4||green<2||red||seen-green<2||Math.abs(player.currentTime-seconds)>0.35)throw Error('playback red='+red+' green='+green+' frames='+seen+' time='+player.currentTime+' expected='+seconds);
       window.doneTest=state+' '+recordInfo.width+'x'+recordInfo.height+' bytes='+blob.size+' expected='+seconds+' green='+green+' seen='+seen+' playback='+player.currentTime+' audio='+testAudio+' pause/resume + end paused PASS, duration='+finished;
      }catch(e){window.doneTest='FAIL '+e.message+' '+el('notice').textContent}
     })()");
     for(int i=0;i<175;i++){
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
