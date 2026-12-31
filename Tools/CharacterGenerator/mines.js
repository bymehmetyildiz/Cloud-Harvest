// Maden girişleri, mağaraların içi, demir kapı, kaya ve büyü topu (iskeletsiz, OBJ).
// Çalıştırma: node mines.js <çıktı klasörü>
// Odaların yeri ve boyu buradaki "caves" listesindedir; mines.json olarak da yazılır.
const fs = require('fs'), path = require('path'), { Part, palette, lerp, step } = require('./shapes');
const out = process.argv[2];
const colors = {
  floorA: ['#a3927c', '#7f705f', '#4b4139'], rockA: ['#8f939c', '#5d6270', '#1b1e29'], dirt: ['#8f6b4c', '#6d4e38', '#402d24'], plank: ['#d9a066', '#b67a45', '#7d4c2d'],
  wood: ['#a86b42', '#824d30', '#50301f'], darkWood: ['#74503a', '#563628', '#33211b'], iron: ['#7b8590', '#4c545f', '#292d36'], void: ['#1b1e29', '#14161f', '#0b0c12'],
  floorB: ['#8f8bb5', '#6a6791', '#3b3a58'], rockB: ['#7c78a8', '#4b4a78', '#171830'], voidB: ['#171830', '#111226', '#090a15'], bone: ['#fff6e0', '#e3d3b0', '#a58f6c'],
  glowGold: ['#fff3b0', '#ffc94d', '#f09a2a'], glowPink: ['#ffc4ff', '#e06cf0', '#8a3ad0'], glowBlue: ['#c8f4ff', '#5cc4ff', '#2c6ee0'], glowGreen: ['#e0ffc0', '#8ff08a', '#2fa86a'],
  moss: ['#9ac76a', '#6b9a4c', '#3c5f38'], ore: ['#ffd98a', '#d99a45', '#8a5426'],
};
const C = Object.fromEntries(Object.keys(colors).map((k, i) => [k, i]));
const sub = (a, b) => a.map((v, i) => v - b[i]), cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const hash = (x, y) => { const s = Math.sin(x * 127.1 + y * 311.7) * 43758.5453; return s - Math.floor(s); };
const noise = (x, y) => { const i = Math.floor(x), j = Math.floor(y), f = x - i, g = y - j, u = f * f * (3 - 2 * f), v = g * g * (3 - 2 * g); return lerp(lerp(hash(i, j), hash(i + 1, j), u), lerp(hash(i, j + 1), hash(i + 1, j + 1), u), v); };

const part = name => new Part(name, () => ({}));
/** Köşeli görünüm: her üçgen kendi düz normaliyle */
function face(p, a, b, c, color, shade) {
  const n = cross(sub(b, a), sub(c, a)), l = Math.hypot(...n), i = p.v.length;
  if (l < 1e-8) return;
  for (const q of [a, b, c]) { p.v.push(q); p.n.push(n.map(x => x / l)); p.uv.push([(color % 8 + .5) / 8, 1 - (Math.floor(color / 8) + Math.min(1, Math.max(0, shade)) * .88 + .06) / 4]); }
  p.tri.push([i, i + 1, i + 2]);
}
function box(p, c, h, color, o = {}) {
  const rz = (o.roll || 0) * Math.PI / 180, ry = (o.turn || 0) * Math.PI / 180;
  const at = ([x, y, z]) => { [x, y] = [x * Math.cos(rz) - y * Math.sin(rz), x * Math.sin(rz) + y * Math.cos(rz)]; [x, z] = [x * Math.cos(ry) + z * Math.sin(ry), -x * Math.sin(ry) + z * Math.cos(ry)]; return [c[0] + x, c[1] + y, c[2] + z]; };
  for (let a = 0; a < 3; a++) for (const s of [1, -1]) {
    const u = (a + 1) % 3, v = (a + 2) % 3, q = [[1, 1], [-1, 1], [-1, -1], [1, -1]].map(([i, j]) => { const e = []; e[a] = s * h[a]; e[u] = i * h[u]; e[v] = j * h[v]; return at(e); });
    if (s < 0) q.reverse();
    const t = a === 1 ? (s > 0 ? .12 : .95) : a === 0 ? .5 : .38;
    face(p, q[0], q[1], q[2], color, t); face(p, q[0], q[2], q[3], color, t);
  }
}
/** Köşeli kaya */
function rock(p, c, r, color, seed, o = {}) {
  const N = o.rows || 5, M = o.seg || 8, pt = (j, i) => { const f = -Math.PI / 2 + j / N * Math.PI, a = (i % M + (j % 2) * .5) / M * 2 * Math.PI, k = .8 + .38 * hash(seed + j * 7.3, j === 0 || j === N ? 0 : i % M * 3.1); return [c[0] + Math.cos(f) * Math.cos(a) * r[0] * k, Math.max(o.low === undefined ? -1e9 : o.low, c[1] + Math.sin(f) * r[1] * k), c[2] + Math.cos(f) * Math.sin(a) * r[2] * k]; };
  for (let j = 0; j < N; j++) for (let i = 0; i < M; i++) for (const t of [[[j, i], [j + 1, i], [j + 1, i + 1]], [[j, i], [j + 1, i + 1], [j, i + 1]]]) {
    const q = t.map(([a, b]) => pt(a, b)), y = (q[0][1] + q[1][1] + q[2][1]) / 3;
    face(p, q[0], q[1], q[2], color, (o.base || .45) - (y - c[1]) / r[1] * .32 + (hash(seed + i, j) - .5) * .16);
  }
}
/** Kristal: altıgen prizma, sivri uç */
function crystal(p, c, h, r, tilt, turn, color) {
  const d = [Math.sin(tilt) * Math.cos(turn), Math.cos(tilt), Math.sin(tilt) * Math.sin(turn)], u = [Math.cos(turn) * Math.cos(tilt), -Math.sin(tilt), Math.sin(turn) * Math.cos(tilt)], w = cross(d, u);
  const at = (y, k, i) => { const a = i / 6 * 2 * Math.PI; return [0, 1, 2].map(q => c[q] + d[q] * y + (u[q] * Math.cos(a) + w[q] * Math.sin(a)) * k); };
  const L = [[0, r * .7], [h * .72, r], [h, 0]];
  for (let j = 0; j < 2; j++) for (let i = 0; i < 6; i++) { const q = [at(...L[j], i), at(...L[j], i + 1), at(...L[j + 1], i + 1), at(...L[j + 1], i)], s = [.62, .42][j] - (i % 3) * .16; face(p, q[0], q[2], q[1], color, s); face(p, q[0], q[3], q[2], color, s); }
}
const cluster = (p, c, size, color, seed, n = 5) => { for (let i = 0; i < n; i++) { const a = hash(seed, i) * 6.28; crystal(p, [c[0] + Math.cos(a) * size * .22 * (i > 0), c[1] - .05, c[2] + Math.sin(a) * size * .22 * (i > 0)], size * (i ? .45 + .35 * hash(seed, i + 9) : 1), size * (i ? .13 : .18), i ? .3 + .35 * hash(seed, i + 5) : .06, a, color); } };
/** Kalaslı kapı çerçevesi: x'te iki direk, üstte kiriş */
function frame(p, x, z, w, h) {
  for (const s of [1, -1]) { box(p, [x + s * w, h / 2, z], [.13, h / 2, .13], C.wood); box(p, [x + s * (w - .28), h - .28, z], [.07, .34, .08], C.darkWood, { roll: s * 45 }); box(p, [x + s * w, .1, z], [.18, .1, .18], C.iron); }
  box(p, [x, h + .1, z], [w + .34, .13, .16], C.plank); for (const s of [1, -1]) box(p, [x + s * (w), h + .1, z], [.05, .15, .18], C.iron);
}
function rails(p, x0, z0, x1, z1) {
  const L = Math.hypot(x1 - x0, z1 - z0), t = Math.atan2(x1 - x0, z1 - z0), turn = t * 180 / Math.PI, n = Math.round(L / .5);
  for (let i = 0; i < n; i++) { const k = (i + .5) / n; box(p, [lerp(x0, x1, k), .02, lerp(z0, z1, k)], [.42, .025, .09], C.darkWood, { turn: turn + (hash(i, z0) - .5) * 8 }); }
  for (const s of [.27, -.27]) box(p, [(x0 + x1) / 2 + Math.cos(t) * s, .07, (z0 + z1) / 2 - Math.sin(t) * s], [.03, .035, L / 2], C.iron, { turn });
}
function cart(p, x, z, turn, glow, seed, color) {
  const a = turn * Math.PI / 180, at = (u, y, v) => [x + u * Math.cos(a) + v * Math.sin(a), y, z - u * Math.sin(a) + v * Math.cos(a)];
  box(p, at(0, .28, 0), [.36, .05, .5], C.iron, { turn });
  for (const s of [1, -1]) { box(p, at(s * .38, .52, 0), [.05, .22, .54], C.wood, { turn }); box(p, at(0, .52, s * .5), [.36, .22, .05], C.wood, { turn }); for (const q of [1, -1]) box(p, at(s * .3, .12, q * .3), [.05, .1, .1], C.iron, { turn }); }
  for (let i = 0; i < 5; i++) crystal(glow, at((hash(seed, i) - .5) * .4, .4, (hash(seed, i + 7) - .5) * .7), .3 + .25 * hash(seed, i + 3), .1, .5 * hash(seed, i + 2), i * 1.7, color);
}

// ---- Mağaralar ----
// rooms: [x, z, yarı en, yarı boy]; halls: odaları bağlayan geçitler; gates: [x, z]; pillars: [x, z, yarıçap]
const caves = {
  QuarryCave: { floor: C.floorA, rock: C.rockA, dark: C.void, glow: [C.glowGold, C.glowGold, C.glowBlue], rail: true,
    rooms: [[0, 0, 3.4, 3], [0, 12, 6.8, 5.5], [3, 27, 7.8, 6.5], [3, 45, 9.2, 8.5]], halls: [[0, 4.8, 1.35, 3], [2, 19, 1.35, 3], [3, 35, 1.5, 3]], gates: [[0, 5], [2, 19], [3, 35]],
    pillars: [[-3.2, 12.6, .75], [3.4, 13.4, .85], [-1.6, 29, .9], [7.4, 25.6, .8], [-2.6, 41, .9], [8.6, 41, .9], [-2.6, 49, .9], [8.6, 49, .9]] },
  CrystalCave: { floor: C.floorB, rock: C.rockB, dark: C.voidB, glow: [C.glowPink, C.glowBlue, C.glowPink, C.glowGreen],
    rooms: [[0, 0, 3.4, 3], [-1, 12.5, 7.2, 6], [-4, 28, 7.6, 6], [1, 43, 8.2, 5.8], [1, 60.5, 9.4, 8.7]], halls: [[0, 4.8, 1.35, 3], [-3, 20.2, 1.35, 3], [-1, 35.6, 1.35, 3], [1, 50.3, 1.5, 3]], gates: [[0, 5], [-3, 20.2], [-1, 35.6], [1, 50.3]],
    pillars: [[-4.4, 13.6, .8], [2.6, 11.4, .8], [-7, 28.6, .8], [-.8, 29.6, .9], [-3.6, 43.4, .9], [5.2, 42.2, .8], [1, 45.4, .7], [-4.6, 57, .9], [6.6, 57, .9], [-4.6, 65, .9], [6.6, 65, .9]] },
};
const sdBox = (x, z, [cx, cz, hx, hz], r) => { const a = Math.abs(x - cx) - hx + r, b = Math.abs(z - cz) - hz + r; return Math.min(Math.max(a, b), 0) + Math.hypot(Math.max(a, 0), Math.max(b, 0)) - r; };
function field(v) {
  return (x, z) => {
    let d = 99;
    for (const r of v.rooms) d = Math.min(d, sdBox(x, z, r, 2.2) + (noise(x * .55 + 9, z * .55) - .35) * 1.1);
    for (const h of v.halls) d = Math.min(d, sdBox(x, z, h, .3));
    for (const [px, pz, pr] of v.pillars) d = Math.max(d, pr - Math.hypot(x - px, z - pz) + (noise(x * 2, z * 2) - .5) * .3);
    return d;
  };
}
function cave(name, v) {
  const G = .6, CH = 9, sd = field(v), parts = [], xs = v.rooms.flatMap(r => [r[0] - r[2], r[0] + r[2]]), zs = v.rooms.flatMap(r => [r[1] - r[3], r[1] + r[3]]), M = 6;
  const x0 = Math.min(...xs) - M, x1 = Math.max(...xs) + M, z0 = Math.min(...zs) - M, z1 = Math.max(...zs) + M, nx = Math.ceil((x1 - x0) / G), nz = Math.ceil((z1 - z0) / G);
  const inPillar = (x, z) => v.pillars.some(([px, pz, pr]) => Math.hypot(x - px, z - pz) < pr + .4);
  const P = [], D = [];
  for (let j = 0; j <= nz; j++) for (let i = 0; i <= nx; i++) {
    const edge = i === 0 || j === 0 || i === nx || j === nz, x = x0 + i * G + (edge ? 0 : (hash(i, j) - .5) * .24), z = z0 + j * G + (edge ? 0 : (hash(j, i + 50) - .5) * .24), d = sd(x, z);
    let h = 0;
    if (edge) h = 3.4;
    else if (d > .02) {
      const gz = (sd(x, z + .2) - sd(x, z - .2)) / .4, n = noise(x * .8, z * .8), n2 = hash(i * 3, j * 5);
      // Kamera güneyden 45° bakar: güney duvarı alçak başlar ki odanın önünü kapatmasın
      const north = step(-.5, .6, gz), low = Math.min(3.3, .75 + .62 * d + n * .5), high = 2.3 + n * 1.5 + Math.min(1, d * .35);
      h = inPillar(x, z) ? .95 + n * .55 + n2 * .25 : lerp(low, high, north) * step(-.25, .55, d) + (n2 - .5) * .3 * Math.min(1, d);
      // Güneyindeki her taş, arkasında yürüyen oyuncuyu gösterecek kadar alçak kalır
      if (!inPillar(x, z)) for (let k = .3; k < 5; k += .3) if (sd(x, z + k) < 0) { h = Math.min(h, .72 + .5 * Math.max(0, k - .4) + n2 * .25); break; }
      h = Math.max(h, .72);
    }
    P.push([x, h, z]); D.push(d);
  }
  const chunk = {}, at = (i, j) => j * (nx + 1) + i;
  for (let j = 0; j < nz; j++) for (let i = 0; i < nx; i++) {
    const key = Math.floor(i * G / CH) + '_' + Math.floor(j * G / CH), p = chunk[key] ||= part('Rock_' + key);
    const quad = (i + j) % 2 ? [[at(i, j), at(i, j + 1), at(i + 1, j + 1)], [at(i, j), at(i + 1, j + 1), at(i + 1, j)]] : [[at(i, j), at(i, j + 1), at(i + 1, j)], [at(i + 1, j), at(i, j + 1), at(i + 1, j + 1)]];
    for (const [k, t] of quad.entries()) {
      const q = t.map(e => P[e]), d = t.reduce((s, e) => s + D[e], 0) / 3, y = Math.max(...q.map(e => e[1])), mx = (q[0][0] + q[1][0] + q[2][0]) / 3, mz = (q[0][2] + q[1][2] + q[2][2]) / 3, r = hash(i * 2 + k, j);
      if (y < .05) { const worn = noise(mx * .45, mz * .45); face(p, ...q, v.rail && worn > .62 ? C.dirt : v.floor, .3 + r * .22 + (1 - worn) * .14 + step(-1.3, 0, d) * .38); }
      else if (d > 4.2) face(p, ...q, v.dark, .1 + r * .2);
      else face(p, ...q, v.rock, inPillar(mx, mz) ? .22 + r * .25 : .16 + r * .22 + Math.max(0, d - .3) * .24);
    }
  }
  const far = part('Rock_Far'), F = 46, H = 3.4, ring = [[x0 - F, z0 - F], [x1 + F, z0 - F], [x1 + F, z1 + F], [x0 - F, z1 + F]], hole = [[x0, z0], [x1, z0], [x1, z1], [x0, z1]].map((c, i) => [i === 0 || i === 3 ? x0 : x0 + nx * G, i < 2 ? z0 : z0 + nz * G]);
  for (let i = 0; i < 4; i++) { const a = ring[i], b = ring[(i + 1) % 4], c = hole[(i + 1) % 4], d = hole[i], y = ([x, z]) => [x, H, z]; face(far, y(a), y(c), y(b), v.dark, .4); face(far, y(a), y(d), y(c), v.dark, .4); }
  parts.push(...Object.values(chunk), far);

  const props = part('Props'), glow = part('Glow'), torches = [];
  for (const [x, z] of v.gates) { for (const s of [-1, 1]) frame(props, x, z + s * .75, 1.32, 2.15); torches.push([x - 1.05, z - 1.9], [x + 1.05, z - 1.9]); }
  if (v.rail) { let a = [0, -2.4]; for (const [x, z] of v.gates) { rails(props, a[0], a[1], x, z - 1.2); rails(props, x, z - 1.2, x, z + 1.4); a = [x, z + 1.4]; } rails(props, a[0], a[1], a[0], a[1] + 3.5); }
  // Duvar diplerine kristaller, odalara çakıl ve kemik
  const spots = [];
  for (const [ri, r] of v.rooms.entries()) {
    const n = ri === 0 ? 5 : 13;
    for (let k = 0; k < n; k++) {
      const a = (k + .5 * hash(ri, k)) / n * 2 * Math.PI, dir = [Math.cos(a), Math.sin(a)];
      let t = 0; while (sd(r[0] + dir[0] * t, r[1] + dir[1] * t) < -.62 && t < 14) t += .1;
      const x = r[0] + dir[0] * t, z = r[1] + dir[1] * t;
      if (t > 13 || v.gates.some(g => Math.hypot(g[0] - x, g[1] - z) < 2.6 || Math.abs(g[0] - x) < 1.7 && Math.abs(g[1] - z) < 5) || inPillar(x, z) || (ri === 0 && dir[1] < -.7)) continue;
      const size = (1.15 + .9 * hash(ri + 3, k)) * (dir[1] < -.4 ? .55 : 1);
      if (k % 2 === 0) { cluster(glow, [x, 0, z], size, v.glow[(k + ri) % v.glow.length], ri * 20 + k, 5); spots.push([x, .7, z, v.glow[(k + ri) % v.glow.length]]); }
      else rock(props, [x - dir[0] * .1, size * .15, z - dir[1] * .1], [size * .5, size * .45, size * .5], v.rock, ri * 30 + k, { base: .35, low: 0 });
    }
    for (let k = 0; k < (ri ? 16 : 5); k++) { const x = r[0] + (hash(ri, k + 40) - .5) * 1.8 * r[2], z = r[1] + (hash(ri + 7, k + 40) - .5) * 1.8 * r[3]; if (sd(x, z) > -.3) continue; if (k % 5 === 4) { box(props, [x, .035, z], [.17, .025, .025], C.bone, { turn: k * 50 }); box(props, [x + .1, .035, z + .12], [.13, .022, .022], C.bone, { turn: k * 50 + 70 }); } else rock(props, [x, .02, z], [.09 + .08 * hash(k, ri), .07, .1], v.rock, k + ri * 9, { rows: 3, seg: 5, base: .3, low: 0 }); }
    for (const [px, pz, pr] of v.pillars) if (sdBox(px, pz, r, 0) < 0) cluster(glow, [px + pr * .75, 0, pz - pr * .95], .8, v.glow[ri % v.glow.length], px * 3 + pz, 4);
  }
  if (v.rail) { cart(props, -1.9, 1.1, 75, glow, 3, C.glowGold); cart(props, 7.4, 38.2, 35, glow, 8, C.glowGold); }
  parts.push(props, glow);
  return { parts, info: { rooms: v.rooms, gates: v.gates, torches, lights: spots.map(([x, y, z, c]) => ({ x, y, z, color: Object.keys(colors)[c] })) } };
}

/** Girişler: +z içeri, kapı -z'ye (kameraya) bakar; merkez eşikte */
function entrance(name, o) {
  const p = part('Rock'), g = part('Glow'), R = (c, r, s, b) => rock(p, c, r, o.rock, s, { low: 0, base: b || .38, seg: 9, rows: 6 });
  R([-1.75, .7, .55], [.95, 1.35, 1.0], 1); R([1.8, .65, .6], [1.0, 1.25, 1.0], 2); R([0, 2.35, 1.0], [1.75, .85, 1.15], 3, .32); R([-1.1, 1.7, 1.3], [1.2, 1.3, 1.1], 4); R([1.2, 1.6, 1.4], [1.15, 1.25, 1.1], 5);
  R([0, 1.0, 2.0], [2.1, 1.7, .9], 6); R([-2.6, .2, .1], [.55, .5, .5], 7); R([2.65, .2, .2], [.6, .55, .5], 8); R([2.2, .1, -.45], [.3, .28, .3], 9); R([-2.05, .1, -.5], [.26, .24, .28], 10);
  if (o.moss) for (const [x, y, z, r] of [[-.5, 3.02, .8, .8], [.75, 2.95, 1.1, .7], [-1.75, 1.95, .5, .5], [1.8, 1.8, .6, .5]]) rock(p, [x, y, z], [r, .16, r * .8], C.moss, x * 5, { rows: 4, seg: 8, base: .3 });
  box(p, [0, .95, .62], [.88, .95, .04], C.void); // karanlık ağız
  for (const s of [1, -1]) box(p, [s * .9, .95, .35], [.04, .95, .3], C.void);
  frame(p, 0, .02, .98, 1.9);
  if (o.rail) { rails(p, 0, -1.25, 0, .6); cart(p, 1.75, -.95, 65, g, 5, C.glowGold); }
  else { cluster(g, [-1.75, .1, -.45], 1.05, C.glowPink, 3, 6); cluster(g, [1.8, .1, -.4], .85, C.glowBlue, 4, 5); cluster(g, [.9, 2.75, .55], .7, C.glowPink, 6, 5); cluster(g, [-1.0, 2.6, .5], .55, C.glowBlue, 7, 4); }
  for (const s of [1, -1]) { box(p, [s * .72, 1.72, -.16], [.012, .1, .012], C.iron); box(p, [s * .72, 1.5, -.16], [.075, .02, .075], C.iron); box(g, [s * .72, 1.575, -.16], [.05, .06, .05], C.glowGold); box(p, [s * .72, 1.65, -.16], [.08, .02, .08], C.iron); }
  // kurukafalı uyarı tahtası
  box(p, [0, 2.32, -.2], [.42, .2, .03], C.plank, { roll: -4 }); rock(p, [0, 2.34, -.25], [.13, .13, .06], C.bone, 11, { rows: 6, seg: 10, base: .2 }); box(p, [0, 2.24, -.27], [.06, .04, .03], C.bone); for (const s of [1, -1]) box(p, [s * .045, 2.35, -.31], [.026, .03, .012], C.void);
  return [p, g];
}
const models = {
  QuarryMineDoor: () => entrance('', { rock: C.rockA, moss: true, rail: true }), CrystalMineDoor: () => entrance('', { rock: C.rockB }),
  MineGate() { const p = part('Gate'); for (let i = -4; i <= 4; i++) { box(p, [i * .29, .95, 0], [.045, .95, .045], C.iron); crystal(p, [i * .29, 1.88, 0], .22, .06, 0, 0, C.iron); } for (const y of [.35, 1.0, 1.65]) box(p, [0, y, 0], [1.3, .06, .065], C.darkWood); return [p]; },
  FallingRock() { const p = part('Rock'); rock(p, [0, 0, 0], [.55, .55, .55], C.rockA, 21, { seg: 8, rows: 5 }); return [p]; },
  MagicBolt() { const g = part('Glow'); rock(g, [0, 0, 0], [.17, .17, .17], C.glowPink, 5, { seg: 8, rows: 6, base: .4 }); return [g]; },
};
function obj(file, parts) { // Unity x'i çevirir
  const o = ['# Cloud Harvest'], f = v => v.toFixed(3); let b = 1;
  for (const p of parts) { if (!p.tri.length) continue; o.push('o ' + p.name, 'g ' + p.name); p.v.forEach(v => o.push(`v ${f(-v[0])} ${f(v[1])} ${f(v[2])}`)); p.uv.forEach(v => o.push(`vt ${v[0].toFixed(4)} ${v[1].toFixed(4)}`)); p.n.forEach(v => o.push(`vn ${f(-v[0])} ${f(v[1])} ${f(v[2])}`)); p.tri.forEach(t => o.push('f ' + [t[0], t[2], t[1]].map(i => `${i + b}/${i + b}/${i + b}`).join(' '))); b += p.v.length; }
  fs.writeFileSync(file, o.join('\n') + '\n');
}
fs.mkdirSync(out, { recursive: true });
palette(path.join(out, 'mines_texture.png'), Object.values(colors), 512);
const info = {};
for (const [n, make] of Object.entries(models)) { const q = make(); obj(path.join(out, n + '.obj'), q); console.log(n, q.reduce((s, p) => s + p.tri.length, 0)); }
for (const [n, v] of Object.entries(caves)) { const c = cave(n, v); obj(path.join(out, n + '.obj'), c.parts); info[n] = c.info; console.log(n, c.parts.length, 'parça', c.parts.reduce((s, p) => s + p.tri.length, 0), 'üçgen'); }
fs.writeFileSync(path.join(out, 'mines.json'), JSON.stringify(info));
