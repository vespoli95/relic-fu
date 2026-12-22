import { Gamepads, PadFrame } from '../input/gamepads';
import { ClassId } from '../config/types';
import { leaderboard, scoringKey } from '../ui/leaderboard';
import {
  HapticEvent,
  HostStateSyncMessage,
  HostWelcomeMessage,
  PhoneClassInfo,
  sanitizePlayerName,
  sanitizeRoomCode,
  TransportKind,
} from '../net/protocol';
import '../ui/manuscript.css';
import './controller.css';
import {
  ClientConnectionState,
  loadSavedPlayerName,
  PhoneControllerClient,
  savePlayerName,
} from './phoneClient';

type ScreenView = 'join' | 'lobby' | 'match';

interface WakeLockSentinelLike {
  released: boolean;
  release(): Promise<void>;
}

const DEFAULT_CLASSES: PhoneClassInfo[] = [
  {
    id: 0,
    name: 'Templar',
    title: 'Oathbound Paladin',
    isMelee: true,
    isBow: false,
    accentHex: '#ffcc3d',
    primaryHex: '#d6deeb',
    weaponName: 'Radiant Greatsword',
    basicAttackName: 'Radiant Cleave',
    basicAttackSummary: 'MELEE: Wide greatsword slash (2 damage).',
    abilityName: 'Aegis Slam',
    abilityRoleTag: 'SHOCKWAVE • SHIELD',
    abilityDescription: '4.0m golden blast (1 dmg), reflects projectiles, & 3.2s shield + haste.',
    abilityCooldown: 5.5,
  },
  {
    id: 1,
    name: 'Ranger',
    title: 'Sylvan Marksman',
    isMelee: false,
    isBow: true,
    accentHex: '#8af56b',
    primaryHex: '#338547',
    weaponName: 'Recurve Longbow',
    basicAttackName: 'Longbow Arrow',
    basicAttackSummary: 'Hold to draw — quick shot (1 dmg) or full draw (2 dmg!).',
    abilityName: "Hunter's Volley",
    abilityRoleTag: '5-ARROW BARRAGE',
    abilityDescription: 'Fires 5 piercing arrows (center 2 dmg) & hops backward.',
    abilityCooldown: 4.2,
  },
  {
    id: 2,
    name: 'Necromancer',
    title: 'Gravelord',
    isMelee: false,
    isBow: false,
    accentHex: '#ad61ff',
    primaryHex: '#422961',
    weaponName: 'Bone Reaper Scythe',
    basicAttackName: 'Soul Bolt',
    basicAttackSummary: 'RANGED HOMING: Fires a curving spectral bolt (1 dmg).',
    abilityName: 'Soul Blink',
    abilityRoleTag: 'BLINK • WRAITH BOMB',
    abilityDescription: 'Teleports through walls, drops 2-dmg Wraith Bomb & slows on arrival.',
    abilityCooldown: 4.5,
  },
  {
    id: 3,
    name: 'Pyromancer',
    title: 'Ember Witch',
    isMelee: false,
    isBow: false,
    accentHex: '#ff801f',
    primaryHex: '#c22e24',
    weaponName: 'Phoenix Flame Staff',
    basicAttackName: 'Fireball',
    basicAttackSummary: 'RANGED SPLASH: Hurls an explosive fireball (1 dmg).',
    abilityName: 'Cinder Nova',
    abilityRoleTag: 'MEGA BLAST • FIRE',
    abilityDescription: '4.8m inferno blast (2 dmg + knockback) & 6 blazing fire pools.',
    abilityCooldown: 5.0,
  },
  {
    id: ClassId.Bandit,
    name: 'Bandit',
    title: 'Highwayman',
    isMelee: true,
    isBow: false,
    accentHex: '#52e6ff',
    primaryHex: '#26386b',
    weaponName: 'Twin Steel Daggers',
    basicAttackName: 'Twin Dagger Slash',
    basicAttackSummary: 'MELEE: 2 damage, or a one-hit KO from stealth.',
    abilityName: 'Smoke Bomb',
    abilityRoleTag: 'STEALTH • AMBUSH',
    abilityDescription: 'Vanish, slow nearby foes and gain 48% speed. Strike from stealth for a one-hit KO.',
    abilityCooldown: 4.8,
  },
  {
    id: ClassId.Warlord, name: 'Warlord', title: 'Breaker of the Forge',
    isMelee: true, isBow: false, accentHex: '#ff9229', primaryHex: '#a54a21',
    weaponName: 'Basalt Maul', basicAttackName: 'Maul Sweep',
    basicAttackSummary: 'A slow, long-reaching hammer swing deals 2 damage.',
    abilityName: 'Fault Line', abilityRoleTag: 'LINE BREAK • PUSH',
    abilityDescription: 'Crack the ground ahead for 2 damage and knock rivals back.', abilityCooldown: 5.5,
  },
  {
    id: ClassId.Witch, name: 'Witch', title: 'Frostweaver',
    isMelee: false, isBow: false, accentHex: '#9bf6ff', primaryHex: '#428cf2',
    weaponName: 'Crescent Staff', basicAttackName: 'Ice Lance',
    basicAttackSummary: 'Fire a fast, straight shard that pierces crates and deals 1 damage.',
    abilityName: 'Winter Hex', abilityRoleTag: 'PULL • SLOW',
    abilityDescription: 'Pull nearby rivals together ahead of you for 1 damage and slow them.', abilityCooldown: 5,
  },
  {
    id: ClassId.Priest, name: 'Priest', title: 'Dawnkeeper',
    isMelee: true, isBow: false, accentHex: '#ffda64', primaryHex: '#a32439',
    weaponName: 'Sunburst Mace', basicAttackName: 'Mace Sweep',
    basicAttackSummary: 'Swing the mace in a wide, short arc for 2 damage.',
    abilityName: 'Holy Volley', abilityRoleTag: 'HOLY BOLTS • HASTE',
    abilityDescription: 'Cast seven bolts of light for 1 damage each and gain a burst of speed.', abilityCooldown: 4.6,
  },
];

class PhoneControllerApp {
  private readonly root: HTMLElement;
  private readonly client: PhoneControllerClient;

  private view: ScreenView = 'join';
  private connState: ClientConnectionState = 'disconnected';
  private statusText = 'Enter the 4-letter Room Code shown on the host screen.';
  private roomCodeInput = '';
  private transportParam: TransportKind | 'auto' = 'auto';
  private nameInput = loadSavedPlayerName();
  private pingMs = 0;

  private classes: PhoneClassInfo[] = DEFAULT_CLASSES;
  private sync: HostStateSyncMessage | null = null;
  private portraitDismissed = false;
  private wakeLock: WakeLockSentinelLike | null = null;
  private flashEl: HTMLElement | null = null;
  private flashTimer: ReturnType<typeof setTimeout> | null = null;

  // Persistent Match DOM refs (never torn down during active touches!)
  private matchEls: {
    screen: HTMLElement;
    slotPill: HTMLElement;
    classTag: HTMLElement;
    hpBar: HTMLElement;
    blessingTag: HTMLElement;
    centerBanner: HTMLElement;
    scorePips: HTMLElement;
    pauseBtn: HTMLButtonElement;
    pingTag: HTMLElement;
    stickZone: HTMLElement;
    stickBase: HTMLElement;
    stickKnob: HTMLElement;
    atkBtn: HTMLElement;
    atkLabel: HTMLElement;
    atkSub: HTMLElement;
    atkAimPip: HTMLElement;
    abilBtn: HTMLElement;
    abilName: HTMLElement;
    abilSub: HTMLElement;
    dashBtn: HTMLElement;
    dashSub: HTMLElement;
    jumpBtn: HTMLElement;
    overlay: HTMLElement;
    overlayTitle: HTMLElement;
    overlaySub: HTMLElement;
    overlayBtn: HTMLButtonElement;
  } | null = null;

  // Live controller input state
  private moveX = 0;
  private moveZ = 0;
  private aimX = 0;
  private aimZ = 0;
  private hasRightAim = false;
  private attackHeld = false;
  private pendingAttackPressed = false;
  private pendingAttackReleased = false;
  private pendingJumpPressed = false;
  private pendingDashPressed = false;
  private pendingAbilityPressed = false;

  // Multi-touch pointer tracking
  private stickPointerId: number | null = null;
  private stickOriginX = 0;
  private stickOriginY = 0;
  private atkPointerId: number | null = null;
  private attackTimer: number | undefined;
  private atkOriginX = 0;
  private atkOriginY = 0;

  // Keyboard fallback for desktop "Test in Tab"
  private keysDown = new Set<string>();
  private pad?: PadFrame;

  constructor(root: HTMLElement) {
    this.root = root;

    if (/iPhone|iPod/.test(navigator.userAgent) && !window.matchMedia('(display-mode: standalone)').matches) {
      document.documentElement.classList.add('ios-browser');
    }
    const params = new URLSearchParams(window.location.search);
    const urlRoom = sanitizeRoomCode(params.get('room') || '');
    const urlT = params.get('t');
    if (urlT === 'ws' || urlT === 'webrtc') {
      this.transportParam = urlT;
    }
    this.roomCodeInput = urlRoom;

    this.client = new PhoneControllerClient({
      onStatusChanged: (state, msg) => {
        this.connState = state;
        this.statusText = msg;
        if (state === 'disconnected' || state === 'error') {
          if (this.view === 'join') this.render();
          else if (state === 'error') {
            this.view = 'join';
            this.matchEls = null;
            this.render();
          }
        } else if (this.view === 'join') {
          this.render();
        }
      },
      onWelcome: (welcome) => this.handleWelcome(welcome),
      onStateSync: (sync) => this.handleStateSync(sync),
      onHaptic: (ev) => this.triggerHaptic(ev),
      onPingMs: (ms) => {
        this.pingMs = ms;
        this.updateConnectionBadge();
      },
      onRejected: (reason) => {
        this.connState = 'error';
        this.statusText = reason;
        this.view = 'join';
        this.matchEls = null;
        this.render();
      },
    });

    this.installGlobalListeners();
    this.startInputSendLoop();
    this.render();

    if (urlRoom.length === 4) {
      void this.client.connect(urlRoom, this.transportParam, this.nameInput);
    }
  }

  private getCurrentClass(): PhoneClassInfo {
    const id = this.sync?.classId ?? 0;
    return this.classes.find((c) => c.id === id) ?? this.classes[0];
  }

  private handleWelcome(msg: HostWelcomeMessage): void {
    this.resetInputs();
    if (Array.isArray(msg.classes) && msg.classes.length > 0) {
      this.classes = msg.classes;
    }
    this.roomCodeInput = msg.roomCode;
    this.sync = {
      type: 'state_sync',
      matchState: msg.matchState,
      roundNumber: 0,
      arenaName: '',
      banner: '',
      teamMode: msg.teamMode,
      slotIndex: msg.slotIndex,
      name: msg.name,
      classId: msg.classId,
      teamIndex: msg.teamIndex,
      ready: msg.ready,
      wins: 0,
      pointsToWin: 5,
      alive: true,
      hp: 5,
      maxHp: 5,
      primaryCd: 0,
      abilityCd: 0,
      abilityActiveRem: 0,
      dashCd: 0,
      chargeNorm: 0,
      isAirborne: false,
      blessing: '',
      joinedCount: 1,
      readyPhoneCount: msg.ready ? 1 : 0,
      connectedPhoneCount: 1,
      paused: false,
      lobbyAutoStartSec: 0,
    };

    this.view = msg.matchState === 'Lobby' ? 'lobby' : 'match';
    this.matchEls = null;
    this.vibrate([20, 25, 30]);
    this.render();
  }

  private handleStateSync(next: HostStateSyncMessage): void {
    const prevState = this.sync?.matchState;
    const prevClass = this.sync?.classId;
    const prevTeam = this.sync?.teamIndex;
    const prevTeamMode = this.sync?.teamMode;
    const prevReady = this.sync?.ready;
    const prevName = this.sync?.name;
    const prevReadyCount = this.sync?.readyPhoneCount;
    const prevConnCount = this.sync?.connectedPhoneCount;
    const prevJoinedCount = this.sync?.joinedCount;
    const prevAutoStart = this.sync?.lobbyAutoStartSec ?? 0;

    const resultsChanged = Boolean(next.standings) !== Boolean(this.sync?.standings);
    const pauseChanged = next.paused !== this.sync?.paused;
    this.sync = next;
    const targetView: ScreenView = next.matchState === 'Lobby' ? 'lobby' : 'match';

    // Rebuild touch targets on pause transitions to release held sticks and attacks.
    if (this.view !== targetView || resultsChanged || (targetView === 'match' && pauseChanged)) {
      this.view = targetView;
      this.resetInputs();
      this.matchEls = null;
      this.render();
      return;
    }

    if (targetView === 'lobby') {
      if (next.lobbyAutoStartSec > 0 && next.lobbyAutoStartSec !== prevAutoStart) {
        this.vibrate(18);
      }
      const lobbyChanged =
        prevState !== next.matchState ||
        prevClass !== next.classId ||
        prevTeam !== next.teamIndex ||
        prevTeamMode !== next.teamMode ||
        prevReady !== next.ready ||
        prevName !== next.name ||
        prevReadyCount !== next.readyPhoneCount ||
        prevConnCount !== next.connectedPhoneCount ||
        prevJoinedCount !== next.joinedCount ||
        prevAutoStart !== next.lobbyAutoStartSec;
      if (lobbyChanged) {
        this.render();
      }
      return;
    }

    if (next.standings) {
      if (next.nextRoundIn !== undefined) {
        const progress = this.root.querySelector('.ctrl-results footer span');
        if (progress) progress.textContent = `Next round in ${next.nextRoundIn}`;
        return;
      }
      // Keep the ready button mounted while other players vote.
      if (prevReady !== next.ready) this.render();
      else if (prevReadyCount !== next.readyPhoneCount || prevConnCount !== next.connectedPhoneCount) {
        const progress = this.root.querySelector('.ctrl-results footer span');
        if (progress) progress.textContent = `${next.readyPhoneCount}/${next.connectedPhoneCount} phones ready`;
      }
      return;
    }

    // In-match: update DOM in-place without tearing down touch targets!
    this.updateMatchHud();
  }

  private resetInputs(): void {
    window.clearTimeout(this.attackTimer);
    this.keysDown.clear();
    this.moveX = 0;
    this.moveZ = 0;
    this.aimX = 0;
    this.aimZ = 0;
    this.hasRightAim = false;
    this.attackHeld = false;
    this.pendingAttackPressed = false;
    this.pendingAttackReleased = false;
    this.pendingJumpPressed = false;
    this.pendingDashPressed = false;
    this.pendingAbilityPressed = false;
    this.stickPointerId = null;
    this.atkPointerId = null;
  }

  private installGlobalListeners(): void {
    const markGesture = () => {
      this.hasUserGesture = true;
    };
    window.addEventListener('pointerdown', markGesture, { passive: true });
    window.addEventListener('keydown', markGesture, { passive: true });

    // Prevent accidental pinch-zoom / context menu during frantic gameplay
    window.addEventListener('contextmenu', (e) => {
      if (this.view === 'match') e.preventDefault();
    });

    document.addEventListener('visibilitychange', () => {
      if (document.visibilityState === 'visible') {
        void this.requestWakeLock();
      } else {
        this.pad = undefined;
        this.resetInputs();
        this.flushInputNow();
      }
    });

    // Desktop keyboard support so "TEST IN TAB" is effortless without touch screen
    window.addEventListener('keydown', (e) => {
      if (this.view !== 'match') return;
      if (document.activeElement?.tagName === 'INPUT') return;
      const code = e.code;
      if (!this.keysDown.has(code)) {
        if (code === 'KeyJ') {
          this.attackHeld = true;
          this.pendingAttackPressed = true;
          this.flushInputNow();
        } else if (code === 'Space') {
          e.preventDefault();
          this.pendingJumpPressed = true;
          this.flushInputNow();
        } else if (code === 'ShiftLeft' || code === 'KeyL') {
          this.pendingDashPressed = true;
          this.flushInputNow();
        } else if (code === 'KeyE' || code === 'KeyQ') {
          this.pendingAbilityPressed = true;
          this.flushInputNow();
        }
      }
      this.keysDown.add(code);
      this.updateKeyboardMove();
    });

    window.addEventListener('keyup', (e) => {
      if (!this.keysDown.has(e.code)) return;
      this.keysDown.delete(e.code);
      if (e.code === 'KeyJ' && this.view === 'match') {
        this.attackHeld = false;
        this.pendingAttackReleased = true;
        this.flushInputNow();
      }
      if (this.view === 'match') {
        this.updateKeyboardMove();
      }
    });
  }

  private updateKeyboardMove(): void {
    if (this.stickPointerId !== null) return;
    let mx = 0;
    let mz = 0;
    if (this.keysDown.has('KeyW') || this.keysDown.has('ArrowUp')) mz -= 1;
    if (this.keysDown.has('KeyS') || this.keysDown.has('ArrowDown')) mz += 1;
    if (this.keysDown.has('KeyA') || this.keysDown.has('ArrowLeft')) mx -= 1;
    if (this.keysDown.has('KeyD') || this.keysDown.has('ArrowRight')) mx += 1;
    const len = Math.hypot(mx, mz);
    this.moveX = len > 0.01 ? mx / len : 0;
    this.moveZ = len > 0.01 ? mz / len : 0;
  }

  private get connectionLabel(): string {
    const ping = this.pingMs > 0 ? `${this.pingMs}ms` : 'LIVE';
    return this.pad ? `PAD · ${ping}` : ping;
  }

  private updateConnectionBadge(): void {
    const badge = this.matchEls?.pingTag ?? this.root.querySelector('[data-ping-badge]');
    if (badge) badge.textContent = this.connectionLabel;
  }

  private pollGamepad(): void {
    if (document.hidden) return;
    Gamepads.poll();
    const previous = this.pad;
    // A phone owns one slot. Keep its pad even when another one connects.
    const pad = Gamepads.find(previous?.device) ?? Gamepads.connected.next().value;
    this.pad = pad;
    if (Boolean(previous) !== Boolean(pad)) this.updateConnectionBadge();
    const state = this.sync;
    if (!state || !this.client.connected || this.view === 'join') return;

    if (this.view === 'lobby' || state.standings) {
      if (!pad) return;
      if (pad.pressed(0)) this.client.sendLobbyAction({ action: 'toggle_ready' });
      else if (this.view === 'lobby') {
        if (pad.classDelta) this.client.sendLobbyAction({ action: 'cycle_class', delta: pad.classDelta });
        if (pad.pressed(3) && state.teamMode) this.client.sendLobbyAction({ action: 'toggle_team' });
        if (pad.pressed(8)) this.client.sendLobbyAction({ action: 'toggle_qr' });
        if (pad.pressed(9) && state.joinedCount >= 2) this.client.sendLobbyAction({ action: 'request_start' });
      }
      return;
    }
    if (pad?.pressed(9)) {
      this.client.sendLobbyAction({ action: state.paused ? 'resume' : 'pause' });
      return;
    }
    if (state.paused) return;
    if (pad?.pressed(0)) this.pendingAttackPressed = true;
    if (previous?.attackHeld && !pad?.attackHeld && !this.attackHeld) this.pendingAttackReleased = true;
    if (pad?.jump) this.pendingJumpPressed = true;
    if (pad?.dash) this.pendingDashPressed = true;
    if (pad?.ability) this.pendingAbilityPressed = true;
    if (this.pendingAttackPressed || this.pendingAttackReleased || this.pendingJumpPressed ||
        this.pendingDashPressed || this.pendingAbilityPressed || (previous && !pad)) {
      this.flushInputNow();
    }
  }

  private startInputSendLoop(): void {
    const poll = () => {
      this.pollGamepad();
      if (Gamepads.available) requestAnimationFrame(poll);
    };
    if (Gamepads.available) requestAnimationFrame(poll);
    // 25 Hz steady stream when in active match (plus immediate flushes on button presses)
    window.setInterval(() => {
      if (this.view !== 'match' || !this.client.connected) return;
      this.flushInputNow();
    }, 40);
  }

  private flushInputNow(): void {
    if (!this.client.connected || this.view !== 'match' || this.sync?.paused || this.sync?.standings) return;

    const pad = this.pad;
    const moving = pad && (pad.moveX || pad.moveZ);
    const aiming = pad && (pad.aimX || pad.aimZ);
    const moveX = moving ? pad.moveX : this.moveX;
    const moveZ = moving ? pad.moveZ : this.moveZ;
    const outAimX = aiming ? pad.aimX : this.hasRightAim ? this.aimX : moveX;
    const outAimZ = aiming ? pad.aimZ : this.hasRightAim ? this.aimZ : moveZ;

    this.client.sendInput({
      moveX: round3(moveX),
      moveZ: round3(moveZ),
      aimX: round3(outAimX),
      aimZ: round3(outAimZ),
      attackHeld: this.attackHeld || !!pad?.attackHeld,
      attackPressed: this.pendingAttackPressed || undefined,
      attackReleased: (this.pendingAttackReleased && !pad?.attackHeld) || undefined,
      jumpPressed: this.pendingJumpPressed || undefined,
      dashPressed: this.pendingDashPressed || undefined,
      abilityPressed: this.pendingAbilityPressed || undefined,
    });

    this.pendingAttackPressed = false;
    this.pendingAttackReleased = false;
    this.pendingJumpPressed = false;
    this.pendingDashPressed = false;
    this.pendingAbilityPressed = false;
  }

  private async enterImmersiveLandscape(showHelp = false): Promise<void> {
    try {
      if (!document.fullscreenElement && document.documentElement.requestFullscreen) {
        await document.documentElement.requestFullscreen();
      }
    } catch {
      // iOS Safari or non-fullscreen environment
    }

    try {
      const orient = screen.orientation as ScreenOrientation & {
        lock?: (o: string) => Promise<void>;
      };
      if (orient?.lock) {
        await orient.lock('landscape');
      }
    } catch {
      // Orientation lock not permitted on some browsers/desktop
    }

    if (showHelp && !document.fullscreenElement && /iPhone|iPod/.test(navigator.userAgent)
        && !window.matchMedia('(display-mode: standalone)').matches) {
      window.alert('Swipe up on the controller header. If the address bar stays visible in Safari, tap the page menu in the address bar, then Hide Toolbar (under … on some versions). For a full-screen controller, choose Share → Add to Home Screen and launch it from there.');
    }
    await this.requestWakeLock();
  }

  private async requestWakeLock(): Promise<void> {
    try {
      const nav = navigator as Navigator & {
        wakeLock?: { request(type: 'screen'): Promise<WakeLockSentinelLike> };
      };
      if (nav.wakeLock && (!this.wakeLock || this.wakeLock.released)) {
        this.wakeLock = await nav.wakeLock.request('screen');
      }
    } catch {
      // Wake lock unavailable (e.g. non-HTTPS LAN)
    }
  }

  private hasUserGesture = false;

  private vibrate(pattern: number | number[]): void {
    const activated =
      this.hasUserGesture ||
      Boolean(
        (navigator as Navigator & { userActivation?: { hasBeenActive?: boolean } }).userActivation
          ?.hasBeenActive
      );
    if (!activated) return;
    try {
      navigator.vibrate?.(pattern);
    } catch {
      // ignore unsupported vibration API
    }
  }

  private triggerHaptic(event: HapticEvent): void {
    if (event === 'ko' || event === 'kill') Gamepads.rumble(this.pad?.device, 0.4, 0.6, 120);
    const cls = this.getCurrentClass();
    switch (event) {
      case 'dash':
        this.vibrate(18);
        this.pulseFlash('#7be8ff', 140);
        break;
      case 'ability':
        this.vibrate(32);
        this.pulseFlash(cls.accentHex, 220);
        break;
      case 'hit':
        this.vibrate([45, 25, 45]);
        this.pulseFlash('#ff3b4a', 260);
        break;
      case 'deflect':
        this.vibrate([22, 18, 35]);
        this.pulseFlash('#ffdb6b', 220);
        break;
      case 'kill':
        this.vibrate([28, 22, 65]);
        this.pulseFlash('#ffd84d', 300);
        break;
      case 'ko':
        this.vibrate([120, 45, 130]);
        this.pulseFlash('#ff1f38', 480);
        break;
      case 'round_start':
        this.vibrate([25, 25, 45]);
        this.pulseFlash(cls.accentHex, 240);
        break;
      case 'round_win':
        this.vibrate([40, 30, 40, 30, 90]);
        this.pulseFlash('#47ff91', 450);
        break;
    }
  }

  private pulseFlash(color: string, ms: number): void {
    if (!this.flashEl) return;
    this.flashEl.style.boxShadow = `inset 0 0 38px 6px ${color}`;
    this.flashEl.style.opacity = '1';
    if (this.flashTimer) clearTimeout(this.flashTimer);
    this.flashTimer = setTimeout(() => {
      if (this.flashEl) this.flashEl.style.opacity = '0';
    }, ms);
  }

  private render(): void {
    this.root.innerHTML = '';

    const flash = document.createElement('div');
    flash.className = 'ctrl-edge-flash';
    this.flashEl = flash;
    this.root.appendChild(flash);

    if (this.view === 'join') {
      this.renderJoinScreen();
    } else if (this.view === 'lobby') {
      this.renderLobbyScreen();
    } else if (this.sync?.standings) {
      this.renderResults(this.sync);
    } else {
      this.renderMatchScreen();
    }

    if (!this.portraitDismissed && this.view !== 'join') {
      this.root.appendChild(this.buildPortraitPrompt());
    }
  }

  private buildPortraitPrompt(): HTMLElement {
    const prompt = document.createElement('div');
    prompt.className = 'ctrl-portrait-guard';
    prompt.innerHTML = `
      <div class="ctrl-portrait-card">
        <div class="ctrl-rotate-icon">📱↻</div>
        <h2>ROTATE PHONE HORIZONTALLY</h2>
        <p>Relic Fu’s gamepad is built for two-thumb landscape grip (Left Stick + Right Action Cluster).</p>
      </div>
    `;
    const card = prompt.querySelector('.ctrl-portrait-card')!;

    const lockBtn = document.createElement('button');
    lockBtn.className = 'ctrl-btn ctrl-btn-gold';
    lockBtn.textContent = 'FULLSCREEN & LOCK LANDSCAPE';
    lockBtn.onclick = () => {
      void this.enterImmersiveLandscape();
    };

    const dismissBtn = document.createElement('button');
    dismissBtn.className = 'ctrl-btn ctrl-btn-ghost';
    dismissBtn.textContent = 'Play in Portrait Anyway';
    dismissBtn.onclick = () => {
      this.portraitDismissed = true;
      prompt.remove();
    };

    card.append(lockBtn, dismissBtn);
    return prompt;
  }

  private renderJoinScreen(): void {
    const wrap = document.createElement('div');
    wrap.className = 'ctrl-join-screen';

    const card = document.createElement('div');
    card.className = 'ctrl-join-card';
    card.innerHTML = `
      <div class="ctrl-brand">
        <h1>Relic Fu</h1>
        <span>PHONE CONTROLLER • UP TO 8 PLAYERS</span>
      </div>
    `;

    const form = document.createElement('form');
    form.className = 'ctrl-join-form';
    form.onsubmit = (e) => {
      e.preventDefault();
      const code = sanitizeRoomCode(codeInput.value);
      const name = sanitizePlayerName(nameField.value, '');
      this.roomCodeInput = code;
      this.nameInput = name;
      if (name) savePlayerName(name);
      void this.enterImmersiveLandscape();
      void this.client.connect(code, this.transportParam, name);
    };

    const codeLabel = document.createElement('label');
    codeLabel.className = 'ctrl-field';
    codeLabel.innerHTML = `<span>ROOM CODE</span>`;
    const codeInput = document.createElement('input');
    codeInput.type = 'text';
    codeInput.maxLength = 4;
    codeInput.autocomplete = 'off';
    codeInput.placeholder = 'ABCD';
    codeInput.className = 'ctrl-code-input';
    codeInput.value = this.roomCodeInput;
    codeInput.oninput = () => {
      codeInput.value = sanitizeRoomCode(codeInput.value);
      this.roomCodeInput = codeInput.value;
    };
    codeLabel.appendChild(codeInput);

    const nameLabel = document.createElement('label');
    nameLabel.className = 'ctrl-field';
    nameLabel.innerHTML = `<span>YOUR NAME (OPTIONAL)</span>`;
    const nameField = document.createElement('input');
    nameField.type = 'text';
    nameField.maxLength = 14;
    nameField.placeholder = 'e.g. Alex';
    nameField.className = 'ctrl-text-input';
    nameField.value = this.nameInput;
    nameField.oninput = () => {
      this.nameInput = nameField.value;
    };
    nameLabel.appendChild(nameField);

    const joinBtn = document.createElement('button');
    joinBtn.type = 'submit';
    joinBtn.className = 'ctrl-btn ctrl-btn-gold ctrl-join-submit';
    joinBtn.disabled = this.connState === 'connecting';
    joinBtn.textContent = this.connState === 'connecting' ? 'CONNECTING...' : 'JOIN ARENA';

    const status = document.createElement('div');
    status.className = `ctrl-join-status ${this.connState}`;
    status.textContent = this.statusText;
    if (this.connState === 'error' && /Android/.test(navigator.userAgent)) {
      status.textContent += this.transportParam === 'ws'
        ? ' Open in Chrome on the host Wi-Fi and allow local network access if prompted.'
        : ' Open the scanned link directly in Chrome and allow local network access if prompted.';
    }

    form.append(codeLabel, nameLabel, joinBtn, status);
    card.appendChild(form);
    wrap.appendChild(card);
    this.root.appendChild(wrap);
  }

  private renderLobbyScreen(): void {
    const s = this.sync;
    if (!s) return;
    const cls = this.getCurrentClass();

    const screen = document.createElement('div');
    screen.className = 'ctrl-lobby-screen';
    screen.style.setProperty('--accent', cls.accentHex);

    // Top Header Bar
    const top = document.createElement('header');
    top.className = 'ctrl-lobby-top';

    const slotBadge = document.createElement('div');
    slotBadge.className = 'ctrl-slot-badge';
    slotBadge.innerHTML = `
      <span class="ctrl-slot-num">P${s.slotIndex + 1}</span>
      <span class="ctrl-slot-name">${escapeHtml(s.name)}</span>
    `;

    const metaRight = document.createElement('div');
    metaRight.className = 'ctrl-top-actions';

    const roomChip = document.createElement('span');
    roomChip.className = 'ctrl-chip';
    roomChip.textContent = `ROOM ${this.roomCodeInput}`;

    const pingChip = document.createElement('span');
    pingChip.className = 'ctrl-chip';
    pingChip.dataset.pingBadge = '1';
    pingChip.textContent = this.connectionLabel;

    const fsBtn = document.createElement('button');
    fsBtn.className = 'ctrl-btn ctrl-btn-sm';
    fsBtn.textContent = document.documentElement.classList.contains('ios-browser') ? 'HIDE BAR' : 'FULLSCREEN';
    fsBtn.onclick = () => void this.enterImmersiveLandscape(true);

    const leaveBtn = document.createElement('button');
    leaveBtn.className = 'ctrl-btn ctrl-btn-sm ctrl-btn-danger';
    leaveBtn.textContent = 'LEAVE';
    leaveBtn.onclick = () => {
      this.client.disconnect();
      this.view = 'join';
      this.matchEls = null;
      this.render();
    };

    const qrBtn = document.createElement('button');
    qrBtn.className = 'ctrl-btn ctrl-btn-sm';
    qrBtn.textContent = 'QR';
    qrBtn.setAttribute('aria-label', 'Toggle QR code on host');
    qrBtn.onclick = () => this.client.sendLobbyAction({ action: 'toggle_qr' });
    metaRight.append(roomChip, pingChip, qrBtn, fsBtn, leaveBtn);
    top.append(slotBadge, metaRight);
    screen.appendChild(top);

    // Main Lobby Body (Two-column landscape layout)
    const body = document.createElement('div');
    body.className = 'ctrl-lobby-body';

    // Left: Class Selector & Info
    const left = document.createElement('section');
    left.className = 'ctrl-class-panel';

    const champRow = document.createElement('div');
    champRow.className = 'ctrl-champ-pills';
    for (const c of this.classes) {
      const btn = document.createElement('button');
      btn.className = `ctrl-champ-pill ${c.id === cls.id ? 'active' : ''}`;
      btn.style.setProperty('--pill-col', c.accentHex);
      btn.innerHTML = `<span class="dot" style="background:${c.accentHex}"></span>${c.name.toUpperCase()}`;
      btn.onclick = () => {
        this.vibrate(14);
        this.client.sendLobbyAction({ action: 'set_class', classId: c.id });
      };
      champRow.appendChild(btn);
    }
    left.appendChild(champRow);

    const heroCard = document.createElement('div');
    heroCard.className = 'ctrl-hero-card';

    const prevArrow = document.createElement('button');
    prevArrow.className = 'ctrl-arrow-btn';
    prevArrow.textContent = '◀';
    prevArrow.onclick = () => {
      this.vibrate(14);
      this.client.sendLobbyAction({ action: 'cycle_class', delta: -1 });
    };

    const heroInfo = document.createElement('div');
    heroInfo.className = 'ctrl-hero-info';
    heroInfo.innerHTML = `
      <div class="ctrl-hero-head">
        <h2>${cls.name}</h2>
        <span class="ctrl-role-tag ${cls.isMelee ? 'melee' : 'ranged'}">${cls.isMelee ? 'MELEE' : 'RANGED'}</span>
      </div>
      <div class="ctrl-hero-title">${cls.title} • ${cls.weaponName}</div>
      <div class="ctrl-skill-line"><strong>ATK:</strong> ${cls.basicAttackName} — ${cls.basicAttackSummary}</div>
      <div class="ctrl-skill-line accent"><strong>${cls.abilityName.toUpperCase()}</strong> (${cls.abilityCooldown.toFixed(1)}s): ${cls.abilityDescription}</div>
    `;

    const nextArrow = document.createElement('button');
    nextArrow.className = 'ctrl-arrow-btn';
    nextArrow.textContent = '▶';
    nextArrow.onclick = () => {
      this.vibrate(14);
      this.client.sendLobbyAction({ action: 'cycle_class', delta: 1 });
    };

    heroCard.append(prevArrow, heroInfo, nextArrow);
    left.appendChild(heroCard);
    body.appendChild(left);

    // Right: Name edit, Team toggle, Ready & Start
    const right = document.createElement('section');
    right.className = 'ctrl-ready-panel';

    const nameRow = document.createElement('div');
    nameRow.className = 'ctrl-name-edit-row';
    const nameInput = document.createElement('input');
    nameInput.type = 'text';
    nameInput.maxLength = 14;
    nameInput.className = 'ctrl-name-input';
    nameInput.value = s.name;
    nameInput.placeholder = 'Player Name';
    const saveNameBtn = document.createElement('button');
    saveNameBtn.className = 'ctrl-btn ctrl-btn-sm';
    saveNameBtn.textContent = 'SET';
    const commitName = () => {
      const clean = sanitizePlayerName(nameInput.value, s.name);
      this.nameInput = clean;
      savePlayerName(clean);
      this.client.sendLobbyAction({ action: 'set_name', name: clean });
    };
    saveNameBtn.onclick = commitName;
    nameInput.onkeydown = (e) => {
      if (e.key === 'Enter') commitName();
    };
    nameRow.append(nameInput, saveNameBtn);
    right.appendChild(nameRow);

    if (s.teamMode) {
      const teamBtn = document.createElement('button');
      teamBtn.className = `ctrl-btn ctrl-team-btn ${s.teamIndex === 0 ? 'sun' : 'moon'}`;
      teamBtn.textContent = s.teamIndex === 0 ? '☀ SUN TEAM (GOLD)' : '☾ MOON TEAM (AZURE)';
      teamBtn.onclick = () => {
        this.vibrate(18);
        this.client.sendLobbyAction({ action: 'toggle_team' });
      };
      right.appendChild(teamBtn);
    }

    const readyBtn = document.createElement('button');
    readyBtn.dataset.cardClass = ClassId[cls.id];
    readyBtn.className = `ctrl-btn ctrl-ready-btn ${s.ready ? 'is-ready' : ''} ${s.lobbyAutoStartSec > 0 ? 'counting-down' : ''}`;
    if (s.lobbyAutoStartSec > 0) {
      readyBtn.innerHTML = `<span>✓ STARTING IN ${s.lobbyAutoStartSec}...</span><small>All ${s.connectedPhoneCount} phones ready • Tap to cancel</small>`;
    } else if (s.ready && s.joinedCount < 2) {
      readyBtn.innerHTML = `<span>✓ READY!</span><small>Waiting for another fighter to join...</small>`;
    } else if (s.ready) {
      readyBtn.innerHTML = `<span>✓ READY!</span><small>${s.readyPhoneCount}/${s.connectedPhoneCount} phones ready</small>`;
    } else {
      readyBtn.innerHTML = `<span>TAP WHEN READY</span><small>${s.readyPhoneCount}/${s.connectedPhoneCount} phones ready</small>`;
    }
    readyBtn.onclick = () => {
      this.vibrate(s.ready ? 15 : [20, 20, 35]);
      void this.enterImmersiveLandscape();
      this.client.sendLobbyAction({ action: 'toggle_ready' });
    };
    right.appendChild(readyBtn);

    const startBtn = document.createElement('button');
    startBtn.className = 'ctrl-btn ctrl-btn-gold ctrl-start-btn';
    startBtn.disabled = s.joinedCount < 2;
    startBtn.textContent = startBtn.disabled ? 'NEED 2 PLAYERS' : 'START BRAWL ON HOST';
    startBtn.onclick = () => {
      this.vibrate([25, 20, 45]);
      void this.enterImmersiveLandscape();
      this.client.sendLobbyAction({ action: 'request_start' });
    };
    right.appendChild(startBtn);

    body.appendChild(right);
    screen.appendChild(body);
    this.root.appendChild(screen);
  }

  private renderResults(s: HostStateSyncMessage): void {
    if (!s.standings) return;
    const final = s.matchState === 'MatchOver';
    const screen = document.createElement('section');
    screen.className = 'ctrl-results';
    const stage = document.createElement('strong');
    stage.textContent = final ? 'FINAL LEADERBOARD' : `ROUND ${s.roundNumber} • LEADERBOARD`;
    const heading = document.createElement('div');
    const won = s.standings.some(row => row.slotIndex === s.slotIndex && row.wonRound);
    screen.classList.toggle('won', won);
    heading.textContent = won ? (final ? 'You win the match!' : 'You win!') : s.banner;
    const key = document.createElement('small');
    key.textContent = scoringKey;
    const progress = document.createElement('span');
    const footer = document.createElement('footer');
    footer.append(progress);
    if (!final) {
      progress.textContent = `Next round in ${s.nextRoundIn}`;
    } else {
      progress.textContent = `${s.readyPhoneCount}/${s.connectedPhoneCount} phones ready`;
      const button = document.createElement('button');
      button.className = 'ctrl-btn ctrl-btn-gold ctrl-results-ready';
      button.classList.toggle('ready', s.ready);
      button.textContent = s.ready ? '✓ READY • TAP TO CANCEL' : 'READY FOR REMATCH';
      button.onclick = () => {
        this.vibrate(20);
        this.client.sendLobbyAction({ action: 'toggle_ready' });
      };
      footer.append(button);
    }
    screen.append(stage, heading, leaderboard(s.standings, s.slotIndex), key, footer);
    this.root.appendChild(screen);
  }

  private renderMatchScreen(): void {
    const s = this.sync;
    if (!s) return;
    const cls = this.getCurrentClass();

    const screen = document.createElement('div');
    screen.className = 'ctrl-match-screen';
    screen.style.setProperty('--accent', cls.accentHex);

    // 1. Slim Top HUD Bar
    const top = document.createElement('div');
    top.className = 'ctrl-match-top';

    const leftMeta = document.createElement('div');
    leftMeta.className = 'ctrl-match-left';

    const slotPill = document.createElement('span');
    slotPill.className = 'ctrl-match-slot';

    const classTag = document.createElement('span');
    classTag.className = 'ctrl-match-class';

    const hpBar = document.createElement('div');
    hpBar.className = 'ctrl-match-hp';

    const blessingTag = document.createElement('span');
    blessingTag.className = 'ctrl-match-blessing';

    leftMeta.append(slotPill, classTag, hpBar, blessingTag);

    const centerMeta = document.createElement('div');
    centerMeta.className = 'ctrl-match-center';

    const centerBanner = document.createElement('span');
    centerBanner.className = 'ctrl-match-banner';

    const scorePips = document.createElement('div');
    scorePips.className = 'ctrl-match-pips';

    centerMeta.append(centerBanner, scorePips);

    const rightMeta = document.createElement('div');
    rightMeta.className = 'ctrl-match-right';

    const pingTag = document.createElement('span');
    pingTag.className = 'ctrl-match-ping';
    pingTag.textContent = this.connectionLabel;

    const fsBtn = document.createElement('button');
    fsBtn.className = 'ctrl-mini-btn';
    fsBtn.innerHTML = '<svg width="14" height="14" viewBox="0 0 16 16" aria-hidden="true"><path stroke="currentColor" fill="none" stroke-width="2" d="M1 6V1h5m4 0h5v5m0 4v5h-5m-4 0H1v-5"/></svg>';
    fsBtn.title = 'Fullscreen Landscape';
    fsBtn.onclick = () => void this.enterImmersiveLandscape(true);

    const pauseBtn = document.createElement('button');
    pauseBtn.className = 'ctrl-mini-btn ctrl-pause-btn';
    pauseBtn.textContent = 'Ⅱ';
    pauseBtn.setAttribute('aria-label', 'Pause match');
    pauseBtn.onclick = () => this.client.sendLobbyAction({ action: 'pause' });
    rightMeta.append(pingTag, pauseBtn, fsBtn);
    top.append(leftMeta, centerMeta, rightMeta);
    screen.appendChild(top);

    // 2. Main Split Gamepad Surface
    const pad = document.createElement('div');
    pad.className = 'ctrl-gamepad-area';
    // Safari can recognize a second thumb as a pinch or repeated taps as zoom.
    // Pointer events handle the pad, so no synthetic click is needed here.
    const preventZoom = (event: Event) => {
      if (event.cancelable) event.preventDefault();
    };
    pad.addEventListener('gesturestart', preventZoom, { passive: false });
    pad.addEventListener('touchend', preventZoom, { passive: false });

    // Left Zone: Floating Virtual Analog Stick
    const stickZone = document.createElement('div');
    stickZone.className = 'ctrl-stick-zone';

    const stickHint = document.createElement('div');
    stickHint.className = 'ctrl-stick-hint';
    stickHint.textContent = 'MOVE & AIM';

    const stickBase = document.createElement('div');
    stickBase.className = 'ctrl-stick-base';

    const stickKnob = document.createElement('div');
    stickKnob.className = 'ctrl-stick-knob';
    stickBase.appendChild(stickKnob);

    stickZone.append(stickHint, stickBase);
    this.bindStickEvents(stickZone, stickBase, stickKnob);

    // Right Zone: Ergonomic 4-Button Cluster (Attack, Ability, Dash, Jump)
    const rightZone = document.createElement('div');
    rightZone.className = 'ctrl-action-zone';

    const cluster = document.createElement('div');
    cluster.className = 'ctrl-button-cluster';

    // ABILITY button (upper-left)
    const abilBtn = document.createElement('div');
    abilBtn.className = 'ctrl-arc-btn ctrl-btn-ability';
    const abilInner = document.createElement('div');
    abilInner.className = 'ctrl-arc-inner';
    const abilName = document.createElement('span');
    abilName.className = 'ctrl-arc-label';
    const abilSub = document.createElement('span');
    abilSub.className = 'ctrl-arc-sub';
    abilInner.append(abilName, abilSub);
    abilBtn.appendChild(abilInner);
    this.bindSimpleButton(abilBtn, () => {
      this.pendingAbilityPressed = true;
      this.vibrate(24);
      this.flushInputNow();
    });

    // JUMP button (top-right above Attack)
    const jumpBtn = document.createElement('div');
    jumpBtn.className = 'ctrl-arc-btn ctrl-btn-jump';
    jumpBtn.innerHTML = `<div class="ctrl-arc-inner"><span class="ctrl-arc-label">JUMP</span><span class="ctrl-arc-sub">FLIP</span></div>`;
    this.bindSimpleButton(jumpBtn, () => {
      this.pendingJumpPressed = true;
      this.vibrate(14);
      this.flushInputNow();
    });

    // DASH button (bottom-left of Attack)
    const dashBtn = document.createElement('div');
    dashBtn.className = 'ctrl-arc-btn ctrl-btn-dash';
    const dashInner = document.createElement('div');
    dashInner.className = 'ctrl-arc-inner';
    const dashLabel = document.createElement('span');
    dashLabel.className = 'ctrl-arc-label';
    dashLabel.textContent = 'DASH';
    const dashSub = document.createElement('span');
    dashSub.className = 'ctrl-arc-sub';
    dashSub.textContent = 'READY';
    dashInner.append(dashLabel, dashSub);
    dashBtn.appendChild(dashInner);
    this.bindSimpleButton(dashBtn, () => {
      this.pendingDashPressed = true;
      this.vibrate(16);
      this.flushInputNow();
    });

    // ATTACK button (extra-large bottom-right with hold-to-draw + drag-to-aim!)
    const atkBtn = document.createElement('div');
    atkBtn.className = 'ctrl-arc-btn ctrl-btn-attack';
    const atkInner = document.createElement('div');
    atkInner.className = 'ctrl-arc-inner';
    const atkLabel = document.createElement('span');
    atkLabel.className = 'ctrl-arc-label';
    atkLabel.textContent = 'ATTACK';
    const atkSub = document.createElement('span');
    atkSub.className = 'ctrl-arc-sub';
    atkSub.textContent = cls.isBow ? 'HOLD • DRAG AIM' : 'FIRE • DRAG AIM';
    atkInner.append(atkLabel, atkSub);

    const atkAimPip = document.createElement('div');
    atkAimPip.className = 'ctrl-atk-aim-pip';
    atkBtn.append(atkInner, atkAimPip);
    this.bindAttackButton(atkBtn, atkAimPip);

    cluster.append(abilBtn, jumpBtn, dashBtn, atkBtn);
    rightZone.appendChild(cluster);

    pad.append(stickZone, rightZone);
    screen.appendChild(pad);

    // 3. State Overlay (KO / RoundOver / MatchOver)
    const overlay = document.createElement('div');
    overlay.className = 'ctrl-match-overlay';
    overlay.style.display = 'none';

    const overlayTitle = document.createElement('div');
    overlayTitle.className = 'ctrl-overlay-title';
    const overlaySub = document.createElement('div');
    overlaySub.className = 'ctrl-overlay-sub';
    const overlayBtn = document.createElement('button');
    overlayBtn.className = 'ctrl-btn ctrl-btn-gold ctrl-rematch-btn';
    overlayBtn.style.display = 'none';
    overlayBtn.onclick = () => {
      this.vibrate(25);
      this.client.sendLobbyAction({ action: 'resume' });
    };

    overlay.append(overlayTitle, overlaySub, overlayBtn);
    screen.appendChild(overlay);

    this.root.appendChild(screen);

    this.matchEls = {
      screen,
      slotPill,
      classTag,
      hpBar,
      blessingTag,
      centerBanner,
      scorePips,
      pauseBtn,
      pingTag,
      stickZone,
      stickBase,
      stickKnob,
      atkBtn,
      atkLabel,
      atkSub,
      atkAimPip,
      abilBtn,
      abilName,
      abilSub,
      dashBtn,
      dashSub,
      jumpBtn,
      overlay,
      overlayTitle,
      overlaySub,
      overlayBtn,
    };

    this.updateMatchHud();
  }

  private bindStickEvents(
    zone: HTMLElement,
    base: HTMLElement,
    knob: HTMLElement
  ): void {
    const MAX_RADIUS = 54;
    const DEADZONE = 0.12;

    const resetVisual = () => {
      base.classList.remove('active');
      base.style.left = '';
      base.style.top = '';
      knob.style.transform = 'translate(-50%, -50%)';
    };

    const updateStick = (clientX: number, clientY: number) => {
      const dx = clientX - this.stickOriginX;
      const dy = clientY - this.stickOriginY;
      const dist = Math.hypot(dx, dy);
      const clampedDist = Math.min(MAX_RADIUS, dist);
      const angle = Math.atan2(dy, dx);
      const kx = Math.cos(angle) * clampedDist;
      const ky = Math.sin(angle) * clampedDist;

      knob.style.transform = `translate(calc(-50% + ${kx.toFixed(1)}px), calc(-50% + ${ky.toFixed(1)}px))`;

      const norm = clampedDist / MAX_RADIUS;
      if (norm < DEADZONE) {
        this.moveX = 0;
        this.moveZ = 0;
      } else {
        const scaled = (norm - DEADZONE) / (1 - DEADZONE);
        this.moveX = Math.cos(angle) * scaled;
        this.moveZ = Math.sin(angle) * scaled;
      }
    };

    zone.addEventListener('pointerdown', (e) => {
      if (this.stickPointerId !== null) return;
      e.preventDefault();
      this.stickPointerId = e.pointerId;
      zone.setPointerCapture(e.pointerId);

      const rect = zone.getBoundingClientRect();
      const localX = e.clientX - rect.left;
      const localY = e.clientY - rect.top;

      this.stickOriginX = rect.left + localX;
      this.stickOriginY = rect.top + localY;

      base.style.left = `${localX}px`;
      base.style.top = `${localY}px`;
      base.classList.add('active');
      updateStick(e.clientX, e.clientY);
      this.flushInputNow();
    });

    zone.addEventListener('pointermove', (e) => {
      if (e.pointerId !== this.stickPointerId) return;
      e.preventDefault();
      updateStick(e.clientX, e.clientY);
    });

    const releaseStick = (e: PointerEvent) => {
      if (e.pointerId !== this.stickPointerId) return;
      this.stickPointerId = null;
      this.moveX = 0;
      this.moveZ = 0;
      resetVisual();
      this.flushInputNow();
    };

    zone.addEventListener('pointerup', releaseStick);
    zone.addEventListener('pointercancel', releaseStick);
    zone.addEventListener('lostpointercapture', releaseStick);
  }

  private bindSimpleButton(btn: HTMLElement, onPress: () => void): void {
    let activePointer: number | null = null;

    btn.addEventListener('pointerdown', (e) => {
      e.preventDefault();
      activePointer = e.pointerId;
      btn.setPointerCapture(e.pointerId);
      btn.classList.add('pressed');
      onPress();
    });

    const release = (e: PointerEvent) => {
      if (e.pointerId !== activePointer) return;
      activePointer = null;
      btn.classList.remove('pressed');
    };

    btn.addEventListener('pointerup', release);
    btn.addEventListener('pointercancel', release);
    btn.addEventListener('lostpointercapture', release);
  }

  private bindAttackButton(btn: HTMLElement, aimPip: HTMLElement): void {
    const AIM_THRESHOLD = 14;
    const PIP_RADIUS = 50;

    const beginAttack = () => {
      window.clearTimeout(this.attackTimer);
      this.attackHeld = true;
      this.pendingAttackPressed = true;
      this.flushInputNow();
    };

    btn.addEventListener('pointerdown', (e) => {
      if (this.atkPointerId !== null) return;
      e.preventDefault();
      this.atkPointerId = e.pointerId;
      btn.setPointerCapture(e.pointerId);
      btn.classList.add('pressed');
      this.atkOriginX = e.clientX;
      this.atkOriginY = e.clientY;
      this.hasRightAim = false;
      aimPip.style.opacity = '0';
      this.vibrate(12);

      // Bows start drawing immediately. Give instant attacks a short chance
      // to pick up a flick. A quick tap fires as soon as the thumb lifts.
      if (this.getCurrentClass().isBow) beginAttack();
      else this.attackTimer = window.setTimeout(beginAttack, 85);
    });

    const updateAim = (e: PointerEvent) => {
      const dx = e.clientX - this.atkOriginX;
      const dy = e.clientY - this.atkOriginY;
      const dist = Math.hypot(dx, dy);
      if (dist >= AIM_THRESHOLD) {
        this.hasRightAim = true;
        this.aimX = dx / dist;
        this.aimZ = dy / dist;
        const px = this.aimX * PIP_RADIUS;
        const py = this.aimZ * PIP_RADIUS;
        aimPip.style.opacity = '1';
        aimPip.style.transform = `translate(calc(-50% + ${px.toFixed(1)}px), calc(-50% + ${py.toFixed(1)}px))`;
      } else {
        this.hasRightAim = false;
        aimPip.style.opacity = '0';
      }
    };

    btn.addEventListener('pointermove', (e) => {
      if (e.pointerId !== this.atkPointerId) return;
      e.preventDefault();
      updateAim(e);
      if (this.hasRightAim && !this.attackHeld) beginAttack();
    });

    const releaseAtk = (e: PointerEvent) => {
      if (e.pointerId !== this.atkPointerId) return;
      window.clearTimeout(this.attackTimer);
      this.atkPointerId = null;
      btn.classList.remove('pressed');
      if (e.type === 'pointerup') {
        updateAim(e);
        if (!this.attackHeld) this.pendingAttackPressed = true;
      }
      this.pendingAttackReleased = this.attackHeld || this.pendingAttackPressed;
      this.attackHeld = false;
      this.flushInputNow();
      this.hasRightAim = false;
      aimPip.style.opacity = '0';
    };

    btn.addEventListener('pointerup', releaseAtk);
    btn.addEventListener('pointercancel', releaseAtk);
    btn.addEventListener('lostpointercapture', releaseAtk);
  }

  private updateMatchHud(): void {
    const els = this.matchEls;
    const s = this.sync;
    if (!els || !s) return;

    const cls = this.getCurrentClass();
    els.screen.style.setProperty('--accent', cls.accentHex);

    els.slotPill.textContent = `P${s.slotIndex + 1} • ${s.name}`;
    els.classTag.textContent = cls.name.toUpperCase();
    els.classTag.style.color = cls.accentHex;

    // HP blocks
    const maxHp = Math.max(1, s.maxHp);
    if (els.hpBar.childElementCount !== maxHp) {
      els.hpBar.innerHTML = '';
      for (let i = 0; i < maxHp; i++) {
        const seg = document.createElement('span');
        seg.className = 'ctrl-hp-seg';
        els.hpBar.appendChild(seg);
      }
    }
    for (let i = 0; i < maxHp; i++) {
      const seg = els.hpBar.children[i] as HTMLElement;
      seg.classList.toggle('filled', s.alive && i < s.hp);
    }

    els.blessingTag.textContent = s.blessing ? `★ ${s.blessing}` : '';

    // Center round/banner
    els.centerBanner.textContent = s.banner
      ? s.banner
      : `ROUND ${s.roundNumber}${s.arenaName ? ` • ${s.arenaName}` : ''}`;

    // Score pips
    const ptsTarget = Math.max(1, s.pointsToWin);
    if (els.scorePips.childElementCount !== ptsTarget) {
      els.scorePips.innerHTML = '';
      for (let i = 0; i < ptsTarget; i++) {
        const pip = document.createElement('span');
        pip.className = 'ctrl-score-pip';
        els.scorePips.appendChild(pip);
      }
    }
    for (let i = 0; i < ptsTarget; i++) {
      const pip = els.scorePips.children[i] as HTMLElement;
      pip.classList.toggle('filled', i < s.wins);
    }

    // Button cooldown rings
    const atkPct = cls.isBow && s.chargeNorm > 0.02 ? s.chargeNorm * 100 : (1 - s.primaryCd) * 100;
    els.atkBtn.style.setProperty('--ring-pct', `${atkPct.toFixed(1)}%`);
    els.atkBtn.classList.toggle('charging', cls.isBow && s.chargeNorm > 0.02);
    els.atkLabel.textContent =
      cls.isBow && s.chargeNorm > 0.02
        ? `${Math.round(s.chargeNorm * 100)}%`
        : 'ATTACK';

    if (cls.isMelee) {
      els.atkSub.textContent = cls.id === ClassId.Bandit && s.abilityActiveRem > 0 ? '1-SHOT SLASH'
        : cls.id === ClassId.Priest ? 'SWEEP • 2 DMG' : 'SLASH • 2 DMG';
    }

    const abilReadyPct = (1 - s.abilityCd) * 100;
    const abilReady = s.abilityCd <= 0.01;
    els.abilBtn.style.setProperty('--ring-pct', `${abilReadyPct.toFixed(1)}%`);
    els.abilBtn.classList.toggle('ready', abilReady);
    els.abilBtn.classList.toggle('active-buff', s.abilityActiveRem > 0.05);
    els.abilName.textContent = cls.abilityName.toUpperCase();
    els.abilSub.textContent =
      s.abilityActiveRem > 0.05
        ? `ACTIVE ${s.abilityActiveRem.toFixed(1)}s`
        : abilReady
          ? 'READY'
          : `${Math.ceil(s.abilityCd * cls.abilityCooldown)}s`;

    const dashReadyPct = (1 - s.dashCd) * 100;
    const dashReady = s.dashCd <= 0.01;
    els.dashBtn.style.setProperty('--ring-pct', `${dashReadyPct.toFixed(1)}%`);
    els.dashBtn.classList.toggle('ready', dashReady);
    els.dashSub.textContent = dashReady ? 'READY' : 'CD';

    els.jumpBtn.classList.toggle('airborne', s.isAirborne);

    // State overlays (KO / RoundOver / MatchOver)
    els.pauseBtn.hidden = s.paused || s.matchState === 'MatchOver';
    if (s.paused && s.matchState !== 'MatchOver') {
      els.overlay.style.display = 'flex';
      els.overlay.className = 'ctrl-match-overlay paused';
      els.overlayTitle.textContent = 'MATCH PAUSED';
      els.overlaySub.textContent = 'Adjust settings on the main screen.';
      els.overlayBtn.textContent = 'RESUME';
      els.overlayBtn.style.display = 'inline-flex';
    } else if (s.matchState === 'RoundOver') {
      els.overlay.style.display = 'flex';
      els.overlay.className = s.wonRound ? 'ctrl-match-overlay victory' : 'ctrl-match-overlay roundover';
      els.overlayTitle.textContent = s.wonRound ? 'You win!' : s.banner || 'ROUND OVER';
      els.overlaySub.textContent = s.wonRound
        ? `Round ${s.roundNumber}  •  ${s.wins} of ${s.pointsToWin} wins`
        : 'Leaderboard coming up…';
      els.overlayBtn.style.display = 'none';
    } else if (!s.alive && s.matchState === 'Playing') {
      els.overlay.style.display = 'flex';
      els.overlay.className = 'ctrl-match-overlay ko';
      els.overlayTitle.textContent = 'ELIMINATED';
      els.overlaySub.textContent = 'Watch the arena — next round starts soon!';
      els.overlayBtn.style.display = 'none';
    } else {
      els.overlay.style.display = 'none';
    }
  }
}

function round3(n: number): number {
  return Math.round(n * 1000) / 1000;
}

function escapeHtml(s: string): string {
  return s
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}

const root = document.getElementById('controller-root');
if (root) {
  new PhoneControllerApp(root);
}
