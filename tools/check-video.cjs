'use strict';
const fs=require('node:fs'),http=require('node:http'),path=require('node:path');
const {chromium}=require('playwright');
const file=path.resolve(process.argv[2]||'artifacts/blackhole.mp4');
const size=fs.statSync(file).size;
const server=http.createServer((req,res)=>{
  if(req.url==='/'){
    res.setHeader('Content-Type','text/html');
    return res.end('<style>html,body{margin:0;background:#000}video{width:100vw;height:100vh;object-fit:contain}</style><video muted preload="auto" src="/video.mp4"></video>');
  }
  if(req.url!=='/video.mp4'){res.statusCode=404;return res.end();}
  res.setHeader('Content-Type','video/mp4');res.setHeader('Accept-Ranges','bytes');
  const range=/bytes=(\d+)-(\d*)/.exec(req.headers.range||'');
  const start=range?Number(range[1]):0,end=range&&range[2]?Math.min(Number(range[2]),size-1):size-1;
  if(range){res.statusCode=206;res.setHeader('Content-Range',`bytes ${start}-${end}/${size}`);}
  res.setHeader('Content-Length',end-start+1);fs.createReadStream(file,{start,end}).pipe(res);
});
(async()=>{
  await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));
  const browser=await chromium.launch({headless:true,executablePath:process.env.CHROMIUM_PATH||'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',args:['--no-sandbox']});
  try{
    const page=await browser.newPage({viewport:{width:1536,height:644}});
    await page.goto('http://127.0.0.1:'+server.address().port);
    await page.waitForFunction(()=>document.querySelector('video').readyState>=2);
    const metadata=await page.evaluate(()=>{const v=document.querySelector('video');return{duration:v.duration,width:v.videoWidth,height:v.videoHeight};});
    async function frame(time,name){
      await page.evaluate(time=>new Promise(resolve=>{const v=document.querySelector('video');
        v.onseeked=()=>requestAnimationFrame(()=>requestAnimationFrame(resolve));v.currentTime=time;}),time);
      await page.screenshot({path:path.join(path.dirname(file),name+'.png')});
      return page.evaluate(()=>{const c=document.createElement('canvas');c.width=384;c.height=161;
        const x=c.getContext('2d');x.drawImage(document.querySelector('video'),0,0,c.width,c.height);
        return Array.from(x.getImageData(0,0,c.width,c.height).data);});
    }
    const first=await frame(.05,'blackhole-first'),middle=await frame(metadata.duration/4,'blackhole-motion'),last=await frame(metadata.duration-.10,'blackhole-last');
    const difference=(a,b)=>a.reduce((sum,n,i)=>sum+(i%4===3?0:Math.abs(n-b[i])),0)/(a.length/4*3);
    const motion=difference(first,middle),seam=difference(first,last);
    console.log(JSON.stringify({...metadata,bytes:size,motionDifference:motion,loopSeamDifference:seam}));
    if(metadata.width!==2560||metadata.height!==1072||metadata.duration<22||metadata.duration>26||motion<.15||seam>=motion)
      throw new Error('O vídeo não passou na validação de resolução, duração, movimento ou continuidade.');
    console.log('MP4 reproduzível, animação presente e fechamento de loop validado.');
  }finally{await browser.close();server.close();}
})().catch(error=>{console.error(error);server.close();process.exitCode=1;});
