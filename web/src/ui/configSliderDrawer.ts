import { ArenaBuilder } from '../arena/arenaBuilder';
import { ConfigManager } from '../config/configManager';
import { SliderDescriptor } from '../config/types';
import { MatchManager } from '../core/matchManager';

const TABS = ['All', 'Match', 'Movement', 'Combat', 'Arena', 'Classes'] as const;

class ConfigSliderDrawerImpl {
  private root: HTMLElement | null = null;
  private selectedTab = 0;
  private sliders: SliderDescriptor[] = [];
  private toastMessage = '';
  private toastTimer = 0;
  private toastEl: HTMLElement | null = null;
  private sourceEl: HTMLElement | null = null;

  get isOpen(): boolean {
    return MatchManager.isPaused;
  }

  attach(root: HTMLElement): void {
    this.root = root;
    this.sliders = ConfigManager.buildSliderDescriptors();
    MatchManager.onStateChanged(() => {
      if (MatchManager.isPaused !== root.hasChildNodes()) this.render();
    });
    this.render();
  }

  toggle(): void {
    this.setOpen(!MatchManager.isPaused);
  }

  setOpen(open: boolean): void {
    MatchManager.setTuningMenuOpen(open);
  }

  update(unscaledDt: number): void {
    if (this.toastTimer > 0) {
      this.toastTimer -= unscaledDt;
      if (this.toastTimer <= 0) {
        this.toastMessage = '';
        if (this.toastEl) this.toastEl.textContent = '';
      }
    }
  }

  private showToast(msg: string): void {
    this.toastMessage = msg;
    this.toastTimer = 2.5;
    if (this.toastEl) this.toastEl.textContent = msg;
  }

  private getFilteredSliders(): SliderDescriptor[] {
    const tab = TABS[this.selectedTab];
    if (tab === 'All') return this.sliders;
    if (tab === 'Classes') {
      return this.sliders.filter((s) => s.category.startsWith('Class:'));
    }
    return this.sliders.filter((s) => s.category === tab);
  }

  private render(): void {
    if (!this.root) return;
    if (!MatchManager.isPaused) {
      this.root.innerHTML = '';
      this.toastEl = null;
      this.sourceEl = null;
      return;
    }

    const overlay = document.createElement('div');
    overlay.className = 'sliders-backdrop';

    const panel = document.createElement('div');
    panel.className = 'sliders-panel';
    panel.innerHTML = `<div class="sliders-top-accent"></div>`;

    // Header row
    const header = document.createElement('div');
    header.className = 'sliders-header';
    const title = document.createElement('div');
    title.className = 'sliders-title';
    const inMatch = MatchManager.isMatchInProgress;
    title.textContent = inMatch ? 'Match Paused' : 'Game Settings';
    header.appendChild(title);

    const presetRow = document.createElement('div');
    presetRow.className = 'sliders-presets';
    const presetLabel = document.createElement('span');
    presetLabel.textContent = 'Presets:';
    presetRow.appendChild(presetLabel);

    const presets: Array<[string, 'Default' | 'HyperChaos' | 'TacticalDuel', string]> = [
      ['Balanced', 'Default', 'Applied Balanced preset!'],
      ['Hyper Chaos', 'HyperChaos', 'Applied Hyper Chaos preset!'],
      ['Tactical Duel', 'TacticalDuel', 'Applied Tactical Duel preset!'],
    ];
    for (const [label, key, msg] of presets) {
      const btn = document.createElement('button');
      btn.className = 'rf-btn';
      btn.textContent = label;
      btn.onclick = () => {
        ConfigManager.applyPreset(key);
        this.render();
        this.showToast(msg);
      };
      presetRow.appendChild(btn);
    }

    const closeBtn = document.createElement('button');
    closeBtn.className = 'rf-btn rf-btn-accent';
    closeBtn.textContent = inMatch ? 'RESUME [ESC]' : 'CLOSE [ESC]';
    closeBtn.onclick = () => this.setOpen(false);
    presetRow.appendChild(closeBtn);
    header.appendChild(presetRow);
    panel.appendChild(header);

    // Tabs
    const tabBar = document.createElement('div');
    tabBar.className = 'sliders-tabs';
    TABS.forEach((tabName, idx) => {
      const btn = document.createElement('button');
      btn.className = `rf-btn sliders-tab ${idx === this.selectedTab ? 'active' : ''}`;
      btn.textContent = tabName;
      btn.onclick = () => {
        this.selectedTab = idx;
        this.render();
      };
      tabBar.appendChild(btn);
    });
    panel.appendChild(tabBar);

    // Scrollable list
    const scroll = document.createElement('div');
    scroll.className = 'sliders-scroll';
    const cfg = ConfigManager.current;
    let lastCat = '';

    for (const s of this.getFilteredSliders()) {
      if (s.category !== lastCat) {
        lastCat = s.category;
        const catHeader = document.createElement('div');
        catHeader.className = 'sliders-cat-header';
        catHeader.textContent = lastCat.toUpperCase();
        scroll.appendChild(catHeader);
      }

      const row = document.createElement('div');
      row.className = 'sliders-row';

      const lbl = document.createElement('label');
      lbl.className = 'sliders-row-label';
      lbl.textContent = s.label;
      row.appendChild(lbl);

      const curVal = s.getter(cfg);
      if (s.isToggle) {
        const tBtn = document.createElement('button');
        tBtn.className = `rf-btn sliders-toggle ${curVal > 0.5 ? 'on' : 'off'}`;
        tBtn.textContent = curVal > 0.5 ? 'ENABLED' : 'DISABLED';
        tBtn.onclick = () => {
          const next = s.getter(ConfigManager.current) > 0.5 ? 0 : 1;
          s.setter(ConfigManager.current, next);
          ConfigManager.notifyLiveEdit();
          tBtn.className = `rf-btn sliders-toggle ${next > 0.5 ? 'on' : 'off'}`;
          tBtn.textContent = next > 0.5 ? 'ENABLED' : 'DISABLED';
        };
        row.appendChild(tBtn);
      } else {
        const input = document.createElement('input');
        input.type = 'range';
        input.className = 'sliders-range';
        input.min = String(s.min);
        input.max = String(s.max);
        input.step = s.wholeNumbers ? '1' : String((s.max - s.min) / 200);
        input.value = String(curVal);
        input.setAttribute('aria-label', s.label);
        input.onkeydown = (event) => {
          if (event.key.startsWith('Arrow')) event.stopPropagation();
        };
        const updateTrack = () => {
          const fraction = (input.valueAsNumber - s.min) / (s.max - s.min);
          input.style.setProperty('--fill', (fraction * 100) + '%');
        };
        updateTrack();

        const valOut = document.createElement('span');
        valOut.className = 'sliders-row-val';
        valOut.textContent = s.wholeNumbers ? String(Math.round(curVal)) : curVal.toFixed(2);

        input.oninput = () => {
          updateTrack();
          let next = parseFloat(input.value);
          if (s.wholeNumbers) next = Math.round(next);
          s.setter(ConfigManager.current, next);
          ConfigManager.notifyLiveEdit();
          valOut.textContent = s.wholeNumbers ? String(Math.round(next)) : next.toFixed(2);
        };

        row.appendChild(input);
        row.appendChild(valOut);
      }

      scroll.appendChild(row);
    }
    panel.appendChild(scroll);

    // Footer buttons
    const footer = document.createElement('div');
    footer.className = 'sliders-footer';

    const saveBtn = document.createElement('button');
    saveBtn.className = 'rf-btn rf-btn-accent';
    saveBtn.textContent = 'SAVE TO BROWSER';
    saveBtn.onclick = () => {
      ConfigManager.save();
      if (this.sourceEl) this.sourceEl.textContent = `Active Config: ${ConfigManager.activeSourceLabel}`;
      this.showToast('Saved config to browser storage!');
    };
    footer.appendChild(saveBtn);

    const exportBtn = document.createElement('button');
    exportBtn.className = 'rf-btn';
    exportBtn.textContent = 'EXPORT game_config.json';
    exportBtn.onclick = () => {
      ConfigManager.exportConfigJson();
      this.showToast('Downloaded game_config.json!');
    };
    footer.appendChild(exportBtn);

    const reloadBtn = document.createElement('button');
    reloadBtn.className = 'rf-btn';
    reloadBtn.textContent = 'RELOAD DEFAULT';
    reloadBtn.onclick = async () => {
      await ConfigManager.reloadFromDefault();
      this.render();
      this.showToast('Reloaded bundled game_config.json!');
    };
    footer.appendChild(reloadBtn);

    const rebuildBtn = document.createElement('button');
    rebuildBtn.className = 'rf-btn';
    rebuildBtn.textContent = 'REBUILD ARENA';
    rebuildBtn.onclick = () => {
      ArenaBuilder.buildArena(Math.max(1, MatchManager.roundNumber || 1));
      this.showToast('Rebuilt arena!');
    };
    footer.appendChild(rebuildBtn);

    const resetBtn = document.createElement('button');
    resetBtn.className = 'rf-btn';
    resetBtn.textContent = 'RESET DEFAULTS';
    resetBtn.onclick = () => {
      ConfigManager.resetToDefaults(true);
      this.render();
      this.showToast('Reset to defaults!');
    };
    footer.appendChild(resetBtn);

    const toast = document.createElement('span');
    toast.className = 'sliders-toast';
    toast.textContent = this.toastMessage;
    this.toastEl = toast;
    footer.appendChild(toast);

    panel.appendChild(footer);

    const sourceLine = document.createElement('div');
    sourceLine.className = 'sliders-source';
    sourceLine.textContent = `Active Config: ${ConfigManager.activeSourceLabel}`;
    this.sourceEl = sourceLine;
    panel.appendChild(sourceLine);

    overlay.appendChild(panel);
    this.root.replaceChildren(overlay);
  }
}

export const ConfigSliderDrawer = new ConfigSliderDrawerImpl();
