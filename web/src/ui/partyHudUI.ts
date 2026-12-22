import { openArenaPicker } from './arenaPicker';
import { leaderboard, scoringKey } from './leaderboard';
import * as THREE from 'three';
import { ArenaBuilder } from '../arena/arenaBuilder';
import { getBlessingDisplayName, RelicBlessingType } from '../arena/arenaInteractables';
import { AudioEngine } from '../audio/audioEngine';
import { ClassCatalog } from '../classes/classCatalog';
import { FighterController } from '../combat/fighterController';
import { ConfigManager } from '../config/configManager';
import { ARENA_COUNT, AttackArchetype, ClassId } from '../config/types';
import { MatchManager, MatchState } from '../core/matchManager';
import { toCssRgba } from '../core/visualFactory';
import { Gamepads } from '../input/gamepads';
import { BrowserInput } from '../input/humanInputSource';
import { PhoneRoomHost } from '../net/phoneRoomHost';
import { MAX_PLAYERS } from '../net/protocol';
import { ClassPortraitStudio } from './classPortraitStudio';
import { ConfigSliderDrawer } from './configSliderDrawer';

function setText(el: HTMLElement, text: string): void {
  if (el.textContent !== text) el.textContent = text;
}

interface FighterHudRefs {
  lastHealth?: number;
  fighter: FighterController;
  cardEl: HTMLElement;
  nameLabelEl: HTMLElement;
  hpTagEl: HTMLElement;
  blessingEl: HTMLElement;
  abilFillEl: HTMLElement;
  dashFillEl: HTMLElement;
  worldBarEl: HTMLElement;
  worldSegEls: HTMLElement[];
}

class PartyHudUIImpl {
  private readonly projVec = new THREE.Vector3();
  private root: HTMLElement | null = null;
  private worldBarsLayer: HTMLElement | null = null;
  private fighterHudRefs: FighterHudRefs[] = [];
  private timerBoxEl: HTMLElement | null = null;
  private timerValueEl: HTMLElement | null = null;
  private arenaNameEl: HTMLElement | null = null;
  private statusBannerEl: HTMLElement | null = null;
  private killFeedEl: HTMLElement | null = null;
  private actionDockEl: HTMLElement | null = null;
  private dockAtkSubEl: HTMLElement | null = null;
  private dockAtkBarEl: HTMLElement | null = null;
  private dockJumpSubEl: HTMLElement | null = null;
  private dockJumpBarEl: HTMLElement | null = null;
  private dockDashSubEl: HTMLElement | null = null;
  private dockDashBarEl: HTMLElement | null = null;
  private dockAbilStatusEl: HTMLElement | null = null;
  private dockAbilHintEl: HTMLElement | null = null;
  private dockAbilBarEl: HTMLElement | null = null;
  private dockAbilTileEl: HTMLElement | null = null;
  private focusedSlotIndex = 0;
  private qrModalOpen = false;
  private copyToastText = '';

  attach(root: HTMLElement): void {
    this.root = root;
    MatchManager.onStateChanged(() => {
      if (MatchManager.state !== MatchState.Lobby) {
        this.qrModalOpen = false;
        document.querySelector<HTMLDialogElement>('dialog.arena-picker[open]')?.close();
      }
      this.render();
    });
    ConfigManager.onConfigChanged(() => {
      if (MatchManager.state === MatchState.Lobby) this.render();
    });
    PhoneRoomHost.onToggleQr = () => {
      this.qrModalOpen = !this.qrModalOpen;
      this.render();
    };
    PhoneRoomHost.onChanged(() => {
      if (MatchManager.state === MatchState.Lobby) this.render();
    });
    this.render();
  }

  private openPhoneQrModal(): void {
    this.qrModalOpen = true;
    if (PhoneRoomHost.status === 'idle' || PhoneRoomHost.status === 'error') {
      void PhoneRoomHost.openRoom();
    }
    this.render();
  }

  private handleGamepads(): boolean {
    const lobby = MatchManager.state === MatchState.Lobby;
    const slots = MatchManager.slots;
    if (lobby) {
      for (const slot of slots) {
        if (slot.pad && !Gamepads.find(slot.pad)) MatchManager.removeSlot(slot.slotIndex);
      }
    }
    for (const pad of Gamepads.connected) {
      const slot = slots.find(s => Gamepads.find(s.pad) === pad);
      if (!slot) {
        if (!pad.pressed(0) || ConfigSliderDrawer.isOpen) continue;
        if (lobby) {
          const free = slots.find(s => !s.isJoined);
          if (free) {
            this.focusedSlotIndex = free.slotIndex;
            MatchManager.joinGamepad(pad.device);
          }
        } else {
          // A Bluetooth reconnect can give the same device a new browser index.
          const lost = slots.find(s => s.pad?.id === pad.device.id && !Gamepads.find(s.pad));
          if (lost?.pad) lost.pad.index = pad.device.index;
        }
        continue;
      }
      if (ConfigSliderDrawer.isOpen) {
        if (pad.pressed(9) || pad.pressed(8)) {
          ConfigSliderDrawer.toggle();
          return true;
        }
      } else if (lobby) {
        if (pad.pressed(1)) {
          MatchManager.removeSlot(slot.slotIndex);
        } else if (pad.classDelta) {
          this.focusedSlotIndex = slot.slotIndex;
          MatchManager.cycleSlotClass(slot.slotIndex, pad.classDelta);
        } else if (pad.pressed(3) && ConfigManager.current.match.teamMode) {
          MatchManager.toggleSlotTeam(slot.slotIndex);
        } else if (pad.pressed(9)) {
          MatchManager.startNewMatch();
          return true;
        }
      } else if (MatchManager.showingResults) {
        if (pad.pressed(0)) {
          MatchManager.continueFromResults();
          return true;
        }
      } else if (pad.pressed(9) || pad.pressed(8)) {
        ConfigSliderDrawer.toggle();
        return true;
      }
    }
    return false;
  }

  handleShortcuts(): void {
    if (this.handleGamepads()) return;
    if (BrowserInput.wasKeyPressed('F11')) {
      this.toggleFullscreen();
    }

    if (MatchManager.showingResults) {
      if (BrowserInput.wasKeyPressed('Enter') || BrowserInput.wasKeyPressed('Space')) {
        MatchManager.continueFromResults();
      }
      return;
    }

    const escapeMenu = BrowserInput.wasKeyPressed('Escape') &&
      (ConfigSliderDrawer.isOpen || MatchManager.isMatchInProgress);
    if (escapeMenu || BrowserInput.wasKeyPressed('F1') || BrowserInput.wasKeyPressed('Tab')) {
      ConfigSliderDrawer.toggle();
      return;
    }

    if (ConfigSliderDrawer.isOpen) return;

    if (MatchManager.state === MatchState.Lobby) {
      if (this.qrModalOpen) {
        if (BrowserInput.wasKeyPressed('Escape')) {
          this.qrModalOpen = false;
          this.render();
        }
        return;
      }
      const targetSlot = MatchManager.slots[this.focusedSlotIndex]?.isJoined
        ? this.focusedSlotIndex
        : (MatchManager.slots.find((s) => s.isJoined)?.slotIndex ?? 0);
      if (BrowserInput.wasKeyPressed('KeyA') || BrowserInput.wasKeyPressed('ArrowLeft')) {
        MatchManager.cycleSlotClass(targetSlot, -1);
      }
      if (BrowserInput.wasKeyPressed('KeyD') || BrowserInput.wasKeyPressed('ArrowRight')) {
        MatchManager.cycleSlotClass(targetSlot, 1);
      }
      if (BrowserInput.wasKeyPressed('Enter') || BrowserInput.wasKeyPressed('Space')) {
        MatchManager.startNewMatch();
      }
    }
  }

  private toggleFullscreen(): void {
    if (document.fullscreenElement) {
      void document.exitFullscreen();
    } else {
      void document.documentElement.requestFullscreen?.();
    }
  }

  updateFrame(camera: THREE.PerspectiveCamera, width: number, height: number): void {
    if (!this.root) return;

    if (MatchManager.state === MatchState.Lobby || MatchManager.showingResults) return;

    // Dynamic in-match HUD updates without rebuilding DOM
    if (this.timerBoxEl && this.timerValueEl && this.arenaNameEl) {
      this.timerBoxEl.classList.toggle('sudden-death', MatchManager.isSuddenDeath);
      setText(this.timerValueEl, MatchManager.isSuddenDeath
        ? 'SUDDEN DEATH!'
        : `R${MatchManager.roundNumber} • ${Math.max(0, Math.ceil(MatchManager.roundTimerRemaining))}s`);
      setText(this.arenaNameEl, ArenaBuilder.currentArenaName);
    }

    if (this.statusBannerEl) {
      const banner = MatchManager.statusBanner;
      this.statusBannerEl.style.display = banner ? 'flex' : 'none';
      setText(this.statusBannerEl, banner);
      const hint = MatchManager.state === MatchState.Countdown
        ? ArenaBuilder.getThemeSubtitle(ArenaBuilder.currentArenaThemeIndex) : '';
      if (this.statusBannerEl.dataset.hint !== hint) this.statusBannerEl.dataset.hint = hint;
    }

    if (this.killFeedEl) {
      const kf = MatchManager.killFeedText;
      this.killFeedEl.style.display = kf ? 'flex' : 'none';
      setText(this.killFeedEl, kf);
    }

    const projVec = this.projVec;
    const showWorldBars =
      MatchManager.state === MatchState.Playing || MatchManager.state === MatchState.Countdown;

    for (const ref of this.fighterHudRefs) {
      const f = ref.fighter;
      ref.cardEl.classList.toggle('ko', !f.isAlive);
      const hpTag = f.isAlive ? `${f.currentHealth}/${f.maxHealth}HP` : 'KO';
      const slot = MatchManager.slots[f.slotIndex];
      setText(ref.nameLabelEl, slot.pad && !Gamepads.find(slot.pad) ? 'Reconnect gamepad' : slot.name);
      setText(ref.hpTagEl, hpTag);

      setText(ref.blessingEl, f.activeBlessing !== RelicBlessingType.None
          ? `★ ${getBlessingDisplayName(f.activeBlessing)}`
          : '');

      const abilReady = 1 - f.abilityCooldownNormalized;
      ref.abilFillEl.style.width = `${(abilReady * 100).toFixed(1)}%`;
      ref.abilFillEl.style.backgroundColor =
        abilReady >= 0.99 ? toCssRgba(f.classDef.accentColor) : '#7385a6';

      const dashReady = 1 - f.dashCooldownNormalized;
      ref.dashFillEl.style.width = `${(dashReady * 100).toFixed(1)}%`;

      // World HP Bar
      if (!showWorldBars || !f.isAlive || (f.isStealthed && f.isBot)) {
        ref.worldBarEl.style.display = 'none';
      } else {
        projVec.set(
          f.position.x,
          f.position.y + 2.25 * f.fighterScale,
          f.position.z
        );
        projVec.project(camera);
        if (projVec.z > 1) {
          ref.worldBarEl.style.display = 'none';
        } else {
          const sx = (projVec.x * 0.5 + 0.5) * width;
          const sy = (-projVec.y * 0.5 + 0.5) * height;
          ref.worldBarEl.style.display = 'flex';
          ref.worldBarEl.style.transform = `translate3d(${sx.toFixed(1)}px, ${(sy - 8).toFixed(1)}px, 0) translate(-50%, -100%)`;

          if (ref.lastHealth !== f.currentHealth) {
            ref.lastHealth = f.currentHealth;
            for (let h = 0; h < ref.worldSegEls.length; h++) {
              const filled = h < f.currentHealth;
              ref.worldSegEls[h].style.backgroundColor = filled
                ? '#52eb6b'
                : 'rgba(61, 36, 41, 0.85)';
            }
          }
        }
      }
    }

    // Player 1 Action Dock (local keyboard/gamepad host only)
    if (this.actionDockEl) {
      const slot0 = MatchManager.slots[0];
      const p1 =
        slot0 && (slot0.controlType === 'human' || slot0.pad)
          ? MatchManager.fighters.find((f) => !f.isBot && f.slotIndex === 0)
          : undefined;
      if (!showWorldBars || !p1 || !p1.isAlive) {
        this.actionDockEl.style.display = 'none';
      } else {
        this.actionDockEl.style.display = 'flex';
        const cls = p1.classDef;
        const priReady = 1 - p1.primaryCooldownNormalized;

        if (this.dockAtkSubEl && this.dockAtkBarEl) {
          let sub = cls.id === ClassId.Witch ? 'Ice lance (1 dmg)' : 'Homing bolt (1 dmg)';
          if (cls.isMelee) {
            sub = p1.isAmbushReady ? '1-SHOT FROM STEALTH' : cls.basicAttackName + ' (2 dmg)';
          } else if (cls.archetype === AttackArchetype.RangedBow) {
            sub =
              p1.chargeNormalized > 0.01
                ? `Drawing ${Math.round(p1.chargeNormalized * 100)}% (2 dmg!)`
                : 'Hold to draw bow';
          } else if (cls.archetype === AttackArchetype.RangedFireball) {
            sub = 'Explosive splash (1 dmg)';
          }
          setText(this.dockAtkSubEl, sub);
          const atkBar =
            cls.archetype === AttackArchetype.RangedBow && p1.chargeNormalized > 0.01
              ? p1.chargeNormalized
              : priReady;
          this.dockAtkBarEl.style.width = `${(atkBar * 100).toFixed(1)}%`;
        }

        if (this.dockJumpSubEl && this.dockJumpBarEl) {
          setText(this.dockJumpSubEl, p1.isAirborne ? 'AIRBORNE!' : 'Flip / Hop');
          this.dockJumpBarEl.style.width = p1.isAirborne ? '55%' : '100%';
          this.dockJumpBarEl.style.backgroundColor = p1.isAirborne ? '#ffe870' : '#8ae8b8';
        }

        if (this.dockDashSubEl && this.dockDashBarEl) {
          const dashReady = 1 - p1.dashCooldownNormalized;
          setText(this.dockDashSubEl, dashReady >= 0.99 ? 'Dodge / Moats' : 'Recharging...');
          this.dockDashBarEl.style.width = `${(dashReady * 100).toFixed(1)}%`;
          this.dockDashBarEl.style.backgroundColor =
            dashReady >= 0.99 ? '#a6ebff' : '#73809e';
        }

        if (
          this.dockAbilStatusEl &&
          this.dockAbilHintEl &&
          this.dockAbilBarEl &&
          this.dockAbilTileEl
        ) {
          const abilReady = 1 - p1.abilityCooldownNormalized;
          const activeRem = p1.abilityActiveSecondsRemaining;
          const isReady = abilReady >= 0.99;

          const activeBuff =
            activeRem > 0.05 || (cls.id === ClassId.Bandit && p1.isAmbushReady);
          this.dockAbilTileEl.classList.toggle('ready', isReady);
          this.dockAbilTileEl.classList.toggle('active-buff', activeBuff);
          setText(this.dockAbilStatusEl, activeRem > 0.05
              ? `ACTIVE (${activeRem.toFixed(1)}s)`
              : isReady
                ? 'READY!'
                : `${p1.abilityCooldownSecondsRemaining.toFixed(1)}s`);

          let hint = cls.abilityShortHint;
          if (cls.id === ClassId.Bandit && p1.isAmbushReady) {
            hint = 'AMBUSH READY — your next dagger strike has extra reach and kills in one hit!';
          }
          setText(this.dockAbilHintEl, hint);

          const barCol =
            activeRem > 0.05
              ? '#ffeb59'
              : isReady
                ? toCssRgba(cls.accentColor)
                : '#7385a6';
          this.dockAbilBarEl.style.width = `${(abilReady * 100).toFixed(1)}%`;
          this.dockAbilBarEl.style.backgroundColor = barCol;
        }
      }
    }
  }

  render(): void {
    if (!this.root) return;
    this.root.innerHTML = '';
    this.fighterHudRefs = [];
    this.worldBarsLayer = null;

    if (MatchManager.state === MatchState.Lobby) {
      this.renderLobby();
    } else if (MatchManager.showingResults) {
      this.renderResults();
    } else {
      this.renderInMatchHud();
    }
    ClassPortraitStudio.bindCanvases(this.root);
  }

  private renderLobby(): void {
    if (!this.root) return;
    const cfg = ConfigManager.current;

    // Ensure focusedSlotIndex points to a valid joined slot (or slot 0 if none joined yet)
    if (!MatchManager.slots[this.focusedSlotIndex]?.isJoined) {
      this.focusedSlotIndex = MatchManager.slots.find((s) => s.isJoined)?.slotIndex ?? 0;
    }
    const focusedSlot = MatchManager.slots[this.focusedSlotIndex];
    const focusedDef = ClassCatalog.get(focusedSlot.selectedClass);
    const focusedTuning = focusedDef.tuning;
    const focusedAccent = toCssRgba(focusedDef.accentColor);

    const lobby = document.createElement('div');
    lobby.className = 'lobby-screen';

    const shell = document.createElement('div');
    shell.className = 'lobby-shell';

    // 1. Header Row (Brand Left + Utility Actions Right)
    const topBar = document.createElement('div');
    topBar.className = 'lobby-topbar';

    const brand = document.createElement('div');
    brand.className = 'lobby-brand';
    brand.innerHTML = `
      <h1 class="lobby-title">Relic Fu</h1>
      <span class="lobby-subtitle">Medieval Arena Brawler</span>
    `;

    const utilityBtns = document.createElement('div');
    utilityBtns.className = 'lobby-top-actions';

    const phoneCount = PhoneRoomHost.connectedPhoneCount;
    const phoneQrBtn = document.createElement('button');
    phoneQrBtn.className = `rf-btn phone-qr-trigger-btn ${PhoneRoomHost.status === 'open' ? 'live' : ''}`;
    phoneQrBtn.textContent =
      PhoneRoomHost.status === 'open'
        ? `PHONES ${phoneCount}/${MAX_PLAYERS} • ${PhoneRoomHost.roomCode}`
        : 'PHONE QR (UP TO 8)';
    phoneQrBtn.onclick = () => this.openPhoneQrModal();

    const slidersBtn = document.createElement('button');
    slidersBtn.className = 'rf-btn';
    slidersBtn.textContent = 'CONFIG (F1)';
    slidersBtn.onclick = () => ConfigSliderDrawer.toggle();

    const audioBtn = document.createElement('button');
    audioBtn.className = 'rf-btn';
    audioBtn.textContent = AudioEngine.isMuted ? 'AUDIO: OFF' : 'AUDIO: ON';
    audioBtn.onclick = () => {
      AudioEngine.toggleMuted();
      audioBtn.textContent = AudioEngine.isMuted ? 'AUDIO: OFF' : 'AUDIO: ON';
    };

    const fsBtn = document.createElement('button');
    fsBtn.className = 'rf-btn';
    fsBtn.textContent = document.fullscreenElement ? 'WINDOWED' : 'FULLSCREEN';
    fsBtn.onclick = () => this.toggleFullscreen();

    utilityBtns.append(phoneQrBtn, slidersBtn, audioBtn, fsBtn);
    topBar.append(brand, utilityBtns);
    shell.appendChild(topBar);

    // 1B. Dedicated Match Rules Strip
    const rulesStrip = document.createElement('div');
    rulesStrip.className = 'lobby-rules-strip';

    const rulesLabel = document.createElement('span');
    rulesLabel.className = 'lobby-rules-prefix';
    rulesLabel.textContent = 'MATCH RULES';
    rulesStrip.appendChild(rulesLabel);

    const makeRulePill = (
      k: string,
      v: string,
      title: string,
      onClick: () => void
    ): HTMLButtonElement => {
      const b = document.createElement('button');
      b.className = 'rf-btn lobby-rule-pill';
      b.title = title;
      b.innerHTML = `<span class="rule-k">${k}</span><strong class="rule-v">${v}</strong>`;
      b.onclick = onClick;
      return b;
    };

    const modeBtn = makeRulePill(
      'MODE',
      cfg.match.teamMode ? 'TEAMS (SUN vs MOON)' : 'FREE-FOR-ALL',
      'Click to toggle Free-For-All vs Sun vs Moon Teams',
      () => {
        cfg.match.teamMode = !cfg.match.teamMode;
        ConfigManager.notifyLiveEdit();
      }
    );

    const arenaValue =
      cfg.arena.arenaPreset === 0
        ? `ROTATE ALL ${ARENA_COUNT}`
        : ArenaBuilder.getThemeName(cfg.arena.arenaPreset).toUpperCase();
    const arenaTitle =
      cfg.arena.arenaPreset === 0
        ? 'Play a different arena every round. Click to pick one.'
        : `${ArenaBuilder.getThemeSubtitle(cfg.arena.arenaPreset)} (click to choose)`;
    const arenaBtn = makeRulePill('ARENA', arenaValue, arenaTitle, () => {
      openArenaPicker(cfg.arena.arenaPreset, id => {
        ConfigManager.current.arena.arenaPreset = id;
        ConfigManager.notifyLiveEdit();
        ArenaBuilder.buildArena(1);
      });
    });
    arenaBtn.setAttribute('aria-haspopup', 'dialog');

    const shrineBtn = makeRulePill(
      'SHRINES',
      cfg.match.enableRelicShrines ? 'ON' : 'OFF',
      'Toggle spawning random Relic Power-Up Shrines mid-round',
      () => {
        cfg.match.enableRelicShrines = !cfg.match.enableRelicShrines;
        ConfigManager.notifyLiveEdit();
      }
    );

    const ptsBtn = makeRulePill(
      'FIRST TO',
      `${cfg.match.pointsToWin} WINS`,
      'Click to adjust points needed to win the match',
      () => {
        cfg.match.pointsToWin = cfg.match.pointsToWin >= 10 ? 3 : cfg.match.pointsToWin + 1;
        ConfigManager.notifyLiveEdit();
      }
    );

    rulesStrip.append(modeBtn, arenaBtn, shrineBtn, ptsBtn);
    shell.appendChild(rulesStrip);

    // 2. Main Two-Column Full-Screen Workspace
    const workspace = document.createElement('div');
    workspace.className = 'lobby-workspace';

    // LEFT: Champion Spotlight & Codex Panel
    const spotlight = document.createElement('section');
    spotlight.className = 'lobby-spotlight';
    spotlight.style.setProperty('--accent', focusedAccent);

    // Champion picker
    const pickerBar = document.createElement('div');
    pickerBar.className = 'champ-picker-bar';
    for (const def of ClassCatalog.all) {
      const isActive = def.id === focusedDef.id;
      const btn = document.createElement('button');
      btn.className = `champ-crest-btn ${isActive ? 'active' : ''}`;
      const colCss = toCssRgba(def.accentColor);
      btn.style.setProperty('--crest-col', colCss);
      btn.innerHTML = `
        <span class="champ-crest-top">
          <span class="champ-crest-dot" style="background:${colCss}"></span>
          <span class="champ-crest-name">${def.tuning.displayName.toUpperCase()}</span>
        </span>
        <span class="champ-crest-type ${def.isMelee ? 'melee' : 'ranged'}">${def.isMelee ? 'MELEE' : 'RANGED'}</span>
      `;
      btn.onclick = () => MatchManager.setSlotClass(this.focusedSlotIndex, def.id);
      pickerBar.appendChild(btn);
    }
    spotlight.appendChild(pickerBar);

    // Animated portrait and class manuscript
    const spotlightBody = document.createElement('div');
    spotlightBody.className = 'spotlight-body';

    const portraitPane = document.createElement('div');
    portraitPane.className = 'spotlight-portrait-pane';
    portraitPane.dataset.cardClass = ClassId[focusedDef.id];

    const slotBadge = document.createElement('div');
    slotBadge.className = 'spotlight-editing-pill';
    slotBadge.textContent = `${focusedSlot.name.toUpperCase()}${this.focusedSlotIndex === 0 && focusedSlot.controlType === 'human' ? ' (HOST)' : ''}`;
    portraitPane.appendChild(slotBadge);

    const canvasWrap = document.createElement('div');
    canvasWrap.className = 'spotlight-canvas-wrap';
    const bigCanvas = document.createElement('canvas');
    bigCanvas.width = 384;
    bigCanvas.height = 384;
    bigCanvas.className = 'portrait-canvas spotlight-canvas';
    bigCanvas.dataset.portraitClass = String(focusedSlot.selectedClass);
    canvasWrap.appendChild(bigCanvas);
    portraitPane.appendChild(canvasWrap);

    const archPill = document.createElement('div');
    archPill.className = `spotlight-arch-pill ${focusedDef.isMelee ? 'melee' : 'ranged'}`;
    archPill.textContent = focusedDef.isMelee
      ? 'MELEE • 2 DAMAGE'
      : focusedDef.archetype === AttackArchetype.RangedBow ? 'RANGED • 1–2 DAMAGE' : 'RANGED • 1 DAMAGE';
    portraitPane.appendChild(archPill);

    // Codex Pane
    const codexPane = document.createElement('div');
    codexPane.className = 'spotlight-codex';

    const movePct = Math.round(Math.min(100, Math.max(20, (focusedTuning.moveSpeedMultiplier - 0.85) * 320)));
    const atkPct = Math.round(Math.min(100, Math.max(20, (focusedTuning.attackSpeedMultiplier - 0.85) * 260)));
    const cdPct = Math.round(Math.min(100, Math.max(25, (6.5 - focusedTuning.abilityCooldown) * 32)));

    codexPane.innerHTML = `
      <div class="codex-header">
        <div class="codex-name-row">
          <h2 class="codex-champ-name">${focusedTuning.displayName}</h2>
          <span class="codex-champ-title">${focusedTuning.title}</span>
        </div>
        <p class="codex-lore">${focusedDef.loreBlurb}</p>
      </div>

      <div class="codex-stats-strip">
        <div class="codex-weapon-pill">
          <span class="codex-stat-k">WEAPON</span>
          <span class="codex-weapon-v">${focusedTuning.weaponName}</span>
        </div>
        <div class="codex-stat-bars">
          <div class="codex-stat-item">
            <span>SPEED</span>
            <div class="codex-bar-track"><div class="codex-bar-fill" style="width:${movePct}%"></div></div>
          </div>
          <div class="codex-stat-item">
            <span>ATTACK</span>
            <div class="codex-bar-track"><div class="codex-bar-fill" style="width:${atkPct}%"></div></div>
          </div>
          <div class="codex-stat-item">
            <span>ABILITY CD</span>
            <div class="codex-bar-track"><div class="codex-bar-fill" style="width:${cdPct}%"></div></div>
          </div>
        </div>
      </div>

      <div class="codex-skill-card">
        <div class="codex-skill-head">
          <kbd class="codex-keycap">${focusedSlot.pad ? 'A / ✕' : 'LMB'}</kbd>
          <span class="codex-skill-name">${focusedDef.basicAttackName}</span>
          <span class="codex-skill-badge">${focusedDef.isMelee ? 'PRIMARY MELEE' : 'PRIMARY SHOT'}</span>
        </div>
        <p class="codex-skill-desc">${focusedDef.basicAttackSummary}</p>
      </div>

      <div class="codex-skill-card signature">
        <div class="codex-skill-head">
          <kbd class="codex-keycap accent">${focusedSlot.pad ? 'Y / △' : 'RMB / E'}</kbd>
          <span class="codex-skill-name">${focusedTuning.abilityName}</span>
          <span class="codex-skill-badge signature-badge">${focusedDef.abilityRoleTag}</span>
          <span class="codex-cd-pill">${focusedTuning.abilityCooldown.toFixed(1)}s CD</span>
        </div>
        <p class="codex-skill-desc">${focusedTuning.abilityDescription}</p>
      </div>
    `;

    spotlightBody.append(portraitPane, codexPane);
    spotlight.appendChild(spotlightBody);

    // RIGHT: Clean 8-Slot Party Roster (Zero Clipping)
    const roster = document.createElement('aside');
    roster.className = 'lobby-roster';

    const joinedCount = MatchManager.slots.filter((s) => s.isJoined).length;
    const rosterHead = document.createElement('div');
    rosterHead.className = 'roster-header';
    rosterHead.innerHTML = `
      <span class="roster-title">Fighters <small>${joinedCount} / ${MAX_PLAYERS}</small></span>
    `;

    const rosterHeadActions = document.createElement('div');
    rosterHeadActions.className = 'roster-head-actions';

    const addBotQuickBtn = document.createElement('button');
    addBotQuickBtn.className = 'rf-btn roster-add-bot-btn';
    addBotQuickBtn.textContent = '+ ADD BOT';
    addBotQuickBtn.disabled = joinedCount >= MAX_PLAYERS;
    addBotQuickBtn.title = 'Add an AI bot to the next open slot';
    addBotQuickBtn.onclick = () => {
      const idx = MatchManager.addBotToFirstOpenSlot();
      if (idx !== null) this.focusedSlotIndex = idx;
    };

    const rosterQrQuickBtn = document.createElement('button');
    rosterQrQuickBtn.className = `rf-btn roster-qr-btn ${PhoneRoomHost.status === 'open' ? 'live' : ''}`;
    rosterQrQuickBtn.textContent =
      PhoneRoomHost.status === 'open' ? `QR • ${PhoneRoomHost.roomCode}` : 'PHONE QR';
    rosterQrQuickBtn.onclick = () => this.openPhoneQrModal();

    rosterHeadActions.append(addBotQuickBtn, rosterQrQuickBtn);
    rosterHead.appendChild(rosterHeadActions);
    roster.appendChild(rosterHead);

    const padHint = document.createElement('div');
    padHint.className = 'pad-join-hint';
    padHint.innerHTML = `<strong>Bluetooth gamepad</strong><span>Pair in device settings · <b>A / ✕</b> to join</span>`;
    if (!Gamepads.available) padHint.textContent = 'Gamepads unavailable · Open in a browser over HTTPS';
    roster.appendChild(padHint);

    const rosterList = document.createElement('div');
    rosterList.className = 'roster-list';

    for (let i = 0; i < MatchManager.slots.length; i++) {
      const slot = MatchManager.slots[i];
      const cls = ClassCatalog.get(slot.selectedClass);
      const colCss = slot.isJoined ? toCssRgba(cls.accentColor) : '#4d5261';
      const isFocused = i === this.focusedSlotIndex && slot.isJoined;

      const row = document.createElement('div');
      row.className = `roster-row ${slot.isJoined ? 'joined' : 'open'} ${isFocused ? 'focused' : ''} ${slot.controlType === 'phone' ? 'is-phone' : ''}`;
      row.style.setProperty('--row-col', colCss);

      if (!slot.isJoined) {
        const addBtn = document.createElement('button');
        addBtn.className = 'roster-add-btn';
        addBtn.innerHTML = `<span>+ Slot ${i + 1} — Add ${i === 0 ? 'Host KB' : 'Bot'}</span><small>or Scan Phone QR</small>`;
        addBtn.onclick = () => {
          MatchManager.toggleSlotMode(i);
          this.focusedSlotIndex = i;
        };
        row.appendChild(addBtn);
        rosterList.appendChild(row);
        continue;
      }

      row.dataset.cardClass = ClassId[cls.id];
      row.onclick = () => {
        if (this.focusedSlotIndex !== i) {
          this.focusedSlotIndex = i;
          this.render();
        }
      };

      const stripe = document.createElement('div');
      stripe.className = 'roster-stripe';
      stripe.style.backgroundColor = colCss;
      row.appendChild(stripe);

      const thumb = document.createElement('canvas');
      thumb.width = 72;
      thumb.height = 72;
      thumb.className = 'portrait-canvas roster-thumb';
      thumb.dataset.portraitClass = String(slot.selectedClass);
      thumb.style.borderColor = colCss;
      row.appendChild(thumb);

      const info = document.createElement('div');
      info.className = 'roster-info';

      const topMeta = document.createElement('div');
      topMeta.className = 'roster-top-meta';

      const nameEl = document.createElement('span');
      nameEl.className = 'roster-player-name';
      nameEl.textContent = slot.name;
      topMeta.appendChild(nameEl);

      if (slot.controlType === 'phone') {
        const phonePill = document.createElement('span');
        phonePill.className = `roster-pill phone ${slot.phoneConnected ? 'online' : 'reconnecting'}`;
        phonePill.textContent = slot.phoneConnected ? 'PHONE' : 'RECONN...';
        topMeta.appendChild(phonePill);

        if (slot.phoneReady) {
          const readyPill = document.createElement('span');
          readyPill.className = 'roster-pill ready';
          readyPill.textContent = 'READY';
          topMeta.appendChild(readyPill);
        }

        const kickBtn = document.createElement('button');
        kickBtn.className = 'rf-btn roster-pill-btn kick';
        kickBtn.textContent = '×';
        kickBtn.title = 'Disconnect phone from slot';
        kickBtn.onclick = (e) => {
          e.stopPropagation();
          PhoneRoomHost.kickSlot(i);
        };
        topMeta.appendChild(kickBtn);
      } else if (slot.pad) {
        const badge = document.createElement('span');
        badge.className = 'roster-pill pad';
        badge.textContent = `PAD ${slot.pad.index + 1}`;
        badge.title = slot.pad.id;
        topMeta.appendChild(badge);
      } else if (i === 0 && slot.controlType === 'human') {
        const hostBtn = document.createElement('button');
        hostBtn.className = 'rf-btn roster-pill-btn host';
        hostBtn.textContent = 'HOST KB';
        hostBtn.title = 'Click to free Slot 1 for a phone player';
        hostBtn.onclick = (e) => {
          e.stopPropagation();
          MatchManager.toggleSlotMode(i);
        };
        topMeta.appendChild(hostBtn);
      } else {
        const modeBtnRow = document.createElement('button');
        modeBtnRow.className = `rf-btn roster-pill-btn ${slot.isBot ? 'bot' : 'human'}`;
        modeBtnRow.textContent = slot.isBot ? 'AI BOT' : 'HUMAN';
        modeBtnRow.title = 'Click to switch between AI Bot and local Human';
        modeBtnRow.onclick = (e) => {
          e.stopPropagation();
          MatchManager.toggleSlotMode(i);
        };
        topMeta.appendChild(modeBtnRow);
      }

      if (cfg.match.teamMode) {
        const teamBtn = document.createElement('button');
        teamBtn.className = `rf-btn roster-pill-btn ${slot.teamIndex === 0 ? 'sun' : 'moon'}`;
        teamBtn.textContent = slot.teamIndex === 0 ? 'SUN' : 'MOON';
        teamBtn.onclick = (e) => {
          e.stopPropagation();
          MatchManager.toggleSlotTeam(i);
        };
        topMeta.appendChild(teamBtn);
      }

      if (slot.controlType !== 'phone' && (i > 0 || slot.pad)) {
        const removeBtn = document.createElement('button');
        removeBtn.className = 'rf-btn roster-pill-btn kick';
        removeBtn.textContent = '×';
        removeBtn.title = 'Remove fighter from this slot';
        removeBtn.onclick = (e) => {
          e.stopPropagation();
          MatchManager.removeSlot(i);
        };
        topMeta.appendChild(removeBtn);
      }

      const switcher = document.createElement('div');
      switcher.className = 'roster-class-switcher';

      const prevBtn = document.createElement('button');
      prevBtn.className = 'rf-btn roster-arrow-btn';
      prevBtn.textContent = '<';
      prevBtn.onclick = (e) => {
        e.stopPropagation();
        this.focusedSlotIndex = i;
        MatchManager.cycleSlotClass(i, -1);
      };

      const clsLabel = document.createElement('span');
      clsLabel.className = 'roster-champ-label';
      clsLabel.textContent = cls.tuning.displayName.toUpperCase();

      const nextBtn = document.createElement('button');
      nextBtn.className = 'rf-btn roster-arrow-btn';
      nextBtn.textContent = '>';
      nextBtn.onclick = (e) => {
        e.stopPropagation();
        this.focusedSlotIndex = i;
        MatchManager.cycleSlotClass(i, 1);
      };

      switcher.append(prevBtn, clsLabel, nextBtn);

      if (isFocused) {
        const editTag = document.createElement('span');
        editTag.className = 'roster-editing-tag';
        editTag.textContent = 'EDITING';
        switcher.appendChild(editTag);
      }

      info.append(topMeta, switcher);
      row.appendChild(info);

      rosterList.appendChild(row);
    }
    roster.appendChild(rosterList);

    workspace.append(spotlight, roster);
    shell.appendChild(workspace);

    // 3. Clean Bottom Action Footer
    const footer = document.createElement('div');
    footer.className = 'lobby-footer';

    const controlsStrip = document.createElement('div');
    controlsStrip.className = 'lobby-controls-strip';
    const hasPad = MatchManager.slots.some(s => s.pad);
    controlsStrip.innerHTML = hasPad ? `
      <span><kbd>← →</kbd> Class</span>
      <span><kbd>B / ○</kbd> Leave</span>
      <span><kbd>Menu</kbd> Start / Pause</span>
      <span><kbd>A / ✕</kbd> Attack</span>
      <span><kbd>X / □</kbd> Jump</span>
      <span><kbd>B / ○</kbd> Dash</span>
      <span><kbd>Y / △</kbd> Ability</span>
    ` : `
      <span><kbd>WASD</kbd> Move</span>
      <span><kbd>Mouse</kbd> Aim</span>
      <span><kbd>LMB</kbd> Attack</span>
      <span><kbd>Space</kbd> Jump</span>
      <span><kbd>RMB / E</kbd> Ability</span>
      <span><kbd>Shift</kbd> Dash</span>
    `;

    const autoSec = Math.ceil(MatchManager.lobbyAutoStartRemaining);
    const footerActions = document.createElement('div');
    footerActions.className = 'lobby-footer-actions';

    if (autoSec > 0) {
      const autoPill = document.createElement('div');
      autoPill.className = 'lobby-autostart-pill';
      autoPill.textContent = `ALL PHONES READY — STARTING IN ${autoSec}...`;

      const cancelBtn = document.createElement('button');
      cancelBtn.className = 'rf-btn lobby-autostart-cancel';
      cancelBtn.textContent = 'CANCEL';
      cancelBtn.onclick = () => MatchManager.cancelLobbyAutoStart();
      autoPill.appendChild(cancelBtn);
      footerActions.appendChild(autoPill);
    }

    const startBtn = document.createElement('button');
    startBtn.className = 'rf-btn rf-btn-accent lobby-start-btn';
    startBtn.disabled = joinedCount < 2;
    startBtn.textContent =
      joinedCount < 2 ? 'NEED 2 PLAYERS' : autoSec > 0 ? `START NOW (${autoSec}s)`
        : hasPad ? 'START MATCH (MENU)' : 'START MATCH (ENTER)';
    startBtn.onclick = () => MatchManager.startNewMatch();
    footerActions.appendChild(startBtn);

    footer.append(controlsStrip, footerActions);
    shell.appendChild(footer);

    lobby.appendChild(shell);
    if (this.qrModalOpen) {
      lobby.appendChild(this.buildPhoneQrModal());
    }
    this.root.appendChild(lobby);
  }

  private buildPhoneQrModal(): HTMLElement {
    const backdrop = document.createElement('div');
    backdrop.className = 'phone-qr-backdrop';
    backdrop.onclick = (e) => {
      if (e.target === backdrop) {
        this.qrModalOpen = false;
        this.render();
      }
    };

    const modal = document.createElement('div');
    modal.className = 'phone-qr-modal';

    const header = document.createElement('div');
    header.className = 'phone-qr-header';
    header.innerHTML = `
      <div>
        <h2 class="phone-qr-title">Phone Controllers — Scan to Join</h2>
        <div class="phone-qr-sub">Up to ${MAX_PLAYERS} friends turn their phones into horizontal arcade controllers — no app install needed.</div>
      </div>
    `;

    const closeBtn = document.createElement('button');
    closeBtn.className = 'rf-btn';
    closeBtn.textContent = 'CLOSE (ESC)';
    closeBtn.onclick = () => {
      this.qrModalOpen = false;
      this.render();
    };
    header.appendChild(closeBtn);
    modal.appendChild(header);

    const body = document.createElement('div');
    body.className = 'phone-qr-body';

    // Left: QR Card
    const qrCol = document.createElement('div');
    qrCol.className = 'phone-qr-left';

    const qrBox = document.createElement('div');
    qrBox.className = 'phone-qr-frame';
    if (PhoneRoomHost.status === 'open' && PhoneRoomHost.qrDataUrl) {
      const img = document.createElement('img');
      img.src = PhoneRoomHost.qrDataUrl;
      img.alt = 'Scan QR code to join Relic Fu with your phone';
      img.className = 'phone-qr-img';
      qrBox.appendChild(img);
    } else if (PhoneRoomHost.status === 'starting') {
      qrBox.innerHTML = `<div class="phone-qr-placeholder">Opening Room...</div>`;
    } else {
      qrBox.innerHTML = `<div class="phone-qr-placeholder error">${PhoneRoomHost.statusMessage || 'Room Closed'}</div>`;
    }
    qrCol.appendChild(qrBox);

    const codeCard = document.createElement('div');
    codeCard.className = 'phone-room-code-box';
    codeCard.innerHTML = `
      <span class="phone-code-label">ROOM CODE</span>
      <span class="phone-code-val">${PhoneRoomHost.roomCode || '----'}</span>
    `;
    qrCol.appendChild(codeCard);

    if (PhoneRoomHost.joinUrl) {
      const urlRow = document.createElement('div');
      urlRow.className = 'phone-url-row';

      const urlText = document.createElement('div');
      urlText.className = 'phone-url-text';
      urlText.textContent = PhoneRoomHost.joinUrl;
      urlText.title = PhoneRoomHost.joinUrl;

      const copyBtn = document.createElement('button');
      copyBtn.className = 'rf-btn';
      copyBtn.textContent = this.copyToastText || 'COPY LINK';
      copyBtn.onclick = () => {
        void navigator.clipboard?.writeText(PhoneRoomHost.joinUrl);
        this.copyToastText = 'COPIED!';
        this.render();
        setTimeout(() => {
          this.copyToastText = '';
          if (this.qrModalOpen) this.render();
        }, 1600);
      };

      const testTabBtn = document.createElement('button');
      testTabBtn.className = 'rf-btn';
      testTabBtn.textContent = 'TEST IN TAB';
      testTabBtn.title = 'Open a phone controller right here in a new browser tab';
      testTabBtn.onclick = () => {
        window.open(PhoneRoomHost.localTestUrl || PhoneRoomHost.joinUrl, '_blank', 'noopener');
      };

      urlRow.append(urlText, copyBtn, testTabBtn);
      qrCol.appendChild(urlRow);
    }

    body.appendChild(qrCol);

    // Right: Connected phones, TV mode & transport controls
    const infoCol = document.createElement('div');
    infoCol.className = 'phone-qr-right';

    const statusBadge = document.createElement('div');
    statusBadge.className = `phone-status-pill ${PhoneRoomHost.status}`;
    statusBadge.textContent = PhoneRoomHost.statusMessage || 'Ready to connect phones';
    infoCol.appendChild(statusBadge);

    // LAN IP warning if localhost without detected LAN IP
    const isLoopback =
      window.location.hostname === 'localhost' || window.location.hostname === '127.0.0.1';
    if (PhoneRoomHost.status === 'open' && isLoopback && PhoneRoomHost.lanIps.length === 0) {
      const warn = document.createElement('div');
      warn.className = 'phone-qr-warn';
      warn.textContent =
        'Running on localhost without a detected LAN IP. Open the game using your computer’s Wi-Fi IP (e.g. http://192.168.x.x:5173) or switch to GitHub Pages so phones can reach the URL.';
      infoCol.appendChild(warn);
    }

    // Connected phones list (8 slots preview)
    const connectedPhones = MatchManager.slots.filter((s) => s.controlType === 'phone' && s.isJoined);
    const listTitle = document.createElement('div');
    listTitle.className = 'phone-list-title';
    listTitle.textContent = `CONNECTED PHONES (${connectedPhones.length} / ${MAX_PLAYERS})`;
    infoCol.appendChild(listTitle);

    const slotGrid = document.createElement('div');
    slotGrid.className = 'phone-slot-grid';
    for (let i = 0; i < MAX_PLAYERS; i++) {
      const slot = MatchManager.slots[i];
      const cell = document.createElement('div');
      const cls = ClassCatalog.get(slot.selectedClass);
      const isPhone = slot.controlType === 'phone' && slot.isJoined;
      cell.className = `phone-slot-cell ${isPhone ? 'connected' : slot.isJoined ? 'occupied' : 'open'}`;
      if (isPhone) {
        cell.style.setProperty('--slot-col', toCssRgba(cls.accentColor));
      }
      const statusLabel = isPhone
        ? slot.phoneReady
          ? 'READY'
          : slot.phoneConnected
            ? cls.tuning.displayName.toUpperCase()
            : 'RECONN...'
        : slot.isJoined
          ? slot.pad ? 'GAMEPAD' : slot.controlType === 'human' ? 'HOST KB' : 'AI BOT'
          : 'OPEN FOR QR';

      cell.innerHTML = `
        <span class="phone-slot-num">P${i + 1}</span>
        <span class="phone-slot-name">${isPhone ? slot.name : slot.isJoined ? slot.name : 'Empty Slot'}</span>
        <span class="phone-slot-tag ${isPhone && slot.phoneReady ? 'ready' : ''}">${statusLabel}</span>
      `;
      slotGrid.appendChild(cell);
    }
    infoCol.appendChild(slotGrid);

    // Quick Mode & Transport Actions
    const actions = document.createElement('div');
    actions.className = 'phone-qr-actions';

    const tvModeBtn = document.createElement('button');
    tvModeBtn.className = 'rf-btn rf-btn-accent';
    tvModeBtn.textContent = 'ALL-PHONES TV MODE (CLEAR BOTS & FREE ALL 8 SLOTS)';
    tvModeBtn.onclick = () => MatchManager.enableAllPhonesMode();
    actions.appendChild(tvModeBtn);

    if (PhoneRoomHost.lanRelayAvailable) {
      const transportRow = document.createElement('div');
      transportRow.className = 'phone-transport-row';

      const wsBtn = document.createElement('button');
      wsBtn.className = `rf-btn ${PhoneRoomHost.transport === 'ws' ? 'rf-btn-accent' : ''}`;
      wsBtn.textContent = 'LAN WI-FI RELAY (FASTEST)';
      wsBtn.onclick = () => void PhoneRoomHost.switchTransport('ws');

      const rtcBtn = document.createElement('button');
      rtcBtn.className = `rf-btn ${PhoneRoomHost.transport === 'webrtc' ? 'rf-btn-accent' : ''}`;
      rtcBtn.textContent = 'ONLINE P2P (WEBRTC)';
      rtcBtn.onclick = () => void PhoneRoomHost.switchTransport('webrtc');

      transportRow.append(wsBtn, rtcBtn);
      actions.appendChild(transportRow);
    }

    if (PhoneRoomHost.lanIps.length > 1 && PhoneRoomHost.transport === 'ws') {
      const ipRow = document.createElement('div');
      ipRow.className = 'phone-ip-row';
      const lbl = document.createElement('span');
      lbl.textContent = 'Wi-Fi IP:';
      const select = document.createElement('select');
      select.className = 'phone-ip-select';
      for (const ip of PhoneRoomHost.lanIps) {
        const opt = document.createElement('option');
        opt.value = ip;
        opt.textContent = ip;
        opt.selected = ip === PhoneRoomHost.selectedLanIp;
        select.appendChild(opt);
      }
      select.onchange = () => void PhoneRoomHost.setSelectedLanIp(select.value);
      ipRow.append(lbl, select);
      actions.appendChild(ipRow);
    }

    const modalAutoSec = Math.ceil(MatchManager.lobbyAutoStartRemaining);
    if (modalAutoSec > 0) {
      const modalAutoBar = document.createElement('div');
      modalAutoBar.className = 'lobby-autostart-pill modal';
      modalAutoBar.textContent = `ALL PHONES READY — STARTING IN ${modalAutoSec}...`;
      const cancelModalBtn = document.createElement('button');
      cancelModalBtn.className = 'rf-btn lobby-autostart-cancel';
      cancelModalBtn.textContent = 'CANCEL';
      cancelModalBtn.onclick = () => MatchManager.cancelLobbyAutoStart();
      modalAutoBar.appendChild(cancelModalBtn);
      actions.appendChild(modalAutoBar);
    }

    const footerBtns = document.createElement('div');
    footerBtns.className = 'phone-qr-footer-btns';

    const reopenBtn = document.createElement('button');
    reopenBtn.className = 'rf-btn';
    reopenBtn.textContent = 'NEW ROOM CODE';
    reopenBtn.onclick = () => void PhoneRoomHost.openRoom(PhoneRoomHost.transport);

    const closeRoomBtn = document.createElement('button');
    closeRoomBtn.className = 'rf-btn';
    closeRoomBtn.textContent = 'CLOSE ROOM';
    closeRoomBtn.onclick = () => {
      PhoneRoomHost.closeRoom(true);
      this.qrModalOpen = false;
      this.render();
    };

    const startMatchBtn = document.createElement('button');
    startMatchBtn.className = 'rf-btn rf-btn-accent';
    startMatchBtn.disabled = MatchManager.slots.filter(s => s.isJoined).length < 2;
    startMatchBtn.textContent = startMatchBtn.disabled ? 'NEED 2 PLAYERS' : modalAutoSec > 0 ? `START NOW (${modalAutoSec}s)` : 'START BRAWL';
    startMatchBtn.onclick = () => {
      this.qrModalOpen = false;
      MatchManager.startNewMatch();
    };

    footerBtns.append(reopenBtn, closeRoomBtn, startMatchBtn);
    actions.appendChild(footerBtns);
    infoCol.appendChild(actions);

    body.appendChild(infoCol);
    modal.appendChild(body);
    backdrop.appendChild(modal);
    return backdrop;
  }

  private renderInMatchHud(): void {
    if (!this.root) return;

    const hud = document.createElement('div');
    hud.className = 'inmatch-hud';

    // World HP bars container
    const worldBars = document.createElement('div');
    worldBars.className = 'world-bars-layer';
    this.worldBarsLayer = worldBars;
    hud.appendChild(worldBars);

    // Top row: Fighter cards + Timer/Controls
    const topBar = document.createElement('div');
    topBar.className = 'hud-top-bar';

    const cardsRow = document.createElement('div');
    cardsRow.className = `hud-fighter-cards ${MatchManager.fighters.length > 6 ? 'compact' : ''}`;

    const targetScore = ConfigManager.current.match.pointsToWin;
    for (const f of MatchManager.fighters) {
      const slot = MatchManager.slots[f.slotIndex];
      const card = document.createElement('div');
      card.className = 'hud-fighter-card';
      card.dataset.cardClass = ClassId[f.classDef.id];

      const stripeCol =
        f.teamIndex === 0
          ? '#ffcc33'
          : f.teamIndex === 1
            ? '#47bdff'
            : toCssRgba(f.classDef.accentColor);
      card.style.borderLeft = `6px solid ${stripeCol}`;

      const headerRow = document.createElement('div');
      headerRow.className = 'hud-fighter-header';
      const nameLabelEl = document.createElement('span');
      nameLabelEl.className = 'hud-fighter-name';
      nameLabelEl.textContent = slot.name;
      nameLabelEl.dataset.fighter = f.classDef.tuning.displayName;
      const hpTagEl = document.createElement('span');
      hpTagEl.className = 'hud-fighter-hp';
      hpTagEl.textContent = `${f.currentHealth}/${f.maxHealth}HP`;
      headerRow.append(nameLabelEl, hpTagEl);
      card.appendChild(headerRow);

      const pips = document.createElement('div');
      pips.className = 'hud-score-pips';
      for (let p = 0; p < targetScore; p++) {
        const pip = document.createElement('span');
        pip.className = `hud-pip ${p < slot.wins ? 'filled' : ''}`;
        pips.appendChild(pip);
      }
      card.appendChild(pips);

      const blessingEl = document.createElement('div');
      blessingEl.className = 'hud-blessing-tag';
      card.appendChild(blessingEl);

      const abilTrack = document.createElement('div');
      abilTrack.className = 'hud-bar-track abil';
      const abilFill = document.createElement('div');
      abilFill.className = 'hud-bar-fill';
      abilTrack.appendChild(abilFill);
      card.appendChild(abilTrack);

      const dashTrack = document.createElement('div');
      dashTrack.className = 'hud-bar-track dash';
      const dashFill = document.createElement('div');
      dashFill.className = 'hud-bar-fill dash-fill';
      dashTrack.appendChild(dashFill);
      card.appendChild(dashTrack);

      cardsRow.appendChild(card);

      // World HP Bar + Overhead Tag
      const worldBar = document.createElement('div');
      worldBar.className = f.isBot ? 'world-hp-bar' : 'world-hp-bar human';

      const worldTag = document.createElement('div');
      worldTag.className = 'world-hp-tag';
      const slotInfo = MatchManager.slots[f.slotIndex];
      const rawTag = !f.isBot
        ? slotInfo?.name && !slotInfo.name.startsWith('Player ')
          ? slotInfo.name
          : `P${f.slotIndex + 1}`
        : `BOT`;
      worldTag.textContent = rawTag;
      worldTag.style.color = toCssRgba(f.classDef.accentColor);
      worldBar.appendChild(worldTag);

      const worldPips = document.createElement('div');
      worldPips.className = 'world-hp-pips';
      const segs: HTMLElement[] = [];
      for (let h = 0; h < Math.max(1, f.maxHealth); h++) {
        const seg = document.createElement('div');
        seg.className = 'world-hp-seg';
        worldPips.appendChild(seg);
        segs.push(seg);
      }
      worldBar.appendChild(worldPips);
      this.worldBarsLayer.appendChild(worldBar);

      this.fighterHudRefs.push({
        fighter: f,
        cardEl: card,
        nameLabelEl,
        hpTagEl,
        blessingEl,
        abilFillEl: abilFill,
        dashFillEl: dashFill,
        worldBarEl: worldBar,
        worldSegEls: segs,
      });
    }
    topBar.appendChild(cardsRow);

    // Top-right column
    const rightCol = document.createElement('div');
    rightCol.className = 'hud-top-right';

    const timerBox = document.createElement('div');
    timerBox.className = 'hud-timer-box';
    const timerVal = document.createElement('div');
    timerVal.className = 'hud-timer-val';
    const arenaName = document.createElement('div');
    arenaName.className = 'hud-arena-name';
    timerBox.append(timerVal, arenaName);
    this.timerBoxEl = timerBox;
    this.timerValueEl = timerVal;
    this.arenaNameEl = arenaName;
    rightCol.appendChild(timerBox);

    const btns = document.createElement('div');
    btns.className = 'hud-quick-btns';
    const slBtn = document.createElement('button');
    slBtn.className = 'rf-btn';
    slBtn.textContent = MatchManager.slots.some(s => s.pad) ? 'Pause [Menu]' : 'Pause [Esc]';
    slBtn.onclick = () => ConfigSliderDrawer.toggle();

    const lobbyBtn = document.createElement('button');
    lobbyBtn.className = 'rf-btn';
    lobbyBtn.textContent = 'Lobby';
    lobbyBtn.onclick = () => MatchManager.returnToLobby();

    btns.append(slBtn, lobbyBtn);
    rightCol.appendChild(btns);
    topBar.appendChild(rightCol);
    hud.appendChild(topBar);

    // Status Banner
    const banner = document.createElement('div');
    banner.className = 'hud-status-banner';
    banner.style.display = 'none';
    this.statusBannerEl = banner;
    hud.appendChild(banner);

    // Kill Feed
    const killFeed = document.createElement('div');
    killFeed.className = 'hud-kill-feed';
    killFeed.style.display = 'none';
    this.killFeedEl = killFeed;
    hud.appendChild(killFeed);

    // Bottom Player Action Dock (local keyboard/gamepad P1 only)
    const slot0 = MatchManager.slots[0];
    const p1 =
      slot0 && (slot0.controlType === 'human' || slot0.pad)
        ? MatchManager.fighters.find((f) => !f.isBot && f.slotIndex === 0)
        : undefined;
    if (p1) {
      const cls = p1.classDef;
      const tuning = cls.tuning;
      const accent = toCssRgba(cls.accentColor);

      const dock = document.createElement('div');
      dock.className = 'hud-action-dock';
      dock.style.borderTop = `3px solid ${accent}`;

      // Tile 1: Basic Attack
      const t1 = document.createElement('div');
      t1.className = 'dock-tile dock-atk';
      t1.innerHTML = `<div class="dock-title">[${slot0.pad ? 'A / ✕' : 'LMB'}] ${cls.basicAttackName.toUpperCase()}</div>`;
      const atkSub = document.createElement('div');
      atkSub.className = 'dock-sub';
      const atkTrack = document.createElement('div');
      atkTrack.className = 'dock-bar-track';
      const atkBar = document.createElement('div');
      atkBar.className = 'dock-bar-fill';
      atkBar.style.backgroundColor = accent;
      atkTrack.appendChild(atkBar);
      t1.append(atkSub, atkTrack);
      this.dockAtkSubEl = atkSub;
      this.dockAtkBarEl = atkBar;

      // Tile 2: Jump / Flip
      const tj = document.createElement('div');
      tj.className = 'dock-tile dock-jump';
      tj.innerHTML = `<div class="dock-title">[${slot0.pad ? 'X / □' : 'SPACE'}] JUMP</div>`;
      const jumpSub = document.createElement('div');
      jumpSub.className = 'dock-sub';
      const jumpTrack = document.createElement('div');
      jumpTrack.className = 'dock-bar-track';
      const jumpBar = document.createElement('div');
      jumpBar.className = 'dock-bar-fill';
      jumpTrack.appendChild(jumpBar);
      tj.append(jumpSub, jumpTrack);
      this.dockJumpSubEl = jumpSub;
      this.dockJumpBarEl = jumpBar;

      // Tile 3: Dash
      const t2 = document.createElement('div');
      t2.className = 'dock-tile dock-dash';
      t2.innerHTML = `<div class="dock-title">[${slot0.pad ? 'B / ○' : 'SHIFT'}] DASH</div>`;
      const dashSub = document.createElement('div');
      dashSub.className = 'dock-sub';
      const dashTrack = document.createElement('div');
      dashTrack.className = 'dock-bar-track';
      const dashBar = document.createElement('div');
      dashBar.className = 'dock-bar-fill';
      dashTrack.appendChild(dashBar);
      t2.append(dashSub, dashTrack);
      this.dockDashSubEl = dashSub;
      this.dockDashBarEl = dashBar;

      // Tile 3: Signature Ability
      const t3 = document.createElement('div');
      t3.className = 'dock-tile dock-abil';
      t3.style.borderLeft = `5px solid ${accent}`;

      const abilHead = document.createElement('div');
      abilHead.className = 'dock-abil-head';
      const abilTitle = document.createElement('span');
      abilTitle.className = 'dock-abil-title';
      abilTitle.textContent = `[${slot0.pad ? 'Y / △' : 'RMB / E'}] ${tuning.abilityName.toUpperCase()}`;

      const abilTag = document.createElement('span');
      abilTag.className = 'dock-abil-tag';
      abilTag.textContent = cls.abilityRoleTag;
      abilTag.style.backgroundColor = toCssRgba(
        {
          r: cls.accentColor.r * 0.32,
          g: cls.accentColor.g * 0.32,
          b: cls.accentColor.b * 0.32,
        },
        0.92
      );

      const abilStatus = document.createElement('span');
      abilStatus.className = 'dock-abil-status';
      abilHead.append(abilTitle, abilTag, abilStatus);

      const abilHint = document.createElement('div');
      abilHint.className = 'dock-abil-hint';

      const abilTrack = document.createElement('div');
      abilTrack.className = 'dock-bar-track';
      const abilBar = document.createElement('div');
      abilBar.className = 'dock-bar-fill';
      abilTrack.appendChild(abilBar);

      t3.append(abilHead, abilHint, abilTrack);
      this.dockAbilStatusEl = abilStatus;
      this.dockAbilHintEl = abilHint;
      this.dockAbilBarEl = abilBar;
      this.dockAbilTileEl = t3;

      dock.append(t1, tj, t2, t3);
      this.actionDockEl = dock;
      hud.appendChild(dock);
    } else {
      this.actionDockEl = null;
    }

    this.root.appendChild(hud);
  }

  private renderResults(): void {
    if (!this.root) return;
    const final = MatchManager.state === MatchState.MatchOver;
    const phones = MatchManager.connectedPhones;
    const overlay = document.createElement('div');
    overlay.className = 'matchover-overlay';
    const card = document.createElement('section');
    card.className = 'matchover-card';
    const line = (style: string, text: string) => {
      const el = document.createElement('div');
      el.className = style;
      el.textContent = text;
      card.appendChild(el);
      return el;
    };

    const stage = final ? 'Final leaderboard' : 'Leaderboard';
    line('matchover-stage', `${stage}  •  Round ${MatchManager.roundNumber}  •  First to ${ConfigManager.current.match.pointsToWin} wins`);
    line('matchover-title', MatchManager.statusBanner);
    card.appendChild(leaderboard(MatchManager.standings, undefined, id => ClassCatalog.get(id).tuning.displayName));
    line('matchover-key', scoringKey);
    const awards = final && MatchManager.buildAwardsSummary();
    if (awards) line('matchover-awards', awards);

    if (!final) {
      line('matchover-ready round-countdown', `Next round in ${Math.ceil(MatchManager.countdownRemaining)}`);
    } else if (phones.length) {
      const ready = phones.filter(s => s.phoneReady).length;
      const progress = line('matchover-ready', `Rematch  •  ${ready}/${phones.length} phones ready`);
      for (const slot of phones) {
        const pill = document.createElement('span');
        pill.textContent = `P${slot.slotIndex + 1}${slot.phoneReady ? ' ✓' : ''}`;
        if (slot.phoneReady) pill.className = 'ready';
        progress.appendChild(pill);
      }
    }
    const actions = line('matchover-btns', '');
    if (final && !phones.length) {
      const button = document.createElement('button');
      button.className = 'rf-btn rf-btn-accent';
      button.textContent = 'REMATCH [ENTER]';
      button.onclick = () => MatchManager.continueFromResults();
      actions.appendChild(button);
    }
    const lobby = document.createElement('button');
    lobby.className = 'rf-btn';
    lobby.textContent = final ? 'CHANGE CLASSES' : 'BACK TO LOBBY';
    lobby.onclick = () => MatchManager.returnToLobby();
    actions.appendChild(lobby);
    overlay.appendChild(card);
    this.root.appendChild(overlay);
  }
}

export const PartyHudUI = new PartyHudUIImpl();
