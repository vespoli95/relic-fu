// Browser-side WebRTC transport for desktop Unity. Each remote player maps to
// one local socket and goes through the same room, join and input checks.
import Peer from 'peerjs';
import { peerConfig } from '../src/net/peerConfig';
import { makeHostPeerId, sanitizeRoomCode } from '../src/net/protocol';

const room = sanitizeRoomCode(location.hash.slice(1));
const status = document.querySelector('p');
document.body.style = 'margin:10%;background:#161522;color:#ffe3aa;font:22px Georgia';
async function connect() {
  const peer = new Peer(makeHostPeerId(room), { config: await peerConfig() });
  peer.on('open', () => {
    status.textContent = `Room ${room} is online. Keep this tab open. Players can enter the code on the web controller.`;
  });
  peer.on('error', e => { status.textContent = e.message + ' • LAN play remains available.'; });
  peer.on('connection', conn => {
    const ws = new WebSocket('ws://' + location.host + '/ws-relay?room=' + room);
    const queue = [];
    conn.on('data', data => {
      const text = JSON.stringify(data);
      if (ws.readyState === WebSocket.OPEN) ws.send(text);
      else if (queue.length < 8) queue.push(text);
    });
    ws.onopen = () => queue.forEach(text => ws.send(text));
    ws.onmessage = e => conn.send(JSON.parse(e.data));
    ws.onclose = () => conn.close();
    conn.on('close', () => ws.close());
    conn.on('error', () => ws.close());
  });
  window.onpagehide = () => peer.destroy();
}
connect();
