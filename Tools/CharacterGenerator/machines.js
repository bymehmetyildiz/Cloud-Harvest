// Lokomotif, yük vagonu, ticaret gemileri ve mal kasaları (iskeletsiz, OBJ).
// Çalıştırma: node machines.js <çıktı klasörü>
const fs = require('fs'), path = require('path'), { Part, palette, lerp } = require('./shapes');
const outDir = process.argv[2], TEX = 'machines_texture.png';
const colors = {
  plank: ['#d9a066', '#b67a45', '#7d4c2d'], wood: ['#a86b42', '#824d30', '#50301f'], darkWood: ['#74503a', '#563628', '#33211b'], iron: ['#6b7480', '#474e59', '#292d36'],
  steel: ['#e6edf2', '#aebac6', '#6d7a8a'], brass: ['#ffe083', '#e2a83e', '#9c6424'], copper: ['#f0a070', '#c9693e', '#803a26'], verdigris: ['#93d6bd', '#4f9f8c', '#2b6460'],
  canvas: ['#fff4dc', '#ecd9b0', '#b99a6c'], red: ['#e8604c', '#bf3c38', '#7d2432'], teal: ['#5cb8a7', '#33867f', '#1d5460'], rope: ['#e8cf96', '#c4a062', '#8a693c'],
  glow: ['#fffbd0', '#ffdc6a', '#ffa63a'], glass: ['#d5f6ff', '#8fd0e8', '#4f93bd'], coal: ['#4a4650', '#2c2932', '#15131a'], wheat: ['#ffe58e', '#efbd4c', '#b97a2b'],
  leaf: ['#d4e86a', '#7fbf4d', '#3c8a4a'], bark: ['#8a5f45', '#664230', '#3f2920'], cut: ['#f6d6a0', '#e3b271', '#b57c44'], stone: ['#c9d0d6', '#98a2ac', '#626c78'],
  ore: ['#8d8a94', '#66636f', '#3f3d49'], gold: ['#fff08a', '#ffc83d', '#c9842a'], crystal: ['#d8fbff', '#74def2', '#3a92cc'], violet: ['#d9b8ff', '#a274dd', '#5f3f9e'],
  white: ['#ffffff', '#f3f3f0', '#c6ccd4'], navy: ['#5b77a8', '#38507e', '#202f52'],
};
const C = Object.fromEntries(Object.keys(colors).map((k, i) => [k, i])), PI2 = 2 * Math.PI;
const part = name => new Part(name, () => ({}));
/** Keskin köşeli kutu */
function box(p, c, h, color, o = {}) {
  const t = (o.turn || 0) * Math.PI / 180, tx = (o.tilt || 0) * Math.PI / 180, tz = (o.roll || 0) * Math.PI / 180;
  const at = ([x, y, z]) => { [x, y] = [x * Math.cos(tz) - y * Math.sin(tz), x * Math.sin(tz) + y * Math.cos(tz)]; [y, z] = [y * Math.cos(tx) - z * Math.sin(tx), y * Math.sin(tx) + z * Math.cos(tx)]; return [c[0] + x * Math.cos(t) + z * Math.sin(t), c[1] + y, c[2] - x * Math.sin(t) + z * Math.cos(t)]; };
  for (let a = 0; a < 3; a++) for (const s of [1, -1]) {
    const u = (a + 1) % 3, v = (a + 2) % 3, q = [[1, 1], [-1, 1], [-1, -1], [1, -1]].map(([i, j]) => { const e = []; e[a] = s * h[a]; e[u] = i * h[u]; e[v] = j * h[v]; return e; });
    const ring = q.map(at), top = o.top !== undefined ? o.top : .12;
    p.quad(s > 0 ? ring : ring.reverse(), color, y => a === 1 ? (s > 0 ? top : .95) : .78 - (y - c[1] + h[1]) / (2 * h[1]) * .5);
  }
}
Part.prototype.quad = function (q, color, shade) {
  const sub = (a, b) => a.map((v, i) => v - b[i]), [a, b] = [sub(q[1], q[0]), sub(q[2], q[0])], n = [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]], l = Math.hypot(...n), i = this.v.length;
  q.forEach(p => { this.v.push(p); this.n.push(n.map(x => x / l)); this.uv.push([(color % 8 + .5) / 8, 1 - (Math.floor(color / 8) + Math.min(1, Math.max(0, shade(p[1]))) * .88 + .06) / 4]); });
  this.tri.push([i, i + 1, i + 2], [i, i + 2, i + 3]);
};
/** Eksen boyunca yuvarlak gövde: axis 0 x, 2 z; list [konum, yarıçap] */
function drum(p, axis, c, list, color, o = {}) {
  const k = o.seg || 16, sh = o.shade || (q => .5 - (q[1] - c[1]) / Math.max(...list.map(l => l[1])) * .42);
  p.grid(list.map(([s, r]) => Array.from({ length: k }, (_, i) => { const a = i / k * PI2, u = Math.cos(a) * r, v = Math.sin(a) * r * (o.flat || 1); return axis === 0 ? [c[0] + s, c[1] + v, c[2] + u] : [c[0] + u, c[1] + v, c[2] + s]; })), color, sh, o);
}
/** Köşeli kaya: girintili çıkıntılı, düz yüzlü küre; plain ise bölünmemiş (topak) */
function crag(p, c, r, color, seed, plain) {
  const g = (1 + Math.sqrt(5)) / 2, nrm = a => { const l = Math.hypot(...a); return a.map(v => v / l); };
  const V = [[-1, g, 0], [1, g, 0], [-1, -g, 0], [1, -g, 0], [0, -1, g], [0, 1, g], [0, -1, -g], [0, 1, -g], [g, 0, -1], [g, 0, 1], [-g, 0, -1], [-g, 0, 1]].map(nrm);
  let F = [[0, 11, 5], [0, 5, 1], [0, 1, 7], [0, 7, 10], [0, 10, 11], [1, 5, 9], [5, 11, 4], [11, 10, 2], [10, 7, 6], [7, 1, 8], [3, 9, 4], [3, 4, 2], [3, 2, 6], [3, 6, 8], [3, 8, 9], [4, 9, 5], [2, 4, 11], [6, 2, 10], [8, 6, 7], [9, 8, 1]];
  if (!plain) { const mid = {}, m = (a, b) => mid[Math.min(a, b) + '_' + Math.max(a, b)] ??= V.push(nrm(V[a].map((v, i) => v + V[b][i]))) - 1; F = F.flatMap(([a, b, d]) => { const x = m(a, b), y = m(b, d), z = m(d, a); return [[a, x, z], [b, y, x], [d, z, y], [x, y, z]]; }); }
  const co = Math.cos(seed * 1.7), si = Math.sin(seed * 1.7), h = i => { const s = Math.sin(i * 127.1 + seed * 311.7) * 43758.5453; return s - Math.floor(s); };
  const P = V.map(([x, y, z], i) => { const k = 1 + (h(i) - .5) * (plain ? .35 : .42); return [c[0] + (x * co - z * si) * r[0] * k, Math.max(0, c[1] + y * r[1] * k), c[2] + (x * si + z * co) * r[2] * k]; });
  for (const t of F) {
    const [a, b, d] = t.map(i => P[i]), u = b.map((v, i) => v - a[i]), w = d.map((v, i) => v - a[i]), n = [u[1] * w[2] - u[2] * w[1], u[2] * w[0] - u[0] * w[2], u[0] * w[1] - u[1] * w[0]], l = Math.hypot(...n), i = p.v.length;
    if (l < 1e-6) continue;
    const sh = Math.min(1, Math.max(0, .5 - n[1] / l * .42 + (h(i + 7) - .5) * .12));
    for (const q of [a, b, d]) { p.v.push(q); p.n.push(n.map(x => x / l)); p.uv.push([(color % 8 + .5) / 8, 1 - (Math.floor(color / 8) + sh * .88 + .06) / 4]); }
    p.tri.push([i, i + 1, i + 2]);
  }
}
const pipe = (p, pts, r, color, o = {}) => p.tube(pts, () => r, color, { rows: o.rows || 10, seg: o.seg || 7, up: o.up || [1, 0, 0], ...o });
const line = (p, a, b, r, color) => p.tube([a, b], () => r, color, { rows: 1, seg: 5, up: Math.abs(a[1] - b[1]) > Math.abs(a[0] - b[0]) ? [1, 0, 0] : [0, 1, 0], shade: () => .4 });
function wheel(name, r, w, spokes) { // x ekseninde döner, merkezi orijinde
  const p = part(name), ring = R => Array.from({ length: 21 }, (_, i) => { const a = i / 20 * PI2; return [0, Math.sin(a) * R, Math.cos(a) * R]; });
  p.tube(ring(r - .025), () => [.03, w], C.iron, { rows: 20, seg: 6, up: [1, 0, 0], shade: () => .4 });
  drum(p, 0, [0, 0, 0], [[-w * 1.3, r * .16], [-w * 1.2, r * .24], [w * 1.2, r * .24], [w * 1.3, r * .16]], C.brass, { seg: 10 });
  for (let i = 0; i < spokes; i++) { const a = i / spokes * PI2; p.tube([[0, 0, 0], [0, Math.sin(a) * (r - .02), Math.cos(a) * (r - .02)]], () => [.022, .02], C.red, { rows: 1, seg: 6, up: [1, 0, 0], shade: () => .35 }); }
  return p;
}
function chassis(p, len, wid, floor) {
  box(p, [0, floor - .05, 0], [wid / 2, .05, len / 2], C.darkWood);
  for (const s of [1, -1]) { box(p, [s * .30, floor - .13, 0], [.035, .045, len / 2 - .03], C.iron); for (const z of [1, -1]) drum(p, 2, [s * .28, floor - .08, z * (len / 2)], [[z > 0 ? 0 : -.09, .045], [z > 0 ? .06 : -.03, .045], [z > 0 ? .065 : -.09 + .0, z > 0 ? .07 : .07], [z > 0 ? .09 : -.0, z > 0 ? .07 : .045]].sort((a, b) => a[0] - b[0]), C.brass, { seg: 10 }); }
  const n = Math.round(len / .19); for (let i = 0; i < n; i++) box(p, [0, floor + .012, (i + .5) / n * len - len / 2], [wid / 2 - .015, .016, len / n / 2 - .006], C.plank, { top: .3 + (i * 7 % 3) * .12 });
}

const models = {
  // Öne (+z) yük vagonunu iter; kazan arkada, yolcular önde ayakta durur
  Loco() {
    const p = part('Loco'), f = .30; chassis(p, 1.9, .92, f);
    drum(p, 2, [0, .66, -.52], [[-.40, .20], [-.38, .27], [-.30, .29], [.28, .29], [.34, .27], [.35, .20]], C.teal, { seg: 20 });
    for (const z of [-.27, .02, .25]) drum(p, 2, [0, .66, -.52 + z], [[-.025, .285], [-.02, .305], [.02, .305], [.025, .285]], C.brass, { seg: 20 });
    for (let i = 0; i < 8; i++) { const a = i / 8 * PI2; p.blob([Math.cos(a) * .235, .66 + Math.sin(a) * .235, -.905], [.016, .016, .012], C.brass, { seg: 6, rows: 4 }); }
    drum(p, 2, [0, .66, -.93], [[-.02, .10], [-.01, .13], [.03, .13]], C.brass, { seg: 12 }); drum(p, 2, [0, .66, -.955], [[-.01, .08], [.01, .09]], C.glow, { seg: 12, shade: () => .3 });
    p.tower([[.90, .075, .075, 0, -.68], [1.20, .07, .07, 0, -.68], [1.30, .085, .085, 0, -.68], [1.38, .14, .14, 0, -.68], [1.43, .145, .145, 0, -.68], [1.435, .09, .09, 0, -.68]], C.iron, { seg: 14, e: 2 });
    p.tower([[1.335, .10, .10, 0, -.68], [1.34, .132, .132, 0, -.68], [1.37, .145, .145, 0, -.68], [1.375, .11, .11, 0, -.68]], C.brass, { seg: 14, e: 2 });
    p.tower([[.92, .07, .07, 0, -.36], [.93, .09, .09, 0, -.36], [1.00, .09, .09, 0, -.36], [1.06, .05, .05, 0, -.36], [1.08, .015, .015, 0, -.36]], C.brass, { seg: 12, e: 2 });
    pipe(p, [[.27, .72, -.22], [.36, .80, -.25], [.37, .62, -.45], [.36, .42, -.60]], .028, C.copper, { up: [0, 0, 1] }); pipe(p, [[-.27, .72, -.22], [-.36, .80, -.25], [-.37, .62, -.45], [-.36, .42, -.60]], .028, C.copper, { up: [0, 0, 1] });
    // göstergeler ve vana
    for (const [x, y, r] of [[-.11, .74, .06], [.11, .74, .06], [0, .60, .05]]) { drum(p, 2, [x, y, -.17], [[-.02, r], [.02, r], [.03, r * .8]], C.brass, { seg: 12 }); drum(p, 2, [x, y, -.135], [[-.01, r * .8], [.0, r * .78]], C.white, { seg: 12, shade: () => .1 }); box(p, [x + .01, y + .012, -.132], [.005, .02, .004], C.red); }
    // korkuluk
    for (const s of [1, -1]) { for (const z of [-.08, .40, .88]) { pipe(p, [[s * .42, f, z], [s * .42, f + .42, z]], .018, C.brass, { rows: 1, seg: 6 }); p.blob([s * .42, f + .43, z], [.028, .028, .028], C.brass, { seg: 7, rows: 5 }); } pipe(p, [[s * .42, f + .40, -.08], [s * .42, f + .40, .88]], .02, C.wood, { rows: 1, seg: 6 }); box(p, [s * .425, f + .12, .40], [.012, .10, .47], C.red); }
    // fener
    box(p, [0, f + .06, .93], [.40, .03, .02], C.brass);
    return [p];
  },
  LocoWheel: () => [wheel('Wheel', .17, .04, 6)],
  // Trenden kopan hurda: eğri levha, dişli ve kırık boru
  Scrap() {
    const p = part('Scrap');
    box(p, [-.03, .05, .02], [.20, .022, .13], C.steel, { turn: 14, tilt: 9, top: .35 }); box(p, [.12, .095, -.03], [.10, .018, .11], C.red, { turn: -22, tilt: -16, top: .25 });
    for (const [x, z] of [[-.17, -.03], [-.13, .10], [.05, .11]]) p.blob([x, .085, z], [.018, .012, .018], C.brass, { seg: 6, rows: 4 });
    pipe(p, [[-.20, .13, -.10], [-.02, .17, -.06], [.10, .15, .03], [.14, .06, .15]], .032, C.copper, { rows: 8 });
    for (let i = 0; i < 8; i++) box(p, [.02 + Math.cos(i * Math.PI / 4) * .092, .16, -.02 + Math.sin(i * Math.PI / 4) * .092], [.022, .022, .022], C.iron, { turn: -i * 45, top: .15 });
    p.tower([[.135, .085, .085, .02, -.02], [.14, .092, .092, .02, -.02], [.18, .092, .092, .02, -.02], [.185, .085, .085, .02, -.02], [.186, .035, .035, .02, -.02]], C.iron, { seg: 16, e: 2 });
    p.blob([.02, .19, -.02], [.03, .02, .03], C.brass, { seg: 8, rows: 4 });
    return [p];
  },
  Wagon() {
    const p = part('Wagon'), f = .30; chassis(p, 1.7, .96, f);
    for (const s of [1, -1]) {
      for (const y of [.065, .155]) box(p, [s * .455, f + y, 0], [.018, .038, .83], C.wood, { top: .2 });
      for (const y of [.065, .155]) box(p, [0, f + y, s * .82], [.44, .038, .018], C.wood, { top: .2 });
      for (const z of [-.80, -.27, .27, .80]) box(p, [s * .475, f + .09, z], [.014, .13, .03], C.iron);
      for (const z of [-.83, .83]) p.blob([s * .455, f + .23, z], [.035, .03, .035], C.brass, { seg: 8, rows: 5 });
    }
    return [p];
  },
  ...Object.fromEntries(['Wheat', 'Wood', 'Stone', 'Ore', 'Crystal'].map(k => ['Crate' + k, () => [crate(k)]])),
  CrateVeg() { const p = crate('Veg'); for (const [x, z, r] of [[-.10, .08, .095], [.10, -.08, .09], [-.09, -.10, .075]]) p.blob([x, .235, z], [r, r * .85, r], C.leaf, { seg: 9, rows: 6, e: 3, shade: q => .6 - (q[1] - .235) * 4 });
    for (const [x, z, t] of [[.09, .10, .35], [.15, .06, .2], [.03, .13, .5], [.0, .0, -.4]]) { p.tower([[.20, .004, .004, x, z], [.27, .03, .03, x + t * .05, z], [.315, .036, .036, x + t * .08, z], [.33, .02, .02, x + t * .09, z]], C.copper, { seg: 7, shade: () => .25 }); p.tower([[.325, .012, .012, x + t * .09, z], [.37, .03, .03, x + t * .12, z], [.42, .003, .003, x + t * .16, z]], C.leaf, { seg: 5, e: 2, shade: () => .55 }); } return [p]; },
  // ---- İlan panosu: ön yüzü +z ----
  NoticeBoard() {
    const p = part('Board');
    for (const s of [1, -1]) {
      box(p, [s * .80, .80, 0], [.065, .80, .065], C.wood); box(p, [s * .80, .05, 0], [.11, .05, .11], C.stone);
      box(p, [s * .80, 1.62, 0], [.085, .03, .085], C.darkWood);
      pipe(p, [[s * .80, .42, 0], [s * .80, .10, .30]], .035, C.darkWood, { rows: 1, seg: 6, up: [1, 0, 0] }); pipe(p, [[s * .80, .42, 0], [s * .80, .10, -.30]], .035, C.darkWood, { rows: 1, seg: 6, up: [1, 0, 0] });
    }
    for (let i = 0; i < 4; i++) box(p, [0, .66 + i * .21, 0], [.74, .098, .03], C.plank, { top: .15 + (i % 2) * .15 });
    for (const y of [.53, 1.42]) box(p, [0, y, .012], [.76, .035, .05], C.darkWood);
    // kiremit çatı
    for (const s of [1, -1]) for (let r = 0; r < 3; r++) for (let i = 0; i < 9; i++) box(p, [-.88 + i * .22, 1.86 - r * .085, s * (.075 + r * .115)], [.104, .018, .085], C.red, { tilt: s * 36, top: .15 + ((i * 7 + r * 5) % 4) * .16 });
    box(p, [0, 1.905, 0], [1.0, .03, .045], C.darkWood); for (const s of [1, -1]) box(p, [s * .80, 1.72, 0], [.05, .13, .20], C.wood);
    // iğnelenmiş ilanlar
    const note = (x, y, w, h, tilt, paper, pin, lines) => { const a = tilt * Math.PI / 180, at = (u, v) => [x + u * Math.cos(a) - v * Math.sin(a), y + u * Math.sin(a) + v * Math.cos(a)];
      const q = (u0, u1, v0, v1, z, c, sh) => p.quad([[u0, v0], [u1, v0], [u1, v1], [u0, v1]].map(([u, v]) => [...at(u, v), z]), c, () => sh);
      q(-w, w, -h, h, .046, paper, .1); for (let i = 0; i < lines; i++) q(-w * .7, w * (i % 2 ? .35 : .7), h * .45 - i * .075, h * .45 - i * .075 + .022, .049, C.bark, .4); p.blob([...at(0, h * .82), .055], [.026, .026, .02], pin, { seg: 8, rows: 5 }); };
    note(-.50, 1.10, .17, .22, 5, C.canvas, C.red, 4); note(-.08, 1.02, .19, .25, -4, C.white, C.teal, 5); note(.36, 1.17, .15, .16, 7, C.canvas, C.brass, 3); note(.50, .78, .16, .15, -6, C.white, C.red, 3); note(-.46, .70, .13, .10, -8, C.canvas, C.teal, 1);
    // mühür ve fener
    p.blob([.03, .84, .055], [.042, .042, .016], C.red, { seg: 10, rows: 6 });
    pipe(p, [[.80, 1.50, .06], [.80, 1.52, .24]], .014, C.iron, { rows: 1, seg: 5, up: [1, 0, 0] }); p.tower([[1.27, .05, .05, .80, .24], [1.29, .065, .065, .80, .24], [1.42, .058, .058, .80, .24], [1.43, .05, .05, .80, .24]], C.glow, { seg: 8, shade: () => .3 }); for (const y of [1.265, 1.435]) p.tower([[y - .015, .06, .06, .80, .24], [y, .08, .08, .80, .24], [y + .02, .05, .05, .80, .24]], C.iron, { seg: 8 });
    return [p]; },
  // ---- Mobilyacının köye yaptıkları ----
  Stool() { const p = part('Stool'); stool(p, 0, 0, 0); return [p]; },
  Table() { const p = part('Table'); table(p); return [p]; },
  TableSet() { // fırının önünde ekmekli masa
    const p = part('TableSet'); table(p); stool(p, -.98, .06, 15); stool(p, .98, -.05, -10);
    p.tower([[.60, .20, .15, -.28, 0], [.615, .25, .18, -.28, 0], [.63, .25, .18, -.28, 0]], C.darkWood, { seg: 16, e: 3 });
    for (const [x, y, z, t] of [[-.36, .69, .02, 20], [-.20, .69, -.03, -35], [-.28, .79, 0, 80]]) { p.blob([x, y, z], [.13, .062, .07], C.copper, { seg: 12, rows: 7, turn: [0, t, 0], shade: q => .7 - (q[1] - y) * 5 }); p.blob([x, y + .045, z], [.075, .024, .02], C.wheat, { seg: 8, rows: 5, turn: [0, t, 0], shade: () => .15 }); }
    p.tower([[.60, .07, .07, .22, .10], [.70, .105, .105, .22, .10], [.80, .075, .075, .22, .10], [.84, .085, .085, .22, .10]], C.teal, { seg: 14 }); for (const [x, z] of [[.44, -.10], [.46, .16]]) p.tower([[.60, .045, .045, x, z], [.69, .055, .055, x, z]], C.brass, { seg: 10 });
    return [p]; },
  Bench() { const p = part('Bench'), w = .74; // sırtlıklı bahçe bankı
    for (const s of [1, -1]) { box(p, [s * (w - .10), .19, .20], [.045, .19, .045], C.wood); box(p, [s * (w - .10), .40, -.20], [.045, .40, .045], C.wood, { tilt: -6 }); box(p, [s * (w - .10), .33, 0], [.04, .035, .22], C.darkWood); box(p, [s * (w - .04), .55, .02], [.05, .028, .24], C.plank); box(p, [s * (w - .04), .46, .20], [.035, .08, .035], C.wood); }
    for (const [i, z] of [-.13, .02, .17].entries()) box(p, [0, .40, z], [w, .028, .066], C.plank, { top: .12 + i * .1 });
    for (const [i, y] of [.58, .73].entries()) box(p, [0, y, -.215 - i * .016], [w, .06, .024], C.plank, { tilt: -6, top: .1 });
    p.blob([0, .84, -.24], [.17, .09, .03], C.wood, { seg: 16, rows: 8, e: 2.4 }); p.blob([0, .84, -.212], [.05, .05, .016], C.leaf, { seg: 10, rows: 6 });
    p.blob([-.46, .50, -.02], [.17, .10, .15], C.red, { seg: 14, rows: 8, e: 3.4, turn: [-12, 8, 0] });
    return [p]; },
  ToolRack() { const p = part('ToolRack'), w = .62; // demircinin alet askısı
    for (const s of [1, -1]) { box(p, [s * w, .62, 0], [.05, .62, .05], C.wood); box(p, [s * w, .035, 0], [.07, .035, .24], C.darkWood); box(p, [s * w, 1.26, 0], [.065, .025, .065], C.darkWood); }
    box(p, [0, 1.08, 0], [w + .06, .055, .035], C.plank); box(p, [0, .74, 0], [w, .04, .03], C.plank); box(p, [0, .20, 0], [w, .025, .17], C.plank);
    // çekiç, maşa, testere, kürek ağzı
    const peg = x => box(p, [x, 1.09, .06], [.014, .014, .05], C.iron);
    peg(-.42); line(p, [-.42, .62, .085], [-.42, 1.10, .085], .02, C.darkWood); box(p, [-.42, 1.10, .085], [.11, .045, .045], C.iron);
    peg(-.12); for (const s of [1, -1]) p.tube([[-.12 + s * .05, .58, .08], [-.12 + s * .015, .82, .08], [-.12 - s * .055, .98, .08], [-.12 - s * .01, 1.10, .08]], () => .014, C.steel, { rows: 8, seg: 6, up: [0, 0, 1] });
    peg(.20); p.quad([[.10, .60, .075], [.28, .60, .075], [.28, 1.0, .075], [.16, 1.0, .075]], C.steel, () => .25); p.quad([[.16, 1.0, .07], [.28, 1.0, .07], [.28, .60, .07], [.10, .60, .07]], C.steel, () => .5); box(p, [.22, 1.05, .075], [.07, .06, .02], C.red);
    peg(.48); line(p, [.48, .70, .085], [.48, 1.10, .085], .02, C.wood); box(p, [.48, .66, .085], [.085, .10, .014], C.iron);
    for (const [x, c] of [[-.36, C.coal], [.05, C.copper], [.38, C.coal]]) p.blob([x, .29, 0], [.13, .07, .10], c, { seg: 7, rows: 5, e: 3 });
    return [p]; },
  FlowerBox() { const p = part('FlowerBox'), rnd = i => { const v = Math.sin(i * 73.1 + 4.2) * 43758.5; return v - Math.floor(v); }; // çiçek sandığı
    for (const z of [1, -1]) for (let i = 0; i < 2; i++) box(p, [0, .12 + i * .16, z * .23], [.68, .074, .025], C.plank, { top: .15 + i * .15 });
    for (const s of [1, -1]) { for (let i = 0; i < 2; i++) box(p, [s * .66, .12 + i * .16, 0], [.025, .074, .22], C.plank); for (const z of [1, -1]) box(p, [s * .66, .20, z * .23], [.045, .20, .045], C.wood); }
    box(p, [0, .30, 0], [.64, .02, .21], C.bark, { top: .6 });
    for (let i = 0; i < 11; i++) { const x = -.54 + i * .108, z = (i % 2 ? .09 : -.09) + (rnd(i) - .5) * .06, H = .50 + rnd(i + 30) * .16, a = (rnd(i + 60) - .5) * .12, c = [C.red, C.brass, C.violet, C.white][i % 4];
      p.tube([[x, .30, z], [x + a * .4, (H + .3) / 2, z], [x + a, H, z]], () => .013, C.leaf, { rows: 3, seg: 5, shade: () => .6 }); p.blob([x, .37, z + .02], [.085, .075, .07], C.leaf, { seg: 7, rows: 5, shade: q => .8 - (q[1] - .32) * 5 });
      for (let k = 0; k < 5; k++) { const q = k / 5 * PI2 + i; p.blob([x + a + Math.cos(q) * .048, H + .012, z + Math.sin(q) * .048], [.036, .02, .036], c, { seg: 7, rows: 4, shade: () => .15 }); } p.blob([x + a, H + .025, z], [.026, .022, .026], c === C.brass ? C.copper : C.glow, { seg: 7, rows: 5 }); }
    return [p]; },
  BirdHouse() { const p = part('BirdHouse'); // direkte kuş evi
    box(p, [0, .06, 0], [.13, .06, .13], C.stone); box(p, [0, .80, 0], [.05, .74, .05], C.wood); for (const s of [1, -1]) line(p, [s * .20, 1.50, 0], [0, 1.24, 0], .024, C.darkWood);
    box(p, [0, 1.53, 0], [.27, .025, .25], C.darkWood); box(p, [0, 1.74, 0], [.20, .19, .18], C.teal);
    for (const z of [.185, -.185]) p.quad(z > 0 ? [[-.20, 1.93, z * .98], [.20, 1.93, z * .98], [.0, 2.10, z * .98], [.0, 2.10, z * .98]] : [[.20, 1.93, z * .98], [-.20, 1.93, z * .98], [.0, 2.10, z * .98], [.0, 2.10, z * .98]], C.teal, () => .25);
    for (const s of [1, -1]) for (let r = 0; r < 2; r++) box(p, [s * (.08 + r * .13), 2.075 - r * .10, 0], [.085, .02, .26], C.red, { roll: s * -40, top: .2 + r * .25 });
    drum(p, 2, [0, 1.76, .18], [[0, .085], [.012, .085], [.02, .066]], C.plank, { seg: 14 }); drum(p, 2, [0, 1.76, .19], [[0, .06], [.014, .055]], C.coal, { seg: 12 }); line(p, [0, 1.63, .17], [0, 1.63, .30], .013, C.wood);
    // tünekteki mavi kuş
    p.blob([.15, 1.625, .21], [.05, .05, .065], C.navy, { seg: 10, rows: 7 }); p.blob([.15, 1.685, .245], [.042, .04, .042], C.navy, { seg: 10, rows: 7 }); p.blob([.15, 1.61, .245], [.035, .035, .04], C.copper, { seg: 8, rows: 5 }); p.blob([.15, 1.682, .29], [.012, .010, .022], C.brass, { seg: 6, rows: 4 }); p.blob([.15, 1.64, .14], [.022, .012, .06], C.navy, { seg: 7, rows: 4 });
    return [p]; },
  // ---- Pazarcı zinciri: tavuk, karga, kümes, korkuluk, sebze tohumu, kasa ve tezgâh (kuşlar +z'ye bakar) ----
  Hen() { const p = part('Hen'), S = q => .62 - (q[1] - .22) * 2.2;
    p.blob([0, .235, -.01], [.135, .125, .17], C.white, { seg: 16, rows: 10, e: 2.4, shade: S }); p.blob([0, .30, .10], [.085, .10, .085], C.white, { seg: 14, rows: 8, shade: S }); p.blob([0, .425, .125], [.078, .075, .076], C.white, { seg: 14, rows: 9, e: 2.3, shade: q => .5 - (q[1] - .42) * 3 });
    for (const [y, z, r] of [[.505, .165, .026], [.52, .128, .032], [.505, .09, .026]]) p.blob([0, y, z], [.014, r, r * .85], C.red, { seg: 8, rows: 6, shade: () => .25 }); p.blob([0, .372, .195], [.014, .032, .016], C.red, { seg: 7, rows: 5, shade: () => .3 });
    p.tube([[0, .420, .180], [0, .416, .215], [0, .405, .252]], t => [.028 * (1 - t) + .004, .022 * (1 - t) + .004], C.gold, { rows: 3, seg: 8, up: [1, 0, 0], shade: () => .45 });
    for (const s of [1, -1]) { p.blob([s * .069, .438, .150], [.010, .017, .015], C.coal, { seg: 8, rows: 6, shade: () => .5 }); p.blob([s * .078, .444, .156], [.004, .006, .005], C.white, { seg: 6, rows: 4, shade: () => 0 });
      p.blob([s * .128, .245, -.02], [.028, .075, .11], C.canvas, { seg: 12, rows: 7, shade: q => .75 - (q[1] - .17) * 3 }); for (const z of [-.10, -.055, -.01]) p.blob([s * .138, .205, z], [.016, .034, .034], C.canvas, { seg: 8, rows: 5, shade: () => .6 });
      line(p, [s * .055, .13, .0], [s * .055, .012, .012], .011, C.glow); for (const d of [-.035, 0, .035]) line(p, [s * .055, .012, .008], [s * .055 + d, .008, .06], .008, C.glow); line(p, [s * .055, .012, .01], [s * .055, .008, -.03], .008, C.glow); }
    for (const [x, y, t] of [[0, .40, 0], [.035, .375, 12], [-.035, .375, -12], [.02, .34, 6], [-.02, .34, -6]]) p.blob([x, y - .03, -.185], [.018, .085, .035], C.white, { seg: 8, rows: 6, turn: [-28, 0, t], shade: q => .75 - (q[1] - .28) * 3.2 });
    return [p]; },
  Crow() { const p = part('Crow'), S = q => .55 - (q[1] - .16) * 2.4, out = [p];
    p.blob([0, .165, -.01], [.085, .08, .14], C.coal, { seg: 14, rows: 9, turn: [-14, 0, 0], shade: S }); p.blob([0, .275, .115], [.062, .06, .066], C.coal, { seg: 12, rows: 8, shade: q => .45 - (q[1] - .27) * 4 });
    p.blob([0, .262, .205], [.018, .017, .055], C.iron, { seg: 8, rows: 6, shade: q => .4 }); for (const s of [1, -1]) { p.blob([s * .050, .292, .145], [.012, .017, .015], C.brass, { seg: 8, rows: 6, shade: () => 0 }); p.blob([s * .058, .292, .150], [.007, .009, .008], C.coal, { seg: 6, rows: 4, shade: () => .9 });
      line(p, [s * .035, .10, .01], [s * .035, .010, .02], .008, C.iron); for (const d of [-.022, 0, .022]) line(p, [s * .035, .010, .015], [s * .035 + d, .006, .055], .006, C.iron); }
    for (const x of [-.025, 0, .025]) p.blob([x, .135, -.185], [.020, .010, .085], C.coal, { seg: 8, rows: 5, shade: () => .35 + Math.abs(x) * 8 });
    return out; },
  CrowWing() { const w = part('CrowWing'); // omuz orijinde, +x'e uzanır
    for (let i = 0; i < 5; i++) w.blob([.02 + i * .052, 0, -.015 - i * .012], [.040, .010, .085 - i * .009], C.coal, { seg: 9, rows: 5, shade: () => .25 + i * .1 }); for (let i = 0; i < 4; i++) w.blob([.075 + i * .055, -.007, -.085 - i * .004], [.020, .007, .055], C.iron, { seg: 7, rows: 4, shade: () => .8 });
    return [w]; },
  Coop() { const p = part('Coop'); // ayaklı küçük kümes; kapısı +z'de, önünde rampa
    for (const x of [-.42, .42]) for (const z of [-.30, .30]) box(p, [x, .20, z], [.045, .20, .045], C.darkWood); box(p, [0, .40, 0], [.56, .035, .44], C.darkWood);
    for (let i = 0; i < 4; i++) for (const s of [1, -1]) { box(p, [s * .48, .50 + i * .125, 0], [.022, .058, .38], C.plank, { top: .1 + (i % 2) * .15 }); box(p, [0, .50 + i * .125, -.37], [.48, .058, .022], C.plank, { top: .1 + (i % 2) * .15 }); }
    for (const s of [1, -1]) for (let i = 0; i < 4; i++) box(p, [s * .335, .50 + i * .125, .37], [.145, .058, .022], C.plank, { top: .1 + (i % 2) * .15 }); box(p, [0, .915, .37], [.19, .035, .022], C.wood);
    for (const z of [.37, -.37]) { const a = [[-.50, .94, z], [.50, .94, z], [0, 1.27, z], [0, 1.27, z]]; p.quad(z > 0 ? a : [a[1], a[0], a[2], a[3]], C.plank, y => .6 - (y - .94)); }
    box(p, [0, .66, .30], [.185, .22, .004], C.coal); for (const s of [1, -1]) box(p, [s * .205, .665, .385], [.022, .235, .03], C.red);
    drum(p, 2, [0, 1.08, .37], [[0, .085], [.02, .085], [.028, .06]], C.canvas, { seg: 16 }); drum(p, 2, [0, 1.08, .375], [[0, .058], [.026, .05]], C.coal, { seg: 14 });
    for (const s of [1, -1]) for (let r = 0; r < 4; r++) box(p, [s * (.09 + r * .155), 1.265 - r * .100, 0], [.105, .024, .50], r % 2 ? C.teal : C.verdigris, { roll: s * -33, top: .15 + r * .12 }); drum(p, 2, [0, 1.335, 0], [[-.52, .034], [.52, .034]], C.darkWood, { seg: 8 });
    box(p, [0, .235, .66], [.16, .018, .33], C.wood, { tilt: 33, top: .2 }); for (let i = 0; i < 5; i++) box(p, [0, .405 - i * .083, .455 + i * .115], [.15, .014, .018], C.plank);
    for (const [x, z, t] of [[.20, .50, 20], [-.24, .56, -30], [.30, .62, 70], [-.12, .84, 10], [.10, .92, 50]]) p.tower([[0, .07, .05, x, z], [.02, .10, .07, x, z], [.045, .03, .02, x, z]], C.wheat, { seg: 7, shade: () => .3 });
    // yanında su kabı
    p.tower([[0, .11, .11, .70, .22], [.09, .13, .13, .70, .22], [.10, .115, .115, .70, .22], [.075, .11, .11, .70, .22]], C.steel, { seg: 16 }); p.tower([[.078, .11, .11, .70, .22], [.079, .001, .001, .70, .22]], C.glass, { seg: 14, shade: () => .3 });
    return [p]; },
  Scarecrow() { const p = part('Scarecrow');
    p.tower([[0, .16, .14, 0, 0], [.07, .11, .10, 0, 0], [.12, .04, .04, 0, 0]], C.wood, { seg: 9 }); box(p, [0, .62, 0], [.035, .62, .035], C.darkWood); box(p, [0, .93, 0], [.56, .03, .03], C.darkWood, { roll: 4 });
    p.tower([[.46, .20, .14], [.50, .22, .16], [.74, .18, .14], [.94, .20, .14], [1.0, .12, .10]], C.red, { seg: 16, e: 2.6, shade: q => .75 - (q[1] - .46) }); for (const [x, y, c] of [[.09, .62, C.navy], [-.08, .80, C.brass]]) box(p, [x, y, .150], [.045, .045, .012], c, { roll: 9 });
    for (const s of [1, -1]) { drum(p, 0, [s * .14, .925 + s * .005, 0], s > 0 ? [[0, .10], [.20, .082], [.30, .095]] : [[-.30, .095], [-.20, .082], [0, .10]], C.red, { seg: 12 }); for (let i = 0; i < 7; i++) { const a = i / 7 * PI2; line(p, [s * .42, .93 + Math.sin(a) * .04, Math.cos(a) * .04], [s * (.55 + (i % 3) * .02), .92 + Math.sin(a) * .085, Math.cos(a) * .085], .014, C.wheat); } }
    for (let i = 0; i < 12; i++) { const a = i / 12 * PI2; line(p, [Math.cos(a) * .15, .50, Math.sin(a) * .11], [Math.cos(a) * .20, .34 + (i % 3) * .03, Math.sin(a) * .16], .015, C.wheat); }
    p.blob([0, 1.19, 0], [.17, .18, .165], C.canvas, { seg: 16, rows: 11, e: 2.3, shade: q => .6 - (q[1] - 1.1) * 1.6 }); p.tower([[1.0, .13, .11], [1.02, .145, .125], [1.05, .12, .10]], C.rope, { seg: 14 });
    for (const s of [1, -1]) { drum(p, 2, [s * .062, 1.225, .150], [[0, .030], [.016, .028], [.022, .012]], C.coal, { seg: 12 }); } p.blob([0, 1.175, .175], [.018, .018, .055], C.copper, { seg: 8, rows: 6 }); pipe(p, [[-.075, 1.125, .148], [0, 1.098, .165], [.075, 1.125, .148]], .009, C.coal, { rows: 6, seg: 5, up: [0, 1, 0] }); for (const x of [-.045, 0, .045]) line(p, [x, 1.125 - (.05 - Math.abs(x)) * .3, .168], [x, 1.090 - (.05 - Math.abs(x)) * .3, .165], .006, C.coal);
    p.tower([[1.295, .30, .29], [1.31, .32, .31], [1.335, .20, .19], [1.44, .15, .145], [1.52, .07, .07, .02, 0], [1.54, .02, .02, .03, 0]], C.wheat, { seg: 18, e: 2, shade: q => .8 - (q[1] - 1.3) * 2 }); p.tower([[1.335, .205, .195], [1.375, .188, .18]], C.navy, { seg: 18 });
    return [p]; },
  SeedVeg() { const p = part('SeedVeg'); // havuç etiketli tohum torbası
    p.tower([[0, .13, .11], [.02, .165, .14], [.14, .175, .15], [.25, .13, .115], [.29, .065, .06], [.33, .10, .09], [.345, .07, .06]], C.canvas, { seg: 18, e: 2.4, shade: q => .75 - q[1] * 1.7 });
    p.tower([[.275, .075, .07], [.29, .082, .076], [.305, .075, .07]], C.red, { seg: 14 }); p.tower([[.075, .004, .010, 0, .152], [.135, .034, .016, 0, .150], [.185, .044, .016, 0, .140], [.20, .02, .012, 0, .135]], C.copper, { seg: 10, shade: () => .2 }); for (const d of [-.03, 0, .03]) line(p, [0, .195, .142], [d, .245, .128], .010, C.leaf);
    return [p]; },
  CrateBare() { const p = crate('Bare'); return [p]; },
  StallStand() { const p = part('StallStand'); // üç basamaklı sebze tezgâhı; +z'ye bakar
    for (let i = 0; i < 3; i++) { const y = .26 + i * .20, z = .34 - i * .32; box(p, [0, y, z], [.86, .02, .16], C.plank, { top: .1 + i * .12 }); box(p, [0, y + .035, z + .165], [.88, .055, .016], C.wood); for (const s of [1, -1]) { box(p, [s * .80, y / 2, z], [.03, y / 2, .13], C.darkWood); box(p, [s * .87, y + .035, z], [.016, .055, .17], C.wood); } }
    return [p]; },
  // ---- Tarla: bir karelik buğday demeti ve filizi ----
  Wheat() { const p = part('Wheat'), rnd = i => { const v = Math.sin(i * 91.7 + 2.3) * 43758.5; return v - Math.floor(v); };
    for (let i = 0; i < 9; i++) { const x = (i % 3 - 1) * .30 + (rnd(i) - .5) * .14, z = (Math.floor(i / 3) - 1) * .30 + (rnd(i + 20) - .5) * .14, a = (rnd(i + 40) - .5) * .22, b = (rnd(i + 60) - .5) * .22, h = .62 + rnd(i + 80) * .16, at = t => [x + a * t * t, h * t, z + b * t * t];
      p.tube([at(0), at(.4), at(.75)], () => .02, C.wheat, { rows: 2, seg: 4, shade: q => .95 - q[1] * .3 });
      p.tube([at(.68), at(.9), at(1.18)], t => .012 + .058 * Math.sin(Math.PI * Math.min(1, t * .9 + .08)), C.wheat, { rows: 5, seg: 6, shade: q => .85 - (q[1] - h * .68) / (h * .5) * .5 });
      const d = rnd(i + 100) * PI2, c = Math.cos(d), n = Math.sin(d); p.tube([at(.12), [x + c * .10, h * .42, z + n * .10], [x + c * .20, h * .36, z + n * .20]], t => [.03 * (1 - t) + .004, .008], C.leaf, { rows: 3, seg: 4, shade: () => .45 }); }
    return [p]; },
  Sprout() { const p = part('Sprout'), rnd = i => { const v = Math.sin(i * 57.3 + 1.1) * 43758.5; return v - Math.floor(v); };
    for (let i = 0; i < 9; i++) { const x = (i % 3 - 1) * .30 + (rnd(i) - .5) * .12, z = (Math.floor(i / 3) - 1) * .30 + (rnd(i + 20) - .5) * .12, h = .15 + rnd(i + 40) * .06; for (let k = 0; k < 3; k++) { const d = (k / 3 + rnd(i + 60)) * PI2, c = Math.cos(d), n = Math.sin(d); p.tube([[x, 0, z], [x + c * .03, h * .7, z + n * .03], [x + c * .10, h, z + n * .10]], t => [.034 * Math.sin(Math.PI * (.25 + t * .72)), .012], C.leaf, { rows: 3, seg: 4, shade: q => .7 - q[1] * 2.6 }); } }
    return [p]; },
  // ---- Demircinin silah işi ----
  SkyRock() { const p = part('SkyRock'); [[0, .17, 0, .36, .20, .33, 10], [.30, .10, .14, .20, .13, .19, 60], [-.28, .10, -.16, .19, .12, .17, 130], [-.10, .08, .32, .15, .10, .14, 200]].forEach(([x, y, z, a, b, c, t]) => p.blob([x, y, z], [a, b, c], C.coal, { seg: 7, rows: 5, e: 3, turn: [t * .3, t, 0], shade: q => .55 - q[1] }));
    [[.02, .05, .95, .13, .10, .04], [-.18, -.06, .68, .095, -.16, -.08], [.18, .12, .62, .09, .18, .12], [.10, -.20, .56, .08, .10, -.18], [-.10, .20, .52, .075, -.10, .16]].forEach(([x, z, H, r, dx, dz], i) => p.tower([[.12, r * .8, r * .8, x, z], [H - r * 1.5, r, r, x + dx * .8, z + dz * .8], [H, .004, .004, x + dx, z + dz]], i % 2 ? C.violet : C.crystal, { seg: 6, e: 2, shade: q => .8 - q[1] * .85 })); return [p]; },
  IronVein() { // demir madeni: köşeli koyu kaya, içinden çıkan parlak demir topakları ve pas
    const p = part('IronVein');
    for (const [x, y, z, a, b, c, s] of [[0, .32, 0, .54, .56, .46, 1], [.50, .16, .14, .34, .34, .31, 2], [-.46, .20, -.10, .34, .42, .33, 3], [-.16, .10, .44, .32, .27, .26, 4], [.22, .12, -.42, .30, .30, .27, 5]]) crag(p, [x, y, z], [a, b, c], C.ore, s);
    for (const [x, y, z, r, s] of [[.05, .72, .20, .19, 11], [-.24, .58, .28, .15, 12], [.33, .50, .30, .17, 13], [-.52, .52, .06, .15, 14], [.58, .40, .16, .14, 15], [-.10, .30, .62, .14, 16], [.10, .66, -.24, .16, 17], [.26, .36, -.56, .13, 18]]) crag(p, [x, y, z], [r, r * .85, r], C.steel, s, 1);
    for (const [x, y, z, r, s] of [[.24, .68, .06, .10, 21], [-.14, .76, .02, .10, 22], [.16, .40, .46, .11, 23], [-.40, .40, .22, .10, 24], [.46, .42, -.06, .09, 25]]) crag(p, [x, y, z], [r, r * .8, r], C.copper, s, 1);
    return [p];
  },
  // ---- Golemin közü: çatlak kaya kabuğun içinde yanan çekirdek ----
  GolemEmber() { const r = part('Rock');
    for (let i = 0; i < 14; i++) { const y = 1 - (i + .5) / 14 * 2, q = Math.sqrt(1 - y * y), d = i * 2.39996, s = .066 + (i * 7 % 5) * .006; crag(r, [Math.cos(d) * q * .13, .19 + y * .135, Math.sin(d) * q * .13], [s, s * .95, s], i % 3 ? C.coal : C.ore, 31 + i, 1); }
    return [r]; },
  GolemCore() { const g = part('Glow'); crag(g, [0, .19, 0], [.15, .155, .15], C.glow, 3); return [g]; },
  // ---- Korucunun nöbet noktası: eski direk, tabure ile fener, ok sepeti ----
  PostPole() { const p = part('PostPole');
    for (const [x, z, r, s] of [[.15, .10, .13, 41], [-.14, .09, .12, 42], [.02, -.16, .13, 43]]) crag(p, [x, .05, z], [r, r * .8, r], C.stone, s, 1);
    p.tube([[0, -.05, 0], [.02, .7, .01], [-.01, 1.75, 0]], t => .065 - t * .012, C.wood, { rows: 8, seg: 8, up: [1, 0, 0] });
    p.tube([[-.10, 1.52, 0], [.2, 1.56, 0], [.50, 1.60, 0]], () => .038, C.wood, { rows: 5, seg: 7, up: [0, 0, 1] });
    p.tube([[0, 1.22, 0], [.14, 1.40, 0], [.27, 1.555, 0]], () => .026, C.darkWood, { rows: 4, seg: 6, up: [0, 0, 1] });
    for (const y of [1.50, 1.56]) p.tower([[y - .025, .05, .05], [y - .02, .076, .076], [y + .02, .076, .076], [y + .025, .05, .05]], C.rope, { seg: 10 });
    return [p]; },
  PostKit() { const p = part('PostKit'); // fener ve tabure
    p.tube([[.45, 1.585, 0], [.45, 1.50, 0]], () => .012, C.iron, { rows: 2, seg: 5, up: [1, 0, 0] });
    p.tower([[1.40, .085, .085], [1.41, .10, .10], [1.46, .055, .055], [1.50, .02, .02]].map(r => [...r, .45, 0]), C.iron, { seg: 8, e: 2 }); p.tower([[1.17, .08, .08], [1.175, .10, .10], [1.205, .10, .10], [1.21, .08, .08]].map(r => [...r, .45, 0]), C.iron, { seg: 8, e: 2 });
    for (let i = 0; i < 4; i++) { const a = (i + .5) / 4 * PI2; line(p, [.45 + Math.cos(a) * .085, 1.20, Math.sin(a) * .085], [.45 + Math.cos(a) * .08, 1.41, Math.sin(a) * .08], .010, C.iron); }
    const sx = -.62, sz = .18; p.tower([[.21, .16, .16], [.215, .185, .185], [.26, .19, .19], [.27, .17, .17]].map(r => [...r, sx, sz]), C.plank, { seg: 14, e: 2.1 });
    for (let i = 0; i < 3; i++) { const a = (i + .2) / 3 * PI2; line(p, [sx + Math.cos(a) * .10, .22, sz + Math.sin(a) * .10], [sx + Math.cos(a) * .17, -.02, sz + Math.sin(a) * .17], .024, C.wood); }
    return [p]; },
  PostLamp() { const g = part('Lamp'); g.tower([[1.20, .055, .055], [1.23, .07, .07], [1.37, .07, .07], [1.40, .05, .05]].map(r => [...r, .45, 0]), C.glow, { seg: 8, e: 2, shade: () => .3 }); return [g]; },
  PostArrows() { const p = part('PostArrows'), x = .52, z = .34; // ok sepeti ve flama
    p.tower([[-.02, .11, .11], [0, .135, .135], [.18, .165, .165], [.34, .175, .175], [.35, .14, .14], [.20, .12, .12]].map(r => [...r, x, z]), C.rope, { seg: 20, e: 2, wave: a => 1 + .03 * Math.cos(a * 10), shade: q => .85 - q[1] * 1.7 });
    for (const y of [.06, .30]) p.tower([[y - .02, .14 + y * .1, .14 + y * .1], [y - .018, .162 + y * .1, .162 + y * .1], [y + .018, .162 + y * .1, .162 + y * .1], [y + .02, .14 + y * .1, .14 + y * .1]].map(r => [...r, x, z]), C.wood, { seg: 20, e: 2 });
    [[0, .05, .66], [1.3, .08, .58], [2.6, .07, .70], [3.9, .08, .61], [5.2, .07, .64], [.6, .0, .73]].forEach(([a, r, y], i) => { const at = k => [x + Math.cos(a) * r * k, 0, z + Math.sin(a) * r * k], A = at(1), B = at(1.7); line(p, [A[0], .1, A[2]], [B[0], y, B[2]], .011, C.plank); for (const t of [0, 1.05, 2.1]) box(p, [B[0], y - .06, B[2]], [.034, .055, .004], i % 2 ? C.red : C.canvas, { turn: t * 180 / Math.PI, top: .2 }); });
    const F = [[-.03, 1.50, .02], [-.03, 1.36, .05], [-.03, 1.16, .035], [-.03, 1.02, .06]];
    p.grid(F.map(([, y, q], i) => { const w = i === 3 ? .10 : .13; return [[-.02 - w * .5 - .10, y, q + .075], [.02 + w * .5 - .10, y, q + .085], [.02 + w * .5 - .10, y, q + .067], [-.02 - w * .5 - .10, y, q + .057]]; }), C.leaf, q => 1 - (q[1] - 1.0) * 1.1);
    return [p]; },
  WizardEye() { const p = part('Claw'); // taş tutamağın içinde donmuş göz
    for (let i = 0; i < 5; i++) { const a = (i / 5 + .25) * PI2, c = Math.cos(a), s = Math.sin(a); line(p, [c * .05, .02, s * .05], [c * .17, .09, s * .17], .03, C.ore); line(p, [c * .17, .09, s * .17], [c * .15, .24, s * .15], .022, C.ore); }
    crag(p, [0, .03, 0], [.11, .05, .11], C.ore, 4); p.blob([0, .215, -.098], [.088, .088, .06], C.glow, { seg: 14, rows: 8 }); p.blob([0, .215, -.135], [.03, .066, .035], C.coal, { seg: 10, rows: 8 }); return [p]; },
  WizardOrb() { const g = part('Orb'); g.blob([0, .2, 0], [.145, .145, .145], C.violet, { seg: 12, rows: 8 }); return [g]; },
  Pellet() { const p = part('Pellet'); crag(p, [0, .045, 0], [.04, .04, .17], C.glow, 0, 1); return [p]; },
  SkyIron() { const p = part('SkyIron'); [[0, .11, 0, .19, .14, .16, 20], [.12, .08, .08, .10, .08, .10, 80]].forEach(([x, y, z, a, b, c, t]) => p.blob([x, y, z], [a, b, c], C.coal, { seg: 7, rows: 5, e: 3, turn: [t, t * 2, 0] })); [[.0, .02, .34, .05, .05, .02], [-.09, -.03, .27, .04, -.07, -.03], [.08, -.06, .25, .035, .06, -.06]].forEach(([x, z, H, r, dx, dz]) => p.tower([[.1, r * .8, r * .8, x, z], [H - r * 1.4, r, r, x + dx * .8, z + dz * .8], [H, .003, .003, x + dx, z + dz]], C.crystal, { seg: 6, e: 2, shade: q => .8 - q[1] * 2.2 })); return [p]; },
  Bread() { const p = part('Bread'); p.blob([0, .10, 0], [.25, .10, .14], C.copper, { seg: 14, rows: 8, shade: q => .75 - q[1] * 3.2 }); for (const x of [-.13, -.045, .045, .13]) p.tube([[x - .03, .165 - Math.abs(x) * .22, -.075], [x, .205 - Math.abs(x) * .22, 0], [x + .03, .165 - Math.abs(x) * .22, .075]], t => .006 + .017 * Math.sin(Math.PI * t), C.wheat, { rows: 5, seg: 5, up: [0, 1, 0], shade: () => .15 }); return [p]; },
  RopeCoil() { const p = part('RopeCoil'); for (let k = 0; k < 4; k++) { const R = .19 - (k % 2) * .012, y = .035 + k * .058; p.tube(Array.from({ length: 21 }, (_, i) => [Math.cos(i / 20 * PI2) * R, y, Math.sin(i / 20 * PI2) * R]), () => .034, C.rope, { rows: 24, seg: 6, up: [0, 1, 0], shade: q => .75 - (q[1] - y) * 9 - k * .06 }); } p.tube([[.19, .20, 0], [.24, .27, .06], [.20, .24, .16]], () => .03, C.rope, { rows: 5, seg: 6, shade: () => .3 }); return [p]; },
  // ---- Eski marangozun terazisi: ayak, kol, yük kefesi, sandık askısı (batı -x uçurum, doğu +x kefe) ----
  ScaleStand() { const p = part('ScaleStand'), H = 3.4;
    for (const [x, z, r, s] of [[.28, .42, .24, 51], [-.26, .40, .22, 52], [.02, .56, .19, 53], [.26, -.42, .23, 54], [-.28, -.40, .24, 55], [-.02, -.58, .18, 56]]) crag(p, [x, .02, z], [r, r * .85, r], C.stone, s, 1);
    for (const s of [1, -1]) {
      p.tube([[.02, -.6, s * .44], [0, 1.4, s * .33], [0, H + .34, s * .21]], t => .115 - t * .02, C.wood, { rows: 8, seg: 9, up: [1, 0, 0] });
      for (const d of [1, -1]) p.tube([[d * .72, -.35, s * .46], [d * .34, .75, s * .39], [d * .03, 1.75, s * .31]], () => .06, C.darkWood, { rows: 5, seg: 7, up: [0, 0, 1] });
      for (const y of [1.68, 1.76, 1.84]) p.tower([[y - .035, .09, .09], [y - .03, .135, .135], [y + .03, .135, .135], [y + .035, .09, .09]].map(r => [...r, 0, s * .30]), C.rope, { seg: 12 });
    }
    drum(p, 2, [0, H, 0], [[-.42, .05], [-.41, .085], [-.36, .085], [-.35, .055], [.35, .055], [.36, .085], [.41, .085], [.42, .05]], C.iron, { seg: 12 });
    box(p, [0, 1.12, 0], [.05, .06, .36], C.darkWood);
    // gösterge: çentikli yay, ortası pirinç
    for (let i = -4; i <= 4; i++) { const a = i * 9 * Math.PI / 180, R = .98; box(p, [Math.sin(a) * R, H - Math.cos(a) * R, -.42], [.082, .07, .025], C.plank, { top: .2 }); if (i) box(p, [Math.sin(a) * R, H - Math.cos(a) * R - .03, -.45], [.011, .035, .01], C.coal); }
    box(p, [0, H - 1.0, -.455], [.028, .075, .014], C.brass); p.blob([0, H - 1.10, -.45], [.045, .045, .03], C.brass, { seg: 10, rows: 6 });
    // kefenin altındaki taş yatak
    for (const [x, z, r, s] of [[-.30, -.28, .27, 61], [.28, -.30, .28, 62], [.31, .27, .26, 63], [-.29, .30, .28, 64], [0, 0, .30, 65]]) crag(p, [1.35 + x, .0, z], [r, .075, r], C.stone, s, 1);
    // yosun
    for (const [x, y, z, r] of [[.24, .20, -.5, .10], [-.3, .19, -.34, .09], [.03, 1.95, -.39, .07]]) p.blob([x, y, z], [r * 1.5, r * .55, r], C.leaf, { seg: 9, rows: 5 });
    return [p]; },
  ScaleBeam() { const p = part('ScaleBeam'); // merkezi milde
    p.tube([[-2.62, 0, 0], [-1.2, .045, 0], [0, .06, 0], [.7, .045, 0], [1.48, 0, 0]], t => .085 + .05 * Math.sin(Math.PI * Math.min(1, t * 1.05)), C.wood, { rows: 16, seg: 10, up: [0, 0, 1] });
    for (const x of [-2.5, 1.35]) { for (const d of [-.05, 0, .05]) drum(p, 0, [x + d, .005, 0], [[-.03, .07], [-.025, .125], [.025, .125], [.03, .07]], C.rope, { seg: 12 }); }
    for (const x of [-.32, .32]) drum(p, 0, [x, .055, 0], [[-.05, .10], [-.045, .155], [.045, .155], [.05, .10]], C.iron, { seg: 14 });
    drum(p, 2, [0, .0, 0], [[-.19, .12], [-.17, .165], [.17, .165], [.19, .12]], C.iron, { seg: 14 });
    line(p, [0, 0, -.42], [0, -.80, -.48], .022, C.iron); p.blob([0, 0, -.44], [.06, .06, .035], C.brass, { seg: 10, rows: 6 });
    box(p, [0, -.86, -.49], [.03, .07, .014], C.red);
    return [p]; },
  ScaleTray() { const p = part('ScaleTray'), h = -2.82, w = .5; // asıldığı yer orijinde, tablası -2.82'de
    line(p, [0, 0, 0], [0, -1.15, 0], .03, C.rope); drum(p, 2, [0, -1.18, 0], [[-.02, .05], [-.018, .075], [.018, .075], [.02, .05]], C.iron, { seg: 12 });
    for (const x of [1, -1]) for (const z of [1, -1]) line(p, [0, -1.2, 0], [x * w, h + .05, z * w], .02, C.rope);
    for (let i = 0; i < 5; i++) box(p, [0, h - .035, (i - 2) * .205], [w + .04, .035, .097], i % 2 ? C.plank : C.wood, { top: .15 + (i % 3) * .1 });
    for (const s of [1, -1]) { box(p, [s * (w + .02), h + .03, 0], [.035, .07, w + .05], C.darkWood); box(p, [0, h + .03, s * (w + .02)], [w, .055, .03], C.darkWood); box(p, [s * .3, h - .1, 0], [.04, .035, w], C.darkWood); }
    return [p]; },
  ScaleDock() { const p = part('ScaleDock'); // sandığın dibine uzanan iskele: üstü y=0
    const x0 = -1.55, x1 = -.15, z0 = -.62, z1 = 1.3, n = 10;
    for (let i = 0; i < n; i++) { const w = (z1 - z0) / n, z = z0 + w * (i + .5), j = ((i * 7) % 5 - 2) * .012; box(p, [(x0 + x1) / 2 + j, -.035 - (i % 3) * .004, z], [(x1 - x0) / 2, .035, w / 2 - .012], i % 3 === 1 ? C.wood : C.plank, { top: .12 + (i * 3 % 4) * .08 }); }
    for (const x of [x0 + .14, x1 - .14]) box(p, [x, -.12, (z0 + z1) / 2], [.06, .055, (z1 - z0) / 2 - .03], C.darkWood);
    for (const z of [z0 + .12, .55]) p.tube([[x0 + .16, -.10, z], [x0 + .55, -.75, z], [x0 + 1.0, -1.35, z]], () => .055, C.darkWood, { rows: 4, seg: 7, up: [0, 0, 1] });
    // korkuluk: güney kenarı ve sandığın önü dışında batı kenarı; sandığın önü açık
    const post = (x, z) => { p.tube([[x, -.25, z], [x + .01, .35, z], [x, .66, z]], () => .048, C.wood, { rows: 4, seg: 8, up: [1, 0, 0] }); p.tower([[.50, .04, .04], [.505, .066, .066], [.58, .066, .066], [.585, .04, .04]].map(r => [...r, x, z]), C.rope, { seg: 10 }); };
    const rail = (a, b) => { for (const y of [.30, .54]) p.tube([[a[0], y, a[1]], [(a[0] + b[0]) / 2, y - .02, (a[1] + b[1]) / 2], [b[0], y, b[1]]], () => .032, C.plank, { rows: 4, seg: 7, up: [0, 1, 0] }); };
    post(x0 + .05, z0 + .05); post(x1 - .32, z0 + .05); rail([x0 + .05, z0 + .05], [x1 - .32, z0 + .05]);
    post(x0 + .05, .62); post(x0 + .05, z1 - .06); rail([x0 + .05, .62], [x0 + .05, z1 - .06]);
    return [p]; },
  ScaleSteps() { const p = part('ScaleSteps'); // kefenin önündeki yükleme platformu: üstü y=.4
    const x0 = 2.0, x1 = 3.05, z0 = -.72, z1 = .34;
    for (let i = 0; i < 5; i++) { const w = (x1 - x0) / 5; box(p, [x0 + w * (i + .5), .365 - (i % 2) * .004, (z0 + z1) / 2], [w / 2 - .01, .035, (z1 - z0) / 2 + (i % 2) * .015], i % 2 ? C.wood : C.plank, { top: .12 + (i % 3) * .1 }); }
    for (const x of [x0 + .08, x1 - .08]) for (const z of [z0 + .08, z1 - .08]) box(p, [x, .06, z], [.06, .28, .06], C.darkWood);
    for (const z of [z0 + .06, z1 - .06]) { box(p, [(x0 + x1) / 2, .27, z], [(x1 - x0) / 2 - .02, .05, .03], C.darkWood); line(p, [x0 + .1, .0, z], [x1 - .1, .25, z], .028, C.wood); }
    for (const s of [0, 1]) box(p, [x1 + .1 + s * .19, .125, (z0 + z1) / 2], [.09, .035, .46], s ? C.wood : C.plank, { top: .2 });
    for (const z of [z0 + .14, z1 - .14]) box(p, [x1 + .19, -.02, z], [.17, .115, .05], C.darkWood);
    return [p]; },
  ScaleCradle() { const p = part('ScaleCradle'), h = -3.4, w = .6, d = .42; // sandığın askısı, tablası -3.4'te
    line(p, [0, 0, 0], [0, -1.55, 0], .032, C.rope); drum(p, 2, [0, -1.58, 0], [[-.02, .055], [-.018, .085], [.018, .085], [.02, .055]], C.iron, { seg: 12 });
    for (const x of [1, -1]) for (const z of [1, -1]) line(p, [0, -1.6, 0], [x * w, h + .03, z * d], .02, C.rope);
    for (let i = 0; i < 6; i++) box(p, [(i - 2.5) * .205, h - .035, 0], [.097, .035, d + .05], i % 2 ? C.wood : C.plank, { top: .15 + (i % 3) * .1 });
    for (const s of [1, -1]) box(p, [0, h - .1, s * .27], [w + .03, .035, .05], C.darkWood);
    return [p]; },
  // ---- İlk ada: bulmacalar, merdiven, asansör ----
  LadderPiece() { const p = part('LadderPiece'), h = .87; for (const s of [1, -1]) box(p, [s * .3, h / 2, 0], [.05, h / 2, .05], C.wood); for (let i = 0; i < 3; i++) { const y = h * (i + .5) / 3; box(p, [0, y, 0], [.27, .035, .035], C.plank); for (const s of [1, -1]) box(p, [s * .3, y, 0], [.065, .03, .065], C.rope); } return [p]; },
  LeverBase() { const p = part('LeverBase'); box(p, [0, .03, 0], [.3, .03, .2], C.darkWood); box(p, [0, .24, 0], [.24, .19, .15], C.wood); box(p, [0, .45, 0], [.27, .025, .18], C.plank); for (const x of [1, -1]) box(p, [x * .2, .24, 0], [.025, .195, .158], C.iron); box(p, [0, .478, 0], [.13, .008, .05], C.coal);
    drum(p, 2, [0, .24, -.17], [[-.02, .11], [.02, .11]], C.brass, { seg: 14 }); for (let i = 0; i < 8; i++) { const a = i / 8 * PI2; box(p, [Math.cos(a) * .125, .24 + Math.sin(a) * .125, -.17], [.022, .022, .018], C.brass); } drum(p, 2, [0, .24, -.19], [[-.02, .035], [.02, .035]], C.iron, { seg: 10 }); return [p]; },
  LeverHandle() { const p = part('LeverHandle'); line(p, [0, 0, 0], [0, .5, 0], .028, C.iron); p.blob([0, .54, 0], [.075, .075, .075], C.red, { seg: 12, rows: 8 }); return [p]; },
  Rope() { const p = part('Rope'); line(p, [0, 0, 0], [0, 1, 0], .035, C.rope); return [p]; }, // boyu oyunda uzar
  Pulley() { const p = part('Pulley'); drum(p, 2, [0, 0, 0], [[-.09, .17], [-.06, .17], [-.05, .11], [.05, .11], [.06, .17], [.09, .17]], C.plank, { seg: 14 }); drum(p, 2, [0, 0, 0], [[-.13, .05], [.13, .05]], C.iron, { seg: 10 }); return [p]; },
  Puff: () => { const p = part('Puff'); p.blob([0, 0, 0], [.5, .5, .5], C.white, { seg: 8, rows: 6 }); return [p]; }, // buhar
  Ship: () => ship({ name: 'Ship', len: 8.4, wid: 1.35, hull: C.wood, stripe: C.red, cloth: C.canvas, band: C.red }),
  ShipPropeller: () => [propeller('Propeller', .72, 4)],
  ShipSmall: () => ship({ name: 'ShipSmall', small: true, len: 6.2, wid: 1.05, hull: C.navy, stripe: C.brass, cloth: C.teal, band: C.brass }),
  ShipPaddle: () => { const p = part('Paddle'), R = .8; for (const x of [-.16, .16]) p.tube(Array.from({ length: 21 }, (_, i) => [x, Math.sin(i / 20 * PI2) * (R - .08), Math.cos(i / 20 * PI2) * (R - .08)]), () => [.03, .022], C.brass, { rows: 20, seg: 6, up: [1, 0, 0] }); for (let i = 0; i < 10; i++) { const a = i / 10 * 360, r = a * Math.PI / 180; box(p, [0, Math.sin(r) * (R - .12), Math.cos(r) * (R - .12)], [.2, .02, .11], C.red, { tilt: -a }); line(p, [-.16, 0, 0], [-.16, Math.sin(r) * (R - .1), Math.cos(r) * (R - .1)], .018, C.iron); line(p, [.16, 0, 0], [.16, Math.sin(r) * (R - .1), Math.cos(r) * (R - .1)], .018, C.iron); } drum(p, 0, [0, 0, 0], [[-.24, .08], [-.22, .13], [.22, .13], [.24, .08]], C.brass, { seg: 12 }); return [p]; },
};
function propeller(name, R, n) { // z ekseninde döner
  const p = part(name); drum(p, 2, [0, 0, 0], [[-.14, .06], [-.10, .12], [.06, .13], [.16, .08], [.22, .02]], C.brass, { seg: 12 });
  for (let i = 0; i < n; i++) { const a = i / n * PI2, c = Math.cos(a), s = Math.sin(a), rot = (u, v, z) => [c * u - s * v, s * u + c * v, z]; p.grid([[.10, .06, .03], [.30, .11, .05], [R * .72, .15, .05], [R, .09, .03]].map(([u, w, t]) => [rot(u, -w, t + .012), rot(u, w, -t + .012), rot(u, w, -t - .012), rot(u, -w, t - .012)]), C.copper, q => .3); }
  return p;
}
function crate(kind) {
  const p = part('Crate'), h = .22, w = .21;
  box(p, [0, .02, 0], [w, .02, w], C.darkWood);
  for (const s of [1, -1]) for (const y of [.075, .165]) { box(p, [s * (w - .012), y, 0], [.012, .037, w - .02], C.plank, { top: .2 }); box(p, [0, y, s * (w - .012)], [w - .02, .037, .012], C.plank, { top: .2 }); }
  for (const x of [1, -1]) for (const z of [1, -1]) box(p, [x * (w - .015), h / 2 + .01, z * (w - .015)], [.024, h / 2 + .01, .024], C.wood);
  const rnd = i => { const v = Math.sin(i * 127.1 + 3.7) * 43758.5; return v - Math.floor(v); };
  if (kind === 'Wheat') { for (let i = 0; i < 9; i++) { const x = (i % 3 - 1) * .11, z = (Math.floor(i / 3) - 1) * .11, a = (rnd(i) - .5) * .12, b = (rnd(i + 9) - .5) * .12; p.tube([[x, .05, z], [x + a * .4, .22, z + b * .4], [x + a, .36, z + b]], t => t < .55 ? .022 : .044 * Math.sin((t - .5) * 5.6) + .012, C.wheat, { rows: 7, seg: 6, shade: q => .9 - q[1] * 2.2 }); } p.tower([[.20, .165, .165], [.205, .185, .185], [.225, .185, .185], [.23, .165, .165]], C.red, { seg: 16, e: 3 }); }
  if (kind === 'Wood') for (const [x, y, r] of [[-.10, .12, .078], [.08, .12, .08], [-.01, .245, .082]]) { drum(p, 2, [x, y, 0], [[-.25, r * .9], [-.24, r], [.24, r], [.25, r * .9]], C.bark, { seg: 10 }); for (const s of [1, -1]) { drum(p, 2, [x, y, s * .251], [[-.004, r * .85], [.004, r * .84]], C.cut, { seg: 10, shade: () => .1 }); drum(p, 2, [x, y, s * .254], [[-.004, r * .45], [.004, r * .43]], C.cut, { seg: 10, shade: () => .7 }); } }
  if (kind === 'Stone' || kind === 'Ore') [[-.09, .17, -.08], [.09, .16, -.07], [-.07, .16, .09], [.09, .18, .09], [0, .26, 0]].forEach(([x, y, z], i) => { p.blob([x, y, z], [.10, .085, .095], kind === 'Ore' ? C.ore : C.stone, { seg: 6, rows: 5, e: 3, turn: [rnd(i) * 40, rnd(i + 5) * 90, 0] }); if (kind === 'Ore') for (let k = 0; k < 3; k++) { const a = rnd(i * 3 + k) * 6.3; p.blob([x + Math.cos(a) * .07, y + .055, z + Math.sin(a) * .07], [.026, .024, .026], k ? C.gold : C.copper, { seg: 5, rows: 4, e: 3 }); } });
  if (kind === 'Crystal') [[0, 0, .36, .062, 0, 0], [-.10, -.06, .27, .045, -.05, -.02], [.10, -.05, .29, .048, .06, -.02], [-.05, .10, .25, .042, -.02, .06], [.08, .09, .23, .04, .05, .05]].forEach(([x, z, H, r, dx, dz], i) => p.tower([[.05, r * .8, r * .8, x, z], [H - r * 1.5, r, r, x + dx * .8, z + dz * .8], [H, .004, .004, x + dx, z + dz]], i % 2 ? C.violet : C.crystal, { seg: 6, e: 2, shade: q => .85 - q[1] * 2.4 }));
  return p;
}
function ship(o) { // burun +z, güverte y=0
  const p = part(o.name), L = o.len / 2, W = o.wid, wAt = t => W * (t < 0 ? 1 - .22 * (-t) ** 2.5 : Math.sqrt(Math.max(0, 1 - t ** 2.6)) * .97 + .03), sheer = t => .10 + .55 * Math.max(0, t) ** 2.4 + .38 * Math.max(0, -t) ** 2.2;
  const ts = Array.from({ length: 19 }, (_, i) => i / 9 - 1), sect = (t, k, y0, y1, n = 9) => Array.from({ length: n }, (_, i) => { const a = Math.PI * i / (n - 1), w = wAt(t) * k; return [Math.cos(a) * w, lerp(sheer(t) + y1, y0 + .35 * Math.max(0, t) ** 2, Math.sin(a) ** .75), t * L * k ** .3]; });
  const depth = o.small ? -1.05 : -1.45;
  p.grid(ts.map(t => sect(t, 1, depth, 0)), o.hull, q => .75 - (q[1] - depth) / 2 * .55);
  // güverte
  const deckY = -.12; for (let i = 0; i < 18; i++) { const a = ts[i], b = ts[i + 1], wa = wAt(a) * .97, wb = wAt(b) * .97, y = t => sheer(t) - .10 + deckY * .1 + .02; p.quad([[wa, y(a) + .02, a * L], [-wa, y(a) + .02, a * L], [-wb, y(b) + .02, b * L], [wb, y(b) + .02, b * L]], C.plank, () => .25 + (i % 3) * .1); }
  // küpeşte, şerit ve omurga
  const rail = (s, dy, k) => ts.map(t => [s * wAt(t) * k, sheer(t) + dy, t * L]);
  for (const s of [1, -1]) {
    p.tube(rail(s, .02, 1.01), () => [.05, .06], o.stripe, { rows: 26, seg: 6, up: [0, 1, 0], shade: () => .3 }); p.tube(rail(s, .30, 1), () => .035, C.brass, { rows: 26, seg: 6, up: [0, 1, 0], shade: () => .3 });
    p.tube(ts.map(t => { const q = sect(t, 1.012, depth, 0); return s > 0 ? q[2] : q[6]; }), () => [.03, .07], o.stripe, { rows: 26, seg: 6, up: [0, 1, 0], shade: () => .4 });
    for (let i = 1; i < 18; i++) { const t = ts[i]; line(p, [s * wAt(t), sheer(t), t * L], [s * wAt(t), sheer(t) + .30, t * L], .022, C.brass); }
    for (const t of [-.45, -.15, .15, .45]) { const q = sect(t, 1.0, depth, 0)[s > 0 ? 1 : 7]; drum(p, 0, [q[0], q[1] - .02, q[2]], [[-.03, .13], [.03, .13], [.04, .10]].map(([x, r]) => [s * x, r]), C.brass, { seg: 12 }); drum(p, 0, [q[0] + s * .035, q[1] - .02, q[2]], [[-.01, .095], [.012, .09]].map(([x, r]) => [s * x, r]), C.glow, { seg: 12, shade: () => .2 }); }
  }
  p.tube(ts.map(t => [0, sect(t, 1, depth, 0)[4][1] - .02, t * L]), () => [.05, .07], C.brass, { rows: 24, seg: 6, up: [1, 0, 0] });
  // burun mahmuzu ve fener
  pipe(p, [[0, sheer(1) - .1, L - .1], [0, sheer(1) + .12, L + .6], [0, sheer(1) + .45, L + 1.15]], .055, C.wood); p.blob([0, sheer(1) + .47, L + 1.18], [.09, .09, .09], C.brass, { seg: 10, rows: 6 });
  // kamara
  const cz = -L * .52, cw = W * .66, cl = L * .24, cy = sheer(-.5) - .05, ch = o.small ? .85 : 1.05;
  box(p, [0, cy + ch / 2, cz], [cw, ch / 2, cl], C.plank); for (const s of [1, -1]) for (const z of [1, -1]) box(p, [s * cw, cy + ch / 2, cz + z * cl], [.05, ch / 2 + .02, .05], C.darkWood);
  p.tower([[cy + ch - .02, cw + .12, cl + .14, 0, cz], [cy + ch + .05, cw + .14, cl + .16, 0, cz], [cy + ch + .16, cw * .8, cl * .82, 0, cz], [cy + ch + .20, cw * .5, cl * .5, 0, cz]], o.stripe, { e: 6, seg: 24 });
  for (const s of [1, -1]) for (const z of [-.45, .45]) { box(p, [s * (cw + .01), cy + ch * .6, cz + z * cl], [.02, .17, .17], C.brass); box(p, [s * (cw + .025), cy + ch * .6, cz + z * cl], [.012, .13, .13], C.glow, { top: .2 }); }
  box(p, [0, cy + .36, cz + cl + .01], [.2, .36, .02], C.darkWood); p.blob([.13, cy + .36, cz + cl + .04], [.025, .025, .02], C.brass, { seg: 6, rows: 4 });
  for (const s of [1, -1]) { box(p, [s * cw * .66, cy + ch * .62, cz + cl + .01], [.13, .15, .02], C.brass); box(p, [s * cw * .66, cy + ch * .62, cz + cl + .025], [.10, .12, .012], C.glow); }
  // buhar kazanı ve bacalar
  const bz = -L * .13, by = sheer(-.1) + .32, br = o.small ? .30 : .40, bw = W * .55;
  drum(p, 0, [0, by, bz], [[-bw, br * .6], [-bw + .04, br * .93], [-bw + .12, br], [bw - .12, br], [bw - .04, br * .93], [bw, br * .6]], C.copper, { seg: 20 });
  for (const x of [-.6, 0, .6]) drum(p, 0, [x * bw, by, bz], [[-.04, br * .98], [-.035, br * 1.06], [.035, br * 1.06], [.04, br * .98]], C.brass, { seg: 20 });
  for (const s of [1, -1]) { box(p, [s * bw * .6, by - br - .02, bz], [.08, .12, br * .9], C.iron); const x = s * bw * .55, top = o.small ? 1.35 : 1.25, out = s * (W + .22); pipe(p, [[x, by + br * .8, bz], [x, by + br + .35, bz], [lerp(x, out, .6), by + br + .62, bz], [out, by + br + .72, bz - .1], [out, by + br + top, bz - .15]], .095, C.iron, { rows: 16, seg: 10, up: [0, 0, 1] }); p.tower([[by + br + top - .05, .09, .09, out, bz - .15], [by + br + top + .02, .15, .15, out, bz - .15], [by + br + top + .10, .16, .16, out, bz - .15], [by + br + top + .105, .10, .10, out, bz - .15]], C.brass, { seg: 12, e: 2 }); }
  drum(p, 2, [0, by, bz + br * .9], [[0, .16], [.09, .16], [.10, .12]], C.brass, { seg: 14 }); drum(p, 2, [0, by, bz + br * .9 + .095], [[0, .11], [.012, .10]], C.glow, { seg: 14, shade: () => .4 });
  // güvertedeki yük
  const loads = o.small ? [[-.3, .30], [.28, .36], [0, .52]] : [[-.45, .22], [.10, .20], [.55, .26], [-.2, .42], [.35, .44]];
  for (const [i, [x, t]] of loads.entries()) { const y = sheer(t) - .08, s = .20 + (i % 3) * .035; if (i % 3 === 1) { p.tower([[y, s * .8, s * .8, x, t * L], [y + s, s, s, x, t * L], [y + s * 2, s * .8, s * .8, x, t * L]], C.wood, { seg: 12, e: 2 }); for (const q of [.5, 1.5]) p.tower([[y + s * q - .03, s * .8, s * .8, x, t * L], [y + s * q - .025, s * .98, s * .98, x, t * L], [y + s * q + .025, s * .98, s * .98, x, t * L], [y + s * q + .03, s * .8, s * .8, x, t * L]], C.iron, { seg: 12, e: 2 }); } else { box(p, [x, y + s, t * L], [s, s, s], C.plank, { turn: i * 17 }); for (const q of [.12, 1.88]) box(p, [x, y + s * q, t * L], [s + .012, .035, s + .012], C.wood, { turn: i * 17 }); } }
  // balon(lar)
  const envs = o.small ? [[-.92, 3.1, .92, L * 1.0], [.92, 3.1, .92, L * 1.0]] : [[0, 4.05, 1.75, L * 1.12]];
  for (const [ex, ey, er, el] of envs) {
    const R = t => er * Math.max(0, 1 - Math.abs(t) ** 2.4) ** .62, st = Array.from({ length: 15 }, (_, i) => Math.sin((i / 14 - .5) * Math.PI) * .995);
    p.grid(st.map(t => Array.from({ length: 24 }, (_, i) => { const a = i / 24 * PI2, r = R(t) * (1 + .012 * Math.cos(a * 12)); return [ex + Math.cos(a) * r, ey + Math.sin(a) * r * .94, t * el]; })), o.cloth, q => .5 - (q[1] - ey) / er * .45);
    for (const t of [-.72, -.38, 0, .38, .72]) p.grid([-.05, -.045, .045, .05].map((d, i) => Array.from({ length: 24 }, (_, k) => { const a = k / 24 * PI2, r = R(t + d / el * 1.2) * (i % 3 ? 1.022 : .97); return [ex + Math.cos(a) * r, ey + Math.sin(a) * r * .94, t * el + d * 1.5]; })), o.band, q => .5 - (q[1] - ey) / er * .4);
    for (const s of [1, -1]) { p.blob([ex, ey, s * el], [.16, .16, .22], C.brass, { seg: 10, rows: 6 }); }
    for (const [a, k] of [[90, 1], [210, 1], [330, 1]]) { const r = a * Math.PI / 180, z0 = -el * .62, z1 = -el * .98, q = (R0, z) => [ex + Math.cos(r) * R0, ey + Math.sin(r) * R0 * .94, z], n = [-Math.sin(r) * .03, Math.cos(r) * .03, 0], sh = (v, d) => v.map((x, i) => x + n[i] * d); const f = [q(er * .62, z0), q(er * 1.05, z1 + .1), q(er * 1.12, z1 - .35), q(er * .15, z1)]; p.grid([f.map(v => sh(v, 1)), f.map(v => sh(v, -1))], o.band, () => .35); }
    for (const t of [-.62, -.3, .02, .34, .64]) for (const s of [1, -1]) { const zt = t * el * .92, inner = o.small && s * ex < 0; if (inner) continue; const a = -.62; line(p, [s * wAt(t * .95) * .99, sheer(t * .95) + .3, t * .95 * L], [ex + s * Math.cos(a) * R(t) * .98, ey + Math.sin(a) * R(t) * .93, zt], .022, C.rope); }
  }
  // yan pervane kolları (büyük) ya da çark yatakları (küçük)
  for (const s of [1, -1]) if (!o.small) { const z = -L * .60, y = -.35; pipe(p, [[s * W * .8, y, z], [s * (W + .75), y + .1, z]], .09, C.iron, { rows: 2, up: [0, 0, 1] }); drum(p, 2, [s * (W + .85), y + .1, z], [[-.55, .10], [-.48, .22], [-.1, .27], [.30, .24], [.42, .10]], C.brass, { seg: 14 }); } else { drum(p, 0, [s * (W + .02), -.25, -.1], [[-.12, .16], [.12, .16]], C.iron, { seg: 10 }); p.tube(Array.from({ length: 13 }, (_, i) => { const a = i / 12 * Math.PI; return [s * (W + .34), -.25 + Math.sin(a) * .93, -.1 + Math.cos(a) * .93]; }), () => [.05, .24], o.stripe, { rows: 16, seg: 8, e: 4, up: [1, 0, 0] === 0 ? 0 : [1, 0, 0], shade: q => .5 - q[1] * .3 }); }
  // dümen
  p.grid([.035, -.035].map(d => [[d, .05, -L + .15], [d, .25, -L - .75], [d, -1.0, -L - .55], [d, -1.0, -L * .82]]), o.stripe, () => .4);
  // yan vinç (büyük)
  if (!o.small) { pipe(p, [[W * .7, sheer(.1), L * .08], [W * .7, 1.35, L * .08], [W + .55, 1.75, L * .08]], .06, C.iron, { rows: 12, up: [0, 0, 1] }); line(p, [W + .5, 1.72, L * .08], [W + .5, .75, L * .08], .014, C.rope); pipe(p, [[W + .5, .76, L * .08], [W + .58, .66, L * .08], [W + .5, .58, L * .08], [W + .43, .64, L * .08]], .022, C.brass, { rows: 8, seg: 6, up: [0, 0, 1] }); }
  return [p];
}

/** Kalın tablalı köy masası; üstü y=.60 */
function table(p) {
  for (const [i, z] of [-.27, 0, .27].entries()) box(p, [0, .57, z], [.72, .03, .131], C.plank, { top: .1 + i * .12 });
  for (const s of [1, -1]) { box(p, [s * .52, .52, 0], [.05, .025, .36], C.darkWood); for (const z of [1, -1]) box(p, [s * .52, .26, z * .24], [.05, .26, .05], C.wood, { tilt: z * -7 }); box(p, [s * .52, .20, 0], [.03, .03, .24], C.darkWood); }
  box(p, [0, .20, 0], [.52, .028, .035], C.darkWood);
}
function stool(p, x, z, turn) {
  const t = turn * Math.PI / 180, at = (u, v) => [x + u * Math.cos(t) + v * Math.sin(t), z - u * Math.sin(t) + v * Math.cos(t)];
  p.tower([[.33, .17, .17, x, z], [.34, .195, .195, x, z], [.385, .195, .195, x, z], [.395, .175, .175, x, z]], C.plank, { seg: 16, e: 2, shade: q => .7 - (q[1] - .33) * 9 });
  for (const [u, v] of [[.12, .12], [-.12, .12], [.12, -.12], [-.12, -.12]]) { const [a, b] = at(u, v), [c, d] = at(u * 1.3, v * 1.3); line(p, [c, 0, d], [a, .34, b], .028, C.wood); }
}

/** Unity OBJ içe alırken x'i çevirir; burada da çevrilip yüz yönü korunur */
function obj(file, parts) {
  const out = ['# Cloud Harvest'], f = v => v.toFixed(4); let b = 1;
  for (const p of parts) { out.push('o ' + p.name); p.v.forEach(v => out.push(`v ${f(-v[0])} ${f(v[1])} ${f(v[2])}`)); p.uv.forEach(v => out.push(`vt ${f(v[0])} ${f(v[1])}`)); p.n.forEach(v => out.push(`vn ${f(-v[0])} ${f(v[1])} ${f(v[2])}`)); p.tri.forEach(t => out.push('f ' + [t[0], t[2], t[1]].map(i => `${i + b}/${i + b}/${i + b}`).join(' '))); b += p.v.length; }
  fs.writeFileSync(file, out.join('\n') + '\n');
}
fs.mkdirSync(outDir, { recursive: true });
palette(path.join(outDir, TEX), Object.values(colors), 512);
for (const [name, make] of Object.entries(models)) { const parts = make(); obj(path.join(outDir, name + '.obj'), parts); console.log(name, parts.reduce((s, p) => s + p.tri.length, 0), 'üçgen'); }
