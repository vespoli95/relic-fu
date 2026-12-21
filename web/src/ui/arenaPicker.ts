import { ARENA_THEME_BLUEPRINTS } from '../arena/arenaThemeBlueprints';
import { runeHints, runeColors } from '../arena/arenaRunes';

export function openArenaPicker(selected: number, onSelect: (id: number) => void): void {
  const dialog = document.createElement('dialog');
  dialog.className = 'arena-picker';
  dialog.setAttribute('aria-labelledby', 'arena-picker-title');
  dialog.innerHTML = `
    <header>
      <h2 id="arena-picker-title">Choose an arena</h2>
      <button class="rf-btn" data-id="0">Rotate all ${ARENA_THEME_BLUEPRINTS.length}</button>
      <button class="rf-btn" aria-label="Close arena picker">✕</button>
    </header>
    <div class="arena-options">
      ${ARENA_THEME_BLUEPRINTS.map(bp => `
        <button data-id="${bp.id}" style="--rune:#${runeColors[bp.rune].toString(16).padStart(6,'0')}">
          <img src="./arenas/${bp.id}.webp" alt="" width="320" height="180">
          <strong>${bp.name}</strong>
          <span>${runeHints[bp.rune]}</span>
        </button>`).join('')}
    </div>`;
  const current = dialog.querySelector<HTMLButtonElement>(`[data-id="${selected}"]`)!;
  current.setAttribute('aria-pressed','true');
  current.autofocus = true;
  dialog.onkeydown = event => event.stopPropagation();
  dialog.onclick = event => {
    const button = (event.target as HTMLElement).closest('button');
    if (!button && event.target !== dialog) return;
    dialog.close();
    if (button?.dataset.id) onSelect(Number(button.dataset.id));
  };
  dialog.onclose = () => dialog.remove();
  document.body.append(dialog);
  dialog.showModal();
}
