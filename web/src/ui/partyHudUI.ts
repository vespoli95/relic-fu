import * as THREE from 'three';
import { ArenaBuilder } from '../arena/arenaBuilder';
import { getBlessingDisplayName, RelicBlessingType } from '../arena/arenaInteractables';
import { AudioEngine } from '../audio/audioEngine';
import { ClassCatalog } from '../classes/classCatalog';
import { FighterController } from '../combat/fighterController';
import { ConfigManager } from '../config/configManager';
import { AttackArchetype, ClassId } from '../config/types';
import { MatchManager, MatchState } from '../core/matchManager';
import { toCssRgba } from '../core/visualFactory';
import { BrowserInput, HumanInputSource } from '../input/humanInputSource';
import { ClassPortraitStudio } from './classPortraitStudio';
import { ConfigSliderDrawer } from './configSliderDrawer';

interface FighterHudRefs {
  fighter: FighterController;
  cardEl: HTMLElement;
  hpTagEl: HTMLElement;
  blessingEl: HTMLElement;
  abilFillEl: HTMLElement;
  dashFillEl: HTMLElement;
  worldBarEl: HTMLElement;
  worldSegEls: HTMLElement[];
}

class PartyHudUIImpl {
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
  private dockDashSubEl: HTMLElement | null = null;
  private dockDashBarEl: HTMLElement | null = null;
  private dockAbilStatusEl: HTMLElement | null = null;
  private dockAbilHintEl: HTMLElement | null = null;
  private dockAbilBarEl: HTMLElement | null = null;
  private dockAbilTileEl: HTMLElement | null = null;

  attach(root: HTMLElement): void {
    this.root = root;
    MatchManager.onStateChanged(() => this.render());
    ConfigManager.onConfigChanged(() => {
      if (MatchManager.state === MatchState.Lobby) this.render();
    });
    this.render();
  }

  handleShortcuts(): void {
    if (BrowserInput.wasKeyPressed('F11')) {
      this.toggleFullscreen();
    }

    if (HumanInputSource.wasMenuTogglePressed()) {
      ConfigSliderDrawer.toggle();
      return;
    }

    if (ConfigSliderDrawer.isOpen) return;

    if (MatchManager.state === MatchState.Lobby) {
      if (BrowserInput.wasKeyPressed('KeyA') || BrowserInput.wasKeyPressed('ArrowLeft')) {
        MatchManager.cycleSlotClass(0, -1);
      }
      if (BrowserInput.wasKeyPressed('KeyD') || BrowserInput.wasKeyPressed('ArrowRight')) {
        MatchManager.cycleSlotClass(0, 1);
      }
      if (BrowserInput.wasKeyPressed('Enter') || BrowserInput.wasKeyPressed('Space')) {
        MatchManager.startNewMatch();
      }
    } else if (MatchManager.state === MatchState.MatchOver) {
      if (BrowserInput.wasKeyPressed('Enter') || BrowserInput.wasKeyPressed('Space')) {
        MatchManager.startNewMatch();
      }
    } else {
      if (BrowserInput.wasKeyPressed('Escape')) {
        MatchManager.returnToLobby();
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

    if (MatchManager.state === MatchState.Lobby) {
      ClassPortraitStudio.blitToCanvases(this.root);
      return;
    }

    // Dynamic in-match HUD updates without rebuilding DOM
    if (this.timerBoxEl && this.timerValueEl && this.arenaNameEl) {
      this.timerBoxEl.classList.toggle('sudden-death', MatchManager.isSuddenDeath);
      this.timerValueEl.textContent = MatchManager.isSuddenDeath
        ? 'SUDDEN DEATH!'
        : `R${MatchManager.roundNumber} • ${Math.max(0, Math.ceil(MatchManager.roundTimerRemaining))}s`;
      this.arenaNameEl.textContent = ArenaBuilder.currentArenaName;
    }

    if (this.statusBannerEl) {
      const banner = MatchManager.statusBanner;
      this.statusBannerEl.style.display = banner ? 'flex' : 'none';
      this.statusBannerEl.textContent = banner;
    }

    if (this.killFeedEl) {
      const kf = MatchManager.killFeedText;
      this.killFeedEl.style.display = kf ? 'flex' : 'none';
      this.killFeedEl.textContent = kf;
    }

    const projVec = new THREE.Vector3();
    const showWorldBars =
      MatchManager.state === MatchState.Playing || MatchManager.state === MatchState.Countdown;

    for (const ref of this.fighterHudRefs) {
      const f = ref.fighter;
      ref.cardEl.classList.toggle('ko', !f.isAlive);
      const hpTag = f.isAlive ? `${f.currentHealth}/${f.maxHealth}HP` : 'KO';
      const devTag = !f.isBot && ConfigManager.current.match.devUnkillablePlayer ? ' [GOD]' : '';
      const slot = MatchManager.slots[f.slotIndex];
      ref.hpTagEl.textContent = `${slot.name} (${f.classDef.tuning.displayName}) ${hpTag}${devTag}`;

      ref.blessingEl.textContent =
        f.activeBlessing !== RelicBlessingType.None
          ? `★ ${getBlessingDisplayName(f.activeBlessing)}`
          : '';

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

          const god = !f.isBot && ConfigManager.current.match.devUnkillablePlayer;
          for (let h = 0; h < ref.worldSegEls.length; h++) {
            const filled = h < f.currentHealth;
            ref.worldSegEls[h].style.backgroundColor = filled
              ? god
                ? '#52f0ff'
                : '#52eb6b'
              : 'rgba(61, 36, 41, 0.85)';
          }
        }
      }
    }

    // Player 1 Action Dock
    if (this.actionDockEl) {
      const p1 = MatchManager.fighters.find((f) => !f.isBot && f.slotIndex === 0);
      if (!showWorldBars || !p1 || !p1.isAlive) {
        this.actionDockEl.style.display = 'none';
      } else {
        this.actionDockEl.style.display = 'flex';
        const cls = p1.classDef;
        const priReady = 1 - p1.primaryCooldownNormalized;

        if (this.dockAtkSubEl && this.dockAtkBarEl) {
          let sub = 'Homing bolt (1 dmg)';
          if (cls.isMelee) sub = '1-SHOT MELEE KO!';
          else if (cls.archetype === AttackArchetype.RangedBow) {
            sub =
              p1.chargeNormalized > 0.01
                ? `Drawing ${Math.round(p1.chargeNormalized * 100)}% (2 dmg!)`
                : 'Hold to draw bow';
          } else if (cls.archetype === AttackArchetype.RangedFireball) {
            sub = 'Explosive splash (1 dmg)';
          }
          this.dockAtkSubEl.textContent = sub;
          const atkBar =
            cls.archetype === AttackArchetype.RangedBow && p1.chargeNormalized > 0.01
              ? p1.chargeNormalized
              : priReady;
          this.dockAtkBarEl.style.width = `${(atkBar * 100).toFixed(1)}%`;
        }

        if (this.dockDashSubEl && this.dockDashBarEl) {
          const dashReady = 1 - p1.dashCooldownNormalized;
          this.dockDashSubEl.textContent = dashReady >= 0.99 ? 'Dodge / Moats' : 'Recharging...';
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

          this.dockAbilTileEl.classList.toggle('ready', isReady);
          this.dockAbilStatusEl.textContent =
            activeRem > 0.05
              ? `ACTIVE (${activeRem.toFixed(1)}s)`
              : isReady
                ? 'READY!'
                : `${p1.abilityCooldownSecondsRemaining.toFixed(1)}s`;

          let hint = cls.abilityShortHint;
          if (cls.id === ClassId.Shadowblade && p1.isShadowStrikeEmpowered) {
            hint = 'EMPOWERED LUNGE READY — your next 1-shot dagger strike leaps twice as far!';
          }
          this.dockAbilHintEl.textContent = hint;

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
    } else if (MatchManager.state === MatchState.MatchOver) {
      this.renderInMatchHud();
      this.renderMatchOverOverlay();
    } else {
      this.renderInMatchHud();
    }
  }

  private renderLobby(): void {
    if (!this.root) return;
    const cfg = ConfigManager.current;

    const lobby = document.createElement('div');
    lobby.className = 'lobby-screen';

    // Top-right Fullscreen & Audio buttons
    const topRight = document.createElement('div');
    topRight.className = 'lobby-top-actions';
    const audioBtn = document.createElement('button');
    audioBtn.className = 'rf-btn';
    audioBtn.textContent = AudioEngine.isMuted ? 'AUDIO: MUTED' : 'AUDIO: ON';
    audioBtn.onclick = () => {
      AudioEngine.toggleMuted();
      audioBtn.textContent = AudioEngine.isMuted ? 'AUDIO: MUTED' : 'AUDIO: ON';
    };
    topRight.appendChild(audioBtn);

    const fsBtn = document.createElement('button');
    fsBtn.className = 'rf-btn';
    fsBtn.textContent = document.fullscreenElement ? 'WINDOWED (F11)' : 'FULLSCREEN (F11)';
    fsBtn.onclick = () => this.toggleFullscreen();
    topRight.appendChild(fsBtn);
    lobby.appendChild(topRight);

    // Title
    const header = document.createElement('div');
    header.className = 'lobby-header';
    header.innerHTML = `
      <h1 class="lobby-title">RELIC FU</h1>
      <div class="lobby-subtitle">MYSTICAL MEDIEVAL ARENA BRAWLER &nbsp;•&nbsp; 1-SHOT MELEE STRIKES &amp; UNIQUE RANGED CLASSES</div>
    `;
    lobby.appendChild(header);

    // Rule Bar
    const ruleBar = document.createElement('div');
    ruleBar.className = 'lobby-rule-bar';

    const modeBtn = document.createElement('button');
    modeBtn.className = 'rf-btn';
    modeBtn.textContent = cfg.match.teamMode
      ? 'MODE: TEAMS (SUN vs MOON)'
      : 'MODE: FREE-FOR-ALL';
    modeBtn.onclick = () => {
      cfg.match.teamMode = !cfg.match.teamMode;
      ConfigManager.notifyLiveEdit();
    };

    const arenaBtn = document.createElement('button');
    arenaBtn.className = 'rf-btn';
    arenaBtn.textContent =
      cfg.arena.arenaPreset === 0
        ? 'ARENA: ROTATE ALL 4'
        : `ARENA: ${ArenaBuilder.getThemeName(cfg.arena.arenaPreset).toUpperCase()}`;
    arenaBtn.onclick = () => {
      cfg.arena.arenaPreset = (cfg.arena.arenaPreset + 1) % 5;
      ConfigManager.notifyLiveEdit();
      ArenaBuilder.buildArena(1);
    };

    const shrineBtn = document.createElement('button');
    shrineBtn.className = 'rf-btn';
    shrineBtn.textContent = cfg.match.enableRelicShrines
      ? 'RELIC SHRINES: ON'
      : 'RELIC SHRINES: OFF';
    shrineBtn.onclick = () => {
      cfg.match.enableRelicShrines = !cfg.match.enableRelicShrines;
      ConfigManager.notifyLiveEdit();
    };

    const ptsBtn = document.createElement('button');
    ptsBtn.className = 'rf-btn';
    ptsBtn.textContent = `WIN SCORE: ${cfg.match.pointsToWin}`;
    ptsBtn.onclick = () => {
      cfg.match.pointsToWin = cfg.match.pointsToWin >= 10 ? 3 : cfg.match.pointsToWin + 1;
      ConfigManager.notifyLiveEdit();
    };

    ruleBar.append(modeBtn, arenaBtn, shrineBtn, ptsBtn);
    lobby.appendChild(ruleBar);

    // 6 Fighter Cards Grid
    const grid = document.createElement('div');
    grid.className = 'lobby-cards-grid';

    for (let i = 0; i < MatchManager.slots.length; i++) {
      const slot = MatchManager.slots[i];
      const classDef = ClassCatalog.get(slot.selectedClass);
      const tuning = classDef.tuning;
      const accentCss = slot.isJoined
        ? toCssRgba(classDef.accentColor)
        : '#4d5261';

      const card = document.createElement('div');
      card.className = 'lobby-card';

      const topStripe = document.createElement('div');
      topStripe.className = 'lobby-card-stripe';
      topStripe.style.backgroundColor = accentCss;
      card.appendChild(topStripe);

      const nameEl = document.createElement('div');
      nameEl.className = 'lobby-card-name';
      nameEl.textContent = slot.name;
      card.appendChild(nameEl);

      if (i > 0) {
        const modeLabel = !slot.isJoined ? 'JOIN (OFF)' : slot.isBot ? 'AI BOT' : 'HUMAN';
        const toggleBtn = document.createElement('button');
        toggleBtn.className = 'rf-btn lobby-slot-btn';
        toggleBtn.textContent = modeLabel;
        toggleBtn.onclick = () => MatchManager.toggleSlotMode(i);
        card.appendChild(toggleBtn);
      } else {
        const hostTag = document.createElement('div');
        hostTag.className = 'lobby-host-tag';
        hostTag.textContent = 'HOST (MOUSE + WASD)';
        card.appendChild(hostTag);
      }

      if (!slot.isJoined) {
        const openHint = document.createElement('div');
        openHint.className = 'lobby-open-hint';
        openHint.innerHTML = 'Click JOIN above<br/>for Bot or<br/>Gamepad';
        card.appendChild(openHint);
        grid.appendChild(card);
        continue;
      }

      if (cfg.match.teamMode) {
        const teamBtn = document.createElement('button');
        teamBtn.className = `rf-btn lobby-team-btn ${slot.teamIndex === 0 ? 'sun' : 'moon'}`;
        teamBtn.textContent = slot.teamIndex === 0 ? 'SUN TEAM (GOLD)' : 'MOON TEAM (AZURE)';
        teamBtn.onclick = () => MatchManager.toggleSlotTeam(i);
        card.appendChild(teamBtn);
      }

      // Class Switcher
      const switcher = document.createElement('div');
      switcher.className = 'lobby-class-switcher';
      const prevBtn = document.createElement('button');
      prevBtn.className = 'rf-btn lobby-arrow-btn';
      prevBtn.textContent = '<';
      prevBtn.onclick = () => MatchManager.cycleSlotClass(i, -1);

      const classLabel = document.createElement('div');
      classLabel.className = 'lobby-class-label';
      classLabel.textContent = tuning.displayName.toUpperCase();
      classLabel.style.backgroundColor = toCssRgba(
        {
          r: classDef.primaryColor.r * 0.45,
          g: classDef.primaryColor.g * 0.45,
          b: classDef.primaryColor.b * 0.45,
        },
        0.92
      );

      const nextBtn = document.createElement('button');
      nextBtn.className = 'rf-btn lobby-arrow-btn';
      nextBtn.textContent = '>';
      nextBtn.onclick = () => MatchManager.cycleSlotClass(i, 1);

      switcher.append(prevBtn, classLabel, nextBtn);
      card.appendChild(switcher);

      // Live 3D Portrait Canvas
      const portBox = document.createElement('div');
      portBox.className = 'lobby-portrait-box';
      portBox.style.borderColor = toCssRgba(classDef.accentColor);
      const canvas = document.createElement('canvas');
      canvas.width = 200;
      canvas.height = 140;
      canvas.className = 'portrait-canvas';
      canvas.dataset.portraitClass = String(slot.selectedClass);
      portBox.appendChild(canvas);

      const archPill = document.createElement('div');
      archPill.className = `lobby-arch-pill ${classDef.isMelee ? 'melee' : 'ranged'}`;
      archPill.textContent = classDef.isMelee ? 'MELEE • 1-SHOT KO' : 'RANGED • UNIQUE SHOT';
      portBox.appendChild(archPill);
      card.appendChild(portBox);

      // Basic Attack Box
      const atkBox = document.createElement('div');
      atkBox.className = 'lobby-info-box';
      atkBox.innerHTML = `
        <div class="lobby-info-title">[LMB] ${classDef.basicAttackName}</div>
        <div class="lobby-info-body">${classDef.basicAttackSummary}</div>
      `;
      card.appendChild(atkBox);

      // Signature Ability Box
      const abilBox = document.createElement('div');
      abilBox.className = 'lobby-info-box lobby-abil-box';
      const tagBg = toCssRgba(
        {
          r: classDef.accentColor.r * 0.36,
          g: classDef.accentColor.g * 0.36,
          b: classDef.accentColor.b * 0.36,
        },
        0.92
      );
      abilBox.innerHTML = `
        <div class="lobby-abil-tag" style="background:${tagBg}">[E] ${tuning.abilityName.toUpperCase()} • ${classDef.abilityRoleTag}</div>
        <div class="lobby-info-body">${tuning.abilityDescription}</div>
      `;
      card.appendChild(abilBox);

      grid.appendChild(card);
    }

    lobby.appendChild(grid);

    // Bottom Actions
    const actions = document.createElement('div');
    actions.className = 'lobby-bottom-actions';
    const startBtn = document.createElement('button');
    startBtn.className = 'rf-btn rf-btn-accent lobby-start-btn';
    startBtn.textContent = 'START BRAWL';
    startBtn.onclick = () => MatchManager.startNewMatch();

    const slidersBtn = document.createElement('button');
    slidersBtn.className = 'rf-btn lobby-sliders-btn';
    slidersBtn.textContent = 'CONFIG SLIDERS (F1)';
    slidersBtn.onclick = () => ConfigSliderDrawer.toggle();

    actions.append(startBtn, slidersBtn);
    lobby.appendChild(actions);

    // Controls Footer
    const footer = document.createElement('div');
    footer.className = 'lobby-controls-footer';
    footer.innerHTML = `
      <div>PC (P1): WASD = Move | Mouse Cursor = Aim | LMB / Space = Class Basic Attack | RMB / E = Class Ability | Shift = Dash | F1 = Sliders</div>
      <div>GAMEPAD / P2: Stick / Arrows = Move &amp; Aim | South (A/B) / R-Shift = Attack | North/West / Enter = Ability | East/ZL / R-Ctrl = Dash</div>
      <div>COMBAT: Melee heroes (Templar, Shadowblade) 1-SHOT KO up close! Ranged heroes (Ranger Bow, Pyromancer Fireball, Necromancer Soul Bolt) chip down 3-HP rivals from afar!</div>
    `;
    lobby.appendChild(footer);

    this.root.appendChild(lobby);
    ClassPortraitStudio.blitToCanvases(this.root);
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
    cardsRow.className = 'hud-fighter-cards';

    const targetScore = ConfigManager.current.match.pointsToWin;
    for (const f of MatchManager.fighters) {
      const slot = MatchManager.slots[f.slotIndex];
      const card = document.createElement('div');
      card.className = 'hud-fighter-card';

      const stripeCol =
        f.teamIndex === 0
          ? '#ffcc33'
          : f.teamIndex === 1
            ? '#47bdff'
            : toCssRgba(f.classDef.accentColor);
      card.style.borderLeft = `6px solid ${stripeCol}`;

      const hpTagEl = document.createElement('div');
      hpTagEl.className = 'hud-fighter-name';
      hpTagEl.textContent = `${slot.name} (${f.classDef.tuning.displayName}) ${f.currentHealth}/${f.maxHealth}HP`;
      card.appendChild(hpTagEl);

      const pips = document.createElement('div');
      pips.className = 'hud-score-pips';
      for (let p = 0; p < targetScore; p++) {
        const pip = document.createElement('span');
        pip.className = `hud-pip ${p < slot.score ? 'filled' : ''}`;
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

      // World HP Bar
      const worldBar = document.createElement('div');
      worldBar.className = 'world-hp-bar';
      const segs: HTMLElement[] = [];
      for (let h = 0; h < Math.max(1, f.maxHealth); h++) {
        const seg = document.createElement('div');
        seg.className = 'world-hp-seg';
        worldBar.appendChild(seg);
        segs.push(seg);
      }
      this.worldBarsLayer.appendChild(worldBar);

      this.fighterHudRefs.push({
        fighter: f,
        cardEl: card,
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
    slBtn.textContent = 'Sliders [F1]';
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

    // Bottom Player Action Dock (P1)
    const p1 = MatchManager.fighters.find((f) => !f.isBot && f.slotIndex === 0);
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
      t1.innerHTML = `<div class="dock-title">[LMB] ${cls.basicAttackName.toUpperCase()}</div>`;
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

      // Tile 2: Dash
      const t2 = document.createElement('div');
      t2.className = 'dock-tile dock-dash';
      t2.innerHTML = `<div class="dock-title">[SHIFT] DASH</div>`;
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
      abilTitle.textContent = `[RMB / E] ${tuning.abilityName.toUpperCase()}`;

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

      dock.append(t1, t2, t3);
      this.actionDockEl = dock;
      hud.appendChild(dock);
    } else {
      this.actionDockEl = null;
    }

    this.root.appendChild(hud);
  }

  private renderMatchOverOverlay(): void {
    if (!this.root) return;
    const overlay = document.createElement('div');
    overlay.className = 'matchover-overlay';

    const card = document.createElement('div');
    card.className = 'matchover-card';

    const title = document.createElement('div');
    title.className = 'matchover-title';
    title.textContent = MatchManager.statusBanner;
    card.appendChild(title);

    const rows = document.createElement('div');
    rows.className = 'matchover-rows';
    for (const s of MatchManager.slots) {
      if (!s.isJoined) continue;
      const clsName = ClassCatalog.get(s.selectedClass).tuning.displayName;
      const teamTag = ConfigManager.current.match.teamMode
        ? s.teamIndex === 0
          ? '[SUN] '
          : '[MOON] '
        : '';
      const row = document.createElement('div');
      row.className = 'matchover-row';
      row.textContent = `${teamTag}${s.name} (${clsName})  —  ${s.score} pts  |  ${s.matchKills} KOs  |  ${s.matchDeflects} Deflects`;
      rows.appendChild(row);
    }
    card.appendChild(rows);

    const awards = MatchManager.buildAwardsSummary();
    if (awards) {
      const awardsBox = document.createElement('div');
      awardsBox.className = 'matchover-awards';
      awardsBox.textContent = awards;
      card.appendChild(awardsBox);
    }

    const btnRow = document.createElement('div');
    btnRow.className = 'matchover-btns';

    const rematchBtn = document.createElement('button');
    rematchBtn.className = 'rf-btn rf-btn-accent';
    rematchBtn.textContent = 'REMATCH';
    rematchBtn.onclick = () => MatchManager.startNewMatch();

    const lobbyBtn = document.createElement('button');
    lobbyBtn.className = 'rf-btn';
    lobbyBtn.textContent = 'CHANGE CLASSES';
    lobbyBtn.onclick = () => MatchManager.returnToLobby();

    btnRow.append(rematchBtn, lobbyBtn);
    card.appendChild(btnRow);

    overlay.appendChild(card);
    this.root.appendChild(overlay);
  }
}

export const PartyHudUI = new PartyHudUIImpl();
