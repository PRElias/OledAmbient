/* Minimal receive-only SignalR JSON Hub Protocol client, implemented against the public spec.
   Direct WebSocket transport; no negotiation or client-to-hub invocations.
   https://github.com/dotnet/aspnetcore/blob/main/src/SignalR/docs/specs/HubProtocol.md */
class AmbientSignalR {
  constructor(onFrame, onState) {
    this.onFrame = onFrame;
    this.onState = onState;
    this.stopped = true;
    this.retry = 0;
  }
  start() { if (!this.stopped) return; this.stopped=false; this.connect(); }
  connect() {
    if (this.stopped) return;
    this.onState(false);
    const url = new URL('/hub', location.href);
    url.protocol = location.protocol === 'https:' ? 'wss:' : 'ws:';
    const ws = new WebSocket(url);
    this.ws = ws;
    let handshake = false, buffer = '', last = Date.now();
    const sep = '\x1e';
    const watchdog = setInterval(() => {
      if (ws.readyState === WebSocket.OPEN && handshake) ws.send('{"type":6}'+sep);
      if (Date.now()-last > 30000) ws.close();
    }, 10000);
    const timeout = setTimeout(() => { if (!handshake) ws.close(); }, 8000);
    ws.onopen = () => ws.send('{"protocol":"json","version":1}'+sep);
    ws.onmessage = e => {
      if (typeof e.data !== 'string') { ws.close(); return; }
      last=Date.now();
      buffer += e.data;
      if (buffer.length > 250000) { ws.close(); return; }
      let index;
      while ((index=buffer.indexOf(sep)) >= 0) {
        const part = buffer.slice(0,index); buffer=buffer.slice(index+1);
        if (!part) continue;
        let msg;
        try { msg=JSON.parse(part); } catch { ws.close(); return; }
        if (!handshake) {
          if (msg.error) { ws.close(); return; }
          handshake=true; this.retry=0; clearTimeout(timeout); this.onState(true);
          continue;
        }
        if (msg.type === 1 && typeof msg.target === 'string' &&
            msg.target.toLowerCase() === 'telemetry' && Array.isArray(msg.arguments)) {
          this.onFrame(msg.arguments[0]);
        } else if (msg.type === 7) { ws.close(); return; }
      }
    };
    ws.onerror = () => ws.close();
    ws.onclose = () => {
      clearInterval(watchdog); clearTimeout(timeout);
      this.onState(false);
      if (!this.stopped) this.pending=setTimeout(() => this.connect(), Math.min(1000*2**this.retry++,10000));
    };
  }
  stop() { this.stopped=true; clearTimeout(this.pending); this.ws?.close(); }
}
