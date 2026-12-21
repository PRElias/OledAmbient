// Optional browser test: npm install --no-save playwright; npx playwright install chromium
// CHROMIUM_PATH may point to a local Chromium binary.
const { chromium } = require('playwright');
const fs = require('node:fs');
const path = require('node:path');
const http = require('node:http');
const assert = require('node:assert/strict');
const root = path.resolve(__dirname,'../src/OledAmbient.Web');
const config={brightness:.55, videoOpacity:.4, fps:30, shiftSeconds:60, shiftPixels:80, blackoutMinutes:1,
    showClock:true, showHardware:true, showAudio:true, demo:true, videoStatus:'sample'};
const server=http.createServer((req,res)=>{
  const url=new URL(req.url,'http://localhost');
  if(url.pathname==='/api/config'){res.setHeader('Content-Type','application/json');return res.end(JSON.stringify(config));}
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
    await page.routeWebSocket('**/hub',ws=>{
      ws.onMessage(msg=>{
        if(msg.includes('"protocol"')) {
          ws.send('{}\x1e');
          ws.send(JSON.stringify({type:1,target:'telemetry',arguments:[{
            hardware:{cpuLoad:33,cpuTemp:48,gpuLoad:56,gpuTemp:62,ramLoad:41,cpuName:'CPU demo',gpuName:'GPU demo',status:'demo'},
            audio:{status:'demo',level:.3,bands:Array.from({length:64},(_,i)=>.25+.22*Math.sin(i*.4))}
          }]})+'\x1e');
        }
      });
    });
    await page.goto('http://127.0.0.1:'+server.address().port);
    await page.waitForFunction(()=>document.querySelector('#cpu-load').textContent==='33%');
    await page.clock.runFor(1500);
    assert.equal(await page.locator('#gpu-temp').textContent(),'62 °C');
    assert.match(await page.locator('#notice').textContent(),/DEMONSTRAÇÃO/);
    assert.equal(await page.locator('#scene').evaluate(el=>el.hidden),false);
    assert.equal(await page.locator('#background').evaluate(el=>el.loop&&el.muted),true);
    const pixels=await page.locator('#visualizer').evaluate(el=>el.getContext('2d').getImageData(0,0,el.width,el.height).data.some(x=>x>0));
    assert.equal(pixels,true);
    if(process.env.SCREENSHOT) await page.screenshot({path:process.env.SCREENSHOT});
    await page.clock.fastForward(61000);
    assert.equal(await page.locator('#scene').evaluate(el=>el.hidden),true);
    assert.equal(await page.locator('#background').evaluate(el=>el.paused),true);
    assert.deepEqual(errors,[]);
    console.log('Frontend: telemetry, video attributes, spectrum, blackout and no JS exceptions OK (mock backend).');
  } catch(e){console.error(e);process.exitCode=1;}
  finally{await browser?.close();server.close();}
})();
