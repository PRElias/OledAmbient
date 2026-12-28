'use strict';
const $ = id => document.getElementById(id);
const scene=$('scene'), video=$('background');
let config, clockTimer, shiftTimer, blackTimer, black=false;
let liveTimer;
function stopLive() {
  clearTimeout(liveTimer);
  $('live-image').removeAttribute('src');
  $('live-image').hidden=true;
}
function startLive() {
  if(black || document.hidden || config?.liveStatus!=='ready') return;
  $('live-status').textContent='Conectando à câmera…';
  $('live-status').hidden=false;
  $('live-image').src='/api/live?t='+Date.now();
}
$('live-image').addEventListener('load',()=>{
  $('live-image').hidden=false; $('live-status').hidden=true;
});
$('live-image').addEventListener('error',()=>{
  stopLive();
  if(black || document.hidden) return;
  $('live-status').textContent='Câmera indisponível · reconectando…';
  $('live-status').hidden=false;
  liveTimer=setTimeout(startLive,10000);
});
addEventListener('visibilitychange',()=>{if(document.hidden) stopLive(); else startLive();});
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
  clearInterval(clockTimer); clearInterval(shiftTimer);
  stopLive();
  try { window.AmbientNews?.stop(); } catch(e) { console.warn(e); }

}
function post(message) { window.chrome?.webview?.postMessage(message); }
addEventListener('keydown', e=>post(e.key==='Escape'?'escape':'activity'));
addEventListener('pointerdown',()=>post('activity'));
addEventListener('pagehide',()=>{stopLive();clearTimeout(blackTimer);try{window.AmbientNews?.stop();}catch(e){console.warn(e);}});
async function init() {
  try {
    const response=await fetch('/api/config',{cache:'no-store'});
    if(!response.ok) throw new Error('Configuração HTTP '+response.status);
    config=await response.json();
    $('clock-widget').hidden=!config.showClock;
    $('live-widget').hidden=!config.liveStatus || config.liveStatus==='disabled';
    if(config.liveStatus==='ready') startLive();
    else if(config.liveStatus==='missing-player') $('live-status').textContent='Instale o VLC para exibir a câmera';
    else if(config.liveStatus==='invalid') $('live-status').textContent='Configuração da câmera inválida';
    const notices=[];
    if(config.demo) notices.push('MODO DEMONSTRAÇÃO · NOTÍCIAS DESATIVADAS');
    if(config.videoStatus==='fallback') notices.push('VÍDEO CONFIGURADO NÃO ENCONTRADO · USANDO PASTA LOCAL');
    if(config.videoStatus==='unavailable') notices.push('VÍDEO INDISPONÍVEL');
    $('notice').textContent=notices.join(' / ');
    video.style.opacity=config.videoOpacity;
    if(config.videoStatus!=='unavailable' && config.videoOpacity>0) {
      video.src=config.videoUrl||'/api/video';
      video.addEventListener('error',()=>{
        video.hidden=true; $('notice').textContent=[...notices,'FALHA NA REPRODUÇÃO DO VÍDEO'].join(' / ');
      });
      video.play().catch(()=>{video.hidden=true; $('notice').textContent=[...notices,'VÍDEO NÃO REPRODUZIDO'].join(' / ');});
    }
    updateClock(); clockTimer=setInterval(updateClock,1000);
    const shiftSeconds=Math.max(2,Number(config.shiftSeconds)||8);
    $('widgets').style.transitionDuration=shiftSeconds+'s';
    shift(); shiftTimer=setInterval(shift,shiftSeconds*1000);
    $('boot').hidden=true; scene.style.opacity=config.brightness;
    if(config.blackoutMinutes>0) blackTimer=setTimeout(blackout,config.blackoutMinutes*60000);
    try { if(config.showNews) window.AmbientNews?.start(config); } catch(e) { console.warn(e); }
  } catch (e) { $('boot').textContent='OledAmbient: configuração indisponível. Reabra o aplicativo.'; console.error(e); }
}
init();
