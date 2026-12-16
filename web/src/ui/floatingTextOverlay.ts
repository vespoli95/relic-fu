import * as THREE from 'three';
import { ConfigManager } from '../config/configManager';
import { RgbaColor, toCssRgba } from '../core/visualFactory';

interface PopupEntry {
  el: HTMLDivElement;
  worldPos: THREE.Vector3;
  elapsed: number;
  duration: number;
}

class FloatingTextOverlayImpl {
  private container: HTMLElement | null = null;
  private entries: PopupEntry[] = [];

  attach(container: HTMLElement): void {
    this.container = container;
  }

  spawn(
    worldPos: THREE.Vector3,
    text: string,
    color: RgbaColor,
    duration = 0.95,
    options?: { className?: string; yOffset?: number }
  ): void {
    if (!this.container || !text) return;
    const scale = Math.max(0.55, Math.min(1.4, ConfigManager.current.arena.fighterScale));
    const el = document.createElement('div');
    el.className = 'floating-callout';
    if (options?.className) el.classList.add(options.className);
    const inner = document.createElement('span');
    inner.className = 'floating-callout-inner';
    inner.textContent = text;
    el.appendChild(inner);
    el.style.color = toCssRgba(color, 1);
    this.container.appendChild(el);

    const yOffset = options?.yOffset ?? 1.9;
    this.entries.push({
      el,
      worldPos: new THREE.Vector3(worldPos.x, worldPos.y + yOffset * scale, worldPos.z),
      elapsed: 0,
      duration: Math.max(0.3, duration),
    });
  }

  update(unscaledDt: number, camera: THREE.PerspectiveCamera, width: number, height: number): void {
    const proj = new THREE.Vector3();
    for (let i = this.entries.length - 1; i >= 0; i--) {
      const e = this.entries[i];
      e.elapsed += unscaledDt;
      e.worldPos.y += 1.25 * unscaledDt;

      if (e.elapsed >= e.duration) {
        e.el.remove();
        this.entries.splice(i, 1);
        continue;
      }

      proj.copy(e.worldPos).project(camera);
      if (proj.z > 1) {
        e.el.style.display = 'none';
        continue;
      }
      const sx = (proj.x * 0.5 + 0.5) * width;
      const sy = (-proj.y * 0.5 + 0.5) * height;
      const alpha = Math.max(0, 1 - e.elapsed / e.duration);

      e.el.style.display = 'block';
      e.el.style.transform = `translate3d(${sx.toFixed(1)}px, ${sy.toFixed(1)}px, 0) translate(-50%, -50%)`;
      e.el.style.opacity = alpha.toFixed(3);
    }
  }

  clear(): void {
    for (const e of this.entries) e.el.remove();
    this.entries = [];
  }
}

export const FloatingTextOverlay = new FloatingTextOverlayImpl();
