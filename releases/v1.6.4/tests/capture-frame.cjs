'use strict';
const fs=require('node:fs'),vm=require('node:vm'),assert=require('node:assert/strict');
const source=fs.readFileSync(require('node:path').join(__dirname,'../src/开始示教.html'),'utf8');
const segment=source.slice(source.indexOf('async function freezeSharedFrame'),source.indexOf('const filename='));
async function scenario(cancel,driverSupportsCursor,failFirst=false){
 const events=[],saved=[],frames=[];let pixel='fixture',sequence=['capture','capture','idle'],clones=0,stops=0,ack=0;
 const track={label:'fixture',getSettings:()=>({displaySurface:'window'}),clone(){
  clones++;return {async applyConstraints(c){assert.equal(c.cursor,'never');},stop(){stops++}};
 }};
 const rec={state:'recording'},preview={videoWidth:900,videoHeight:600},response=text=>({headers:{get:()=>''},text:async()=>text});
 const ctx={el:id=>id==='preview'?preview:{},rec,display:{getVideoTracks:()=>[track]},levels:new Float32Array(4),analyser:{getFloatTimeDomainData(){}},
  location:{pathname:'/workbench-v2'},navigator:{mediaDevices:{getSupportedConstraints:()=>({cursor:driverSupportsCursor})}},MediaStream:class{},
  elapsed:()=>1,pause:async()=>{},setTimeout,clearTimeout,endRequested:false,entry:v=>saved.push(v),note(){},
  document:{createElement(tag){if(tag==='video')return {videoWidth:900,videoHeight:600,readyState:4,play:async()=>{},pause(){}};
   let frozen;return {getContext:()=>({drawImage(){events.push('freeze');frozen=pixel;}}),toBlob(cb){cb(failFirst&&clones===1?null:frozen);}};}},
  async fetch(path,options){
   if(path.startsWith('poll?')){if(ack){ack--;return {headers:{get:()=>'image/png'},blob:async()=>Buffer.from('fixture')};}
    if(!sequence.length){rec.state='inactive';return response('idle');}pixel='fixture';return response(sequence.shift());}
   if(path.startsWith('bind/')){events.push('bind');pixel='CROSS';return response(cancel?'cancel':'ok');}
   if(path==='frame-window'){frames.push(options.body);ack++;}
   return response('ok');
  },FileReader:class{readAsDataURL(b){this.result=b.toString('base64');this.onload();}}};
 vm.createContext(ctx);vm.runInContext(segment,ctx);await vm.runInContext('armDesktop()',ctx);
 assert.equal(clones,2);assert.equal(stops,2);assert.equal(events[0],'freeze');assert.equal(events[failFirst?2:1],'bind');
 const count=cancel?0:failFirst?1:2;assert.equal(saved.length,count);assert.deepEqual(frames,Array(count).fill('fixture'));
}
(async()=>{await scenario(false,true);await scenario(false,false);await scenario(true,true);await scenario(false,true,true);console.log('PASS 4 capture scenarios: clean frame order, cursor fallback, cancellation, retry after encoding failure');})().catch(e=>{console.error(e);process.exitCode=1});
