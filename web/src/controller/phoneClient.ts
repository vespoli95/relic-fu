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
    this.disconnect(true);
    this.intentionalDisconnect = false;
    this.roomCode = sanitizeRoomCode(roomCode);
    this.playerName = playerName ? sanitizePlayerName(playerName, '') : loadSavedPlayerName();

    if (this.roomCode.length < 3) {
      this.callbacks.onStatusChanged('error', 'Enter a valid 4-character Room Code.');
      return;
    }

    this.callbacks.onStatusChanged('connecting', `Connecting to room ${this.roomCode}...`);

    let chosen: TransportKind;
    if (transport === 'auto') {
      const hasLocalRelay = await this.probeLocalRelay();
      chosen = hasLocalRelay ? 'ws' : 'webrtc';
    } else {
      chosen = transport;
    }
    this.transport = chosen;

    try {
      if (chosen === 'ws') {
        this.connectWebSocket();
      } else if (typeof RTCPeerConnection === 'undefined') {
        this.callbacks.onStatusChanged('error', 'This browser lacks WebRTC. Open the link in your full browser.');
      } else {
        this.connectPeerJs();
      }
    } catch {
      this.disconnect(true);
      this.callbacks.onStatusChanged('error', 'The browser could not start the connection. Check network permissions and retry.');
    }
  }

  disconnect(silent = false): void {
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

    const timeout = setTimeout(() => {
      if (ws.readyState !== WebSocket.OPEN) {
        try {
          ws.close();
        } catch {
          // ignore
        }
      }
    }, 5000);

    ws.onopen = () => {
      clearTimeout(timeout);
      this.isConnected = true;
      this.send({
        type: 'join',
        clientId: this.clientId,
        name: this.playerName || undefined,
      });
      this.startPingLoop();
    };

    ws.onmessage = (ev) => {
      try {
        const msg = JSON.parse(String(ev.data)) as HostToPhoneMessage;
        this.handleHostMessage(msg);
      } catch {
        // ignore malformed packets
      }
    };

    ws.onclose = () => {
      clearTimeout(timeout);
      if (this.ws !== ws) return;
      this.ws = null;
      const wasConnected = this.isConnected;
      this.isConnected = false;
      this.stopPingLoop();

      if (this.intentionalDisconnect) return;

      if (wasConnected) {
        this.callbacks.onStatusChanged('connecting', 'Connection lost — reconnecting...');
        this.scheduleReconnect();
      } else {
        this.callbacks.onStatusChanged(
          'error',
          `Could not join room ${this.roomCode}. Check that the Host QR room is open.`
        );
      }
    };

    ws.onerror = () => {
      // Handled by onclose
    };
  }

  private connectPeerJs(): void {
    const hostPeerId = makeHostPeerId(this.roomCode);
    const peer = new Peer({
      debug: 0,
      // Keep PeerJS default STUN and TURN servers for restrictive mobile networks.
    });
    this.peer = peer;

    const connectTimeout = setTimeout(() => {
      if (!this.isConnected && this.peer === peer) {
        this.callbacks.onStatusChanged(
          'error',
          `Timed out finding room ${this.roomCode}. Make sure the Host room is open.`
        );
        this.disconnect(true);
      }
    }, 20_000);

    peer.once('open', () => {
      if (this.peer !== peer) return;
      const conn = peer.connect(hostPeerId, {
        reliable: true,
        serialization: 'json',
      });
      this.conn = conn;

      conn.on('open', () => {
        clearTimeout(connectTimeout);
        if (this.conn !== conn) return;
        this.isConnected = true;
        this.send({
          type: 'join',
          clientId: this.clientId,
          name: this.playerName || undefined,
        });
        this.startPingLoop();
      });

      conn.on('data', (raw) => {
        if (!raw || typeof raw !== 'object') return;
        this.handleHostMessage(raw as HostToPhoneMessage);
      });

      conn.on('close', () => {
        clearTimeout(connectTimeout);
        if (this.conn !== conn) return;
        this.conn = null;
        const wasConnected = this.isConnected;
        this.isConnected = false;
        this.stopPingLoop();

        if (this.intentionalDisconnect) return;
        if (wasConnected) {
          this.callbacks.onStatusChanged('connecting', 'Reconnecting to host...');
          this.scheduleReconnect();
        } else {
          this.callbacks.onStatusChanged('error', `Could not reach room ${this.roomCode}.`);
        }
      });

      conn.on('error', () => {
        // Handled by close/peer error
      });
    });

    peer.on('error', (err) => {
      clearTimeout(connectTimeout);
      if (this.peer !== peer || this.intentionalDisconnect) return;
      const msg =
        err.type === 'peer-unavailable'
          ? `Room ${this.roomCode} not found. Check the code on the Host screen.`
          : `Connection error: ${err.message || err.type}`;
      this.callbacks.onStatusChanged('error', msg);
    });
  }

  private handleHostMessage(msg: HostToPhoneMessage): void {
    switch (msg.type) {
      case 'welcome':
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
        const rtt = Math.max(1, Math.round(performance.now() - msg.t));
        this.callbacks.onPingMs(rtt);
        break;
      }
      case 'room_full':
        this.intentionalDisconnect = true;
        this.callbacks.onRejected(msg.reason);
        this.disconnect(true);
        break;
      case 'kicked':
        this.intentionalDisconnect = true;
        this.callbacks.onRejected(msg.reason);
        this.disconnect(true);
        break;
    }
  }

  private startPingLoop(): void {
    this.stopPingLoop();
    const doPing = () => {
      if (this.isConnected) {
        this.send({ type: 'ping', t: performance.now() });
      }
    };
    doPing();
    this.pingTimer = setInterval(doPing, 2500);
  }

  private stopPingLoop(): void {
    if (this.pingTimer) {
      clearInterval(this.pingTimer);
      this.pingTimer = null;
    }
  }

  private scheduleReconnect(): void {
    if (this.reconnectTimer || this.intentionalDisconnect) return;
    this.reconnectTimer = setTimeout(() => {
      this.reconnectTimer = null;
      if (this.intentionalDisconnect || !this.roomCode) return;
      void this.connect(this.roomCode, this.transport, this.playerName);
    }, 1800);
  }
}
