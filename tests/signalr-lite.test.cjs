// Runs without npm dependencies: node --test tests/signalr-lite.test.cjs
const {test} = require('node:test');
const assert = require('node:assert/strict');
const fs = require('node:fs');
const vm = require('node:vm');
const path = require('node:path');
const source=fs.readFileSync(path.join(__dirname,'../src/OledAmbient.Web/signalr-lite.js'),'utf8');
function harness() {
  const sockets=[];
  let next=0;
  const timers=new Map();
  class WebSocket {
    static OPEN=1;
    constructor(url){this.url=String(url);this.sent=[];this.readyState=1;sockets.push(this);}
    send(x){this.sent.push(x);}
    close(){this.readyState=3;this.onclose?.();}
    message(data){this.onmessage({data});}
  }
  const sandbox={WebSocket,URL,location:{href:'http://127.0.0.1:54321/',protocol:'http:'},Date,
    setTimeout:(fn)=>{timers.set(++next,fn);return next;},clearTimeout:id=>timers.delete(id),
    setInterval:(fn)=>{timers.set(++next,fn);return next;},clearInterval:id=>timers.delete(id)};
  vm.createContext(sandbox);vm.runInContext(source+'\nglobalThis.Client=AmbientSignalR;',sandbox);
  return {Client:sandbox.Client,sockets,timers};
}
test('direct connection, handshake and multiple framed messages',()=>{
  const {Client,sockets}=harness(), frames=[], states=[];
  const client=new Client(f=>frames.push(f),s=>states.push(s));client.start();
  const socket=sockets[0];assert.equal(socket.url,'ws://127.0.0.1:54321/hub');
  socket.onopen();assert.equal(socket.sent[0],'{"protocol":"json","version":1}\x1e');
  socket.message('{}\x1e{"type":6}\x1e{"type":1,"target":"telemetry","arguments":[{"hardware":{"cpuLoad":15}}]}\x1e');
  assert.equal(states.at(-1),true);assert.equal(frames[0].hardware.cpuLoad,15);
  socket.message('{"type":1,"target":"telemetry","arguments":');
  socket.message('[{"audio":{"level":0.5}}]}\x1e');assert.equal(frames[1].audio.level,.5);
  client.stop();assert.equal(states.at(-1),false);
});
test('failed handshake reconnects and stop cancels retry',()=>{
  const {Client,sockets,timers}=harness();
  const client=new Client(()=>{},()=>{});client.start();
  sockets[0].message('{"error":"no"}\x1e');assert.equal(timers.size,1);
  [...timers.values()][0]();assert.equal(sockets.length,2);
  client.stop();assert.ok(!client.pending || !timers.has(client.pending));
});
