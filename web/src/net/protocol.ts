import type { Standing } from '../core/scoring';
export const MAX_PLAYERS = 8;
export const PEER_ID_PREFIX = 'relicfu-room-';

export type TransportKind = 'ws' | 'webrtc';

export type HapticEvent =
  | 'hit'
  | 'ko'
  | 'kill'
  | 'deflect'
  | 'dash'
  | 'ability'
  | 'round_start'
  | 'round_win';

export interface PhoneClassInfo {
  id: number;
  name: string;
  title: string;
  isMelee: boolean;
  isBow: boolean;
  accentHex: string;
  primaryHex: string;
  weaponName: string;
  basicAttackName: string;
  basicAttackSummary: string;
  abilityName: string;
  abilityRoleTag: string;
  abilityDescription: string;
  abilityCooldown: number;
}

export interface PhoneInputPayload {
  type: 'input';
  seq: number;
  moveX: number;
  moveZ: number;
  aimX: number;
  aimZ: number;
  attackHeld: boolean;
  attackPressed?: boolean;
  attackReleased?: boolean;
  jumpPressed?: boolean;
  dashPressed?: boolean;
  abilityPressed?: boolean;
}

export interface PhoneJoinMessage {
  type: 'join';
  clientId: string;
  name?: string;
}

export interface PhoneLobbyActionMessage {
  type: 'lobby_action';
  action:
    | 'set_class'
    | 'cycle_class'
    | 'toggle_team'
    | 'toggle_qr'
    | 'pause'
    | 'resume'
    | 'toggle_ready'
    | 'set_name'
    | 'request_start';
  classId?: number;
  delta?: number;
  name?: string;
}

export interface PhonePingMessage {
  type: 'ping';
  t: number;
}

export type PhoneToHostMessage =
  | PhoneJoinMessage
  | PhoneInputPayload
  | PhoneLobbyActionMessage
  | PhonePingMessage;

export interface HostWelcomeMessage {
  type: 'welcome';
  roomCode: string;
  slotIndex: number;
  maxPlayers: number;
  name: string;
  classId: number;
  teamIndex: number;
  teamMode: boolean;
  ready: boolean;
  matchState: string;
  classes: PhoneClassInfo[];
}

export interface HostStateSyncMessage {
  type: 'state_sync';
  matchState: string;
  roundNumber: number;
  nextRoundIn?: number;
  arenaName: string;
  banner: string;
  teamMode: boolean;
  slotIndex: number;
  name: string;
  classId: number;
  teamIndex: number;
  ready: boolean;
  wonRound?: boolean;
  wins: number;
  standings?: Standing[];
  pointsToWin: number;
  alive: boolean;
  hp: number;
  maxHp: number;
  primaryCd: number;
  abilityCd: number;
  abilityActiveRem: number;
  dashCd: number;
  chargeNorm: number;
  isAirborne: boolean;
  blessing: string;
  joinedCount: number;
  readyPhoneCount: number;
  connectedPhoneCount: number;
  paused: boolean;
  lobbyAutoStartSec: number;
}

export interface HostHapticMessage {
  type: 'haptic';
  event: HapticEvent;
}

export interface HostRoomFullMessage {
  type: 'room_full';
  reason: string;
}

export interface HostKickedMessage {
  type: 'kicked';
  reason: string;
}

export interface HostPongMessage {
  type: 'pong';
  t: number;
}

export type HostToPhoneMessage =
  | HostWelcomeMessage
  | HostStateSyncMessage
  | HostHapticMessage
  | HostRoomFullMessage
  | HostKickedMessage
  | HostPongMessage;

// Avoid ambiguous characters (0/O, 1/I/L) so manual code entry is effortless
const ROOM_ALPHABET = 'ABCDEFGHJKMNPQRSTUVWXYZ23456789';

export function generateRoomCode(length = 4): string {
  let out = '';
  for (let i = 0; i < length; i++) {
    out += ROOM_ALPHABET[Math.floor(Math.random() * ROOM_ALPHABET.length)];
  }
  return out;
}

export function sanitizeRoomCode(raw: string): string {
  return raw
    .toUpperCase()
    .replace(/[^A-Z0-9]/g, '')
    .slice(0, 6);
}

export function sanitizePlayerName(raw: string, fallback: string): string {
  const cleaned = raw.replace(/[^\w\s\-'.!]/g, '').trim().slice(0, 14);
  return cleaned.length > 0 ? cleaned : fallback;
}

export function makeHostPeerId(roomCode: string): string {
  return `${PEER_ID_PREFIX}${sanitizeRoomCode(roomCode)}`;
}
