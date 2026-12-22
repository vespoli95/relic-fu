import { peerConfig } from './peerConfig';
import Peer, { DataConnection } from 'peerjs';
import QRCode from 'qrcode';
import { ArenaBuilder } from '../arena/arenaBuilder';
import { getBlessingDisplayName, RelicBlessingType } from '../arena/arenaInteractables';
import { ClassCatalog } from '../classes/classCatalog';
import { ConfigManager } from '../config/configManager';
import { AttackArchetype, ClassId } from '../config/types';
import { MatchManager, MatchState } from '../core/matchManager';
import { RgbaColor } from '../core/visualFactory';
import { RemotePhoneInputSource } from '../input/remotePhoneInputSource';
import {
  generateRoomCode,
  HapticEvent,
  HostStateSyncMessage,
  HostToPhoneMessage,
  makeHostPeerId,
  MAX_PLAYERS,
  PhoneClassInfo,
  PhoneToHostMessage,
  sanitizePlayerName,
  TransportKind,
} from './protocol';

export type RoomStatus = 'idle' | 'starting' | 'open' | 'error';

interface ConnectedPhone {
  transport: TransportKind;
  clientId: string;
  slotIndex: number;
  connected: boolean;
  send: (msg: HostToPhoneMessage) => void;
  close: () => void;
  graceTimer: ReturnType<typeof setTimeout> | null;
}

interface LanInfoResponse {
  relayAvailable?: boolean;
  wsPath?: string;
  port?: number;
  ips?: string[];
}

function rgbaToHex(c: RgbaColor): string {
  const toHex = (v: number): string =>
    Math.max(0, Math.min(255, Math.round(v * 255)))
      .toString(16)
      .padStart(2, '0');
  return `#${toHex(c.r)}${toHex(c.g)}${toHex(c.b)}`;
}

function buildPhoneClassCatalog(): PhoneClassInfo[] {
  return ClassCatalog.all.map((def) => {
    const t = def.tuning;
    return {
      id: def.id,
      name: t.displayName,
      title: t.title,
      isMelee: def.isMelee,
      isBow: def.archetype === AttackArchetype.RangedBow,
      accentHex: rgbaToHex(def.accentColor),
      primaryHex: rgbaToHex(def.primaryColor),
      weaponName: t.weaponName,
      basicAttackName: def.basicAttackName,
      basicAttackSummary: def.basicAttackSummary,
      abilityName: t.abilityName,
      abilityRoleTag: def.abilityRoleTag,
      abilityDescription: t.abilityDescription,
      abilityCooldown: t.abilityCooldown,
    };
  });
}

const RECONNECT_GRACE_MS = 15_000;
const SYNC_INTERVAL_PLAYING = 1 / 12; // 12 Hz during active play
const SYNC_INTERVAL_LOBBY = 0.5;

class PhoneRoomHostImpl {
  status: RoomStatus = 'idle';
  statusMessage = '';
  roomCode = '';
  transport: TransportKind = 'webrtc';
  lanRelayAvailable = false;
  lanIps: string[] = [];
  selectedLanIp = '';
  lanPort = 5173;
  joinUrl = '';
  localTestUrl = '';
  qrDataUrl = '';

  private ws: WebSocket | null = null;
  private peer: Peer | null = null;
  private clients = new Map<string, ConnectedPhone>();
  private inputSources = new Map<number, RemotePhoneInputSource>();
  private listeners = new Set<() => void>();
  private syncAccumulator = 0;
  private unsubMatch: (() => void) | null = null;
  private unsubConfig: (() => void) | null = null;
  private initialized = false;
  private generation = 0;

  init(): void {
    if (this.initialized) return;
    this.initialized = true;

    this.unsubMatch = MatchManager.onStateChanged(() => {
      if (MatchManager.isPaused) {
        for (const source of this.inputSources.values()) source.reset();
      }
      if (this.status === 'open') {
        this.broadcastStateSync();
      }
    });
    this.unsubConfig = ConfigManager.onConfigChanged(() => {
      if (this.status === 'open') {
        this.broadcastStateSync();
      }
    });
  }

  onToggleQr?: () => void;

  onChanged(listener: () => void): () => void {
    this.listeners.add(listener);
    return () => this.listeners.delete(listener);
  }

  private emitChanged(): void {
    for (const l of this.listeners) l();
  }

  get connectedPhoneCount(): number {
    let count = 0;
    for (const c of this.clients.values()) {
      if (c.connected) count++;
    }
    return count;
  }

  getInputSourceForSlot(slotIndex: number): RemotePhoneInputSource {
    let src = this.inputSources.get(slotIndex);
    if (!src) {
      src = new RemotePhoneInputSource(slotIndex);
      this.inputSources.set(slotIndex, src);
    }
    return src;
  }

  async openRoom(preferredTransport?: TransportKind): Promise<void> {
    this.init();
    this.closeRoom();
    const generation = this.generation;

    this.status = 'starting';
    this.statusMessage = 'Opening phone controller room...';
    this.roomCode = generateRoomCode(4);
    this.emitChanged();

    // Probe local Vite relay availability once
    const lanInfo = await this.probeLanInfo();
    if (this.generation !== generation) return;
    this.lanRelayAvailable = Boolean(lanInfo?.relayAvailable);
    this.lanIps = Array.isArray(lanInfo?.ips) ? lanInfo.ips : [];
    if (lanInfo?.port) this.lanPort = lanInfo.port;
    if (!this.selectedLanIp || !this.lanIps.includes(this.selectedLanIp)) {
      this.selectedLanIp = this.lanIps[0] ?? '';
    }

    const chosen: TransportKind =
      preferredTransport ?? (this.lanRelayAvailable ? 'ws' : 'webrtc');
    this.transport = chosen;

    // A Vite-hosted P2P room can also accept phones whose networks block ICE.
    if (this.lanRelayAvailable) await this.startWsHost();
    if (this.generation !== generation) return;
    if (this.transport === 'ws' && this.ws?.readyState === WebSocket.OPEN) {
      await this.announceLocalRoom();
      return;
    }
    this.transport = 'webrtc';
    await this.startPeerJsHost();
  }

  async switchTransport(next: TransportKind): Promise<void> {
    if (next === 'ws' && !this.lanRelayAvailable) return;
    await this.openRoom(next);
  }

  async setSelectedLanIp(ip: string): Promise<void> {
    this.selectedLanIp = ip;
    await this.refreshJoinUrlAndQr();
    this.emitChanged();
  }

  closeRoom(releaseSlots = true): void {
    this.generation++;
    if (this.ws) {
      try {
        this.ws.close();
      } catch {
        // ignore
      }
      this.ws = null;
    }
    if (this.peer) {
      try {
        this.peer.destroy();
      } catch {
        // ignore
      }
      this.peer = null;
    }

    for (const c of this.clients.values()) {
      if (c.graceTimer) clearTimeout(c.graceTimer);
      try {
        c.close();
      } catch {
        // ignore
      }
    }
    this.clients.clear();

    for (const src of this.inputSources.values()) {
      src.reset();
    }

    if (releaseSlots) {
      MatchManager.releaseAllPhoneSlots();
    }

    this.status = 'idle';
    this.statusMessage = '';
    this.qrDataUrl = '';
    this.joinUrl = '';
    this.localTestUrl = '';
    this.emitChanged();
  }

  kickSlot(slotIndex: number): void {
    for (const [clientId, client] of this.clients.entries()) {
      if (client.slotIndex === slotIndex && MatchManager.slots[slotIndex]?.phoneClientId === clientId) {
        if (client.graceTimer) clearTimeout(client.graceTimer);
        try {
          client.send({ type: 'kicked', reason: 'Removed by the host.' });
          client.close();
        } catch {
          // ignore
        }
        this.clients.delete(clientId);
        this.inputSources.get(slotIndex)?.reset();
        MatchManager.releasePhoneSlot(clientId);
        this.emitChanged();
        return;
      }
    }
    // Fallback if slot had stale phone metadata
    MatchManager.forceClearPhoneSlot(slotIndex);
    this.emitChanged();
  }

  sendHaptic(slotIndex: number, event: HapticEvent): void {
    if (this.status !== 'open') return;
    for (const c of this.clients.values()) {
      if (c.slotIndex === slotIndex && c.connected) {
        c.send({ type: 'haptic', event });
      }
    }
  }

  broadcastHaptic(event: HapticEvent): void {
    if (this.status !== 'open') return;
    for (const c of this.clients.values()) {
      if (c.connected) {
        c.send({ type: 'haptic', event });
      }
    }
  }

  update(unscaledDt: number): void {
    if (this.status !== 'open' || this.clients.size === 0) return;
    this.syncAccumulator += unscaledDt;
    const interval =
      MatchManager.state === MatchState.Playing || MatchManager.state === MatchState.Countdown
        ? SYNC_INTERVAL_PLAYING
        : SYNC_INTERVAL_LOBBY;
    if (this.syncAccumulator >= interval) {
      this.syncAccumulator = 0;
      this.broadcastStateSync();
    }
  }

  private async probeLanInfo(): Promise<LanInfoResponse | null> {
    const controller = new AbortController();
    const timer = setTimeout(() => controller.abort(), 1100);
    try {
      const res = await fetch('/api/lan-info', {
        cache: 'no-store',
        signal: controller.signal,
      });
      if (!res.ok) return null;
      const data = (await res.json()) as LanInfoResponse;
      return data;
    } catch {
      return null;
    } finally {
      clearTimeout(timer);
    }
  }

  private async startWsHost(): Promise<void> {
    const generation = this.generation;
    const wsProto = window.location.protocol === 'https:' ? 'wss:' : 'ws:';
    const wsUrl = `${wsProto}//${window.location.host}/ws-relay?room=${encodeURIComponent(this.roomCode)}&role=host`;

    try {
      const ws = new WebSocket(wsUrl);
      this.ws = ws;

      await new Promise<void>((resolve, reject) => {
        const timeout = setTimeout(() => reject(new Error('Local relay connection timed out')), 4000);
        ws.onopen = () => {
          clearTimeout(timeout);
          resolve();
        };
        ws.onerror = () => {
          clearTimeout(timeout);
          reject(new Error('Failed to connect to local WebSocket relay'));
        };
      });

      if (this.ws !== ws) return;
      ws.onmessage = (ev) => {
        if (this.ws !== ws) return;
        try {
          const msg = JSON.parse(String(ev.data)) as {
            _relayEvent?: string;
            from?: string;
            payload?: PhoneToHostMessage;
          };
          if (!msg || typeof msg.from !== 'string') return;
          const clientId = msg.from;

          if (msg._relayEvent === 'client_connected') {
            // Wait for explicit 'join' message with preferred name
            return;
          }
          if (msg._relayEvent === 'client_disconnected') {
            if (this.clients.get(clientId)?.transport === 'ws') this.handleClientDisconnect(clientId);
            return;
          }
          if (msg._relayEvent === 'message' && msg.payload) {
            this.handleClientMessage(
              'ws', clientId,
              msg.payload,
              (out) => {
                if (this.ws && this.ws.readyState === WebSocket.OPEN) {
                  this.ws.send(JSON.stringify({ to: clientId, payload: out }));
                }
              },
              () => {
                // Relay closes socket when client receives kicked
              }
            );
          }
        } catch {
          // ignore malformed frames
        }
      };

      ws.onclose = () => {
        if (this.ws !== ws) return;
        this.ws = null;
        for (const client of this.clients.values()) {
          if (client.transport === 'ws') this.handleClientDisconnect(client.clientId);
        }
        if (this.transport === 'ws') {
          this.status = 'error';
          this.statusMessage = 'Local Wi-Fi relay disconnected. Click Reopen Room.';
          this.emitChanged();
        }
      };
    } catch (err) {
      if (generation !== this.generation) return;
      this.ws?.close();
      this.ws = null;
      console.warn('[PhoneRoomHost] Local relay unavailable:', err);
    }
  }

  private async announceLocalRoom(): Promise<void> {
    this.transport = 'ws';
    this.status = 'open';
    this.statusMessage = 'Local Wi-Fi Relay Active (Ultra-Low Latency)';
    await this.refreshJoinUrlAndQr();
    this.emitChanged();
  }

  private async startPeerJsHost(): Promise<void> {
    const generation = this.generation;
    const peerId = makeHostPeerId(this.roomCode);
    try {
      const config = await peerConfig();
      if (generation !== this.generation) return;
      const peer = new Peer(peerId, {
        debug: 0,
        config,
      });
      this.peer = peer;

      await new Promise<void>((resolve, reject) => {
        const timeout = setTimeout(
          () => reject(new Error('Could not reach WebRTC signaling server')),
          9000
        );
        peer.once('open', () => {
          clearTimeout(timeout);
          resolve();
        });
        peer.once('error', (err) => {
          clearTimeout(timeout);
          reject(err);
        });
      });

      if (this.peer !== peer) return;
      peer.on('connection', (conn: DataConnection) => {
        let boundClientId: string | undefined;
        const close = () => conn.close();
        const isCurrent = () => boundClientId && this.clients.get(boundClientId)?.close === close;

        conn.on('data', (raw) => {
          const msg = raw as PhoneToHostMessage;
          if (!msg || typeof msg !== 'object' || typeof msg.type !== 'string') return;
          if (this.peer !== peer) return;
          if (!boundClientId && msg.type === 'join' && msg.clientId) {
            boundClientId = msg.clientId;
          } else if (!boundClientId || !isCurrent()) return;
          this.handleClientMessage(
            'webrtc', boundClientId,
            msg,
            (out) => {
              if (conn.open) conn.send(out);
            },
            close
          );
        });

        // An old channel can close after a reload already reclaimed this slot.
        const disconnected = () => {
          if (boundClientId && isCurrent()) this.handleClientDisconnect(boundClientId);
        };
        conn.on('close', disconnected);
        conn.on('error', disconnected);
      });

      peer.on('disconnected', () => {
        if (this.peer === peer && !peer.destroyed) {
          try {
            peer.reconnect();
          } catch {
            // ignore
          }
        }
      });

      peer.on('error', (err) => {
        if (this.peer === peer && this.status === 'open') {
          this.statusMessage = `P2P notice: ${err.message || err.type}`;
          this.emitChanged();
        }
      });

      this.status = 'open';
      this.statusMessage = 'Online P2P WebRTC Ready (Works on GitHub Pages & Wi-Fi)';
      await this.refreshJoinUrlAndQr();
      this.emitChanged();
    } catch (err) {
      if (generation !== this.generation) return;
      this.peer?.destroy();
      this.peer = null;
      if (this.ws?.readyState === WebSocket.OPEN) return this.announceLocalRoom();
      this.status = 'error';
      const detail = err instanceof Error ? err.message : String(err);
      this.statusMessage = `Unable to open room: ${detail}`;
      this.emitChanged();
    }
  }

  private async refreshJoinUrlAndQr(): Promise<void> {
    const fallback = this.transport === 'webrtc' && this.ws?.readyState === WebSocket.OPEN ? '&fallback=ws' : '';
    const query = `?room=${encodeURIComponent(this.roomCode)}&t=${this.transport}${fallback}`;
    const localResolved = new URL(`./controller.html${query}`, window.location.href).toString();
    this.localTestUrl = localResolved;

    // If running locally on localhost/127.0.0.1 and we discovered a LAN IPv4, point the QR code to that LAN IP!
    const hostName = window.location.hostname;
    const isLoopback = hostName === 'localhost' || hostName === '127.0.0.1' || hostName === '[::1]';
    if (isLoopback && this.selectedLanIp) {
      const u = new URL(localResolved);
      u.hostname = this.selectedLanIp;
      if (this.lanPort && !u.port) {
        u.port = String(this.lanPort);
      }
      this.joinUrl = u.toString();
    } else {
      this.joinUrl = localResolved;
    }

    try {
      this.qrDataUrl = await QRCode.toDataURL(this.joinUrl, {
        width: 280,
        margin: 4,
        errorCorrectionLevel: 'M',
        color: {
          dark: '#101421',
          light: '#fff9ea',
        },
      });
    } catch {
      this.qrDataUrl = '';
    }
  }

  private handleClientMessage(
    transport: TransportKind,
    clientId: string,
    msg: PhoneToHostMessage,
    send: (out: HostToPhoneMessage) => void,
    close: () => void
  ): void {
    if (msg.type === 'ping') {
      send({ type: 'pong', t: msg.t });
      return;
    }

    if (msg.type === 'join') {
      const existing = this.clients.get(clientId);
      if (existing && existing.graceTimer) {
        clearTimeout(existing.graceTimer);
        existing.graceTimer = null;
      }

      const slotIndex = MatchManager.assignPhoneToSlot(clientId, msg.name);
      if (slotIndex === null) {
        send({
          type: 'room_full',
          reason: `All ${MAX_PLAYERS} fighter slots are currently occupied.`,
        });
        return;
      }

      const client: ConnectedPhone = {
        transport,
        clientId,
        slotIndex,
        connected: true,
        send,
        close,
        graceTimer: null,
      };
      this.clients.set(clientId, client);
      if (existing && existing.close !== close) existing.close();
      this.getInputSourceForSlot(slotIndex).reset();

      const slot = MatchManager.slots[slotIndex];
      send({
        type: 'welcome',
        roomCode: this.roomCode,
        slotIndex,
        maxPlayers: MAX_PLAYERS,
        name: slot.name,
        classId: slot.selectedClass,
        teamIndex: slot.teamIndex,
        teamMode: ConfigManager.current.match.teamMode,
        ready: Boolean(slot.phoneReady),
        matchState: MatchManager.state,
        classes: buildPhoneClassCatalog(),
      });

      this.sendStateSyncToClient(client);
      this.emitChanged();
      return;
    }

    const client = this.clients.get(clientId);
    if (!client?.connected || client.transport !== transport || MatchManager.slots[client.slotIndex].phoneClientId !== clientId) return;

    if (msg.type === 'input') {
      if (MatchManager.isPaused || MatchManager.showingResults) return;
      this.getInputSourceForSlot(client.slotIndex).applyPacket(msg);
      return;
    }

    if (msg.type === 'lobby_action') {
      const slotIndex = client.slotIndex;
      if (MatchManager.showingResults && msg.action !== 'toggle_ready') return;
      switch (msg.action) {
        case 'toggle_qr':
          if (MatchManager.state === MatchState.Lobby) this.onToggleQr?.();
          return;
        case 'pause':
        case 'resume':
          if (MatchManager.isMatchInProgress && MatchManager.isPaused !== (msg.action === 'pause')) {
            MatchManager.setTuningMenuOpen(msg.action === 'pause');
          }
          return;
        case 'set_class':
          if (typeof msg.classId === 'number') {
            MatchManager.setSlotClass(slotIndex, msg.classId as ClassId);
          }
          break;
        case 'cycle_class':
          MatchManager.cycleSlotClass(slotIndex, msg.delta && msg.delta < 0 ? -1 : 1);
          break;
        case 'toggle_team':
          MatchManager.toggleSlotTeam(slotIndex);
          break;
        case 'toggle_ready':
          MatchManager.togglePhoneReady(slotIndex);
          break;
        case 'set_name':
          if (typeof msg.name === 'string') {
            const clean = sanitizePlayerName(msg.name, `Phone P${slotIndex + 1}`);
            MatchManager.setSlotName(slotIndex, clean);
          }
          break;
        case 'request_start':
          if (MatchManager.state === MatchState.Lobby) {
            MatchManager.startNewMatch();
          }
          break;
      }
      this.broadcastStateSync();
      this.emitChanged();
    }
  }

  private handleClientDisconnect(clientId: string): void {
    const client = this.clients.get(clientId);
    if (!client || !client.connected) return;

    client.connected = false;
    this.inputSources.get(client.slotIndex)?.reset();
    MatchManager.setPhoneConnectionState(clientId, false);
    this.emitChanged();

    if (client.graceTimer) clearTimeout(client.graceTimer);
    client.graceTimer = setTimeout(() => {
      const cur = this.clients.get(clientId);
      if (cur === client && !cur.connected) {
        this.clients.delete(clientId);
        if (MatchManager.slots[cur.slotIndex].phoneClientId !== clientId) return;
        this.inputSources.get(cur.slotIndex)?.reset();
        MatchManager.releasePhoneSlot(clientId);
        this.emitChanged();
      }
    }, RECONNECT_GRACE_MS);
  }

  private broadcastStateSync(): void {
    for (const c of this.clients.values()) {
      if (c.connected) {
        this.sendStateSyncToClient(c);
      }
    }
  }

  private sendStateSyncToClient(client: ConnectedPhone): void {
    const slot = MatchManager.slots[client.slotIndex];
    if (!slot) return;

    const fighter = MatchManager.fighters.find((f) => f.slotIndex === client.slotIndex) ?? null;
    const joinedCount = MatchManager.slots.filter((s) => s.isJoined).length;
    const connectedPhones = MatchManager.connectedPhones;
    const readyPhoneCount = connectedPhones.filter((s) => s.phoneReady).length;

    const payload: HostStateSyncMessage = {
      type: 'state_sync',
      matchState: MatchManager.state,
      roundNumber: MatchManager.roundNumber,
      nextRoundIn: MatchManager.state === MatchState.Standings ? Math.ceil(MatchManager.countdownRemaining) : undefined,
      arenaName: ArenaBuilder.currentArenaName,
      banner: MatchManager.statusBanner,
      teamMode: ConfigManager.current.match.teamMode,
      slotIndex: slot.slotIndex,
      name: slot.name,
      classId: slot.selectedClass,
      teamIndex: slot.teamIndex,
      ready: Boolean(slot.phoneReady),
      wonRound: MatchManager.state === MatchState.RoundOver
        ? MatchManager.standings.find(row => row.slotIndex === slot.slotIndex)?.wonRound
        : undefined,
      wins: slot.wins,
      standings: MatchManager.showingResults ? MatchManager.standings : undefined,
      pointsToWin: ConfigManager.current.match.pointsToWin,
      alive: fighter ? fighter.isAlive : true,
      hp: fighter ? fighter.currentHealth : ConfigManager.current.combat.fighterMaxHealth,
      maxHp: fighter ? fighter.maxHealth : ConfigManager.current.combat.fighterMaxHealth,
      primaryCd: fighter ? fighter.primaryCooldownNormalized : 0,
      abilityCd: fighter ? fighter.abilityCooldownNormalized : 0,
      abilityActiveRem: fighter ? fighter.abilityActiveSecondsRemaining : 0,
      dashCd: fighter ? fighter.dashCooldownNormalized : 0,
      chargeNorm: fighter ? fighter.chargeNormalized : 0,
      isAirborne: fighter ? fighter.isAirborne : false,
      blessing:
        fighter && fighter.activeBlessing !== RelicBlessingType.None
          ? getBlessingDisplayName(fighter.activeBlessing)
          : '',
      joinedCount,
      readyPhoneCount,
      connectedPhoneCount: connectedPhones.length,
      paused: MatchManager.isPaused,
      lobbyAutoStartSec: Math.max(0, Math.ceil(MatchManager.lobbyAutoStartRemaining)),
    };

    client.send(payload);
  }

  dispose(): void {
    this.closeRoom(false);
    this.unsubMatch?.();
    this.unsubConfig?.();
  }
}

export const PhoneRoomHost = new PhoneRoomHostImpl();
