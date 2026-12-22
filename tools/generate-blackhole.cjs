// Original procedural black-hole animation. Requires Node + Playwright + Edge.
// Examples: node tools/generate-blackhole.cjs --preview
//           node tools/generate-blackhole.cjs --output artifacts/blackhole.mp4
'use strict';
const fs=require('node:fs');
const path=require('node:path');
const {chromium}=require('playwright');
const root=path.resolve(__dirname,'..');
const option=(name,fallback)=>{const i=process.argv.indexOf(name);return i>=0?process.argv[i+1]:fallback;};
const preview=process.argv.includes('--preview');
const width=Number(option('--width',2560)),height=Number(option('--height',1072));
const seconds=Number(option('--seconds',24)),fps=24;
const output=path.resolve(root,option('--output','artifacts/blackhole.mp4'));
const shader=fs.readFileSync(path.join(__dirname,'blackhole.frag'),'utf8');
(async()=>{
  const browser=await chromium.launch({headless:true,
    executablePath:process.env.CHROMIUM_PATH||'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
    args:['--no-sandbox','--disable-background-timer-throttling','--disable-renderer-backgrounding']});
  try{
    const page=await browser.newPage({viewport:{width:1536,height:644},deviceScaleFactor:1});
    await page.setContent('<style>html,body{margin:0;background:#000;width:100%;height:100%;overflow:hidden}canvas{width:100%;height:100%;display:block}</style><canvas></canvas>');
    await page.evaluate(({shader,width,height})=>{
      const canvas=document.querySelector('canvas');canvas.width=width;canvas.height=height;
      const gl=canvas.getContext('webgl2',{alpha:false,antialias:false,preserveDrawingBuffer:true});
      if(!gl)throw new Error('WebGL 2 indisponível.');
      const compile=(kind,text)=>{const s=gl.createShader(kind);gl.shaderSource(s,text);gl.compileShader(s);
        if(!gl.getShaderParameter(s,gl.COMPILE_STATUS))throw new Error(gl.getShaderInfoLog(s));return s;};
      const vertex=compile(gl.VERTEX_SHADER,'#version 300 es\nin vec2 position;void main(){gl_Position=vec4(position,0,1);}');
      const fragment=compile(gl.FRAGMENT_SHADER,shader);
      const program=gl.createProgram();gl.attachShader(program,vertex);gl.attachShader(program,fragment);gl.linkProgram(program);
      if(!gl.getProgramParameter(program,gl.LINK_STATUS))throw new Error(gl.getProgramInfoLog(program));
      gl.useProgram(program);
      const buffer=gl.createBuffer();gl.bindBuffer(gl.ARRAY_BUFFER,buffer);gl.bufferData(gl.ARRAY_BUFFER,new Float32Array([-1,-1,1,-1,-1,1,-1,1,1,-1,1,1]),gl.STATIC_DRAW);
      const location=gl.getAttribLocation(program,'position');gl.enableVertexAttribArray(location);gl.vertexAttribPointer(location,2,gl.FLOAT,false,0,0);
      gl.uniform2f(gl.getUniformLocation(program,'resolution'),width,height);gl.viewport(0,0,width,height);
      const time=gl.getUniformLocation(program,'phase');
      window.drawFrame=phase=>{gl.uniform1f(time,phase);gl.drawArrays(gl.TRIANGLES,0,6);gl.finish();};
      window.drawFrame(0);
    },{shader,width,height});
    fs.mkdirSync(path.dirname(output),{recursive:true});
    const poster=output.replace(/\.[^.]+$/,'.png');
    await page.locator('canvas').screenshot({path:poster});
    if(preview){console.log('Prévia: '+poster);return;}
    console.log(`Renderizando loop original: ${width}x${height}, ${seconds}s, ${fps}fps.`);
    const encoded=await page.evaluate(async({seconds,fps})=>{
      const canvas=document.querySelector('canvas');
      const stream=canvas.captureStream(0),track=stream.getVideoTracks()[0];
      const mime=['video/mp4;codecs=avc1.640033','video/mp4'].find(type=>MediaRecorder.isTypeSupported(type));
      if(!mime)throw new Error('Codificador MP4 indisponível.');
      const recorder=new MediaRecorder(stream,{mimeType:mime,videoBitsPerSecond:10000000});
      const chunks=[];
      const stopped=new Promise((resolve,reject)=>{recorder.ondataavailable=e=>{if(e.data.size)chunks.push(e.data);};
        recorder.onstop=resolve;recorder.onerror=e=>reject(e.error||new Error('Falha de codificação.'));});
      recorder.start(1000);
      const frames=Math.round(seconds*fps),start=performance.now();
      for(let i=0;i<frames;i++){
        window.drawFrame(2*Math.PI*i/frames);track.requestFrame();
        const wait=(i+1)*1000/fps-(performance.now()-start);
        if(wait>0)await new Promise(resolve=>setTimeout(resolve,wait));
      }
      recorder.stop();await stopped;track.stop();
      const bytes=new Uint8Array(await new Blob(chunks,{type:mime}).arrayBuffer());
      let binary='';for(let i=0;i<bytes.length;i+=32768)binary+=String.fromCharCode(...bytes.subarray(i,i+32768));
      return btoa(binary);
    },{seconds,fps});
    fs.writeFileSync(output,Buffer.from(encoded,'base64'));
    console.log(`Vídeo gerado: ${output} (${fs.statSync(output).size} bytes).`);
  }finally{await browser.close();}
})().catch(error=>{console.error(error);process.exitCode=1;});
