import { rankStandings, Standing, totalPoints } from './scoring';
import * as THREE from 'three';
import { ArenaBuilder } from '../arena/arenaBuilder';
import { RelicShrine } from '../arena/arenaInteractables';
import { SfxType, SoundFX } from '../audio/soundFX';
import { ClassCatalog } from '../classes/classCatalog';
import { CombatProjectile } from '../combat/combatProjectile';
import { FighterController, resolveFighterSeparation } from '../combat/fighterController';
import { HazardZone } from '../combat/hazardZone';
import { ConfigManager } from '../config/configManager';
import { ClassId } from '../config/types';
import { BotInputSource } from '../input/botInputSource';
import { Gamepads, PadBinding } from '../input/gamepads';
import { HumanInputSource } from '../input/humanInputSource';
import { IInputSource } from '../input/types';
import { PhoneRoomHost } from '../net/phoneRoomHost';
import { MAX_PLAYERS, sanitizePlayerName } from '../net/protocol';
import { FloatingTextOverlay } from '../ui/floatingTextOverlay';
import { CameraRig } from './cameraRig';
import { VisualFactory } from './visualFactory';

export enum MatchState {
  Lobby = 'Lobby',
  Countdown = 'Countdown',
  Playing = 'Playing',
  RoundOver = 'RoundOver',
  Standings = 'Standings',
  MatchOver = 'MatchOver',
}

export type SlotControlType = 'human' | 'bot' | 'phone' | 'gamepad';

export interface PlayerSlotSetup {
  slotIndex: number;
  name: string;
  controlType: SlotControlType;
  isBot: boolean;
  isJoined: boolean;
  teamIndex: number;
  selectedClass: ClassId;
  classPicked: boolean;
  wins: number;
  outlasted: number;
  matchKills: number;
  matchDeflects: number;
  pad?: PadBinding;
  phoneClientId?: string;
  phoneConnected?: boolean;
  phoneReady?: boolean;
}

function randomClass(): ClassId {
  const enabled = ClassCatalog.all.filter((fighter) => fighter.tuning.enabled);
  const pool = enabled.length ? enabled : ClassCatalog.all;
  return pool[Math.floor(Math.random() * pool.length)].id;
}

function resetClass(slot: PlayerSlotSetup): void {
  slot.selectedClass = randomClass();
  slot.classPicked = false;
}

class MatchManagerImpl {
  private scene: THREE.Scene | null = null;
  private listeners = new Set<() => void>();

  state: MatchState = MatchState.Lobby;
  roundTimerRemaining = 0;
  countdownRemaining = 0;
  lobbyAutoStartRemaining = 0;
  currentSuddenDeathRadius = 99;
  statusBanner = 'CHOOSE YOUR MYSTICAL CLASS';
  killFeedText = '';
  roundNumber = 0;
  timeScale = 0.72;

  readonly slots: PlayerSlotSetup[] = [];
  readonly fighters: FighterController[] = [];

  private isTuningMenuOpen = false;
  private hitStopTimer = 0;
  private slowMoTimer = 0;
  private shrineSpawnTimer = 0;
  private killFeedTimer = 0;
  private lastCountdownTick = 0;
  private lastLobbyAutoStartTick = 0;
  standings: Standing[] = [];
  private readonly knockoutTimes = new Map<number, number>();
  private roundEndTimer = 0;
  private pendingMatchFinished = false;
  private pendingWinnerHeadline = '';
  private elapsedScaled = 0;

  init(scene: THREE.Scene): void {
    this.scene = scene;
    this.initializeDefaultSlots();
    ConfigManager.onConfigChanged(() => this.refreshTimeScale());
    this.refreshTimeScale();
  }

  onStateChanged(listener: () => void): () => void {
    this.listeners.add(listener);
    return () => this.listeners.delete(listener);
  }

  private emitStateChanged(): void {
    for (const l of this.listeners) l();
  }

  get isGameplayActive(): boolean {
    return this.state === MatchState.Playing && !this.isTuningMenuOpen;
  }

  get isSuddenDeath(): boolean {
    return this.state === MatchState.Playing && this.roundTimerRemaining <= 0;
  }

  get isPaused(): boolean {
    return this.isTuningMenuOpen;
  }

  get showingResults(): boolean {
    return this.state === MatchState.Standings || this.state === MatchState.MatchOver;
  }

  get connectedPhones(): PlayerSlotSetup[] {
    return this.slots.filter(s => s.isJoined && s.controlType === 'phone' && s.phoneConnected);
  }

  continueFromResults(): void {
    if (this.state !== MatchState.MatchOver || this.isPaused || this.connectedPhones.some(s => !s.phoneReady)) return;
    this.startNewMatch();
  }

  get isMatchInProgress(): boolean {
    return (
      this.state === MatchState.Countdown ||
      this.state === MatchState.Playing ||
      this.state === MatchState.RoundOver
    );
  }

  initializeDefaultSlots(): void {
    this.slots.length = 0;
    const botCount = ConfigManager.current.match.botCount;
    for (let i = 0; i < MAX_PLAYERS; i++) {
      const joined = i > 0 && i <= botCount;
      this.slots.push({
        slotIndex: i,
        name: joined ? `Bot ${i}` : 'Open Slot',
        controlType: 'bot',
        isBot: true,
        isJoined: joined,
        teamIndex: i % 2,
        selectedClass: randomClass(),
        classPicked: false,
        wins: 0,
        outlasted: 0,
        matchKills: 0,
        matchDeflects: 0,
      });
    }
    this.emitStateChanged();
  }

  setTuningMenuOpen(open: boolean): void {
    this.isTuningMenuOpen = open;
    this.refreshTimeScale();
    this.emitStateChanged();
  }

  private refreshTimeScale(): void {
    const basePace = Math.max(0.35, Math.min(1.5, ConfigManager.current.match.gamePaceScale));
    if (this.isTuningMenuOpen) {
      this.timeScale = 0;
    } else if (this.hitStopTimer > 0) {
      this.timeScale = 0.05;
    } else if (this.slowMoTimer > 0) {
      this.timeScale = Math.min(ConfigManager.current.match.finalKillSlowMoScale, basePace);
    } else {
      this.timeScale = basePace;
    }
  }

  cycleSlotClass(slotIndex: number, delta: number): void {
    if (slotIndex < 0 || slotIndex >= this.slots.length) return;
    const count = ClassCatalog.all.length;
    const next = (this.slots[slotIndex].selectedClass + delta + count) % count;
    this.setSlotClass(slotIndex, next as ClassId);
  }

  setSlotClass(slotIndex: number, classId: ClassId): void {
    if (slotIndex < 0 || slotIndex >= this.slots.length) return;
    const clamped = ((Math.round(classId) % ClassCatalog.all.length) + ClassCatalog.all.length) % ClassCatalog.all.length;
    this.slots[slotIndex].classPicked = true;
    if (this.slots[slotIndex].selectedClass === clamped) return;
    this.slots[slotIndex].selectedClass = clamped as ClassId;
    this.emitStateChanged();
  }

  setSlotName(slotIndex: number, name: string): void {
    if (slotIndex < 0 || slotIndex >= this.slots.length) return;
    this.slots[slotIndex].name = sanitizePlayerName(name, `Player ${slotIndex + 1}`);
    this.emitStateChanged();
  }

  toggleSlotTeam(slotIndex: number): void {
    if (slotIndex < 0 || slotIndex >= this.slots.length) return;
    this.slots[slotIndex].teamIndex = 1 - this.slots[slotIndex].teamIndex;
    this.emitStateChanged();
  }

  private randomPlayerName(): string {
    const names = ['Ember', 'Rune', 'Frost', 'Ash', 'Raven', 'Bolt', 'Sage', 'Luna',
      'Flint', 'Wolf', 'Ivy', 'Nova', 'Onyx', 'Echo', 'Storm', 'Hawk']
      .filter(name => !this.slots.some(s => s.isJoined && s.name.toLowerCase() === name.toLowerCase()));
    return names[Math.floor(Math.random() * names.length)];
  }

  joinGamepad(device: Gamepad): number | null {
    if (this.state !== MatchState.Lobby || this.slots.some(s => s.pad?.index === device.index)) return null;
    const slot = this.slots.find(s => !s.isJoined);
    if (!slot) return null;
    resetClass(slot);
    slot.name = this.randomPlayerName();
    slot.pad = { index: device.index, id: device.id };
    slot.controlType = 'gamepad';
    slot.isBot = false;
    slot.isJoined = true;
    this.emitStateChanged();
    Gamepads.rumble(slot.pad, 0.2, 0.4, 100);
    return slot.slotIndex;
  }

  toggleSlotMode(slotIndex: number): void {
    if (slotIndex < 0 || slotIndex >= this.slots.length) return;
    const slot = this.slots[slotIndex];
    if (slot.controlType === 'phone') {
      PhoneRoomHost.kickSlot(slotIndex);
      return;
    }

    if (slot.pad) {
      this.removeSlot(slotIndex);
      return;
    }
    if (slotIndex === 0) {
      // Allow Host (Slot 1) to toggle between Local Keyboard/Mouse and Open (for all-phone TV play!)
      if (slot.isJoined && slot.controlType === 'human') {
        resetClass(slot);
        slot.isJoined = false;
        slot.controlType = 'bot';
        slot.isBot = true;
        slot.name = 'Open Slot';
      } else {
        slot.isJoined = true;
        slot.controlType = 'human';
        slot.isBot = false;
        slot.name = 'Player 1';
      }
      this.emitStateChanged();
      return;
    }

    if (!slot.isJoined) {
      slot.isJoined = true;
      slot.controlType = 'bot';
      slot.isBot = true;
      slot.name = `Bot ${slotIndex}`;
    } else if (slot.controlType === 'bot') {
      slot.controlType = 'human';
      slot.isBot = false;
      slot.name = `Player ${slotIndex + 1}`;
    } else {
      slot.controlType = 'bot';
      slot.isBot = true;
      slot.name = `Bot ${slotIndex}`;
    }
    this.emitStateChanged();
  }

  removeSlot(slotIndex: number): void {
    if (slotIndex < 0 || slotIndex >= this.slots.length) return;
    const slot = this.slots[slotIndex];
    if (slot.controlType === 'phone') {
      PhoneRoomHost.kickSlot(slotIndex);
      return;
    }
    resetClass(slot);
    slot.pad = undefined;
    slot.isJoined = false;
    slot.controlType = 'bot';
    slot.isBot = true;
    slot.name = 'Open Slot';
    this.emitStateChanged();
  }

  addBotToFirstOpenSlot(): number | null {
    const target =
      this.slots.find((s) => !s.isJoined && s.slotIndex > 0) ??
      this.slots.find((s) => !s.isJoined);
    if (!target) return null;
    target.isJoined = true;
    target.controlType = 'bot';
    target.isBot = true;
    target.name = target.slotIndex === 0 ? 'Bot 1' : `Bot ${target.slotIndex}`;
    this.emitStateChanged();
    return target.slotIndex;
  }

  /**
   * Frees all non-phone slots (including Slot 1) so up to 8 phones can join directly on a TV/monitor.
   */
  enableAllPhonesMode(): void {
    for (const slot of this.slots) {
      if (slot.controlType === 'phone' && slot.isJoined) continue;
      slot.pad = undefined;
      resetClass(slot);
      slot.isJoined = false;
      slot.controlType = 'bot';
      slot.isBot = true;
      slot.name = 'Open Slot';
      slot.phoneClientId = undefined;
      slot.phoneConnected = undefined;
      slot.phoneReady = undefined;
    }
    this.emitStateChanged();
  }

  assignPhoneToSlot(clientId: string, preferredName?: string): number | null {
    // 1. Reconnect to existing slot owned by this clientId
    const existing = this.slots.find((s) => s.phoneClientId === clientId);
    if (existing) {
      existing.phoneConnected = true;
      existing.isJoined = true;
      existing.controlType = 'phone';
      existing.isBot = false;
      if (preferredName && preferredName.trim().length > 0) {
        existing.name = sanitizePlayerName(preferredName, existing.name);
      }
      this.emitStateChanged();
      return existing.slotIndex;
    }

    // 2. Find best available slot:
    //    Priority A: First open (unjoined) slot (starts at P1 when Slot 0 is open, or P2..P8 when Host KB occupies Slot 0)
    //    Priority B: AI Bot slot (prefer 1..7 first, then 0)
    //    Priority C: Disconnected phone slot
    let target: PlayerSlotSetup | undefined =
      this.slots.find((s) => !s.isJoined) ??
      this.slots.find((s) => s.controlType === 'bot' && s.slotIndex > 0) ??
      this.slots.find((s) => s.controlType === 'bot') ??
      this.slots.find((s) => s.controlType === 'phone' && !s.phoneConnected);

    // Priority D: If 7 phones already occupy slots 1..7 and an 8th phone scans the QR code,
    // allow it to take Slot 0 in Lobby so up to 8 phones can always play together!
    if (!target && this.state === MatchState.Lobby) {
      const slot0 = this.slots[0];
      if (slot0 && slot0.controlType === 'human') {
        target = slot0;
      }
    }

    if (!target) return null;

    if (this.state === MatchState.Lobby) resetClass(target);
    target.isJoined = true;
    target.controlType = 'phone';
    target.isBot = false;
    target.phoneClientId = clientId;
    target.phoneConnected = true;
    target.phoneReady = false;
    target.name = sanitizePlayerName(preferredName ?? '', this.randomPlayerName());

    this.emitStateChanged();
    return target.slotIndex;
  }

  setPhoneConnectionState(clientId: string, connected: boolean): void {
    const slot = this.slots.find((s) => s.phoneClientId === clientId);
    if (!slot) return;
    slot.phoneConnected = connected;
    if (!connected) slot.phoneReady = false;
    this.emitStateChanged();
  }

  togglePhoneReady(slotIndex: number): void {
    const slot = this.slots[slotIndex];
    if (!slot || !slot.phoneConnected || slot.controlType !== 'phone') return;
    if (this.state !== MatchState.Lobby && this.state !== MatchState.MatchOver) return;
    slot.phoneReady = !slot.phoneReady;
    this.emitStateChanged();
  }

  releasePhoneSlot(clientId: string): void {
    const slot = this.slots.find((s) => s.phoneClientId === clientId);
    if (!slot) return;
    this.forceClearPhoneSlot(slot.slotIndex);
  }

  forceClearPhoneSlot(slotIndex: number): void {
    const slot = this.slots[slotIndex];
    if (!slot) return;
    slot.phoneClientId = undefined;
    slot.phoneConnected = undefined;
    slot.phoneReady = undefined;
    if (this.state !== MatchState.Lobby) {
      // A lost controller must not leave the next round without an opponent.
      slot.controlType = 'bot';
      slot.isBot = true;
      slot.name = `Bot P${slotIndex + 1}`;
      this.emitStateChanged();
      return;
    }
    resetClass(slot);
    slot.isJoined = false;
    slot.controlType = 'bot';
    slot.isBot = true;
    slot.name = 'Open Slot';
    this.emitStateChanged();
  }

  releaseAllPhoneSlots(): void {
    let changed = false;
    for (const slot of this.slots) {
      if (slot.controlType === 'phone') {
        resetClass(slot);
        slot.phoneClientId = undefined;
        slot.phoneConnected = undefined;
        slot.phoneReady = undefined;
        slot.isJoined = false;
        slot.controlType = 'bot';
        slot.isBot = true;
        slot.name = 'Open Slot';
        changed = true;
      }
    }
    if (changed) this.emitStateChanged();
  }

  startNewMatch(): void {
    if (this.isPaused) return;
    const joined = this.slots.filter((s) => s.isJoined);
    if (joined.length < 2) return;

    this.lobbyAutoStartRemaining = 0;
    this.lastLobbyAutoStartTick = 0;
    for (const s of this.slots) {
      s.wins = 0;
      s.outlasted = 0;
      s.matchKills = 0;
      s.matchDeflects = 0;
    }
    this.standings = [];
    this.roundNumber = 0;
    this.startNextRound();
  }

  returnToLobby(): void {
    this.slowMoTimer = 0;
    this.hitStopTimer = 0;
    this.lobbyAutoStartRemaining = 0;
    this.lastLobbyAutoStartTick = 0;
    this.refreshTimeScale();
    this.clearRoundEntities();
    this.state = MatchState.Lobby;
    this.statusBanner = 'CHOOSE YOUR MYSTICAL CLASS';
    this.killFeedText = '';
    for (const s of this.slots) {
      if (!s.classPicked) resetClass(s);
      if (s.controlType === 'phone') {
        s.phoneReady = false;
      }
    }
    this.emitStateChanged();
  }

  private startNextRound(afterStandings = false): void {
    this.knockoutTimes.clear();
    for (const s of this.slots) s.phoneReady = false;
    this.slowMoTimer = 0;
    this.hitStopTimer = 0;
    this.refreshTimeScale();
    this.clearRoundEntities();

    this.roundNumber++;
    ArenaBuilder.buildArena(this.roundNumber);
    this.spawnFighters();

    const matchCfg = ConfigManager.current.match;
    const arenaCfg = ConfigManager.current.arena;
    this.roundTimerRemaining = matchCfg.roundTimeSeconds;
    this.shrineSpawnTimer = matchCfg.shrineSpawnInterval * 0.65;
    this.currentSuddenDeathRadius = Math.max(arenaCfg.arenaWidth, arenaCfg.arenaDepth) * 0.65;
    ArenaBuilder.updateSuddenDeathVisual(false, this.currentSuddenDeathRadius);

    if (afterStandings) {
      this.beginPlay();
      return;
    }
    this.state = MatchState.Countdown;
    this.countdownRemaining = matchCfg.roundStartCountdown;
    this.lastCountdownTick = Math.ceil(this.countdownRemaining);
    this.statusBanner = `ROUND ${this.roundNumber} • ${ArenaBuilder.currentArenaName.toUpperCase()}`;
    this.emitStateChanged();
  }

  private beginPlay(): void {
    this.countdownRemaining = 0;
    SoundFX.play(SfxType.Ability, 0.65);
    this.state = MatchState.Playing;
    this.statusBanner = '';
    PhoneRoomHost.broadcastHaptic('round_start');
    this.emitStateChanged();
  }

  private spawnFighters(): void {
    if (!this.scene) return;
    this.fighters.length = 0;
    let spawnCursor = 0;
    const isTeams = ConfigManager.current.match.teamMode;

    for (const slot of this.slots) {
      if (!slot.isJoined) continue;
      const classDef = ClassCatalog.get(slot.selectedClass);
      let input: IInputSource;
      if (slot.controlType === 'bot' || slot.controlType === 'phone') {
        const bot = new BotInputSource(() => ({
          fighters: this.fighters,
          projectiles: CombatProjectile.allActive,
          suddenDeathRadius: this.currentSuddenDeathRadius,
          elapsedTime: this.elapsedScaled,
        }));
        input = bot;
        if (slot.controlType === 'phone') {
          const phone = PhoneRoomHost.getInputSourceForSlot(slot.slotIndex);
          phone.reset();
          // Keep playing during a disconnect and hand control back on reconnect.
          input = {
            kind: phone.kind,
            pollInput: (fighter, dt) => (slot.phoneConnected ? phone : bot).pollInput(fighter, dt),
          };
        }
      } else {
        input = new HumanInputSource(slot.slotIndex, slot.pad);
      }

      const spawn = ArenaBuilder.getSpawnPoint(spawnCursor);
      spawnCursor++;

      const team = isTeams ? slot.teamIndex : -1;
      const fighter = new FighterController(
        this.scene,
        slot.slotIndex,
        slot.name,
        classDef,
        input,
        slot.isBot,
        spawn,
        team,
        {
          getFighters: () => this.fighters,
          triggerHitStop: (s) => this.triggerHitStop(s),
          recordDeflect: (idx) => this.recordDeflect(idx),
          onFighterHit: (victim, attacker) => {
            PhoneRoomHost.sendHaptic(victim.slotIndex, 'hit');
            if (attacker && attacker !== victim) {
              PhoneRoomHost.sendHaptic(attacker.slotIndex, 'deflect');
            }
          },
          onFighterDash: (f) => {
            PhoneRoomHost.sendHaptic(f.slotIndex, 'dash');
          },
          onFighterAbility: (f) => {
            PhoneRoomHost.sendHaptic(f.slotIndex, 'ability');
          },
          onFighterEliminated: (v, a, lbl) => this.onFighterEliminated(v, a, lbl),
        }
      );
      this.fighters.push(fighter);
    }

    CameraRig.setTargets(this.fighters);
  }

  private clearRoundEntities(): void {
    CombatProjectile.clearAll();
    HazardZone.clearAll();
    RelicShrine.clearAll();
    VisualFactory.clearTransientEffects();
    FloatingTextOverlay.clear();
    for (const f of this.fighters) {
      f.dispose();
    }
    this.fighters.length = 0;
  }

  triggerHitStop(scale = 1): void {
    const dur = ConfigManager.current.match.hitStopDuration * scale;
    if (dur <= 0.001) return;
    this.hitStopTimer = Math.max(this.hitStopTimer, dur);
    this.refreshTimeScale();
  }

  recordDeflect(slotIndex: number): void {
    if (slotIndex >= 0 && slotIndex < this.slots.length) {
      this.slots[slotIndex].matchDeflects++;
      PhoneRoomHost.sendHaptic(slotIndex, 'deflect');
    }
  }

  onFighterEliminated(
    victim: FighterController,
    attacker: FighterController | null,
    sourceLabel: string
  ): void {
    if (this.state !== MatchState.Playing || this.knockoutTimes.has(victim.slotIndex)) return;
    this.knockoutTimes.set(victim.slotIndex, this.elapsedScaled);
    if (
      attacker &&
      attacker !== victim &&
      (victim.teamIndex < 0 || victim.teamIndex !== attacker.teamIndex) &&
      attacker.slotIndex >= 0 &&
      attacker.slotIndex < this.slots.length
    ) {
      this.slots[attacker.slotIndex].matchKills++;
    }

    const killerName = attacker && attacker !== victim ? attacker.displayName : 'The Arena';
    this.killFeedText = `${killerName} felled ${victim.displayName} (${sourceLabel})`;
    this.killFeedTimer = 2.8;

    Gamepads.rumble(this.slots[victim.slotIndex]?.pad, 0.6, 0.8, 180);
    PhoneRoomHost.sendHaptic(victim.slotIndex, 'ko');
    if (attacker && !attacker.isBot) {
      Gamepads.rumble(this.slots[attacker.slotIndex]?.pad, 0.2, 0.5, 100);
      PhoneRoomHost.sendHaptic(attacker.slotIndex, 'kill');
    }
  }

  private checkRoundEndCondition(): void {
    if (this.state !== MatchState.Playing) return;

    const isTeams = this.fighters.some(f => f.teamIndex >= 0);
    let aliveCount = 0;
    let lastAlive: FighterController | null = null;
    let aliveTeamMask = 0;
    let survivingTeam = -1;

    for (const f of this.fighters) {
      if (f.isAlive) {
        aliveCount++;
        lastAlive = f;
        if (isTeams && f.teamIndex >= 0) {
          aliveTeamMask |= 1 << f.teamIndex;
          survivingTeam = f.teamIndex;
        }
      }
    }

    const roundFinished = isTeams
      ? aliveCount === 0 || aliveTeamMask === 1 || aliveTeamMask === 2
      : aliveCount <= 1;

    if (roundFinished) {
      this.slowMoTimer = ConfigManager.current.match.finalKillSlowMoDuration;
      this.refreshTimeScale();
      this.beginRoundEnd(lastAlive, isTeams ? survivingTeam : -1);
    }
  }

  private beginRoundEnd(winner: FighterController | null, winningTeam: number): void {
    this.state = MatchState.RoundOver;
    // Resolve after the whole simulation step so simultaneous KOs share placement.
    const previous = this.standings;
    const timeAlive = (f: FighterController) => this.knockoutTimes.get(f.slotIndex) ?? Infinity;
    const target = ConfigManager.current.match.pointsToWin;
    let matchFinished = false;
    this.standings = rankStandings(this.fighters.map(f => {
      const slot = this.slots[f.slotIndex];
      const won = winningTeam >= 0 ? f.teamIndex === winningTeam : f === winner;
      if (won) {
        slot.wins++;
        if (slot.wins >= target) matchFinished = true;
        PhoneRoomHost.sendHaptic(f.slotIndex, 'round_win');
      }
      slot.outlasted += this.fighters.filter(other =>
        (f.teamIndex < 0 || f.teamIndex !== other.teamIndex) && timeAlive(other) < timeAlive(f)
      ).length;
      const points = totalPoints(slot.wins, slot.matchKills, slot.outlasted);
      const before = previous.find(row => row.slotIndex === f.slotIndex)?.points ?? 0;
      return {
        slotIndex: f.slotIndex, name: f.displayName, classId: f.classDef.id, teamIndex: f.teamIndex,
        wonRound: won, wins: slot.wins, kills: slot.matchKills, outlasted: slot.outlasted, points, gained: points - before,
      };
    }));

    const victor = winningTeam >= 0 ? (winningTeam === 0 ? 'Sun Team' : 'Moon Team') : winner?.displayName;
    this.statusBanner = victor ? `${victor} wins round ${this.roundNumber}!` : 'Double KO! Round drawn';
    if (winner) {
      SoundFX.play(SfxType.RoundWin, 0.95);
      SoundFX.voice(winner.classDef.id, 'Victory', winner.position.x);
    }
    this.pendingMatchFinished = matchFinished;
    this.pendingWinnerHeadline = `${victor} claims the Relic Crown!`;
    this.roundEndTimer = ConfigManager.current.match.roundEndDelay;
    this.emitStateChanged();
  }

  buildAwardsSummary(): string {
    let topKiller: PlayerSlotSetup | null = null;
    let topDeflector: PlayerSlotSetup | null = null;

    for (const s of this.slots) {
      if (!s.isJoined) continue;
      if (!topKiller || s.matchKills > topKiller.matchKills) topKiller = s;
      if (!topDeflector || s.matchDeflects > topDeflector.matchDeflects) topDeflector = s;
    }

    const parts: string[] = [];
    if (topKiller && topKiller.matchKills > 0) {
      parts.push(`Slayer Award: ${topKiller.name} (${topKiller.matchKills} KOs)`);
    }
    if (topDeflector && topDeflector.matchDeflects > 0) {
      parts.push(`Deflect Master: ${topDeflector.name} (${topDeflector.matchDeflects} deflects)`);
    }
    return parts.join('   •   ');
  }

  private canAutoStartLobby(): boolean {
    if (this.state !== MatchState.Lobby || this.isTuningMenuOpen) return false;
    const connectedPhones = this.connectedPhones;
    if (connectedPhones.length === 0) return false;
    const joinedCount = this.slots.filter((s) => s.isJoined).length;
    if (joinedCount < 2) return false;
    return connectedPhones.every((s) => Boolean(s.phoneReady));
  }

  cancelLobbyAutoStart(): void {
    this.lobbyAutoStartRemaining = 0;
    this.lastLobbyAutoStartTick = 0;
    for (const s of this.slots) {
      if (s.controlType === 'phone') {
        s.phoneReady = false;
      }
    }
    this.emitStateChanged();
  }

  update(unscaledDt: number): void {
    if (this.isPaused) return;
    if (this.state === MatchState.Standings) {
      const previous = Math.ceil(this.countdownRemaining);
      this.countdownRemaining -= unscaledDt;
      if (this.countdownRemaining <= 1e-8) this.startNextRound(true);
      else if (Math.ceil(this.countdownRemaining) !== previous) {
        SoundFX.play(SfxType.CountdownTick, 0.7);
        this.emitStateChanged();
      }
      return;
    }
    if (this.state === MatchState.MatchOver) {
      const phones = this.connectedPhones;
      if (phones.length && phones.every(s => s.phoneReady)) this.continueFromResults();
      return;
    }
    const scaledDt = unscaledDt * this.timeScale;
    this.elapsedScaled += scaledDt;

    let changed = false;
    if (this.hitStopTimer > 0) {
      this.hitStopTimer -= unscaledDt;
      if (this.hitStopTimer <= 0) changed = true;
    }
    if (this.slowMoTimer > 0) {
      this.slowMoTimer -= unscaledDt;
      if (this.slowMoTimer <= 0) changed = true;
    }
    if (changed) this.refreshTimeScale();

    if (this.killFeedTimer > 0) {
      this.killFeedTimer -= unscaledDt;
      if (this.killFeedTimer <= 0) this.killFeedText = '';
    }

    if (this.state === MatchState.Lobby) {
      if (this.canAutoStartLobby()) {
        if (this.lobbyAutoStartRemaining <= 0) {
          this.lobbyAutoStartRemaining = 3.0;
          this.lastLobbyAutoStartTick = 3;
          SoundFX.play(SfxType.CountdownTick, 0.65);
          this.emitStateChanged();
        } else {
          this.lobbyAutoStartRemaining -= unscaledDt;
          const tick = Math.ceil(this.lobbyAutoStartRemaining);
          if (tick !== this.lastLobbyAutoStartTick && tick > 0) {
            this.lastLobbyAutoStartTick = tick;
            SoundFX.play(SfxType.CountdownTick, 0.65);
            this.emitStateChanged();
          }
          if (this.lobbyAutoStartRemaining <= 0) {
            this.lobbyAutoStartRemaining = 0;
            this.lastLobbyAutoStartTick = 0;
            this.startNewMatch();
            return;
          }
        }
      } else if (this.lobbyAutoStartRemaining > 0) {
        this.lobbyAutoStartRemaining = 0;
        this.lastLobbyAutoStartTick = 0;
        this.emitStateChanged();
      }
    } else if (this.lobbyAutoStartRemaining > 0) {
      this.lobbyAutoStartRemaining = 0;
      this.lastLobbyAutoStartTick = 0;
    }

    if (this.state === MatchState.Countdown) {
      this.countdownRemaining -= unscaledDt;
      const tick = Math.ceil(this.countdownRemaining);
      if (tick !== this.lastCountdownTick && tick > 0) {
        this.lastCountdownTick = tick;
        SoundFX.play(SfxType.CountdownTick, 0.7);
      }
      this.statusBanner =
        this.countdownRemaining > 0.55
          ? `ROUND ${this.roundNumber} (${ArenaBuilder.currentArenaName}) — ${Math.max(1, tick)}`
          : 'FIGHT!';

      if (this.countdownRemaining <= 0) {
        this.beginPlay();
      }
    } else if (this.state === MatchState.RoundOver) {
      this.roundEndTimer -= unscaledDt;
      if (this.roundEndTimer <= 0) {
        this.slowMoTimer = 0;
        this.refreshTimeScale();
        this.state = this.pendingMatchFinished ? MatchState.MatchOver : MatchState.Standings;
        if (this.pendingMatchFinished) this.statusBanner = this.pendingWinnerHeadline;
        else {
          this.countdownRemaining = 3;
          SoundFX.play(SfxType.CountdownTick, 0.7);
        }
        for (const s of this.slots) s.phoneReady = false;
        this.emitStateChanged();
        return;
      }
    }

    // Update world entities
    const active = this.isGameplayActive;
    for (const f of this.fighters) {
      f.update(scaledDt, unscaledDt, active);
    }
    if (active) {
      resolveFighterSeparation(this.fighters);
      CombatProjectile.updateAll(scaledDt, this.fighters);
      HazardZone.updateAll(scaledDt, this.fighters);
    }
    ArenaBuilder.updateInteractables(
      scaledDt,
      this.elapsedScaled,
      active,
      this.fighters,
      CombatProjectile.allActive
    );
    VisualFactory.updateEffects(scaledDt, unscaledDt);

    if (!active) return;

    const matchCfg = ConfigManager.current.match;

    if (matchCfg.enableRelicShrines && this.scene) {
      this.shrineSpawnTimer -= scaledDt;
      if (this.shrineSpawnTimer <= 0) {
        this.shrineSpawnTimer = matchCfg.shrineSpawnInterval;
        const spot = ArenaBuilder.getRandomSafeInteriorPoint();
        RelicShrine.spawnRandom(this.scene, spot);
        this.killFeedText = 'A Mystical Relic Shrine has manifested!';
        this.killFeedTimer = 2.2;
      }
    }

    this.roundTimerRemaining -= scaledDt;
    if (this.roundTimerRemaining <= 0) {
      this.currentSuddenDeathRadius = Math.max(
        2.2,
        this.currentSuddenDeathRadius - matchCfg.suddenDeathShrinkSpeed * scaledDt
      );
      ArenaBuilder.updateSuddenDeathVisual(true, this.currentSuddenDeathRadius);
      this.statusBanner = 'SUDDEN DEATH — STAY INSIDE THE RUNE RING!';

      for (const f of this.fighters) {
        if (!f.isAlive) continue;
        const dist = Math.hypot(f.position.x, f.position.z);
        if (dist > this.currentSuddenDeathRadius) {
          const inward =
            dist > 0.001
              ? new THREE.Vector3(-f.position.x / dist, 0, -f.position.z / dist)
              : new THREE.Vector3(0, 0, 1);
          f.receiveLethalHit(null, inward, 'Sudden Death Ring');
        }
      }
    }
    if (this.knockoutTimes.size) this.checkRoundEndCondition();
  }
}

export const MatchManager = new MatchManagerImpl();
