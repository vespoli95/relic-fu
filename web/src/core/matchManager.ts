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
import { BrowserInput, HumanInputSource } from '../input/humanInputSource';
import { IInputSource } from '../input/types';
import { FloatingTextOverlay } from '../ui/floatingTextOverlay';
import { CameraRig } from './cameraRig';
import { VisualFactory } from './visualFactory';

export enum MatchState {
  Lobby = 'Lobby',
  Countdown = 'Countdown',
  Playing = 'Playing',
  RoundOver = 'RoundOver',
  MatchOver = 'MatchOver',
}

export interface PlayerSlotSetup {
  slotIndex: number;
  name: string;
  isBot: boolean;
  isJoined: boolean;
  teamIndex: number;
  selectedClass: ClassId;
  score: number;
  matchKills: number;
  matchDeflects: number;
}

class MatchManagerImpl {
  private scene: THREE.Scene | null = null;
  private listeners = new Set<() => void>();

  state: MatchState = MatchState.Lobby;
  roundTimerRemaining = 0;
  countdownRemaining = 0;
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

  get inBattleMusicMode(): boolean {
    return (
      this.state === MatchState.Countdown ||
      this.state === MatchState.Playing ||
      this.state === MatchState.RoundOver
    );
  }

  initializeDefaultSlots(): void {
    this.slots.length = 0;
    const botCount = ConfigManager.current.match.botCount;
    const totalPlayers = Math.max(2, Math.min(6, 1 + botCount));

    const defaults: ClassId[] = [
      ClassId.Ranger,
      ClassId.Templar,
      ClassId.Pyromancer,
      ClassId.Necromancer,
      ClassId.Shadowblade,
      ClassId.Ranger,
    ];

    const pads = HumanInputSource.connectedGamepadCount;
    for (let i = 0; i < 6; i++) {
      const isHuman = i === 0 || i < pads;
      const joined = i < totalPlayers || isHuman;
      this.slots.push({
        slotIndex: i,
        name: isHuman ? `Player ${i + 1}` : `Bot ${i}`,
        isBot: !isHuman,
        isJoined: joined,
        teamIndex: i % 2,
        selectedClass: defaults[i % defaults.length],
        score: 0,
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
    this.slots[slotIndex].selectedClass = next as ClassId;
    this.emitStateChanged();
  }

  setSlotClass(slotIndex: number, classId: ClassId): void {
    if (slotIndex < 0 || slotIndex >= this.slots.length) return;
    if (this.slots[slotIndex].selectedClass === classId) return;
    this.slots[slotIndex].selectedClass = classId;
    this.emitStateChanged();
  }

  toggleSlotTeam(slotIndex: number): void {
    if (slotIndex < 0 || slotIndex >= this.slots.length) return;
    this.slots[slotIndex].teamIndex = 1 - this.slots[slotIndex].teamIndex;
    this.emitStateChanged();
  }

  toggleSlotMode(slotIndex: number): void {
    if (slotIndex <= 0 || slotIndex >= this.slots.length) return;
    const slot = this.slots[slotIndex];
    if (!slot.isJoined) {
      slot.isJoined = true;
      slot.isBot = true;
      slot.name = `Bot ${slotIndex}`;
    } else if (slot.isBot) {
      slot.isBot = false;
      slot.name = `Player ${slotIndex + 1}`;
    } else {
      slot.isJoined = false;
      slot.name = 'Open Slot';
    }
    this.emitStateChanged();
  }

  startNewMatch(): void {
    for (const s of this.slots) {
      s.score = 0;
      s.matchKills = 0;
      s.matchDeflects = 0;
    }
    this.roundNumber = 0;
    this.startNextRound();
  }

  returnToLobby(): void {
    this.slowMoTimer = 0;
    this.hitStopTimer = 0;
    this.refreshTimeScale();
    this.clearRoundEntities();
    this.state = MatchState.Lobby;
    this.statusBanner = 'CHOOSE YOUR MYSTICAL CLASS';
    this.killFeedText = '';
    this.emitStateChanged();
  }

  startNextRound(): void {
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

    this.state = MatchState.Countdown;
    this.countdownRemaining = matchCfg.roundStartCountdown;
    this.lastCountdownTick = Math.ceil(this.countdownRemaining);
    this.statusBanner = `ROUND ${this.roundNumber} • ${ArenaBuilder.currentArenaName.toUpperCase()}`;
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
      const input: IInputSource = slot.isBot
        ? new BotInputSource(() => ({
            fighters: this.fighters,
            projectiles: CombatProjectile.allActive,
            suddenDeathRadius: this.currentSuddenDeathRadius,
            elapsedTime: this.elapsedScaled,
          }))
        : new HumanInputSource(slot.slotIndex);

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
    }
  }

  onFighterEliminated(
    victim: FighterController,
    attacker: FighterController | null,
    sourceLabel: string
  ): void {
    if (
      attacker &&
      attacker !== victim &&
      attacker.slotIndex >= 0 &&
      attacker.slotIndex < this.slots.length
    ) {
      this.slots[attacker.slotIndex].matchKills++;
    }

    const killerName = attacker && attacker !== victim ? attacker.displayName : 'The Arena';
    this.killFeedText = `${killerName} felled ${victim.displayName} (${sourceLabel})`;
    this.killFeedTimer = 2.8;

    BrowserInput.pulseRumble(victim.slotIndex, 0.6, 0.8, 0.18);
    if (attacker && !attacker.isBot) {
      BrowserInput.pulseRumble(attacker.slotIndex, 0.2, 0.5, 0.1);
    }

    this.checkRoundEndCondition();
  }

  private checkRoundEndCondition(): void {
    if (this.state !== MatchState.Playing) return;

    const isTeams = ConfigManager.current.match.teamMode;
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
    const isTeams = ConfigManager.current.match.teamMode;
    let matchFinished = false;
    let winnerHeadline = '';

    if (isTeams && winningTeam >= 0) {
      const teamLabel = winningTeam === 0 ? 'SUN TEAM (GOLD)' : 'MOON TEAM (AZURE)';
      this.statusBanner = `${teamLabel} WINS ROUND ${this.roundNumber}!`;
      SoundFX.play(SfxType.RoundWin, 0.95);

      for (const s of this.slots) {
        if (s.isJoined && s.teamIndex === winningTeam) {
          s.score++;
          if (s.score >= ConfigManager.current.match.pointsToWin) {
            matchFinished = true;
            winnerHeadline = `${teamLabel} CLAIMS THE RELIC CROWN!`;
          }
        }
      }
    } else if (winner) {
      const slot = this.slots[winner.slotIndex];
      slot.score++;
      this.statusBanner = `${slot.name} (${winner.classDef.tuning.displayName}) WINS ROUND ${this.roundNumber}!`;
      SoundFX.play(SfxType.RoundWin, 0.95);

      if (slot.score >= ConfigManager.current.match.pointsToWin) {
        matchFinished = true;
        winnerHeadline = `${slot.name} CLAIMS THE RELIC CROWN!`;
      }
    } else {
      this.statusBanner = 'DOUBLE KO! DRAW ROUND';
    }

    this.pendingMatchFinished = matchFinished;
    this.pendingWinnerHeadline = winnerHeadline;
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

  update(unscaledDt: number): void {
    const scaledDt = unscaledDt * this.timeScale;
    this.elapsedScaled += scaledDt;

    if (!this.isTuningMenuOpen) {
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
    }

    if (this.killFeedTimer > 0) {
      this.killFeedTimer -= unscaledDt;
      if (this.killFeedTimer <= 0) this.killFeedText = '';
    }

    if (this.state === MatchState.Countdown && !this.isTuningMenuOpen) {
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
        SoundFX.play(SfxType.Ability, 0.65);
        this.state = MatchState.Playing;
        this.statusBanner = '';
        this.emitStateChanged();
      }
    } else if (this.state === MatchState.RoundOver && !this.isTuningMenuOpen) {
      this.roundEndTimer -= unscaledDt;
      if (this.roundEndTimer <= 0) {
        this.slowMoTimer = 0;
        this.refreshTimeScale();
        if (this.pendingMatchFinished) {
          this.state = MatchState.MatchOver;
          this.statusBanner = this.pendingWinnerHeadline;
          this.emitStateChanged();
        } else {
          this.startNextRound();
        }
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
  }
}

export const MatchManager = new MatchManagerImpl();
