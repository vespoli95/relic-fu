import type { IncomingMessage, Server as HttpServer } from 'http';
import os from 'os';
import type { Duplex } from 'stream';
import type { Plugin, PreviewServer, ViteDevServer } from 'vite';
import { WebSocket, WebSocketServer } from 'ws';

interface RelayRoom {
  host: WebSocket | null;
  clients: Map<string, WebSocket>;
  lastActivity: number;
}

function getLocalLanIPv4Addresses(): string[] {
  const nets = os.networkInterfaces();
  const preferred: string[] = [];
  const fallback: string[] = [];

  for (const [name, addrs] of Object.entries(nets)) {
    if (!addrs) continue;
    for (const info of addrs) {
      if (info.family !== 'IPv4' || info.internal) continue;
      // Prefer common private LAN ranges (Wi-Fi / Ethernet) over docker/bridge interfaces
      const isPrivateLan =
        info.address.startsWith('192.168.') ||
        info.address.startsWith('10.') ||
        /^172\.(1[6-9]|2\d|3[01])\./.test(info.address);
      const looksVirtual = /docker|veth|br-|virbr|wsl|tailscale|tun|tap/i.test(name);
      if (isPrivateLan && !looksVirtual) {
        preferred.push(info.address);
      } else {
        fallback.push(info.address);
      }
    }
  }
  return [...preferred, ...fallback];
}

function attachRelay(
  httpServer: HttpServer | null,
  middlewares: ViteDevServer['middlewares'] | PreviewServer['middlewares']
): void {
  const rooms = new Map<string, RelayRoom>();

  const getOrCreateRoom = (roomCode: string): RelayRoom => {
    let room = rooms.get(roomCode);
    if (!room) {
      room = { host: null, clients: new Map(), lastActivity: Date.now() };
      rooms.set(roomCode, room);
    }
    room.lastActivity = Date.now();
    return room;
  };

  // Expose LAN IPv4 addresses so Host QR codes automatically use the reachable Wi-Fi IP instead of localhost
  middlewares.use((req, res, next) => {
    const urlPath = (req.url || '').split('?')[0];
    if (urlPath === '/api/lan-info') {
      const hostHeader = req.headers.host || 'localhost:5173';
      const portMatch = hostHeader.match(/:(\d+)$/);
      const port = portMatch ? Number(portMatch[1]) : 5173;
      const ips = getLocalLanIPv4Addresses();
      res.statusCode = 200;
      res.setHeader('Content-Type', 'application/json');
      res.setHeader('Cache-Control', 'no-store');
      res.end(
        JSON.stringify({
          relayAvailable: true,
          wsPath: '/ws-relay',
          port,
          ips,
        })
      );
      return;
    }
    next();
  });

  if (!httpServer) return;

  const wss = new WebSocketServer({ noServer: true });

  httpServer.on('upgrade', (req: IncomingMessage, socket: Duplex, head: Buffer) => {
    const rawUrl = req.url || '';
    if (!rawUrl.startsWith('/ws-relay')) return;

    wss.handleUpgrade(req, socket, head, (ws) => {
      wss.emit('connection', ws, req);
    });
  });

  wss.on('connection', (ws: WebSocket, req: IncomingMessage) => {
    const parsed = new URL(req.url || '/ws-relay', 'http://localhost');
    const roomCode = (parsed.searchParams.get('room') || '').toUpperCase().slice(0, 8);
    const role = parsed.searchParams.get('role') || 'client';
    const clientId = (parsed.searchParams.get('clientId') || '').slice(0, 48);

    if (!roomCode) {
      ws.close(1008, 'Missing room code');
      return;
    }

    const room = getOrCreateRoom(roomCode);

    if (role === 'host') {
      if (room.host && room.host !== ws && room.host.readyState === WebSocket.OPEN) {
        room.host.close(1000, 'Replaced by newer host');
      }
      room.host = ws;

      ws.on('message', (raw) => {
        room.lastActivity = Date.now();
        try {
          const envelope = JSON.parse(raw.toString()) as { to?: string; payload?: unknown };
          if (!envelope || typeof envelope.to !== 'string') return;
          const target = room.clients.get(envelope.to);
          if (target && target.readyState === WebSocket.OPEN) {
            target.send(JSON.stringify(envelope.payload));
          }
        } catch {
          // Ignore malformed host envelopes
        }
      });

      ws.on('close', () => {
        if (room.host === ws) {
          room.host = null;
          for (const clientWs of room.clients.values()) {
            if (clientWs.readyState === WebSocket.OPEN) {
              clientWs.send(
                JSON.stringify({ type: 'kicked', reason: 'Host closed the room.' })
              );
              clientWs.close(1000, 'Host disconnected');
            }
          }
          room.clients.clear();
          rooms.delete(roomCode);
        }
      });
      return;
    }

    // Phone client connection
    if (!clientId) {
      ws.close(1008, 'Missing clientId');
      return;
    }
    if (!room.host || room.host.readyState !== WebSocket.OPEN) {
      ws.send(JSON.stringify({ type: 'kicked', reason: 'Room not found or host is offline.' }));
      ws.close(1000, 'Room not found');
      return;
    }

    const prev = room.clients.get(clientId);
    if (prev && prev !== ws && prev.readyState === WebSocket.OPEN) {
      prev.close(1000, 'Reconnected from same session');
    }
    room.clients.set(clientId, ws);

    // Notify host that a client socket connected
    room.host.send(JSON.stringify({ _relayEvent: 'client_connected', from: clientId }));

    ws.on('message', (raw) => {
      room.lastActivity = Date.now();
      if (!room.host || room.host.readyState !== WebSocket.OPEN) return;
      try {
        const payload = JSON.parse(raw.toString());
        room.host.send(JSON.stringify({ _relayEvent: 'message', from: clientId, payload }));
      } catch {
        // Ignore malformed client messages
      }
    });

    ws.on('close', () => {
      if (room.clients.get(clientId) === ws) {
        room.clients.delete(clientId);
        if (room.host && room.host.readyState === WebSocket.OPEN) {
          room.host.send(JSON.stringify({ _relayEvent: 'client_disconnected', from: clientId }));
        }
      }
    });
  });

  // Periodic cleanup of abandoned rooms
  const cleanupTimer = setInterval(() => {
    const now = Date.now();
    for (const [code, room] of rooms.entries()) {
      if (!room.host && room.clients.size === 0 && now - room.lastActivity > 120_000) {
        rooms.delete(code);
      }
    }
  }, 60_000);
  cleanupTimer.unref?.();
}

export function relicFuRelayPlugin(): Plugin {
  return {
    name: 'relic-fu-phone-relay',
    configureServer(server) {
      attachRelay(server.httpServer as HttpServer | null, server.middlewares);
    },
    configurePreviewServer(server) {
      attachRelay(server.httpServer as HttpServer | null, server.middlewares);
    },
  };
}
