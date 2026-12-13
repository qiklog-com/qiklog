/**
 * The tape deck on the landing page. Two reels, the tape between them, and a line counter.
 * Before a visitor has a log link it plays a short example. After that it only moves when
 * a real line lands, so motion always means something.
 */

export type ExampleLine = { ts: string; level: 'debug' | 'info' | 'warn' | 'error'; text: string };

/** The first line is the one the code sample sends. */
export const EXAMPLE_LINES: ExampleLine[] = [
  { ts: '14:02:11', level: 'info', text: 'it broke' },
  { ts: '14:02:12', level: 'info', text: 'POST /checkout started' },
  { ts: '14:02:12', level: 'debug', text: 'SELECT * FROM carts' },
  { ts: '14:02:13', level: 'warn', text: 'cart has no address' },
  { ts: '14:02:13', level: 'error', text: '500 POST /checkout NullReferenceException' },
  { ts: '14:02:31', level: 'info', text: 'retry: POST /checkout 200 in 84 ms' },
];

export const VIEW = { width: 560, height: 92 };
export const SUPPLY = { x: 46, y: 42 };
export const TAKEUP = { x: VIEW.width - 46, y: 42 };
const ROLLER_Y = 82;
const ROLLER_LEFT = 104;
const ROLLER_RIGHT = VIEW.width - 104;
const PACK_MIN = 15;
const PACK_MAX = 34;

type Point = { x: number; y: number };

/** Tape has a fixed length, so the two packs always share the same total area. */
export function packRadii(progress: number): { supply: number; takeup: number } {
  const p = Math.min(1, Math.max(0, progress));
  const span = PACK_MAX ** 2 - PACK_MIN ** 2;
  return {
    supply: Math.sqrt(PACK_MIN ** 2 + (1 - p) * span),
    takeup: Math.sqrt(PACK_MIN ** 2 + p * span),
  };
}

/** Where a straight line from `from` touches the underside of a pack. */
function tangent(center: Point, radius: number, from: Point): Point {
  const toward = Math.atan2(from.y - center.y, from.x - center.x);
  const spread = Math.acos(radius / Math.hypot(from.x - center.x, from.y - center.y));
  const [a, b] = [toward + spread, toward - spread].map((angle) => ({
    x: center.x + radius * Math.cos(angle),
    y: center.y + radius * Math.sin(angle),
  }));
  return a.y > b.y ? a : b;
}

export function tapePath(progress: number): string {
  const { supply, takeup } = packRadii(progress);
  const start = tangent(SUPPLY, supply, { x: ROLLER_LEFT, y: ROLLER_Y });
  const end = tangent(TAKEUP, takeup, { x: ROLLER_RIGHT, y: ROLLER_Y });
  const at = (p: Point): string => `${p.x.toFixed(1)} ${p.y.toFixed(1)}`;
  return `M${at(start)} L${ROLLER_LEFT} ${ROLLER_Y} L${ROLLER_RIGHT} ${ROLLER_Y} L${at(end)}`;
}

export type TapeDeck = {
  /** Play the example from the top. */
  example: () => void;
  /** Stop the example and count real lines from zero. */
  live: () => void;
  /** A line left this page: run it along the tape. */
  send: () => void;
  /** A real line landed in the tail. */
  land: () => void;
};

const PLAY_SPEED = 70; // tape speed, in view units a second
const REWIND_SPEED = -520;
const PULSE_MS = 650;
const PULSE_LENGTH = 26;
const LINE_EVERY_MS = 1500;
const REWIND_MS = 1100;
const HOLD_MS = 2600;
const MAX_PLAYS = 3;
const LIVE_FULL_AT = 50; // lines that fill the take-up reel in live mode

export function createTapeDeck(root: Element): TapeDeck {
  const q = <T extends Element>(sel: string): T | null => root.querySelector<T>(sel);
  const reels = { supply: q('[data-reel="supply"]'), takeup: q('[data-reel="takeup"]') };
  const packs = { supply: q('[data-pack="supply"]'), takeup: q('[data-pack="takeup"]') };
  const tape = q<SVGPathElement>('[data-tape]');
  const pulse = q<SVGPathElement>('[data-pulse]');
  const state = q('[data-state]');
  const toggle = q<HTMLButtonElement>('[data-toggle]');
  const digits = [...root.querySelectorAll<HTMLElement>('[data-digit]')];
  const countText = q('[data-count-text]');
  const countLabel = q('[data-count-label]');
  const lines = [...root.querySelectorAll('[data-example-line]')];

  const still = window.matchMedia('(prefers-reduced-motion: reduce)').matches;

  let mode: 'example' | 'live' = 'example';
  let phase: 'rewind' | 'play' | 'done' = 'rewind';
  let paused = false;
  let onScreen = true;
  let shown = lines.length;
  let plays = 0;
  let timer = 0;
  let spinTimer = 0;

  // Motion state, advanced by one animation frame loop that sleeps when nothing moves.
  let frame = 0;
  let last = 0;
  let speed = 0;
  let targetSpeed = 0;
  let progress = 1;
  let targetProgress = 1;
  const angle = { supply: 0, takeup: 0 };
  let pulseAt = -1;
  let onPulseEnd: (() => void) | null = null;

  function draw(): void {
    const radii = packRadii(progress);
    packs.supply?.setAttribute('r', radii.supply.toFixed(2));
    packs.takeup?.setAttribute('r', radii.takeup.toFixed(2));
    reels.supply?.setAttribute('transform', `rotate(${angle.supply.toFixed(1)} ${SUPPLY.x} ${SUPPLY.y})`);
    reels.takeup?.setAttribute('transform', `rotate(${angle.takeup.toFixed(1)} ${TAKEUP.x} ${TAKEUP.y})`);
    const d = tapePath(progress);
    tape?.setAttribute('d', d);
    if (!pulse) return;
    pulse.setAttribute('d', d);
    pulse.style.opacity = pulseAt < 0 ? '0' : '1';
    if (pulseAt >= 0) {
      const length = pulse.getTotalLength();
      pulse.style.strokeDasharray = `${PULSE_LENGTH} ${length + PULSE_LENGTH}`;
      pulse.style.strokeDashoffset = String(PULSE_LENGTH - pulseAt * (length + PULSE_LENGTH));
    }
  }

  function tick(now: number): void {
    const dt = Math.min(0.05, (now - last) / 1000);
    last = now;
    speed += (targetSpeed - speed) * Math.min(1, dt * 7);
    if (targetSpeed === 0 && Math.abs(speed) < 1) speed = 0;
    progress += (targetProgress - progress) * Math.min(1, dt * 4);
    if (Math.abs(targetProgress - progress) < 0.001) progress = targetProgress;

    // Tape leaves and arrives under the packs, so both turn counterclockwise, and the
    // fuller pack turns slower.
    const radii = packRadii(progress);
    const turn = (speed * dt * 180) / Math.PI;
    angle.supply = (angle.supply - turn / radii.supply) % 360;
    angle.takeup = (angle.takeup - turn / radii.takeup) % 360;

    if (pulseAt >= 0) {
      pulseAt += (dt * 1000) / PULSE_MS;
      if (pulseAt >= 1) {
        pulseAt = -1;
        const done = onPulseEnd;
        onPulseEnd = null;
        done?.();
      }
    }
    draw();
    const moving = speed !== 0 || targetSpeed !== 0 || progress !== targetProgress || pulseAt >= 0;
    frame = moving ? requestAnimationFrame(tick) : 0;
  }

  function wake(): void {
    if (still) {
      progress = targetProgress;
      draw();
      return;
    }
    if (frame) return;
    last = performance.now();
    frame = requestAnimationFrame(tick);
  }

  function run(next: number): void {
    targetSpeed = next;
    wake();
  }

  function startPulse(done: (() => void) | null): void {
    if (still) {
      done?.();
      return;
    }
    pulseAt = 0;
    onPulseEnd = done;
    wake();
  }

  function setCount(count: number): void {
    const text = String(Math.min(count, 9999)).padStart(digits.length, '0');
    digits.forEach((digit, i) => digit.style.setProperty('--digit', text[i]));
    if (countText) countText.textContent = String(count);
  }

  function setState(text: string, status: string): void {
    if (state) state.textContent = text;
    root.setAttribute('data-status', status);
  }

  function showLines(count: number): void {
    const landed = count === shown + 1 ? shown : -1;
    shown = count;
    lines.forEach((line, i) => {
      line.classList.toggle('is-on', i < count);
      line.classList.toggle('is-new', i === landed);
    });
    setCount(count);
    targetProgress = count / lines.length;
    wake();
  }

  function step(): void {
    window.clearTimeout(timer);
    if (mode !== 'example' || still || paused || !onScreen || document.hidden) {
      if (mode === 'example') run(0);
      return;
    }
    if (phase === 'done') {
      run(0);
      setState('Example', 'stopped');
      return;
    }
    if (phase === 'rewind') {
      setState('Rewinding', 'rewinding');
      showLines(0);
      run(REWIND_SPEED);
      phase = 'play';
      timer = window.setTimeout(step, REWIND_MS);
      return;
    }
    setState('Example', 'playing');
    if (shown < lines.length) {
      run(PLAY_SPEED);
      startPulse(() => {
        if (mode === 'example') showLines(shown + 1);
      });
      timer = window.setTimeout(step, LINE_EVERY_MS);
      return;
    }
    plays += 1;
    phase = plays >= MAX_PLAYS ? 'done' : 'rewind';
    run(0);
    if (phase === 'done') setPaused(true);
    else timer = window.setTimeout(step, HOLD_MS);
  }

  function setPaused(next: boolean): void {
    paused = next;
    if (toggle) toggle.setAttribute('aria-label', paused ? 'Play the example' : 'Pause the example');
    if (paused) setState('Example', 'stopped');
    step();
  }

  function example(): void {
    mode = 'example';
    plays = 0;
    phase = 'rewind';
    if (toggle) toggle.hidden = still;
    if (countLabel) countLabel.textContent = 'lines';
    setState('Example', still ? 'stopped' : 'playing');
    showLines(lines.length);
    paused = false;
    toggle?.setAttribute('aria-label', 'Pause the example');
    if (!still) timer = window.setTimeout(step, HOLD_MS / 2);
  }

  let landed = 0;

  function live(): void {
    mode = 'live';
    window.clearTimeout(timer);
    window.clearTimeout(spinTimer);
    onPulseEnd = null;
    landed = 0;
    if (toggle) toggle.hidden = true;
    if (countLabel) countLabel.textContent = 'new lines';
    setState('Live', 'live');
    setCount(0);
    targetProgress = 0;
    run(0);
  }

  function spin(): void {
    window.clearTimeout(spinTimer);
    run(PLAY_SPEED * 1.6);
    spinTimer = window.setTimeout(() => run(0), LINE_EVERY_MS);
  }

  function send(): void {
    if (mode !== 'live') return;
    spin();
    startPulse(null);
  }

  function land(): void {
    if (mode !== 'live') return;
    landed += 1;
    setCount(landed);
    targetProgress = Math.min(1, landed / LIVE_FULL_AT);
    spin();
  }

  toggle?.addEventListener('click', () => {
    if (phase === 'done') {
      plays = 0;
      phase = 'rewind';
    }
    setPaused(!paused);
  });
  document.addEventListener('visibilitychange', step);
  new IntersectionObserver(([entry]) => {
    const next = entry.isIntersecting;
    if (next === onScreen) return;
    onScreen = next;
    step();
  }).observe(root);

  return { example, live, send, land };
}
