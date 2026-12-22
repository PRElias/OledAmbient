// Optional browser test: npm install --no-save playwright; npx playwright install chromium
// CHROMIUM_PATH may point to a local Chromium binary.
const { chromium } = require('playwright');
const fs = require('node:fs');
const path = require('node:path');
const http = require('node:http');
const assert = require('node:assert/strict');
const root = path.resolve(__dirname,'../src/OledAmbient.Web');
const config={brightness:.55, videoOpacity:.4, fps:30, shiftSeconds:60, shiftPixels:80, blackoutMinutes:1,
    showClock:true, showNews:true, newsSeconds:5, demo:true, videoStatus:'playlist',videoUrl:'/api/video?entry=0'};
const news=Array.from({length:3},(_,i)=>({title:'Manchete de teste '+(i+1),url:'https://example.invalid/'+i,
  source:'Fonte de teste',author:'Autora de teste',publishedAt:'2026-12-21T12:00:00Z'}));
const shown=[];
const server=http.createServer((req,res)=>{
  const url=new URL(req.url,'http://localhost');
  if(url.pathname==='/api/config'){res.setHeader('Content-Type','application/json');return res.end(JSON.stringify(config));}
  if(url.pathname==='/api/news'){res.setHeader('Content-Type','application/json');return res.end(JSON.stringify(news));}
  if(url.pathname==='/api/news/shown'&&req.method==='POST'){
    let body='';req.on('data',chunk=>body+=chunk);req.on('end',()=>{shown.push(JSON.parse(body).url);res.statusCode=204;res.end();});return;
  }
  const file=path.join(root,url.pathname==='/'?'index.html':url.pathname==='/api/video'?'media/ambient.mp4':url.pathname.slice(1));
  if(!file.startsWith(root+path.sep)||!fs.existsSync(file)){res.statusCode=404;return res.end();}
  const ext=path.extname(file);
  res.setHeader('Content-Type',({'.html':'text/html','.css':'text/css','.js':'text/javascript','.mp4':'video/mp4'})[ext]||'application/octet-stream');
  fs.createReadStream(file).pipe(res);
});
(async()=>{
  let browser;
  try {
    await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
    browser=await chromium.launch({headless:true,executablePath:process.env.CHROMIUM_PATH||undefined,args:['--no-sandbox']});
    const page=await browser.newPage({viewport:{width:1600,height:900}});
    const errors=[];page.on('pageerror',e=>errors.push(e.message));
    await page.clock.install();
    const telemetryRequests=[];
    page.on('request',request=>{if(request.url().includes('/hub')) telemetryRequests.push(request.url());});
    const nextVideoRequests=[];
    page.on('request',request=>{if(request.url().includes('/api/video/next')) nextVideoRequests.push(request.url());});
    await page.goto('http://127.0.0.1:'+server.address().port);
    await page.waitForFunction(()=>document.querySelector('#boot').hidden);
    await page.clock.runFor(1500);
    assert.match(await page.locator('#notice').textContent(),/DEMONSTRAÇÃO/);
    assert.equal(await page.locator('#scene').evaluate(el=>el.hidden),false);
    assert.equal(await page.locator('#background').evaluate(el=>el.loop&&el.muted),true);
    const chosenVideo=await page.locator('#background').getAttribute('src');
    await page.locator('#background').evaluate(el=>el.dispatchEvent(new Event('ended')));
    assert.equal(await page.locator('#background').getAttribute('src'),chosenVideo,'O mesmo vídeo deve continuar no fim da reprodução');
    assert.deepEqual(nextVideoRequests,[]);
    assert.equal(await page.locator('#hardware,#audio,#visualizer').count(),0);
    assert.deepEqual(telemetryRequests,[]);
    assert.notEqual(await page.locator('#clock').textContent(),'--:--');
    await page.waitForFunction(()=>document.querySelector('#news-title').textContent.includes('Manchete de teste 1'));
    await page.waitForTimeout(100);
    assert.equal(await page.locator('#news a,#news img').count(),0);
    assert.match(await page.locator('#news-credit').textContent(),/Fonte de teste.*Autora de teste/);
    assert.deepEqual(shown,[news[0].url]);
    await page.clock.runFor(5500);
    await page.waitForFunction(()=>document.querySelector('#news-title').textContent.includes('Manchete de teste 2'));
    await page.waitForTimeout(100);
    assert.deepEqual(shown,[news[0].url,news[1].url]);
    if(process.env.SCREENSHOT) await page.screenshot({path:process.env.SCREENSHOT});
    await page.clock.fastForward(61000);
    assert.equal(await page.locator('#scene').evaluate(el=>el.hidden),true);
    assert.equal(await page.locator('#background').evaluate(el=>el.paused),true);
    await page.waitForTimeout(100);
    const recordedAtBlackout=shown.length;
    await page.clock.runFor(10000);
    assert.equal(shown.length,recordedAtBlackout);
    assert.deepEqual(errors,[]);
    await page.close();
    const failures=[
      {name:'RSS HTTP 500',url:'**/api/news',response:{status:500,body:'unavailable'}},
      {name:'JSON inválido',url:'**/api/news',response:{contentType:'application/json',body:'{broken'}},
      {name:'Itens inválidos',url:'**/api/news',response:{json:[null,{},'broken',{title:'Inválida',url:123}]}},
      {name:'Gravação indisponível',url:'**/api/news/shown',response:{status:500,body:'disk unavailable'}},
      {name:'Módulo de notícias com falha',url:'**/news.js',response:{contentType:'text/javascript',body:'throw new Error("News failure test");'}}
    ];
    for(const failure of failures){
      const isolated=await browser.newPage({viewport:{width:1600,height:900}});
      await isolated.clock.install();
      await isolated.route(failure.url,route=>route.fulfill(failure.response));
      await isolated.goto('http://127.0.0.1:'+server.address().port);
      await isolated.waitForFunction(()=>document.querySelector('#boot').hidden);
      await isolated.clock.runFor(2000);
      assert.equal(await isolated.locator('#scene').evaluate(el=>el.hidden),false,failure.name);
      assert.equal(await isolated.locator('#background').evaluate(el=>el.loop&&el.muted),true,failure.name);
      const clock=await isolated.locator('#clock').textContent();
      assert.notEqual(clock,'--:--',failure.name);
      await isolated.clock.fastForward(60000);
      assert.notEqual(await isolated.locator('#clock').textContent(),clock,failure.name+' mantém o relógio');
      assert.equal(await isolated.locator('#scene').evaluate(el=>el.hidden),true,failure.name+' mantém o blackout');
      await isolated.close();
    }
    const continuous=await browser.newPage({viewport:{width:1600,height:900}});
    await continuous.clock.install();
    await continuous.route('**/api/config',route=>route.fulfill({json:{...config,blackoutMinutes:0,showNews:false}}));
    await continuous.goto('http://127.0.0.1:'+server.address().port);
    await continuous.waitForFunction(()=>document.querySelector('#boot').hidden);
    await continuous.clock.fastForward(16*60000);
    assert.equal(await continuous.locator('#scene').evaluate(el=>el.hidden),false,'Sem blackout: tela continua após 16 minutos');
    assert.notEqual(await continuous.locator('#clock').textContent(),'--:--');
    await continuous.close();
    console.log('Blackout desativado: exibição permaneceu ativa após 16 minutos simulados.');
    console.log('Falhas de RSS, JSON, itens, gravação e módulo JS não interromperam relógio, vídeo ou blackout.');
    console.log('Frontend: relógio, vídeo, notícias e blackout OK; sem sensores, gráfico de áudio ou telemetria.');
  } catch(e){console.error(e);process.exitCode=1;}
  finally{await browser?.close();server.close();}
})();
