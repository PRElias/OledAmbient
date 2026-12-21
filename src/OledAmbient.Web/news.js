'use strict';
// Optional feature: no dependency from the clock/video on this module's success.
(()=>{
  let items=[],position=0,current='',timer,poll,retry,emptyAttempts=0,stopped=true,loading=false,request;
  const element=id=>document.getElementById(id);
  const warn=error=>console.warn('Notícias temporariamente indisponíveis.',error);
  function safely(action){try{action();}catch(error){warn(error);}}
  function stop(){stopped=true;clearInterval(timer);clearInterval(poll);clearTimeout(retry);request?.abort();}
  async function load(){
    if(stopped||loading) return;
    loading=true;
    const controller=new AbortController();request=controller;
    const timeout=setTimeout(()=>controller.abort(),5000);
    try{
      const response=await fetch('/api/news',{cache:'no-store',signal:controller.signal});
      if(!response.ok) return;
      const data=await response.json();
      if(stopped||!Array.isArray(data)) return;
      const valid=data.slice(0,3200).filter(item=>item&&typeof item.title==='string'&&item.title.length>0&&
        typeof item.url==='string'&&/^https?:\/\//i.test(item.url)&&typeof item.source==='string');
      if(!valid.length){if(++emptyAttempts<=5) retry=setTimeout(()=>void load(),2000);return;}
      emptyAttempts=0;items=valid;
      const index=items.findIndex(item=>item.url===current);
      position=index>=0?(index+1)%items.length:0;
      if(!current) safely(rotate);
    }catch(error){if(!stopped) warn(error);}
    finally{clearTimeout(timeout);loading=false;if(request===controller) request=null;}
  }
  async function record(article){
    const controller=new AbortController(),timeout=setTimeout(()=>controller.abort(),5000);
    try{
      const response=await fetch('/api/news/shown',{method:'POST',headers:{'Content-Type':'application/json'},
        body:JSON.stringify({url:article.url}),keepalive:true,signal:controller.signal});
      if(!response.ok) throw new Error('Histórico HTTP '+response.status);
    }catch(error){warn(error);}
    finally{clearTimeout(timeout);}
  }
  function rotate(){
    if(stopped||document.hidden||!items.length) return;
    const article=items[position++%items.length];current=article.url;
    element('news-title').textContent='“'+article.title+'”';
    const published=typeof article.publishedAt==='string'?new Date(article.publishedAt):null;
    const date=published&&!Number.isNaN(published.getTime())?published.toLocaleString('pt-BR',{
      day:'2-digit',month:'2-digit',hour:'2-digit',minute:'2-digit'}):'';
    element('news-credit').textContent=[article.source,typeof article.author==='string'?article.author:'',date].filter(Boolean).join(' · ');
    element('news').hidden=false;
    requestAnimationFrame(()=>safely(()=>requestAnimationFrame(()=>safely(()=>{
      if(!stopped&&!document.hidden&&current===article.url) void record(article);
    }))));
  }
  function start(config){
    stop();stopped=false;items=[];current='';position=0;emptyAttempts=0;
    const seconds=Number.isFinite(config.newsSeconds)?Math.max(5,Math.min(120,config.newsSeconds)):15;
    void load();timer=setInterval(()=>safely(rotate),seconds*1000);poll=setInterval(()=>void load(),30000);
  }
  window.AmbientNews={start,stop};
})();
