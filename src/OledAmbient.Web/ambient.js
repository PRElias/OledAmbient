'use strict';
const $ = id => document.getElementById(id);
const scene=$('scene'), video=$('background'), canvas=$('visualizer'), ctx=canvas.getContext('2d');
const bands = new Float32Array(64), target = new Float32Array(64);
let config, hub, animation, clockTimer, shiftTimer, staleTimer, blackTimer, lastDraw=0, lastFrame=0, lastHardware=0, black=false;
const status = {live:'AO VIVO',silent:'SILÊNCIO',demo:'SIMULAÇÃO',starting:'INICIANDO',unavailable:'INDISPONÍVEL',stopped:'INTERROMPIDO','unsupported-format':'FORMATO NÃO SUPORTADO',disabled:'DESATIVADO'};
function metric(id,num) {
  const exists=Number.isFinite(num);
  $(id+'-load').textContent=exists?Math.round(num)+'%':'—';
  $(id+'-bar').style.width=exists?Math.max(0,Math.min(100,num))+'%':'0%';
}
function temperature(id,n) { $(id+'-temp').textContent=Number.isFinite(n)?Math.round(n)+' °C':'—'; }
function updateHardware(h={}) {
  metric('cpu',h.cpuLoad); metric('gpu',h.gpuLoad); metric('ram',h.ramLoad);
  temperature('cpu',h.cpuTemp); temperature('gpu',h.gpuTemp);
  $('cpu-name').textContent=h.cpuName||''; $('gpu-name').textContent=h.gpuName||'';
  $('hardware-status').textContent=status[h.status]||'SEM DADOS';
}
function disconnected() {
  updateHardware();
  $('audio-status').textContent='SEM CONEXÃO';
  target.fill(0);
}
function receive(frame) {
  if (black || !frame) return;
  lastFrame=performance.now();
  if (lastFrame-lastHardware>500 || lastHardware===0) {updateHardware(frame.hardware);lastHardware=lastFrame;}
  if (frame.audio) {
    $('audio-status').textContent=status[frame.audio.status]||'SEM DADOS';
    for(let i=0;i<64;i++) target[i]=Math.max(0,Math.min(1,Number(frame.audio.bands?.[i])||0));
  }
}
function draw(t) {
  if (black || !config.showAudio) return;
  animation=requestAnimationFrame(draw);
  if (t-lastDraw<1000/config.fps-1) return;
  const dt=lastDraw?Math.min(t-lastDraw,100):33; lastDraw=t;
  const rect=canvas.getBoundingClientRect(), dpr=Math.min(devicePixelRatio||1,1.5);
  const w=Math.max(1,Math.round(rect.width*dpr)), h=Math.max(1,Math.round(rect.height*dpr));
  if(canvas.width!==w||canvas.height!==h){canvas.width=w;canvas.height=h;}
  ctx.clearRect(0,0,w,h);
  const step=w/64, barWidth=Math.max(1,step*.52);
  for(let i=0;i<64;i++) {
    const alpha=1-Math.exp(-dt/(target[i]>bands[i]?65:210));
    bands[i]+=(target[i]-bands[i])*alpha;
    const v=bands[i]; if(v<.008) continue;
    const height=v*h*.92;
    ctx.fillStyle='rgba(112,175,178,'+(0.22+v*.55)+')';
    ctx.fillRect(i*step+(step-barWidth)/2,h-height,barWidth,height);
  }
}
function updateClock() {
  const now=new Date();
  $('clock').textContent=now.toLocaleTimeString('pt-BR',{hour:'2-digit',minute:'2-digit'});
  $('date').textContent=now.toLocaleDateString('pt-BR',{weekday:'long',day:'numeric',month:'long'});
}
let phase=0;
function shift() {
  if(black) return;
  const edge=Math.min(innerWidth,innerHeight)*.035, r=Math.min(config.shiftPixels,edge);
  phase+=2.399963;
  $('widgets').style.transform='translate('+Math.round(Math.cos(phase)*r)+'px,'+Math.round(Math.sin(phase)*r)+'px)';
}
function blackout() {
  black=true;
  scene.style.transition='none'; scene.style.opacity='0'; scene.hidden=true; video.pause();
  cancelAnimationFrame(animation); clearInterval(clockTimer); clearInterval(shiftTimer); clearInterval(staleTimer);
  try { window.AmbientNews?.stop(); } catch(e) { console.warn(e); }
  hub?.stop();
}
function post(message) { window.chrome?.webview?.postMessage(message); }
addEventListener('keydown', e=>post(e.key==='Escape'?'escape':'activity'));
addEventListener('pointerdown',()=>post('activity'));
addEventListener('pagehide',()=>{hub?.stop();clearTimeout(blackTimer);try{window.AmbientNews?.stop();}catch(e){console.warn(e);}});
async function init() {
  try {
    const response=await fetch('/api/config',{cache:'no-store'});
    if(!response.ok) throw new Error('Configuração HTTP '+response.status);
    config=await response.json();
    $('clock-widget').hidden=!config.showClock;
    $('hardware').hidden=!config.showHardware;
    $('audio').hidden=!config.showAudio;
    const notices=[];
    if(config.demo) notices.push('MODO DEMONSTRAÇÃO · DADOS SIMULADOS');
    if(config.videoStatus==='fallback') notices.push('VÍDEO CONFIGURADO NÃO ENCONTRADO · USANDO EXEMPLO');
    if(config.videoStatus==='unavailable') notices.push('VÍDEO INDISPONÍVEL');
    $('notice').textContent=notices.join(' / ');
    video.style.opacity=config.videoOpacity;
    if(config.videoStatus!=='unavailable' && config.videoOpacity>0) {
      video.src='/api/video';
      video.addEventListener('error',()=>{
        video.hidden=true; $('notice').textContent=[...notices,'FALHA NA REPRODUÇÃO DO VÍDEO'].join(' / ');
      });
      video.play().catch(()=>{video.hidden=true; $('notice').textContent=[...notices,'VÍDEO NÃO REPRODUZIDO'].join(' / ');});
    }
    updateClock(); clockTimer=setInterval(updateClock,1000);
    shift(); shiftTimer=setInterval(shift,config.shiftSeconds*1000);
    hub=new AmbientSignalR(receive, connected=>{if(!connected&&!black) disconnected();});
    hub.start();
    staleTimer=setInterval(()=>{if(lastFrame && performance.now()-lastFrame>3000) disconnected();},1000);
    if(config.showAudio) animation=requestAnimationFrame(draw);
    $('boot').hidden=true; scene.style.opacity=config.brightness;
    if(config.blackoutMinutes>0) blackTimer=setTimeout(blackout,config.blackoutMinutes*60000);
    try { if(config.showNews) window.AmbientNews?.start(config); } catch(e) { console.warn(e); }
  } catch (e) { $('boot').textContent='OledAmbient: configuração indisponível. Reabra o aplicativo.'; console.error(e); }
}
init();
