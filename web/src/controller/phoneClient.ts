import { peerConfig } from '../net/peerConfig';
import Peer, { DataConnection } from 'peerjs';
import {
  HapticEvent,
  HostStateSyncMessage,
  HostToPhoneMessage,
  HostWelcomeMessage,
  makeHostPeerId,
  PhoneInputPayload,
  PhoneLobbyActionMessage,
  PhoneToHostMessage,
  sanitizePlayerName,
  sanitizeRoomCode,
  TransportKind,
} from '../net/protocol';

export type ClientConnectionState = 'disconnected' | 'connecting' | 'connected' | 'error';

export interface PhoneClientCallbacks {
  onStatusChanged: (state: ClientConnectionState, message: string) => void;
  onWelcome: (msg: HostWelcomeMessage) => void;
  onStateSync: (msg: HostStateSyncMessage) => void;
  onHaptic: (event: HapticEvent) => void;
  onPingMs: (ms: number) => void;
  onRejected: (reason: string) => void;
}

const CLIENT_ID_KEY = 'relicfu_phone_client_id';
const PLAYER_NAME_KEY = 'relicfu_phone_player_name';

function getOrCreateClientId(): string {
  try {
    const existing = sessionStorage.getItem(CLIENT_ID_KEY);
    if (existing && existing.length >= 6) return existing;
    const fresh = `p_${Math.random().toString(36).slice(2, 10)}${Date.now().toString(36).slice(-4)}`;
    sessionStorage.setItem(CLIENT_ID_KEY, fresh);
    return fresh;
  } catch {
    return `p_${Math.random().toString(36).slice(2, 12)}`;
  }
}

export function loadSavedPlayerName(): string {
  try {
    return localStorage.getItem(PLAYER_NAME_KEY) || '';
  } catch {
    return '';
  }
}

export function savePlayerName(name: string): void {
  try {
    localStorage.setItem(PLAYER_NAME_KEY, name);
  } catch {
    // ignore storage errors
  }
}

export class PhoneControllerClient {
  readonly clientId: string;
  private readonly callbacks: PhoneClientCallbacks;

  private ws: WebSocket | null = null;
  private peer: Peer | null = null;
  private conn: DataConnection | null = null;

  private roomCode = '';
  private transport: TransportKind = 'webrtc';
  private playerName = '';
  private intentionalDisconnect = false;
  private reconnectTimer: ReturnType<typeof setTimeout> | null = null;
  private pingTimer: ReturnType<typeof setInterval> | null = null;
  private attempt = 0;
  private retries = 0;
  private lastPong = 0;
  private seq = 0;
  private isConnected = false;

  constructor(callbacks: PhoneClientCallbacks) {
    this.clientId = getOrCreateClientId();
    this.callbacks = callbacks;
  }

  get connected(): boolean {
    return this.isConnected;
  }

  async connect(roomCode: string, transport: TransportKind | 'auto', playerName?: string): Promise<void> {
    this.retries = 0;
    this.disconnect(true);
    const attempt = this.attempt;
    this.intentionalDisconnect = false;
    this.roomCode = sanitizeRoomCode(roomCode);
    this.playerName = playerName ? sanitizePlayerName(playerName, '') : loadSavedPlayerName();

    if (this.roomCode.length !== 4) {
      this.callbacks.onStatusChanged('error', 'Enter a valid 4-character Room Code.');
      return;
    }

    this.callbacks.onStatusChanged('connecting', `Connecting to room ${this.roomCode}...`);

    let chosen: TransportKind;
    if (transport === 'auto') {
      const hasLocalRelay = await this.probeLocalRelay();
      if (this.attempt !== attempt) return;
      chosen = hasLocalRelay ? 'ws' : 'webrtc';
    } else {
      chosen = transport;
    }
    this.transport = chosen;
    await this.startConnection();
  }

  private get hasLocalFallback(): boolean {
    return this.transport === 'webrtc' && new URLSearchParams(location.search).get('fallback') === 'ws';
  }

  private async startConnection(): Promise<void> {
    this.intentionalDisconnect = false;

    try {
      if (this.hasLocalFallback && typeof RTCPeerConnection === 'undefined') this.transport = 'ws';
      if (this.transport === 'ws') {
        this.connectWebSocket();
      } else if (typeof RTCPeerConnection === 'undefined') {
        this.callbacks.onStatusChanged('error', 'This browser lacks WebRTC. Open the link in your full browser.');
      } else {
        const attempt = this.attempt;
        const config = await peerConfig();
        if (attempt === this.attempt) this.connectPeerJs(config);
      }
    } catch {
      if (this.hasLocalFallback) {
        this.retryConnection('Could not open WebRTC.');
        return;
      }
      this.disconnect(true);
      this.callbacks.onStatusChanged('error', 'The browser could not start the connection. Check network permissions and retry.');
    }
  }

  disconnect(silent = false): void {
    this.attempt++;
    this.intentionalDisconnect = true;
    this.isConnected = false;

    if (this.reconnectTimer) {
      clearTimeout(this.reconnectTimer);
      this.reconnectTimer = null;
    }
    if (this.pingTimer) {
      clearInterval(this.pingTimer);
      this.pingTimer = null;
    }

    if (this.ws) {
      try {
        this.ws.close();
      } catch {
        // ignore
      }
      this.ws = null;
    }
    if (this.conn) {
      try {
        this.conn.close();
      } catch {
        // ignore
      }
      this.conn = null;
    }
    if (this.peer) {
      try {
        this.peer.destroy();
      } catch {
        // ignore
      }
      this.peer = null;
    }

    if (!silent) {
      this.callbacks.onStatusChanged('disconnected', 'Disconnected');
    }
  }

  sendInput(input: Omit<PhoneInputPayload, 'type' | 'seq'>): void {
    if (!this.isConnected) return;
    this.seq = (this.seq + 1) % 100_000;
    this.send({
      type: 'input',
      seq: this.seq,
      ...input,
    });
  }

  sendLobbyAction(action: Omit<PhoneLobbyActionMessage, 'type'>): void {
    if (!this.isConnected) return;
    if (action.action === 'set_name' && action.name) this.playerName = action.name;
    this.send({
      type: 'lobby_action',
      ...action,
    });
  }

  private send(msg: PhoneToHostMessage): void {
    if (this.ws && this.ws.readyState === WebSocket.OPEN) {
      this.ws.send(JSON.stringify(msg));
    } else if (this.conn && this.conn.open) {
      this.conn.send(msg);
    }
  }

  private async probeLocalRelay(): Promise<boolean> {
    const controller = new AbortController();
    const timer = setTimeout(() => controller.abort(), 900);
    try {
      const res = await fetch('/api/lan-info', { cache: 'no-store', signal: controller.signal });
      if (!res.ok) return false;
      const data = (await res.json()) as { relayAvailable?: boolean };
      return Boolean(data.relayAvailable);
    } catch {
      return false;
    } finally {
      clearTimeout(timer);
    }
  }

  private connectWebSocket(): void {
    const wsProto = window.location.protocol === 'https:' ? 'wss:' : 'ws:';
    const wsUrl = `${wsProto}//${window.location.host}/ws-relay?room=${encodeURIComponent(this.roomCode)}&role=client&clientId=${encodeURIComponent(this.clientId)}`;

    const ws = new WebSocket(wsUrl);
    this.ws = ws;

    // An open relay socket doesn't guarantee a live game host.
    const timeout = setTimeout(() => {
      if (this.ws === ws && !this.isConnected) {
        this.retryConnection('The local host did not answer. Check the Wi-Fi and rescan the room.');
      }
    }, 5000);

    ws.onopen = () => {
      if (this.ws === ws) this.sendJoin();
    };

    ws.onmessage = (ev) => {
      if (this.ws !== ws) return;
      let msg: HostToPhoneMessage;
      try {
        msg = JSON.parse(String(ev.data));
      } catch {
        return;
      }
      if (!msg || typeof msg.type !== 'string') return;
      if (msg.type === 'welcome') clearTimeout(timeout);
      this.handleHostMessage(msg);
    };

    ws.onclose = (event) => {
      clearTimeout(timeout);
      if (this.ws !== ws || this.intentionalDisconnect) return;
      if (event.reason === 'Reconnected from same session') {
        this.disconnect(true);
        this.callbacks.onRejected('This controller is open in another tab.');
        return;
      }
      this.retryConnection(`Could not join room ${this.roomCode}. Check that the host room is open.`);
    };
  }

  private sendJoin(): void {
    this.send({ type: 'join', clientId: this.clientId, name: this.playerName || undefined });
  }

  private connectPeerJs(config: RTCConfiguration): void {
    const hostPeerId = makeHostPeerId(this.roomCode);
    // A fresh ID per attempt avoids the extra PeerServer HTTP ID request
    // and lets an old signaling session expire without blocking a retry.
    const id = Array.from(crypto.getRandomValues(new Uint8Array(16)),
      byte => byte.toString(16).padStart(2, '0')).join('');
    const peer = new Peer('relicfu-phone-' + id, {
      debug: 0,
      config,
    });
    this.peer = peer;

    let stage = 'Could not reach the PeerJS signaling service.';
    const fail = (message: string) => {
      if (this.peer !== peer || this.intentionalDisconnect) return;
      clearTimeout(connectTimeout);
      this.retryConnection(message);
    };
    const connectTimeout = setTimeout(() => fail(stage), this.hasLocalFallback ? 5500 : 11000);

    peer.once('open', () => {
      if (this.peer !== peer) return;
      stage = `Room ${this.roomCode} did not answer. Check the host room code.`;
      const conn = peer.connect(hostPeerId, {
        reliable: true,
        serialization: 'json',
      });
      this.conn = conn;
      conn.peerConnection.addEventListener('signalingstatechange', () => {
        if (conn.peerConnection?.remoteDescription && !conn.open) {
          stage = 'Host answered but WebRTC could not connect. Try another network or mobile data.';
        }
      });

      conn.on('open', () => {
        if (this.conn !== conn) return;
        stage = 'Connected but the host did not confirm the join. Refresh the host and rescan.';
        this.sendJoin();
      });

      conn.on('data', (raw) => {
        if (this.conn !== conn || !raw || typeof raw !== 'object') return;
        if ((raw as HostToPhoneMessage).type === 'welcome') clearTimeout(connectTimeout);
        this.handleHostMessage(raw as HostToPhoneMessage);
      });

      conn.on('close', () => fail(stage));
      conn.on('error', () => fail(stage));
    });

    peer.on('error', (err) => {
      if (this.peer !== peer || this.intentionalDisconnect) return;
      if (this.isConnected) return; // An established data channel survives signaling outages.
      const msg =
        err.type === 'peer-unavailable'
          ? `Room ${this.roomCode} not found. Check the code on the Host screen.`
          : `Connection error: ${err.message || err.type}`;
      fail(msg);
    });
  }

  private handleHostMessage(msg: HostToPhoneMessage): void {
    switch (msg.type) {
      case 'welcome':
        this.isConnected = true;
        this.retries = 0;
        this.startPingLoop();
        this.callbacks.onStatusChanged('connected', `Joined Slot P${msg.slotIndex + 1}`);
        this.callbacks.onWelcome(msg);
        break;
      case 'state_sync':
        this.callbacks.onStateSync(msg);
        break;
      case 'haptic':
        this.callbacks.onHaptic(msg.event);
        break;
      case 'pong': {
        this.lastPong = performance.now();
        const rtt = Math.max(1, Math.round(performance.now() - msg.t));
        this.callbacks.onPingMs(rtt);
        break;
      }
      case 'room_full':
      case 'kicked':
        this.intentionalDisconnect = true;
        this.callbacks.onRejected(msg.reason);
        this.disconnect(true);
        break;
    }
  }

  private startPingLoop(): void {
    if (this.pingTimer) clearInterval(this.pingTimer);
    this.lastPong = performance.now();
    const doPing = () => {
      if (!this.isConnected) return;
      if (performance.now() - this.lastPong > 8000) {
        this.retryConnection('Lost contact with the host. Check your connection and retry.');
        return;
      }
      this.send({ type: 'ping', t: performance.now() });
    };
    doPing();
    this.pingTimer = setInterval(doPing, 2500);
  }

  private retryConnection(message: string): void {
    if (this.intentionalDisconnect) return;
    this.disconnect(true);
    if (this.hasLocalFallback) {
      this.transport = 'ws';
      this.callbacks.onStatusChanged('connecting', 'Trying the local Wi-Fi relay...');
      void this.startConnection();
      return;
    }
    if (this.retries >= 2) {
      this.callbacks.onStatusChanged('error', message);
      return;
    }
    this.retries++;
    this.callbacks.onStatusChanged('connecting', 'Reconnecting to host...');
    this.reconnectTimer = setTimeout(() => {
      this.reconnectTimer = null;
      void this.startConnection();
    }, this.retries * 750);
  }
}
