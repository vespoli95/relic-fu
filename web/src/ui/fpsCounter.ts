class FpsCounterImpl {
  private el: HTMLElement | null = null;
  private windowStart = 0;
  private frames = 0;
  private lastText = '';
  private lastClass = '';

  attach(el: HTMLElement | null): void {
    this.el = el;
    this.windowStart = 0;
    this.frames = 0;
    this.lastText = '';
    this.lastClass = '';
  }

  tick(nowMs: number): void {
    if (!this.el) return;

    if (this.windowStart === 0) {
      this.windowStart = nowMs;
    }

    this.frames += 1;
    const elapsed = nowMs - this.windowStart;

    if (elapsed > 2000) {
      this.windowStart = nowMs;
      this.frames = 0;
      return;
    }

    if (elapsed >= 250) {
      const fps = Math.round((this.frames * 1000) / elapsed);
      const text = `${fps} FPS`;
      if (text !== this.lastText) {
        this.el.textContent = text;
        this.lastText = text;
      }

      const cls = fps >= 50 ? 'fps-good' : fps >= 30 ? 'fps-warn' : 'fps-low';
      if (cls !== this.lastClass) {
        this.el.className = cls;
        this.lastClass = cls;
      }

      this.windowStart = nowMs;
      this.frames = 0;
    }
  }
}

export const FpsCounter = new FpsCounterImpl();
