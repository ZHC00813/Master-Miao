const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
global.FileReader=class {
 async readAsArrayBuffer(blob){this.result=await blob.arrayBuffer();this.onload({target:this})}
};
const JSZip=require('../app/jszip.min.js');
const source=fs.readFileSync(path.join(__dirname,'../app/开始示教.html'),'utf8').split('<script>').pop().split('</script>')[0];
new vm.Script(source);
const controls=new Map();
function el(id){
 if(!controls.has(id))controls.set(id,{value:id==='quality'?'1080':'',style:{},append(){},addEventListener(){},getContext(){return {}},querySelectorAll(){return []},remove(){}});
 return controls.get(id);
}
const document={getElementById:el,createElement:()=>el('temp'),body:{append(){}}};
const ctx=vm.createContext({setTimeout,clearTimeout,document,location:{hostname:'test'},localStorage:{getItem(){return null}},JSZip,window:{},DOMParser:class{parseFromString(){return {body:{childNodes:[]}}}},File,Blob,console});
vm.runInContext(source,ctx);
async function main(){
 const calls=[];
 const testTrack={stop(){calls.push('released')}};
 ctx.navigator={mediaDevices:{getUserMedia:async()=>{calls.push('mic');return {getTracks:()=>[testTrack],getAudioTracks:()=>[testTrack]}},getDisplayMedia:async()=>{calls.push('share');throw Error('cancel')}}};
 await el('micCheck').onclick();
 assert.deepEqual(calls.splice(0),['mic','released']);
 await el('start').onclick();
 assert.deepEqual(calls.splice(0),['mic','share','released']);
 ctx.navigator.userActivation={isActive:false};
 await el('start').onclick();
 assert.deepEqual(calls.splice(0),['mic','released']);
 ctx.navigator.mediaDevices.getUserMedia=async()=>{throw Error('denied')};
 await el('start').onclick();
 assert.deepEqual(calls,[]);
 assert.equal(el('start').disabled,false);
 assert.match(el('notice').textContent,/不录入声音/);
 console.log('PASS preflight release, microphone before sharing, picker cancellation, expired activation and denial');
 for(const q of ['720','1080','native']){
  const constraints=[];
  const track={getSettings:()=>({displaySurface:'monitor'}),applyConstraints:async c=>constraints.push(c),stop(){}};
  const micTrack={stop(){}};
  const shared={getVideoTracks:()=>[track],getTracks:()=>[track]};
  const mic={getAudioTracks:()=>[micTrack],getTracks:()=>[micTrack]};
  Object.assign(ctx,{navigator:{mediaDevices:{getDisplayMedia:async c=>{constraints.push(c.video);return shared},getUserMedia:async()=>mic}},
   AudioContext:class{createAnalyser(){return {fftSize:512}}createMediaStreamSource(){return {connect(){}}}async resume(){}},
   MediaStream:class{constructor(tracks){this.tracks=tracks}},MediaRecorder:class{static isTypeSupported(){return true}constructor(stream,opts){this.stream=stream;this.mimeType=opts?.mimeType||'audio/webm'}start(){this.state='recording';this.ondataavailable({data:new Blob(['data'])})}pause(){this.state='paused'}resume(){this.state='recording'}},
   performance:{now:()=>100},setInterval:()=>1});
  Object.assign(el('preview'),{play:async()=>{},videoWidth:1280,videoHeight:720,readyState:1});el('quality').value=q;
  await el('start').onclick();
  assert.equal(vm.runInContext('rec.state',ctx),'recording');
  assert.equal(vm.runInContext('rec.stream.tracks.length',ctx),2);
  assert.equal(constraints[0].cursor,'always');
  if(q==='native')assert.equal(constraints.length,1);else assert.equal(constraints[1].height.max,Number(q));
 }
 console.log('PASS all three quality settings and video + microphone track selection');
 const archive=await vm.runInContext(`(async()=>{
 blob=new Blob(['video'],{type:'video/webm'});speechBlob=new Blob(['voice'],{type:'audio/webm'});
 items=[{t:4,img:'data:image/png;base64,eA==',words:'标注'},{t:1,text:'开始'}];finished=6;
 frames=[{t:0,img:'data:image/jpeg;base64,eQ=='}];trace=[{ms:200,kind:'left-down',x:5,y:8}];
 attachments=[{ms:300,file:new File(['文件内容'],'图纸.txt')},{ms:700,file:new File(['另一份'],'图纸.txt')}];
 recordInfo={quality:'720',width:1280,height:720};
 return buildPackage()
 })()`,ctx);
 const zip=await JSZip.loadAsync(await archive.arrayBuffer());
 const timeline=JSON.parse(await zip.file('时间线.json').async('string'));
 assert.equal(timeline.events[0].ms,200);
 assert.equal(timeline.recordInfo.height,720);
 assert.equal(await zip.file(timeline.video).async('string'),'video');
 assert.equal(await zip.file(timeline.audio).async('string'),'voice');
 assert.equal(await zip.file(timeline.annotations[1].image).async('string'),'x');
 assert.equal(await zip.file(timeline.keyframes[0].path).async('string'),'y');
 assert.deepEqual(await Promise.all(timeline.files.map(f=>zip.file(f.path).async('string'))),['文件内容','另一份']);
 assert.ok(zip.file('示教交接.html'));
 assert.equal(await vm.runInContext("fileEvidence(attachments[0].file)",ctx),'文件内容');
 let micRequests=0;
 ctx.navigator.mediaDevices.getUserMedia=async()=>{micRequests++;throw Error('unexpected microphone request')};
 el('silent').checked=true;
 await el('start').onclick();
 assert.equal(micRequests,0);
 assert.equal(vm.runInContext('rec.stream.tracks.length',ctx),1);
 assert.equal(vm.runInContext('speechRec',ctx),null);
 assert.equal(vm.runInContext('recordInfo.withAudio',ctx),false);
 assert.ok(!vm.runInContext('rec.mimeType',ctx).includes('opus'));
 let clock=2100;
 ctx.performance.now=()=>clock;
 vm.runInContext('items=[];attachments=[]',ctx);
 await el('pauseTeaching').onclick();
 clock+=30000;
 assert.equal(vm.runInContext('elapsedMs()',ctx),2000);
 await el('pauseTeaching').onclick();
 clock+=1500;
 el('memo').value='continued';
 el('add').onclick();
 el('attachments').onchange({target:{files:[new File(['demo'],'resume.txt')]}});
 await el('pauseTeaching').onclick();
 clock+=90000;
 const requests=[];
 Object.assign(ctx,{clearInterval(){},URL:{createObjectURL(){return 'blob:demo'}},fetch:async url=>{
  requests.push(url);return {ok:true,json:async()=>({choices:[{message:{content:'无声示教总结'}}]})};
 }});
 el('save').click=()=>{};
 await vm.runInContext("rec.stop=()=>{rec.state='inactive';return rec.onstop()}; finish();",ctx);
 for(let i=0;i<100&&!vm.runInContext('packageBlob',ctx);i++)await new Promise(r=>setTimeout(r,10));
 assert.deepEqual(requests,['https://api.deepseek.com/v1/chat/completions']);
 const silentZip=await JSZip.loadAsync(await vm.runInContext('packageBlob.arrayBuffer()',ctx));
 const silentTimeline=JSON.parse(await silentZip.file('时间线.json').async('string'));
 assert.equal(silentTimeline.durationSeconds,3);
 assert.equal(silentTimeline.annotations[0].ms,3000);
 assert.equal(silentTimeline.files[0].ms,3500);
 console.log('PASS export excludes 120 seconds paused from time, memo and attachment');
 assert.equal(silentTimeline.audio,null);
 assert.ok(silentZip.file(silentTimeline.video));
 assert.ok(!Object.keys(silentZip.files).some(name=>name.startsWith('讲解音频')));
 assert.match(await silentZip.file('示教交接.md').async('string'),/本次未录音/);
 console.log('PASS silent start, stop and export without microphone access, audio codec, audio file or ASR');
 console.log('PASS ZIP round trip: independent audio/video, timed events, annotated image, keyframe, same-name files, offline handoff and text evidence');
}
main().catch(e=>{console.error(e);process.exitCode=1});

