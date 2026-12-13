// Yeawon hair-click game
// Plain canvas + JavaScript. Open index.html to play.
// Press D during play (or add ?debug to the URL) to show the hit areas.
//
// Top-5 leaderboard: when the canvas has data-board-url, data-ticket-url and
// data-score-url (the band website's Game page), scores are shared through the
// site. Without them (index.html opened on its own), the top 5 is kept in this
// browser only. data-base, if given, is the folder the images and music are in.
(() => {
  'use strict';

  const GAME_EL = document.getElementById('game');
  const ASSET_BASE = (GAME_EL && GAME_EL.dataset.base) || '';
  // Paths below stay as plain 'animations/...' strings: build-single-file.ps1
  // looks for them to pack the files in.
  const asset = p => /^(data:|blob:|https?:|\/)/.test(p) ? p : ASSET_BASE + p;

  // ---------------------------------------------------------------------
  // Configuration
  // ---------------------------------------------------------------------

  // Sprite sheet paths: the ONLY place the file names appear.
  const SHEET_PATHS = {
    front: 'animations/front_3frame_spritesheet_hair.png',
    back:  'animations/back_3frame_spritesheet.png',
    left:  'animations/left_3frame_spritesheet.png',
    right: 'animations/right_3frame_spritesheet.png',
  };
  const FRAMES_PER_SHEET = 3;

  // The band: still figures on the stage. Yeawon walks in front of or behind
  // them but not through them, and clicking one costs POINTS_BAND.
  //   x, baseY:  where the bottom centre of the figure stands on the floor
  //   height:    drawn height in pixels (the image is scaled to fit)
  //   crop:      [x, y, w, h] part of the source image to use (null = all)
  //   hitRects:  [x, y, w, h] click areas in source-image pixels, used when
  //              the browser will not let us read the image's pixels (page
  //              opened from disk). When served, the exact outline is used.
  //   footprint: [half-width, depth] floor area her feet cannot enter
  const BAND = [
    {
      id: 'bassist',
      src: 'animations/bass_player_transparent_185px.png',
      x: 150, baseY: 440, height: 185, crop: null,
      hitRects: [[22, 0, 56, 185], [0, 82, 100, 42]],
      footprint: [30, 26],
    },
    {
      id: 'drummer',
      src: 'animations/wanseo2.png',
      srcWidth: 1536,   // width of the original image; crop and hitRects use its pixels
      x: 480, baseY: 360, height: 192, crop: [172, 8, 1191, 959],
      hitRects: [[570, 10, 390, 330], [190, 320, 1170, 646]],
      footprint: [100, 40],
    },
  ];
  const HERO_FOOT_HALF_WIDTH = 16;

  const W = 960, H = 540;
  // Soundtrack played during a round. The round lasts as long as the music
  // (the track is 55.4 s and goes silent at 54.9 s).
  const MUSIC_PATH = 'music/dont_touch_my_head.mp3';
  const MUSIC_VOLUME = 0.5;         // 0..1; the track is loud next to the beeps
  const ROUND_SECONDS = 55;
  // The speed curve is laid out over SPEED_RAMP_SECONDS. A round shorter than
  // that starts part-way along it, so the seconds are cut from the slow start
  // and the fast finish stays the same.
  const SPEED_RAMP_SECONDS = 60;
  const SPEED_START = 0.6;          // speed multiplier at the start of the ramp (a round starts at about 80 px/s)
  const SPEED_END = 2.0;            // ... and at the end
  const SPEED_CURVE = 2;            // 1 = steady rise; higher = slow for longer, faster finish
  const BASE_SPEED_X = 132;         // px per second, left/right
  const BASE_SPEED_Y = 84;          // px per second, front/back (depth)
  const DIR_MIN = 0.5, DIR_MAX = 2.0; // seconds between direction changes
  const ANIM_FPS_START = 6, ANIM_FPS_END = 8;

  const POINTS_SPIKE = 10, POINTS_BODY = -10, POINTS_MISS = -5, POINTS_BAND = -25;

  // Stage: the floor band her feet move within (with a margin).
  const FLOOR_TOP = 270;
  const FEET_MIN_Y = FLOOR_TOP + 20;
  const FEET_MAX_Y = H - 18;
  const SIDE_MARGIN = 24;

  const BEST_KEY = 'yeawon.bestScore';
  const LOCAL_BOARD_KEY = 'yeawon.top5';      // leaderboard when there is no website
  // An earlier version remembered the last name typed; the name box now always
  // starts empty, so any name it saved is removed.
  try { localStorage.removeItem('yeawon.playerName'); } catch (e) { /* storage blocked */ }
  const BOARD_SIZE = 5;
  const NAME_MAX = 10;                        // letters

  // Limited palette (roughly 16 colours, c.1990 home-computer style).
  const PAL = {
    black: '#000000', navy: '#1a1c2c', purple: '#5d275d', red: '#b13e53',
    orange: '#ef7d57', yellow: '#ffcd75', lime: '#a7f070', green: '#38b764',
    teal: '#257179', blue: '#29366f', sky: '#41a6f6', cyan: '#73eff7',
    white: '#f4f4f4', grey: '#94b0c2', slate: '#566c86', dark: '#333c57',
    brown: '#7a4a2a', wood: '#a0663a', woodDark: '#6b3f22', pink: '#ff4fa8',
    crossRed: '#e8202a',
  };

  // Hand-tuned hit shapes, in frame-local pixels (origin = top-left of a
  // 185px-high frame). Used when the browser will not let us read sprite
  // pixels (e.g. when index.html is opened straight from disk). When the game
  // is served over http(s), a pixel-accurate mask built from the sprite
  // colours is used instead.
  //   hair: ellipse [cx, cy, rx, ry] around the whole spiky burst, so the
  //         gaps between spikes count as a spike hit.
  //   face: rectangle [x, y, w, h] inside the hair zone that counts as body.
  //   body: rectangle [x, y, w, h] for the rest of her.
  const SHAPES = {
    front: { hair: [54, 32, 46, 37], face: [38, 40, 34, 34], body: [22, 42, 70, 141] },
    back:  { hair: [56, 32, 44, 35], face: null,             body: [30, 64, 56, 119] },
    left:  { hair: [60, 30, 44, 34], face: [28, 38, 30, 30], body: [28, 40, 58, 143] },
    right: { hair: [50, 30, 44, 34], face: [50, 38, 28, 30], body: [22, 40, 58, 143] },
  };

  const DIRS = ['front', 'back', 'left', 'right'];
  const DIR_VEC = { front: [0, 1], back: [0, -1], left: [-1, 0], right: [1, 0] };
  const OPPOSITE = { front: 'back', back: 'front', left: 'right', right: 'left' };

  // ---------------------------------------------------------------------
  // Canvas setup
  // ---------------------------------------------------------------------
  const canvas = document.getElementById('game');
  const ctx = canvas.getContext('2d');
  ctx.imageSmoothingEnabled = false;

  let debug = /[?&]debug\b/.test(location.search);

  // ---------------------------------------------------------------------
  // Pixel font (5x7), for blocky retro text
  // ---------------------------------------------------------------------
  const FONT = {
    '0': [14, 17, 19, 21, 25, 17, 14], '1': [4, 12, 4, 4, 4, 4, 14],
    '2': [14, 17, 1, 2, 4, 8, 31], '3': [31, 2, 4, 2, 1, 17, 14],
    '4': [2, 6, 10, 18, 31, 2, 2], '5': [31, 16, 30, 1, 1, 17, 14],
    '6': [6, 8, 16, 30, 17, 17, 14], '7': [31, 1, 2, 4, 8, 8, 8],
    '8': [14, 17, 17, 14, 17, 17, 14], '9': [14, 17, 17, 15, 1, 2, 12],
    A: [14, 17, 17, 31, 17, 17, 17], B: [30, 17, 17, 30, 17, 17, 30],
    C: [14, 17, 16, 16, 16, 17, 14], D: [28, 18, 17, 17, 17, 18, 28],
    E: [31, 16, 16, 30, 16, 16, 31], F: [31, 16, 16, 30, 16, 16, 16],
    G: [14, 17, 16, 23, 17, 17, 15], H: [17, 17, 17, 31, 17, 17, 17],
    I: [14, 4, 4, 4, 4, 4, 14], J: [7, 2, 2, 2, 2, 18, 12],
    K: [17, 18, 20, 24, 20, 18, 17], L: [16, 16, 16, 16, 16, 16, 31],
    M: [17, 27, 21, 21, 17, 17, 17], N: [17, 17, 25, 21, 19, 17, 17],
    O: [14, 17, 17, 17, 17, 17, 14], P: [30, 17, 17, 30, 16, 16, 16],
    Q: [14, 17, 17, 17, 21, 18, 13], R: [30, 17, 17, 30, 20, 18, 17],
    S: [15, 16, 16, 14, 1, 1, 30], T: [31, 4, 4, 4, 4, 4, 4],
    U: [17, 17, 17, 17, 17, 17, 14], V: [17, 17, 17, 17, 17, 10, 4],
    W: [17, 17, 17, 21, 21, 21, 10], X: [17, 17, 10, 4, 10, 17, 17],
    Y: [17, 17, 10, 4, 4, 4, 4], Z: [31, 1, 2, 4, 8, 16, 31],
    ' ': [0, 0, 0, 0, 0, 0, 0], '-': [0, 0, 0, 31, 0, 0, 0],
    '+': [0, 4, 4, 31, 4, 4, 0], ':': [0, 12, 12, 0, 12, 12, 0],
    '!': [4, 4, 4, 4, 4, 0, 4], '.': [0, 0, 0, 0, 0, 12, 12],
    ',': [0, 0, 0, 0, 12, 4, 8], '/': [1, 1, 2, 4, 8, 16, 16],
    '?': [14, 17, 1, 2, 4, 0, 4], "'": [4, 4, 8, 0, 0, 0, 0],
    '_': [0, 0, 0, 0, 0, 0, 31], '&': [12, 18, 20, 8, 21, 18, 13],
  };

  // Letters the pixel font lacks (players' names, e.g. Korean) are drawn with
  // the browser's own font, in a wider cell.
  const charAdvance = (ch, s) => (FONT[ch] ? 6 : 8) * s;

  function textWidth(str, s) {
    let w = 0;
    for (const ch of String(str).toUpperCase()) w += charAdvance(ch, s);
    return w - s;
  }

  function drawText(str, x, y, s, color, align = 'left', shadow = PAL.black) {
    str = String(str).toUpperCase();
    if (align === 'center') x -= textWidth(str, s) / 2;
    else if (align === 'right') x -= textWidth(str, s);
    x = Math.round(x); y = Math.round(y);
    const passes = shadow ? [[s, s, shadow], [0, 0, color]] : [[0, 0, color]];
    for (const [ox, oy, col] of passes) {
      ctx.fillStyle = col;
      let cx = x + ox;
      for (const ch of str) {
        const g = FONT[ch];
        if (!g) {
          ctx.font = 'bold ' + (8 * s) + 'px sans-serif';
          ctx.textBaseline = 'top';
          ctx.textAlign = 'left';
          ctx.fillText(ch, cx, y + oy - s, 8 * s);
          cx += charAdvance(ch, s);
          continue;
        }
        for (let row = 0; row < 7; row++) {
          const bits = g[row];
          if (!bits) continue;
          for (let col2 = 0; col2 < 5; col2++) {
            if (bits & (16 >> col2)) ctx.fillRect(cx + col2 * s, y + oy + row * s, s, s);
          }
        }
        cx += 6 * s;
      }
    }
  }

  // ---------------------------------------------------------------------
  // Sound (Web Audio, chiptune beeps, no files)
  // ---------------------------------------------------------------------
  let audio = null;

  function initAudio() {
    if (audio) { if (audio.state === 'suspended') audio.resume(); return; }
    const AC = window.AudioContext || window.webkitAudioContext;
    if (AC) audio = new AC();
  }

  // Phones (iPhones especially) only let sound start from certain gestures,
  // such as the end of a tap. Try on each of them, playing a silent sound to
  // unlock audio, until it is running.
  function unlockAudio() {
    initAudio();
    if (!audio || audio.state === 'running') return;
    const buf = audio.createBuffer(1, 1, 22050);
    const src = audio.createBufferSource();
    src.buffer = buf;
    src.connect(audio.destination);
    src.start(0);
  }
  for (const ev of ['pointerup', 'touchend', 'click', 'keydown']) {
    window.addEventListener(ev, unlockAudio, { passive: true });
    window.addEventListener(ev, unlockMusic, { passive: true });
  }

  // Soundtrack: an <audio> element, which (unlike fetch) also works when the
  // page is opened straight from disk.
  const music = new Audio(asset(MUSIC_PATH));
  music.preload = 'auto';
  music.volume = MUSIC_VOLUME;
  let musicUnlocked = false;

  const roundElapsed = () => ROUND_SECONDS - state.timeLeft;

  // Start (or resume) the music at the point the round has reached.
  function playMusic() {
    if (music.error) return;
    const at = clamp(roundElapsed(), 0, ROUND_SECONDS);
    if (Math.abs(music.currentTime - at) > 0.15) music.currentTime = at;
    const p = music.play();
    if (p) p.catch(() => { /* not allowed yet; unlockMusic tries again */ });
  }

  function stopMusic() {
    music.pause();
  }

  // Phones only let an <audio> element start from certain gestures. On the
  // first one, start and stop it silently; after that it can play at any
  // time. If a round is already under way without music (the Start tap did
  // not count as a gesture), start it now instead.
  function unlockMusic() {
    if (state.mode === 'playing') {
      if (music.paused) playMusic();
      musicUnlocked = true;
      return;
    }
    if (musicUnlocked || music.error) return;
    musicUnlocked = true;
    music.muted = true;
    const p = music.play();
    const done = () => {
      if (state.mode !== 'playing') { music.pause(); music.currentTime = 0; }
      music.muted = false;
    };
    if (p) p.then(done, () => { musicUnlocked = false; music.muted = false; });
    else done();
  }

  // The game pauses while its tab is hidden; so does the music.
  document.addEventListener('visibilitychange', () => {
    if (state.mode !== 'playing') return;
    if (document.hidden) stopMusic(); else playMusic();
  });

  // notes: array of [frequency, duration]; played one after another.
  function playNotes(notes, type = 'square', volume = 0.12) {
    if (!audio) return;
    let t = audio.currentTime + 0.005;
    for (const [freq, dur] of notes) {
      const osc = audio.createOscillator();
      const gain = audio.createGain();
      osc.type = type;
      osc.frequency.setValueAtTime(freq, t);
      gain.gain.setValueAtTime(volume, t);
      gain.gain.exponentialRampToValueAtTime(0.001, t + dur);
      osc.connect(gain).connect(audio.destination);
      osc.start(t);
      osc.stop(t + dur + 0.02);
      t += dur;
    }
  }

  const sfx = {
    spike: () => playNotes([[988, 0.05], [1319, 0.09]]),
    body:  () => playNotes([[196, 0.08], [147, 0.14]], 'sawtooth', 0.1),
    miss:  () => playNotes([[262, 0.07]], 'triangle', 0.2),
    band:  () => playNotes([[466, 0.09], [440, 0.09], [415, 0.09], [392, 0.25]], 'square', 0.1),
    start: () => playNotes([[523, 0.08], [659, 0.08], [784, 0.08], [1047, 0.18]]),
    end:   () => playNotes([[784, 0.12], [659, 0.12], [523, 0.12], [392, 0.12], [262, 0.35]]),
  };

  // ---------------------------------------------------------------------
  // Sprites
  // ---------------------------------------------------------------------
  const sheets = {};       // dir -> { img, fw, fh, mask }
  let loadError = null;
  let pixelMasks = false;  // true when pixel-accurate masks were built

  function loadSheets() {
    return Promise.all(DIRS.map(dir => new Promise((resolve, reject) => {
      const img = new Image();
      img.onload = () => {
        sheets[dir] = {
          img,
          fw: Math.floor(img.width / FRAMES_PER_SHEET),
          fh: img.height,
          mask: null,
        };
        resolve();
      };
      img.onerror = () => reject(new Error('Could not load ' + SHEET_PATHS[dir]));
      img.src = asset(SHEET_PATHS[dir]);
    })));
  }

  // Load each band member and pre-scale it once to its drawn size. Large
  // images are halved step by step with smoothing on, which shrinks pixel art
  // far more cleanly than one big jump; the result is then drawn crisp.
  function loadBand() {
    return Promise.all(BAND.map(p => new Promise((resolve, reject) => {
      const img = new Image();
      img.onload = () => {
        // crop and hitRects are measured on the original image (srcWidth wide).
        // If a smaller copy is loaded (as in the single-file build), scale them.
        const k = p.srcWidth ? img.width / p.srcWidth : 1;
        const [ox, oy, ow, oh] = p.crop || [0, 0, img.width / k, img.height / k];
        p.scale = p.height / oh;            // original-image pixels -> drawn pixels
        p.w = Math.round(ow * p.scale);
        const cx = ox * k, cy = oy * k, cw = ow * k, ch = oh * k;
        p.h = p.height;
        p.img = img;
        p.srcRect = [cx, cy, cw, ch];
        const g = paintBand(p);

        // Exact outline for clicks, when the browser allows reading pixels.
        try {
          const data = g.getImageData(0, 0, p.w, p.h).data;
          p.mask = new Uint8Array(p.w * p.h);
          for (let i = 0; i < p.mask.length; i++) p.mask[i] = data[i * 4 + 3] > 100 ? 1 : 0;
        } catch (e) {
          p.mask = null; // page opened from disk: use hitRects instead
        }
        resolve();
      };
      img.onerror = () => reject(new Error('Could not load ' + p.src));
      img.src = asset(p.src);
    })));
  }

  // Draw a band member, at its drawn size, onto its own off-screen canvas.
  // Browsers may wipe off-screen canvases to save memory (for example while
  // the tab or phone is in the background), so this is run again whenever
  // that happens; see drawBandMember.
  function paintBand(p) {
    if (!p.canvas) {
      p.canvas = document.createElement('canvas');
      p.canvas.width = p.w; p.canvas.height = p.h;
      // willReadFrequently keeps the canvas in ordinary memory, which
      // browsers wipe far less often than graphics-card memory.
      p.ctx = p.canvas.getContext('2d', { willReadFrequently: true });
      p.canvas.addEventListener('contextrestored', () => paintBand(p));
    }
    const g = p.ctx;
    const img = p.img;
    let [sx, sy, sw, sh] = p.srcRect;
    let src = img;
    while (sw / 2 >= p.w * 1.01) {
      const half = document.createElement('canvas');
      half.width = Math.round(sw / 2); half.height = Math.round(sh / 2);
      const hc = half.getContext('2d');
      hc.imageSmoothingEnabled = true;
      hc.imageSmoothingQuality = 'high';
      hc.drawImage(src, sx, sy, sw, sh, 0, 0, half.width, half.height);
      src = half; sx = 0; sy = 0; sw = half.width; sh = half.height;
    }
    g.clearRect(0, 0, p.w, p.h);
    g.imageSmoothingEnabled = sw !== p.w || sh !== p.h;
    g.imageSmoothingQuality = 'high';
    g.drawImage(src, sx, sy, sw, sh, 0, 0, p.w, p.h);
    return g;
  }

  const bandLeft = p => Math.round(p.x - p.w / 2);
  const bandTop = p => Math.round(p.baseY - p.h);

  // Is the canvas point (px, py) on this band member?
  function bandHit(p, px, py) {
    const lx = Math.floor(px - bandLeft(p));
    const ly = Math.floor(py - bandTop(p));
    if (lx < -2 || ly < -2 || lx >= p.w + 2 || ly >= p.h + 2) return false;
    if (p.mask) {
      for (let oy = -1; oy <= 1; oy++) {
        for (let ox = -1; ox <= 1; ox++) {
          const x = lx + ox, y = ly + oy;
          if (x >= 0 && y >= 0 && x < p.w && y < p.h && p.mask[y * p.w + x]) return true;
        }
      }
      return false;
    }
    const [cx, cy] = p.crop || [0, 0];
    for (const [rx, ry, rw, rh] of p.hitRects) {
      const x0 = (rx - cx) * p.scale, y0 = (ry - cy) * p.scale;
      if (lx >= x0 && lx < x0 + rw * p.scale && ly >= y0 && ly < y0 + rh * p.scale) return true;
    }
    return false;
  }

  // Would Yeawon's feet at (x, y) be standing inside a band member?
  function blockedByBand(x, y) {
    for (const p of BAND) {
      const [hw, depth] = p.footprint;
      if (Math.abs(x - p.x) < hw + HERO_FOOT_HALF_WIDTH && y > p.baseY - depth && y < p.baseY + 6) {
        return true;
      }
    }
    return false;
  }

  // Classify each sprite pixel as 0 = empty, 1 = body, 2 = hair, 3 = dark
  // outline near the top. Hair is the saturated pink/green near the top of
  // the frame. Then, for each row, record the left and right edges of the
  // hair, widened using nearby rows so the notches between spikes are filled
  // in: anything inside that outline (except her face) counts as a spike.
  // This needs getImageData, which browsers block for pages opened from disk,
  // so failure is expected there and the hand-tuned SHAPES are used instead.
  const HAIR_MAX_Y = 70;
  const SPAN_SMOOTH = 7;   // rows either side used to fill notches between spikes
  const SPAN_PAD = 3;      // extra pixels of leeway beyond the spike tips
  function buildMasks() {
    try {
      for (const dir of DIRS) {
        const s = sheets[dir];
        const c = document.createElement('canvas');
        c.width = s.img.width; c.height = s.img.height;
        const cx = c.getContext('2d');
        cx.drawImage(s.img, 0, 0);
        const data = cx.getImageData(0, 0, c.width, c.height).data;
        const mask = new Uint8Array(c.width * c.height);
        for (let y = 0; y < c.height; y++) {
          for (let x = 0; x < c.width; x++) {
            const i = (y * c.width + x) * 4;
            const r = data[i], g = data[i + 1], b = data[i + 2], a = data[i + 3];
            if (a < 128) continue;
            const pink = r > 170 && g < 140 && b > 90;
            const green = g > 150 && r < 180 && b < 150 && g > r + 20;
            const skin = r > 170 && g > 110 && b > 70 && r >= g && g >= b && r - b > 30;
            let v = 1;
            if (y < HAIR_MAX_Y && (pink || green)) v = 2;
            else if (y < HAIR_MAX_Y && !skin) v = 3;  // outlines, edge shades, eyes, earrings
            mask[y * c.width + x] = v;
          }
        }
        s.mask = mask;
        s.maskW = c.width;

        // Per-frame hair outline: raw row spans, then widened across rows.
        s.spanL = []; s.spanR = [];
        for (let f = 0; f < FRAMES_PER_SHEET; f++) {
          const rawL = new Array(HAIR_MAX_Y).fill(Infinity);
          const rawR = new Array(HAIR_MAX_Y).fill(-Infinity);
          for (let y = 0; y < HAIR_MAX_Y; y++) {
            for (let x = 0; x < s.fw; x++) {
              if (mask[y * c.width + f * s.fw + x] === 2) {
                rawL[y] = Math.min(rawL[y], x);
                rawR[y] = Math.max(rawR[y], x);
              }
            }
          }
          const L = new Array(HAIR_MAX_Y), R = new Array(HAIR_MAX_Y);
          for (let y = 0; y < HAIR_MAX_Y; y++) {
            let l = Infinity, r = -Infinity;
            for (let k = Math.max(0, y - SPAN_SMOOTH); k <= Math.min(HAIR_MAX_Y - 1, y + SPAN_SMOOTH); k++) {
              l = Math.min(l, rawL[k]); r = Math.max(r, rawR[k]);
            }
            // Only rows that actually contain hair get a span (keeps the
            // tips and the bottom edge from growing upward/downward).
            if (rawR[y] >= 0 || (y > 0 && rawR[y - 1] >= 0 && y + 1 < HAIR_MAX_Y && rawR[y + 1] >= 0)) {
              L[y] = l - SPAN_PAD; R[y] = r + SPAN_PAD;
            } else {
              L[y] = Infinity; R[y] = -Infinity;
            }
          }
          s.spanL.push(L); s.spanR.push(R);
        }
      }
      pixelMasks = true;
    } catch (e) {
      pixelMasks = false; // canvas tainted (file://), fall back to shapes
    }
  }

  // ---------------------------------------------------------------------
  // Game state
  // ---------------------------------------------------------------------
  const state = {
    mode: 'loading',        // loading | title | playing | name | saving | over
    score: 0,
    best: loadBest(),
    newBest: false,
    timeLeft: ROUND_SECONDS,
    modeTime: 0,            // seconds since the current mode began
    popups: [],             // floating score text
  };

  const hero = {
    x: W / 2, y: (FEET_MIN_Y + FEET_MAX_Y) / 2,
    dir: 'front',
    dirTimer: 1,
    frame: 0,
    frameTimer: 0,
  };

  // What was last drawn on screen; clicks are tested against this, so a
  // click is judged on exactly what the player saw.
  let lastDrawn = null;
  // Back-to-front order of what was last drawn: band objects and 'hero'.
  let drawOrder = [];

  function loadBest() {
    try { return parseInt(localStorage.getItem(BEST_KEY), 10) || 0; } catch (e) { return 0; }
  }
  function saveBest(v) {
    try { localStorage.setItem(BEST_KEY, String(v)); } catch (e) { /* storage blocked */ }
  }

  const rand = (a, b) => a + Math.random() * (b - a);
  const clamp = (v, a, b) => Math.max(a, Math.min(b, v));

  function speedMultiplier() {
    if (state.mode !== 'playing') return SPEED_START;
    const skipped = SPEED_RAMP_SECONDS - ROUND_SECONDS;   // slow start cut off
    const t = clamp((skipped + roundElapsed()) / SPEED_RAMP_SECONDS, 0, 1);
    // Smooth, continuous rise that starts gently and builds towards the end.
    return SPEED_START + (SPEED_END - SPEED_START) * Math.pow(t, SPEED_CURVE);
  }

  function pickNewDirection() {
    const options = DIRS.filter(d => d !== hero.dir);
    hero.dir = options[Math.floor(Math.random() * options.length)];
    hero.dirTimer = rand(DIR_MIN, DIR_MAX);
  }

  function maxHalfWidth() {
    let w = 0;
    for (const dir of DIRS) if (sheets[dir]) w = Math.max(w, sheets[dir].fw);
    return (w || 114) / 2;
  }

  function startRound() {
    initAudio();
    state.mode = 'playing';
    state.modeTime = 0;
    state.score = 0;
    state.newBest = false;
    state.timeLeft = ROUND_SECONDS;
    state.popups.length = 0;
    hero.x = W / 2;
    hero.y = (FEET_MIN_Y + FEET_MAX_Y) / 2;
    hero.dir = 'front';
    pickNewDirection();
    hero.frame = 0;
    hero.frameTimer = 0;
    if (music.error) sfx.start(); else playMusic();
    board.highlight = -1;
    board.saveFailed = false;
    requestTicket();
  }

  // A score in the top 5 asks for the player's name first, then shows the
  // end screen; any other score goes straight to the end screen.
  function endRound() {
    state.modeTime = 0;
    state.timeLeft = 0;
    if (state.score > state.best) {
      state.best = state.score;
      state.newBest = true;
      saveBest(state.best);
    }
    stopMusic();
    sfx.end();
    if (madeTopFive(state.score)) {
      state.mode = 'name';
      showNameEntry();
    } else {
      state.mode = 'over';
      fetchBoard();
    }
  }

  function setMode(mode) {
    state.mode = mode;
    state.modeTime = 0;
  }

  // ---------------------------------------------------------------------
  // Leaderboard (top 5, with names)
  // ---------------------------------------------------------------------
  const api = GAME_EL ? {
    board: GAME_EL.dataset.boardUrl,
    ticket: GAME_EL.dataset.ticketUrl,
    score: GAME_EL.dataset.scoreUrl,
    token: GAME_EL.dataset.token || '',
  } : {};
  const online = !!(api.board && api.ticket && api.score);

  const board = {
    entries: [],          // [{ name, score }], best first
    ready: !online,       // the list has been loaded
    failed: false,        // the website could not be reached
    highlight: -1,        // the player's new line on the end screen
    saveFailed: false,
    ticket: null,         // the website's note that this round started
  };
  if (!online) board.entries = loadLocalBoard();

  function loadLocalBoard() {
    try {
      const list = JSON.parse(localStorage.getItem(LOCAL_BOARD_KEY) || '[]');
      return Array.isArray(list) ? list.filter(e => e && typeof e.name === 'string' && Number.isFinite(e.score)).slice(0, BOARD_SIZE) : [];
    } catch (e) { return []; }
  }

  function getJson(url) {
    return fetch(url, { credentials: 'same-origin', headers: { Accept: 'application/json' }, cache: 'no-store' })
      .then(r => r.ok ? r.json() : Promise.reject(new Error('HTTP ' + r.status)));
  }

  function takeBoard(list) {
    if (!Array.isArray(list)) return;
    board.entries = list.slice(0, BOARD_SIZE);
    board.ready = true;
    board.failed = false;
  }

  function fetchBoard() {
    if (!online) return;
    getJson(api.board).then(d => takeBoard(d.board)).catch(() => { if (!board.ready) board.failed = true; });
  }

  // Each round gets a ticket from the website, which it needs to save a score.
  function requestTicket() {
    board.ticket = null;
    if (!online) return;
    getJson(api.ticket)
      .then(d => { board.ticket = d.ticket || null; takeBoard(d.board); })
      .catch(() => { if (!board.ready) board.failed = true; });
  }

  // Equal to the 5th best is not enough: the earlier score keeps its place.
  function madeTopFive(score) {
    if (!board.ready || (online && !board.ticket)) return false;
    return board.entries.length < BOARD_SIZE || score > board.entries[board.entries.length - 1].score;
  }

  // Same rules as the website: up to 10 letters (any language), digits,
  // single spaces and a little punctuation.
  function cleanName(raw, keepTrailingSpace) {
    const allowed = /^[\p{L}\p{M}\p{Nd}\-'.!?_& ]$/u;
    const chars = typeof Intl !== 'undefined' && Intl.Segmenter
      ? Array.from(new Intl.Segmenter().segment(raw || ''), s => s.segment)
      : Array.from(raw || '');
    let out = [];
    for (let ch of chars) {
      if (/^\s$/.test(ch)) ch = ' ';
      if (!allowed.test(ch.normalize('NFC')) && !/^\p{L}\p{M}+$/u.test(ch)) continue;
      if (ch === ' ' && (out.length === 0 || out[out.length - 1] === ' ')) continue;
      if (out.length >= NAME_MAX) break;
      out.push(ch);
    }
    const s = out.join('');
    return keepTrailingSpace ? s : s.trimEnd();
  }

  function saveScore(name) {
    const score = state.score;

    if (!online) {
      const entry = { name: name || '???', score };
      const list = board.entries.slice();
      let at = list.findIndex(e => score > e.score);
      if (at < 0) at = list.length;
      list.splice(at, 0, entry);
      board.entries = list.slice(0, BOARD_SIZE);
      board.highlight = at < BOARD_SIZE ? at : -1;
      try { localStorage.setItem(LOCAL_BOARD_KEY, JSON.stringify(board.entries)); } catch (e) { /* storage blocked */ }
      setMode('over');
      return;
    }

    setMode('saving');
    const ticket = board.ticket;
    board.ticket = null;
    const abort = typeof AbortController !== 'undefined' ? new AbortController() : null;
    const timer = abort ? setTimeout(() => abort.abort(), 10000) : 0;
    fetch(api.score, {
      method: 'POST',
      credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json', Accept: 'application/json', RequestVerificationToken: api.token },
      body: JSON.stringify({ name, score, ticket }),
      signal: abort ? abort.signal : undefined,
    })
      .then(r => r.ok ? r.json() : Promise.reject(new Error('HTTP ' + r.status)))
      .then(d => {
        takeBoard(d.board);
        board.highlight = Number.isInteger(d.rank) ? d.rank : -1;
      })
      .catch(() => { board.saveFailed = true; fetchBoard(); })
      .finally(() => { clearTimeout(timer); setMode('over'); });
  }

  // The name box is an HTML form laid over the canvas (so phones show their
  // keyboard). Without one on the page, the browser's own prompt is used.
  const nameForm = document.getElementById('name-entry');
  const nameInput = document.getElementById('name-input');

  // The name box always starts empty, even for the same player.
  function showNameEntry() {
    if (!nameForm || !nameInput) {
      // Give the end-of-round sound a moment before the prompt stops the page.
      setTimeout(() => saveScore(cleanName(window.prompt('You made the top 5! Your name:', '') || '')), 300);
      return;
    }
    nameInput.value = '';
    nameForm.hidden = false;
    nameInput.focus({ preventScroll: true });
  }

  if (nameForm && nameInput) {
    nameInput.setAttribute('maxlength', String(NAME_MAX * 2));
    nameInput.addEventListener('input', e => {
      if (e.isComposing) return;   // e.g. Korean: wait until the letter is finished
      const cleaned = cleanName(nameInput.value, true);
      if (cleaned !== nameInput.value) nameInput.value = cleaned;
    });
    nameInput.addEventListener('compositionend', () => {
      const cleaned = cleanName(nameInput.value, true);
      if (cleaned !== nameInput.value) nameInput.value = cleaned;
    });
    nameForm.addEventListener('submit', e => {
      e.preventDefault();
      if (state.mode !== 'name') return;
      nameForm.hidden = true;
      nameInput.blur();
      saveScore(cleanName(nameInput.value));
    });
  }

  fetchBoard();

  // ---------------------------------------------------------------------
  // Update
  // ---------------------------------------------------------------------
  function update(dt) {
    state.modeTime += dt;

    for (const p of state.popups) p.age += dt;
    state.popups = state.popups.filter(p => p.age < p.life);

    if (state.mode === 'playing') {
      state.timeLeft -= dt;
      if (state.timeLeft <= 0) { endRound(); return; }

      const mult = speedMultiplier();

      hero.dirTimer -= dt;
      if (hero.dirTimer <= 0) pickNewDirection();

      const movedDir = hero.dir;
      const [vx, vy] = DIR_VEC[movedDir];
      const prevX = hero.x, prevY = hero.y;
      hero.x += vx * BASE_SPEED_X * mult * dt;
      hero.y += vy * BASE_SPEED_Y * mult * dt;

      // Keep her on the stage. The limits use the widest sheet so they do not
      // shift when she changes direction (the sheets differ in frame width).
      // She only turns round when she hits an edge she is walking towards;
      // any other edge just holds her in place.
      const hw = maxHalfWidth();
      const minX = SIDE_MARGIN + hw, maxX = W - SIDE_MARGIN - hw;
      const hitEdge =
        (vx < 0 && hero.x <= minX) || (vx > 0 && hero.x >= maxX) ||
        (vy < 0 && hero.y <= FEET_MIN_Y) || (vy > 0 && hero.y >= FEET_MAX_Y);
      hero.x = clamp(hero.x, minX, maxX);
      hero.y = clamp(hero.y, FEET_MIN_Y, FEET_MAX_Y);

      // She cannot walk through the band: step back and turn round. Her last
      // position was always clear, so stepping back can never leave her stuck.
      const hitBand = blockedByBand(hero.x, hero.y);
      if (hitBand) { hero.x = prevX; hero.y = prevY; }

      if (hitEdge || hitBand) {
        hero.dir = OPPOSITE[movedDir];
        hero.dirTimer = rand(DIR_MIN, DIR_MAX);
      }

      animate(dt, mult);
    } else if (state.mode === 'title') {
      hero.dir = 'front';
      hero.x = 860;
      hero.y = 500;
      animate(dt, 1);
    }
  }

  function animate(dt, mult) {
    const t = (mult - SPEED_START) / (SPEED_END - SPEED_START);
    const fps = ANIM_FPS_START + (ANIM_FPS_END - ANIM_FPS_START) * clamp(t, 0, 1);
    hero.frameTimer += dt;
    const step = 1 / fps;
    while (hero.frameTimer >= step) {
      hero.frameTimer -= step;
      hero.frame = (hero.frame + 1) % FRAMES_PER_SHEET;
    }
  }

  // ---------------------------------------------------------------------
  // Hit testing
  // ---------------------------------------------------------------------
  // Judge a click against everything on stage, front-most first, in the order
  // last drawn: 'band', 'spike', 'body' or 'miss'.
  function classifyStageClick(px, py) {
    for (let i = drawOrder.length - 1; i >= 0; i--) {
      const item = drawOrder[i];
      if (item === 'hero') {
        const r = classifyClick(px, py);
        if (r !== 'miss') return r;
      } else if (bandHit(item, px, py)) {
        return 'band';
      }
    }
    return 'miss';
  }

  // Returns 'spike', 'body' or 'miss' for a point in canvas coordinates.
  function classifyClick(px, py) {
    const d = lastDrawn;
    if (!d) return 'miss';
    const lx = Math.floor(px - d.left);
    const ly = Math.floor(py - d.top);
    if (lx < -6 || ly < -6 || lx >= d.fw + 6 || ly >= d.fh + 6) return 'miss';

    if (pixelMasks) return classifyByMask(d, lx, ly);
    return classifyByShapes(d.dir, lx, ly);
  }

  const inBox = (x, y, b) => b && x >= b[0] && x < b[0] + b[2] && y >= b[1] && y < b[1] + b[3];

  function classifyByShapes(dir, lx, ly) {
    const sh = SHAPES[dir];
    if (inBox(lx, ly, sh.face)) return 'body';
    const [cx, cy, rx, ry] = sh.hair;
    const dx = (lx - cx) / rx, dy = (ly - cy) / ry;
    if (dx * dx + dy * dy <= 1) return 'spike';
    if (inBox(lx, ly, sh.body)) return 'body';
    return 'miss';
  }

  // Pixel-accurate test. Inside the filled-in hair outline, everything is a
  // spike except her face/skin; outside it, sprite pixels are body and a
  // couple of pixels of leeway around her count as body too.
  function classifyByMask(d, lx, ly) {
    const s = sheets[d.dir];
    if (ly >= 0 && ly < HAIR_MAX_Y) {
      const L = s.spanL[d.frame][ly], R = s.spanR[d.frame][ly];
      if (lx >= L && lx <= R) {
        const here = maskAt(s, d.frame, lx, ly);
        // Face: skin, plus eyes/lips/outline pixels right next to skin.
        if (here === 1 || (here === 3 && maskNear(s, d.frame, lx, ly, 1, 2))) return 'body';
        return 'spike';
      }
    }
    return classifyByMaskOutside(d, lx, ly);
  }

  function maskAt(s, frame, x, y) {
    if (x < 0 || y < 0 || x >= s.fw || y >= s.fh) return 0;
    return s.mask[y * s.maskW + frame * s.fw + x];
  }

  function maskNear(s, frame, lx, ly, cls, r) {
    for (let oy = -r; oy <= r; oy++) {
      for (let ox = -r; ox <= r; ox++) {
        if (ox * ox + oy * oy <= r * r && maskAt(s, frame, lx + ox, ly + oy) === cls) return true;
      }
    }
    return false;
  }

  function classifyByMaskOutside(d, lx, ly) {
    const s = sheets[d.dir];
    const at = (x, y) => maskAt(s, d.frame, x, y);
    const near = (cls, r) => maskNear(s, d.frame, lx, ly, cls, r);
    const here = at(lx, ly);
    if (here === 2) return 'spike';
    // Spike tips: outline pixels at the top that are not part of the face,
    // and the empty space just beyond the hair or those tips.
    if (here === 3) return near(1, 2) ? 'body' : 'spike';
    if (here === 0 && (near(2, 4) || near(3, 2))) return 'spike';
    if (here) return 'body';
    if (near(1, 2) || near(3, 2)) return 'body';
    return 'miss';
  }

  // ---------------------------------------------------------------------
  // Input
  // ---------------------------------------------------------------------
  const BUTTON = { w: 300, h: 64 };
  // Start screen: the panel's middle (Yeawon stands to its right).
  const TITLE_CX = 415;
  function buttonRect() {
    return state.mode === 'title'
      ? { x: TITLE_CX - BUTTON.w / 2, y: 420, w: BUTTON.w, h: BUTTON.h }
      : { x: (W - BUTTON.w) / 2, y: 408, w: BUTTON.w, h: BUTTON.h };
  }
  function inRect(px, py, r) {
    return px >= r.x && px < r.x + r.w && py >= r.y && py < r.y + r.h;
  }

  function toCanvas(e) {
    const r = canvas.getBoundingClientRect();
    return {
      x: (e.clientX - r.left) * (W / r.width),
      y: (e.clientY - r.top) * (H / r.height),
    };
  }

  canvas.addEventListener('pointerdown', e => {
    e.preventDefault();
    const { x, y } = toCanvas(e);

    if (state.mode === 'title') {
      if (inRect(x, y, buttonRect())) startRound();
      return;
    }
    if (state.mode === 'over') {
      // Short pause so a frantic last click does not restart straight away.
      if (state.modeTime > 0.8 && inRect(x, y, buttonRect())) startRound();
      return;
    }
    if (state.mode === 'name') {
      // A tap anywhere on the name screen goes back to typing (on phones, brings the keyboard back).
      if (nameInput) nameInput.focus({ preventScroll: true });
      return;
    }
    if (state.mode !== 'playing') return;

    const result = classifyStageClick(x, y);
    let pts, color;
    if (result === 'band') { pts = POINTS_BAND; color = PAL.orange; sfx.band(); }
    else if (result === 'spike') { pts = POINTS_SPIKE; color = PAL.lime; sfx.spike(); }
    else if (result === 'body') { pts = POINTS_BODY; color = PAL.red; sfx.body(); }
    else { pts = POINTS_MISS; color = PAL.yellow; sfx.miss(); }
    state.score += pts;
    state.popups.push({
      x, y, text: (pts > 0 ? '+' : '') + pts, color, kind: result, age: 0, life: 0.8,
    });
  });

  canvas.addEventListener('contextmenu', e => e.preventDefault());

  window.addEventListener('keydown', e => {
    // Keys typed into the name box (or any other box on the page) are not game keys.
    const t = e.target;
    if (t && (t.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(t.tagName))) return;
    if (e.key === 'd' || e.key === 'D') debug = !debug;
    // Enter or space on a link or button elsewhere on the page keeps its usual job.
    const onPage = !t || t === document.body || t === document.documentElement || t === canvas;
    if (onPage && (e.key === 'Enter' || e.key === ' ') &&
        (state.mode === 'title' || (state.mode === 'over' && state.modeTime > 0.8))) {
      e.preventDefault();
      startRound();
    }
  });

  // ---------------------------------------------------------------------
  // Drawing
  // ---------------------------------------------------------------------
  function drawStage() {
    // Back wall
    ctx.fillStyle = PAL.navy;
    ctx.fillRect(0, 0, W, FLOOR_TOP);
    // Spotlight glow (stepped bands, no gradients, to keep the 8-bit look)
    ctx.fillStyle = PAL.dark;
    ctx.fillRect(220, 60, 520, FLOOR_TOP - 60);
    ctx.fillStyle = PAL.blue;
    ctx.fillRect(300, 100, 360, FLOOR_TOP - 100);

    // Curtains
    for (let i = 0; i < 6; i++) {
      ctx.fillStyle = i % 2 ? PAL.red : PAL.purple;
      ctx.fillRect(i * 16, 0, 16, FLOOR_TOP + 10);
      ctx.fillRect(W - (i + 1) * 16, 0, 16, FLOOR_TOP + 10);
    }
    // Valance
    ctx.fillStyle = PAL.red;
    ctx.fillRect(0, 0, W, 36);
    ctx.fillStyle = PAL.purple;
    for (let x = 0; x < W; x += 48) ctx.fillRect(x, 36, 24, 12);
    ctx.fillStyle = PAL.yellow;
    ctx.fillRect(0, 32, W, 4);

    // Floor planks
    ctx.fillStyle = PAL.wood;
    ctx.fillRect(0, FLOOR_TOP, W, H - FLOOR_TOP);
    ctx.fillStyle = PAL.woodDark;
    for (let y = FLOOR_TOP, row = 0; y < H; y += 30, row++) {
      ctx.fillRect(0, y, W, 4);
      const off = (row % 2) * 80;
      for (let x = off; x < W; x += 160) ctx.fillRect(x, y, 4, 30);
    }
    ctx.fillStyle = PAL.brown;
    ctx.fillRect(0, FLOOR_TOP, W, 6);

    // Footlights
    for (let x = 40; x < W; x += 80) {
      ctx.fillStyle = PAL.dark;
      ctx.fillRect(x - 14, H - 10, 28, 10);
      ctx.fillStyle = PAL.yellow;
      ctx.fillRect(x - 8, H - 14, 16, 6);
    }
  }

  function drawHero() {
    const s = sheets[hero.dir];
    if (!s) return;
    const left = Math.round(hero.x - s.fw / 2);   // anchor: centre bottom (feet)
    const top = Math.round(hero.y - s.fh);

    // Shadow under her feet
    ctx.fillStyle = 'rgba(0,0,0,0.35)';
    ctx.fillRect(Math.round(hero.x - 34), Math.round(hero.y - 6), 68, 8);
    ctx.fillRect(Math.round(hero.x - 44), Math.round(hero.y - 4), 88, 4);

    ctx.drawImage(s.img, hero.frame * s.fw, 0, s.fw, s.fh, left, top, s.fw, s.fh);
    lastDrawn = { dir: hero.dir, frame: hero.frame, left, top, fw: s.fw, fh: s.fh };
  }

  function drawBandMember(p) {
    if (!p.canvas) return;
    const hw = p.footprint[0];
    ctx.fillStyle = 'rgba(0,0,0,0.35)';
    ctx.fillRect(Math.round(p.x - hw), Math.round(p.baseY - 6), hw * 2, 8);
    ctx.fillRect(Math.round(p.x - hw - 10), Math.round(p.baseY - 4), hw * 2 + 20, 4);
    if (p.ctx.isContextLost && p.ctx.isContextLost()) {
      // Its canvas was wiped: draw from the original image until the browser
      // hands the canvas back (then paintBand redraws it).
      const [sx, sy, sw, sh] = p.srcRect;
      ctx.save();
      ctx.imageSmoothingEnabled = true;
      ctx.drawImage(p.img, sx, sy, sw, sh, bandLeft(p), bandTop(p), p.w, p.h);
      ctx.restore();
      return;
    }
    ctx.drawImage(p.canvas, bandLeft(p), bandTop(p));
  }

  // Draw the band and Yeawon back to front: whoever stands further forward
  // (lower on the screen) is drawn on top.
  function drawScene(showHero) {
    const items = BAND.map(p => ({ y: p.baseY, item: p }));
    if (showHero) items.push({ y: hero.y, item: 'hero' });
    items.sort((a, b) => a.y - b.y);
    drawOrder = items.map(i => i.item);
    for (const item of drawOrder) {
      if (item === 'hero') drawHero(); else drawBandMember(item);
    }
    if (debug) {
      if (showHero && lastDrawn) drawHitAreas(lastDrawn);
      drawBandHitAreas();
    }
  }

  function drawBandHitAreas() {
    ctx.save();
    ctx.globalAlpha = 0.4;
    ctx.fillStyle = '#ff8800';
    for (const p of BAND) {
      if (!p.canvas) continue;
      const l = bandLeft(p), t = bandTop(p);
      for (let y = 0; y < p.h; y += 3) {
        for (let x = 0; x < p.w; x += 3) {
          if (bandHit(p, l + x, t + y)) ctx.fillRect(l + x, t + y, 3, 3);
        }
      }
      // Floor footprint her feet cannot enter
      const [hw, depth] = p.footprint;
      ctx.strokeStyle = '#ffff00';
      ctx.globalAlpha = 0.9;
      ctx.strokeRect(p.x - hw - HERO_FOOT_HALF_WIDTH, p.baseY - depth, (hw + HERO_FOOT_HALF_WIDTH) * 2, depth + 6);
      ctx.globalAlpha = 0.4;
    }
    ctx.restore();
  }

  function drawHitAreas(d) {
    // Paint what a click at each point would score: cyan = spike, red = body.
    ctx.save();
    ctx.globalAlpha = 0.45;
    for (let y = -6; y < d.fh + 6; y += 2) {
      for (let x = -6; x < d.fw + 6; x += 2) {
        const r = pixelMasks ? classifyByMask(d, x, y) : classifyByShapes(d.dir, x, y);
        if (r === 'miss') continue;
        ctx.fillStyle = r === 'spike' ? '#00ffff' : '#ff0000';
        ctx.fillRect(d.left + x, d.top + y, 2, 2);
      }
    }
    ctx.restore();
    drawText(pixelMasks ? 'DEBUG: PIXEL MASK' : 'DEBUG: SHAPES', 12, H - 30, 2, PAL.cyan);
  }

  function drawPopups() {
    for (const p of state.popups) {
      const t = p.age / p.life;
      // Stepped fade keeps it chunky.
      ctx.save();
      ctx.globalAlpha = t < 0.6 ? 1 : (t < 0.8 ? 0.6 : 0.3);
      // Burst: four little squares flying outward
      const burst = 6 + t * 26;
      ctx.fillStyle = p.color;
      for (const [dx, dy] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) {
        ctx.fillRect(Math.round(p.x + dx * burst - 3), Math.round(p.y + dy * burst - 3), 6, 6);
      }
      drawText(p.text, p.x, p.y - 30 - t * 40, 4, p.color, 'center');
      ctx.restore();
    }
  }

  function drawHUD() {
    ctx.fillStyle = 'rgba(0,0,0,0.55)';
    ctx.fillRect(0, 48, W, 44);
    drawText('SCORE ' + state.score, 110, 58, 4, state.score < 0 ? PAL.orange : PAL.white);
    drawText('BEST ' + state.best, W / 2, 62, 3, PAL.grey, 'center');
    const secs = Math.max(0, Math.ceil(state.timeLeft));
    const low = state.mode === 'playing' && secs <= 10;
    const blinkOff = low && Math.floor(state.timeLeft * 4) % 2 === 0;
    drawText('TIME ' + secs, W - 110, 58, 4, blinkOff ? PAL.red : (low ? PAL.yellow : PAL.white), 'right');
  }

  function drawButton(label) {
    const r = buttonRect();
    ctx.fillStyle = PAL.black;
    ctx.fillRect(r.x + 6, r.y + 6, r.w, r.h);
    ctx.fillStyle = PAL.pink;
    ctx.fillRect(r.x, r.y, r.w, r.h);
    ctx.fillStyle = PAL.white;
    ctx.fillRect(r.x, r.y, r.w, 4);
    ctx.fillRect(r.x, r.y, 4, r.h);
    drawText(label, r.x + r.w / 2, r.y + (r.h - 28) / 2, 4, PAL.white, 'center');
  }

  function drawPanel(x, y, w, h) {
    ctx.fillStyle = 'rgba(26,28,44,0.85)';
    ctx.fillRect(x, y, w, h);
    ctx.fillStyle = PAL.yellow;
    ctx.fillRect(x, y, w, 4);
    ctx.fillRect(x, y + h - 4, w, 4);
  }

  // A thick straight stroke from (x0, y0) to (x1, y1), t pixels wide, drawn
  // as chunky square blocks.
  function chunkyLine(x0, y0, x1, y1, t, color) {
    const steps = Math.max(1, Math.ceil(Math.max(Math.abs(x1 - x0), Math.abs(y1 - y0))));
    ctx.fillStyle = color;
    for (let i = 0; i <= steps; i++) {
      const f = i / steps;
      ctx.fillRect(Math.round(x0 + (x1 - x0) * f - t / 2), Math.round(y0 + (y1 - y0) * f - t / 2), t, t);
    }
  }

  // "DON'T" with a big red cross through the "N'T". Draws `first` (which
  // must start with DON'T) at its left edge x, then the cross on top.
  function drawStruckDont(first, x, y, s, color) {
    drawText(first, x, y, s, color);
    const cw = 6 * s;                         // character advance
    const x0 = x + 2 * cw - s, x1 = x + 5 * cw;   // across N, ', T (a little overshoot)
    const y0 = y - 1.5 * s, y1 = y + 8.5 * s;     // a little taller than the letters
    const t = Math.max(3, Math.round(s * 1.1));   // stroke thickness
    const outline = Math.max(1, Math.round(s / 3));
    // Both black outlines first, then both red strokes, so the red X is unbroken.
    chunkyLine(x0, y0, x1, y1, t + outline * 2, PAL.black);
    chunkyLine(x0, y1, x1, y0, t + outline * 2, PAL.black);
    chunkyLine(x0, y0, x1, y1, t, PAL.crossRed);
    chunkyLine(x0, y1, x1, y0, t, PAL.crossRed);
  }

  // The game name. big = two lines for the start screen; otherwise one line.
  function drawGameName(cx, y, s, color, big) {
    if (big) {
      const line1 = "DON'T TOUCH", line2 = 'MY HEAD';
      drawStruckDont(line1, Math.round(cx - textWidth(line1, s) / 2), y, s, color);
      drawText(line2, cx, y + 9 * s, s, color, 'center');
    } else {
      const name = "DON'T TOUCH MY HEAD";
      drawStruckDont(name, Math.round(cx - textWidth(name, s) / 2), y, s, color);
    }
  }

  // The top 5: a heading at y, then one line per place (empty places as ---).
  // The player's new line blinks.
  function drawBoard(cx, y) {
    const s = 3, rowH = 26, x0 = cx - 200, x1 = cx + 200;
    drawText('TOP 5', cx, y, s, PAL.yellow, 'center');
    const top = y + 30;
    if (!board.ready) {
      drawText(board.failed ? 'SCORES UNAVAILABLE' : 'LOADING...', cx, top + 2 * rowH, s, PAL.grey, 'center');
      return;
    }
    for (let i = 0; i < BOARD_SIZE; i++) {
      const e = board.entries[i];
      const ry = top + i * rowH;
      drawText((i + 1) + '.', x0, ry, s, PAL.yellow);
      if (!e) {
        drawText('---', x0 + 54, ry, s, PAL.slate);
        continue;
      }
      const mine = i === board.highlight;
      const color = mine ? (Math.floor(state.modeTime * 3) % 2 === 0 ? PAL.lime : PAL.white) : PAL.white;
      drawText(e.name, x0 + 54, ry, s, color);
      drawText(String(e.score), x1, ry, s, mine ? color : PAL.cyan, 'right');
    }
  }

  function drawTitle() {
    drawPanel(40, 44, 750, 454);
    const cx = TITLE_CX; // panel centre (she stands to the right)
    drawGameName(cx, 60, 6, PAL.pink, true);
    drawText("CLICK ON YEAWON'S SPIKES FOR POINTS", cx, 168, 2, PAL.white, 'center');
    drawText('SPIKE +10   BODY -10   MISS -5', cx, 188, 2, PAL.yellow, 'center');
    drawText('HIT THE BAND -25', cx, 208, 2, PAL.orange, 'center');
    drawText(ROUND_SECONDS + ' SECONDS. SHE GETS FASTER!', cx, 228, 2, PAL.cyan, 'center');
    drawBoard(cx, 256);
    drawButton('START');
  }

  // Shown while the name box (an HTML form over the canvas) is open, then
  // while the score is being saved.
  function drawNameEntry() {
    drawPanel(140, 100, W - 280, 256);
    drawText('YOU MADE THE TOP 5!', W / 2, 124, 4, PAL.lime, 'center');
    drawText('SCORE ' + state.score, W / 2, 168, 4, PAL.white, 'center');
    if (state.mode === 'saving') {
      drawText('SAVING...', W / 2, 270, 4, PAL.yellow, 'center');
      return;
    }
    drawText('ENTER YOUR NAME', W / 2, 222, 3, PAL.yellow, 'center');
    if (nameForm && nameInput) drawNameBox();
  }

  // The name box and OK button, drawn in the game's own lettering. The real
  // (invisible) text box and button lie exactly on top, in the same places
  // (see .name-entry in the CSS), and take the typing and clicks.
  const NAME_BOX = { x: 290, y: 258, w: 280, h: 64 };
  const OK_BOX = { x: 582, y: 258, w: 88, h: 64 };

  function drawNameBox() {
    const b = NAME_BOX, focused = document.activeElement === nameInput;
    ctx.fillStyle = focused ? PAL.lime : PAL.yellow;
    ctx.fillRect(b.x, b.y, b.w, b.h);
    ctx.fillStyle = PAL.navy;
    ctx.fillRect(b.x + 4, b.y + 4, b.w - 8, b.h - 8);

    const text = nameInput.value;
    // Big letters with room for the cursor after them; smaller if wide letters (e.g. Korean) would not fit.
    const s = textWidth(text, 4) + 6 * 4 <= b.w - 16 ? 4 : 3;
    const tx = b.x + 12, ty = b.y + (b.h - 7 * s) / 2;
    const selStart = nameInput.selectionStart ?? text.length;
    const selEnd = nameInput.selectionEnd ?? text.length;
    if (focused && selEnd > selStart) {
      // Letters the player has selected (to type over): shown highlighted.
      const x0 = tx + (selStart ? textWidth(text.slice(0, selStart), s) + s : 0);
      ctx.fillStyle = PAL.blue;
      ctx.fillRect(x0 - s, ty - s, textWidth(text.slice(selStart, selEnd), s) + 2 * s, 9 * s);
    }
    drawText(text, tx, ty, s, PAL.white);
    if (focused && selEnd === selStart && Math.floor(state.modeTime * 2.5) % 2 === 0) {
      const cx = tx + (selEnd ? textWidth(text.slice(0, selEnd), s) + s : 0);
      ctx.fillStyle = PAL.lime;
      ctx.fillRect(cx, ty + 7 * s - s, 5 * s, s);   // underline cursor
    }

    const o = OK_BOX;
    ctx.fillStyle = PAL.black;
    ctx.fillRect(o.x + 6, o.y + 6, o.w, o.h);
    ctx.fillStyle = PAL.pink;
    ctx.fillRect(o.x, o.y, o.w, o.h);
    ctx.fillStyle = PAL.white;
    ctx.fillRect(o.x, o.y, o.w, 4);
    ctx.fillRect(o.x, o.y, 4, o.h);
    drawText('OK', o.x + o.w / 2, o.y + (o.h - 28) / 2, 4, PAL.white, 'center');
  }

  function drawOver() {
    drawPanel(140, 100, W - 280, 384);
    drawText('TIME UP!', W / 2, 112, 6, PAL.pink, 'center');
    drawText('SCORE ' + state.score, W / 2, 166, 4, PAL.white, 'center');
    if (state.newBest && Math.floor(state.modeTime * 3) % 2 === 0) {
      drawText('NEW BEST!', W / 2, 202, 3, PAL.lime, 'center');
    }
    drawBoard(W / 2, 232);
    if (board.saveFailed) drawText('YOUR SCORE COULD NOT BE SAVED', W / 2, 390, 2, PAL.red, 'center');
    if (state.modeTime > 0.8) drawButton('PLAY AGAIN');
  }

  function render() {
    ctx.imageSmoothingEnabled = false;
    ctx.clearRect(0, 0, W, H);
    drawStage();

    if (state.mode === 'loading') {
      drawText(loadError ? 'ERROR' : 'LOADING...', W / 2, 200, 6, loadError ? PAL.red : PAL.white, 'center');
      if (loadError) drawText(loadError.message, W / 2, 280, 2, PAL.white, 'center');
      return;
    }

    drawScene(state.mode === 'playing' || state.mode === 'title');
    if (state.mode !== 'title') {
      drawGameName(W / 2, 6, 3, PAL.yellow, false);  // on the curtain valance
      drawHUD();
    }
    drawPopups();
    if (state.mode === 'title') drawTitle();
    if (state.mode === 'name' || state.mode === 'saving') drawNameEntry();
    if (state.mode === 'over') drawOver();
  }

  // ---------------------------------------------------------------------
  // Main loop
  // ---------------------------------------------------------------------
  let lastTime = performance.now();
  function frame(now) {
    const dt = Math.min(0.05, (now - lastTime) / 1000); // clamp after tab switches
    lastTime = now;
    update(dt);
    render();
    requestAnimationFrame(frame);
  }

  Promise.all([loadSheets(), loadBand()])
    .then(() => {
      buildMasks();
      state.mode = 'title';
    })
    .catch(err => {
      loadError = err;
      console.error(err);
    });

  requestAnimationFrame(frame);
})();
