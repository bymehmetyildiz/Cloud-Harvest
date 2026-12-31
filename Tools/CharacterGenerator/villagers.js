// Köylüler: fırıncı, çiftçi, madenci, oduncu, demirci, pazarcı, tüccar, taşıyıcı ve panodan tutulan işçiler.
// Çalıştırma: node villagers.js <KayKit Mage.fbx> <çıktı klasörü> [isim]
const path = require('path'), { rig } = require('./fbx'), { Part, palette, lerp } = require('./shapes');
const { bone, HEAD, surface, panel, band, head, hairCap, lock, beard, moustache, torso, arm, leg, held, normalize } = require('./person');
const [, , template, outDir, only] = process.argv, TEX = 'villagers_texture.png';

// Bütün köylüler tek dokuyu paylaşır (8x4 renk)
const colors = {
  skin: ['#f9cfae', '#f3bb95', '#e59a74'], tan: ['#eab488', '#dc9d6e', '#bd7a50'], dark: ['#a8714c', '#8f5a3b', '#6b3f2b'], blush: ['#f6b79a', '#ee9c84', '#dd7a68'],
  blushTan: ['#e5a07c', '#d6845f', '#b8634a'], blushDark: ['#9c5f43', '#84492f', '#653423'], eye: ['#2c2a33', '#17151c', '#060508'], white: ['#ffffff', '#f3f3f0', '#c6ccd4'],
  cream: ['#f7ecd4', '#e6d2ac', '#bd9c70'], wood: ['#c79461', '#9c6a42', '#5f3926'], leather: ['#9a6644', '#704831', '#402a21'], darkLeather: ['#5d4338', '#412e29', '#241a1a'],
  iron: ['#6b7480', '#474e59', '#292d36'], steel: ['#e6edf2', '#aebac6', '#6d7a8a'], glow: ['#fff6b8', '#ffd45e', '#ff9d2e'], leaf: ['#d4e86a', '#7fbf4d', '#3c8a4a'],
  straw: ['#ffe79a', '#efc35d', '#c08a36'], red: ['#ee6b55', '#cc4238', '#8c2733'], darkRed: ['#8f2f36', '#6e2230', '#451723'], denim: ['#6f9bc9', '#44709f', '#2a4871'],
  sky: ['#bfe0ee', '#8dbfd8', '#5a8fb3'], ginger: ['#f29a4e', '#d4712f', '#94431f'], brown: ['#8d5f42', '#67412e', '#3d261f'], black: ['#4a4048', '#2f282f', '#17131a'],
  purple: ['#a97bc4', '#7d5199', '#4e3168'], teal: ['#5cb8a7', '#33867f', '#1d5460'], gold: ['#ffe07a', '#f0b03c', '#b36f22'], crust: ['#f0b868', '#d08a3c', '#925023'],
  crystal: ['#c9fbff', '#6fdcf0', '#3796c8'], grey: ['#a9aeb0', '#7f868c', '#50565f'], pants: ['#7a6a58', '#5a4c42', '#372e2c'], mustard: ['#f3c65a', '#d79a34', '#9a6424'],
};
const C = Object.fromEntries(Object.keys(colors).map((k, i) => [k, i])), rad = d => d * Math.PI / 180;
const face = (tone, hair) => ({ skin: C[tone], blush: C[{ skin: 'blush', tan: 'blushTan', dark: 'blushDark' }[tone]], eye: C.eye, white: C.white, mouth: C.darkRed, hair: C[hair] });
const limbs = (n, a, ao, l, lo) => [arm(n, 1, a, ao), arm(n, -1, a, ao), leg(n, 1, l, lo), leg(n, -1, l, lo)];
/** Pantolon kalçası + gömlek */
function trunk(n, rows, shirt, pants) {
  const b = new Part(n + '_Body', torso);
  b.tower([[.37, rows[0][1] * .55, rows[0][2] * .7], [.40, rows[0][1] * .86, rows[0][2] * .92], [.46, rows[0][1] * .98, rows[0][2]], [.62, rows[0][1] * .99, rows[0][2] * .99], [.68, rows[0][1] * .9, rows[0][2] * .9]], pants, { seg: 26 });
  b.tower(rows, shirt, { seg: 28 });
  return b;
}
const collar = (b, color, k = 1) => b.tower([[1.13, .22 * k, .19 * k], [1.15, .275 * k, .24 * k], [1.21, .27 * k, .235 * k], [1.235, .21 * k, .18 * k]], color, { seg: 22, shade: () => .3 });
const strap = (b, rows, s, x0, x1, y0, y1, color, o = {}) => { // önden omuzun üstünden arkaya askı
  const pts = [...[0, .33, .66, 1].map(t => surface(rows, s * lerp(x0, x1, t), lerp(y0, y1, t), .012)), [s * x1, 1.215, 0], ...[1, .66, .33, 0].map(t => surface(rows, s * lerp(x0, x1, t), lerp(o.back || y0, y1, t), .012, -1))];
  // genişlik hep yana baksın
  b.tube(pts, () => [.018, o.w || .042], color, { rows: 26, seg: 8, e: 3.5, up: [1, 0, 0], shade: p => .7 - (p[1] - y0) * .8 });
};

const pickaxe = n => held(n + '_Pickaxe', -1, p => {
  p.tube([[0, -.36, 0], [.006, 0, .004], [-.004, .4, 0], [0, .80, 0]], t => .032 + (t < .06 ? .008 : 0), C.wood, { rows: 12, seg: 8, up: [1, 0, 0] });
  p.tube([[-.40, .575, 0], [-.22, .70, 0], [0, .745, 0], [.22, .70, 0], [.40, .575, 0]], t => { const k = Math.sin(t * Math.PI); return [.012 + .048 * k ** .7, .014 + .034 * k ** .7]; }, C.steel, { rows: 16, seg: 8, e: 3, shade: q => .15 + (.78 - q[1]) * 2 });
  p.tower([[.655, .05, .055], [.665, .066, .066], [.82, .066, .066], [.83, .05, .05]], C.iron, { seg: 12, e: 3.2 });
});
const wrench = n => held(n + '_Wrench', -1, p => {
  p.tube([[0, -.20, 0], [0, 0, 0], [0, .20, 0], [0, .44, 0]], t => [.044 - .008 * Math.sin(t * Math.PI), .030], C.steel, { rows: 12, seg: 10, e: 3.2, up: [1, 0, 0] });
  p.tube([[0, -.15, 0], [0, .10, 0]], () => [.052, .040], C.red, { rows: 6, seg: 10, e: 3, up: [1, 0, 0] });
  p.blob([0, -.22, 0], [.062, .058, .034], C.steel, { e: 3, seg: 12, rows: 6 });
  p.blob([0, .47, 0], [.105, .085, .044], C.steel, { e: 3, seg: 14, rows: 8 });
  for (const s of [1, -1]) p.tube([[s * .070, .47, 0], [s * .108, .55, 0], [s * .098, .635, 0], [s * .078, .68, 0]], t => [.044 - .014 * t, .040], C.steel, { rows: 8, seg: 8, e: 3, up: [0, 0, 1] });
});
const woodAxe = n => held(n + '_Axe', -1, p => {
  p.tube([[.02, -.38, 0], [0, -.2, 0], [.008, .15, 0], [-.006, .5, 0], [0, .82, 0]], t => t < .07 ? .042 : .031, C.wood, { rows: 14, seg: 8, up: [1, 0, 0] });
  const sect = (x, y0, y1, w) => [[x, y0, w], [x, y0, -w], [x, y1, -w], [x, y1, w]];
  p.grid([sect(-.10, .635, .765, .042), sect(.03, .63, .77, .046), sect(.12, .60, .80, .032), sect(.22, .52, .86, .016)], C.red, q => .35);
  p.grid([sect(.215, .52, .862, .018), sect(.25, .495, .875, .012), sect(.285, .515, .855, .002)], C.steel, q => .1);
});

/** Önlük: etekten göğse tek parça, askılı ve kuşaklı */
function apron(b, rows, color, belt) {
  panel(b, [[.24, rows[0][1], rows[0][2] + .01], ...rows.slice(1)], [[.25, .22, .05], [.265, .25, .062], [.45, .27, .045], [.68, .27, .035], [.74, .21, .032], [.98, .17, .032], [1.0, .155, .02]], color, { n: 10 });
  band(b, rows, .655, .705, .044, belt);
  for (const s of [1, -1]) strap(b, rows, s, .14, .18, .96, 1.10, color, { w: .03, back: .70 });
  panel(b, rows, [[.77, .085, .044], [.78, .095, .054], [.89, .10, .054], [.90, .09, .044]], color, { n: 5, shade: () => .75 });
}
const scarf = (b, color) => {
  b.tower([[1.12, .235, .205], [1.14, .30, .262], [1.19, .305, .265], [1.235, .235, .20]], color, { seg: 22, wave: a => 1 + .025 * Math.sin(a * 7), shade: p => .8 - (p[1] - 1.12) * 5 });
  b.blob([0, 1.13, .29], [.045, .04, .04], color, { seg: 10, rows: 6 });
  for (const s of [1, -1]) lock(b, [[s * .01, 1.13, .30], [s * .05, 1.06, .325], [s * .08, .99, .345]], .045, .02, color);
};
const slim = [[.60, .365, .32], [.72, .36, .31], [.84, .365, .305], [.96, .37, .30], [1.08, .34, .27], [1.18, .26, .218], [1.24, .185, .165]];

const people = {
  // ---------------- FIRINCI ----------------
  Baker() {
    const n = 'Baker', rows = [[.60, .415, .375], [.70, .43, .40], [.82, .425, .39], [.95, .40, .345], [1.08, .355, .285], [1.18, .27, .22], [1.24, .19, .17]];
    const h = head(n, face('skin', 'brown'), { nose: .085, smile: false });
    hairCap(h, C.brown, { cut: 1.85 });
    for (const s of [1, -1]) { moustache(h, s, C.brown, 1.1, .03); h.blob([s * .46, 1.66, .10], [.05, .10, .09], C.brown, { seg: 10, rows: 6 }); }
    h.blob([0, 1.375, .435], [.06, .028, .02], C.darkRed, { seg: 10, rows: 6 });
    // kabarık aşçı şapkası, hafif yana yatık
    const hat = new Part(n + '_Hat', bone('head'));
    hat.tower([[1.845, .42, .39], [1.85, .468, .442], [2.05, .452, .428], [2.07, .40, .38]], C.white, { seg: 28, e: 2.4, shade: p => .75 - (p[1] - 1.85) * 2 });
    hat.tower([[2.03, .40, .38], [2.10, .47, .45, .01], [2.22, .575, .54, .02], [2.36, .60, .565, .035], [2.48, .53, .50, .05], [2.56, .36, .34, .06], [2.585, .14, .14, .06]], C.white, { seg: 36, e: 2.1, wave: (a, y) => 1 + .045 * Math.cos(a * 9) * Math.min(1, (2.62 - y) * 2.4), shade: p => .85 - (p[1] - 2.03) * 1.5 });
    const b = trunk(n, rows, C.white, C.pants);
    // önlük
    panel(b, rows.concat([]).map((r, i) => i ? r : [.20, .415, .385]), [[.21, .25, .05], [.225, .285, .065], [.45, .30, .045], [.68, .30, .035], [.72, .24, .032], [.98, .19, .032], [1.0, .175, .02]], C.cream, { n: 10 });
    band(b, rows, .67, .72, .046, C.red);
    b.tube([surface(rows, -.12, .97, .02), surface(rows, -.17, 1.08, .02), [-.17, 1.215, .02], surface(rows, -.10, 1.14, .02, -1)], () => [.014, .028], C.cream, { rows: 12, seg: 6, up: [1, 0, 0] });
    b.tube([surface(rows, .12, .97, .02), surface(rows, .17, 1.08, .02), [.17, 1.215, .02], surface(rows, .10, 1.14, .02, -1)], () => [.014, .028], C.cream, { rows: 12, seg: 6, up: [1, 0, 0] });
    // arkadaki fiyonk
    for (const s of [1, -1]) { b.blob([s * .085, .70, -.45], [.085, .05, .035], C.red, { turn: [0, 0, s * 18], seg: 10, rows: 6 }); b.tube([[s * .02, .69, -.45], [s * .06, .58, -.455], [s * .085, .47, -.44]], () => [.03, .014], C.red, { rows: 5, seg: 6 }); }
    b.blob([0, .695, -.46], [.035, .035, .03], C.red, { seg: 8, rows: 6 });
    // cepten çıkan ekmekler
    for (const [x, t, y] of [[-.07, 14, .60], [.055, -10, .62]]) { b.blob([x, y, .475], [.058, .17, .05], C.crust, { turn: [0, 0, t], seg: 12, rows: 8, e: 2.3, shade: p => .5 - (p[1] - y) * 1.6 }); for (const d of [.03, .085, .135]) { const q = rad(t); b.blob([x - Math.sin(q) * d, y + Math.cos(q) * d, .521 - d * .06], [.034, .010, .010], C.cream, { turn: [0, 0, t + 25], seg: 8, rows: 5, shade: () => .3 }); } }
    panel(b, [[.20, .415, .385], ...rows.slice(1)], [[.36, .15, .085], [.37, .17, .105], [.52, .18, .125], [.545, .18, .125], [.55, .16, .10]], C.cream, { n: 6, thick: .05, shade: p => .85 - (p[1] - .36) * 2.6 });
    // kırmızı fular
    b.tower([[1.12, .25, .22], [1.14, .32, .28], [1.19, .325, .285], [1.235, .25, .215]], C.red, { seg: 24, wave: a => 1 + .025 * Math.sin(a * 7), shade: p => .8 - (p[1] - 1.12) * 5 });
    b.blob([0, 1.13, .305], [.05, .042, .04], C.red, { seg: 10, rows: 6 });
    for (const s of [1, -1]) lock(b, [[s * .01, 1.13, .315], [s * .05, 1.06, .335], [s * .08, .985, .365]], .05, .02, C.red);
    for (const y of [1.06, .90, .78]) for (const s of [1]) b.blob(surface(rows, s * .245, y, .012), [.022, .022, .014], C.gold, { seg: 8, rows: 5 });
    const pin = held(n + '_RollingPin', -1, p => {
      p.tower([[-.10, .026, .026], [-.09, .034, .034], [.07, .034, .034], [.10, .028, .028]], C.wood, { seg: 10 });
      p.tower([[.09, .06, .06], [.10, .078, .078], [.52, .078, .078], [.53, .06, .06]], C.crust, { seg: 14, shade: q => .35 });
      p.tower([[.53, .026, .026], [.54, .032, .032], [.64, .036, .036], [.67, .02, .02]], C.wood, { seg: 10 });
    });
    return [h, hat, b, pin, ...limbs(n, { sleeve: C.white, cuff: C.white, skin: C.skin }, { roll: .50, r: .138 }, { pants: C.pants, boot: C.darkLeather, bootTrim: C.leather, sole: C.wood }, { boot: .17 })];
  },

  // ---------------- ÇİFTÇİ ----------------
  Farmer() {
    const n = 'Farmer', rows = [[.60, .365, .325], [.72, .355, .305], [.84, .355, .30], [.96, .355, .29], [1.08, .33, .265], [1.18, .255, .215], [1.24, .18, .165]];
    const h = head(n, face('tan', 'ginger'), { lashes: true, nose: .06, brow: .026 });
    hairCap(h, C.ginger, { cut: 1.89, low: 1.32 });
    // ayrık kâkül
    for (const [a, b2, c] of [[.05, -.24, -.38], [.0, .20, .36], [.12, .33, .45]]) lock(h, [[a, 1.91, .35], [lerp(a, b2, .5), 1.865, .445], [b2, 1.80, .445], [c, 1.62, .33]], .085, .04, C.ginger);
    // burun çilleri
    for (const s of [1, -1]) for (const [x, y] of [[.22, 1.525], [.27, 1.545], [.255, 1.50]]) h.blob([s * x, y, .428 - (x - .2) * .3], [.011, .011, .008], C.blushDark, { seg: 6, rows: 4 });
    // iki örgü omuzdan öne iner
    const braid = new Part(n + '_Braids', q => { const c = Math.min(1, Math.max(0, (1.32 - q[1]) / .3)) * .8; return { head: 1 - c, chest: c }; });
    for (const s of [1, -1]) {
      const at = t => [s * lerp(.44, .285, Math.min(1, t * 1.25)), lerp(1.44, .84, t), lerp(.02, .345, Math.min(1, t * 1.7) ** .8)];
      for (let i = 0; i < 6; i++) { const [x, y, z] = at(i / 6); braid.blob([x, y, z], [.092 - i * .006, .075, .078 - i * .004], C.ginger, { turn: [0, 0, s * (i % 2 ? 24 : -24)], seg: 10, rows: 6 }); }
      const [x, y, z] = at(.98); braid.blob([x, y + .02, z], [.052, .028, .05], C.red, { seg: 10, rows: 5 }); lock(braid, [[x, y, z], [x, y - .06, z + .01], [x, y - .14, z]], .06, .05, C.ginger);
    }
    // hasır şapka
    const hat = new Part(n + '_Hat', bone('head')), brim = (a, y) => .05 * Math.cos(a * 2) - .02 * Math.sin(a * 3), lift = (a, y) => y < 1.97 ? brim(a) : 0;
    hat.tower([[1.925, .42, .40], [1.875, .78, .74], [1.885, .83, .79], [1.905, .83, .79], [1.925, .78, .74], [1.968, .47, .45]], C.straw, { seg: 36, e: 2, lift, shade: p => .7 - (Math.hypot(p[0], p[2]) < .6 ? .1 : .45) + (p[1] < 1.9 ? .25 : 0) });
    hat.tower([[1.86, .74, .70], [1.90, .80, .76], [1.915, .80, .76], [1.90, .72, .68]], C.crust, { seg: 36, e: 2, lift, shade: () => .3 });
    hat.tower([[1.93, .45, .43], [1.97, .462, .442], [2.10, .43, .41], [2.21, .36, .34], [2.27, .22, .21], [2.285, .08, .08]], C.straw, { seg: 28, e: 2.3, shade: p => .65 - (p[1] - 1.93) * 1.6 });
    hat.tower([[1.955, .45, .43], [1.96, .482, .462], [2.045, .468, .448], [2.05, .42, .40]], C.red, { seg: 28, e: 2.3, shade: () => .35 });
    for (let i = 0; i < 6; i++) { const a = i / 6 * 2 * Math.PI; hat.blob([-.33 + Math.cos(a) * .058, 2.03 + Math.sin(a) * .058, .375], [.034, .034, .02], C.white, { turn: [0, -38, 0], seg: 8, rows: 5, shade: () => .15 }); }
    hat.blob([-.335, 2.03, .39], [.034, .034, .024], C.gold, { seg: 8, rows: 6 });
    for (const t of [30, -30]) hat.blob([-.40 - t * .001, 1.985, .335], [.06, .014, .03], C.leaf, { turn: [0, -40, t], seg: 8, rows: 5 });
    const b = trunk(n, rows, C.cream, C.denim); collar(b, C.cream);
    // kareli gömlek çizgileri
    for (const y of [.80, .90, 1.0, 1.09]) band(b, rows, y - .012, y + .012, .006, C.red);
    // bahçıvan tulumu
    const ov = [[.42, .372, .335], ...rows.slice(1)];
    band(b, ov, .58, .74, .02, C.denim, { shade: p => .5 });
    panel(b, rows, [[.70, .25, .026], [.72, .25, .032], [.98, .20, .032], [1.0, .19, .022]], C.denim, { shade: p => .75 - (p[1] - .7) * 2 });
    panel(b, rows, [[.80, .095, .045], [.81, .105, .056], [.93, .11, .056], [.94, .10, .045]], C.denim, { n: 5, shade: () => .75 });
    panel(b, rows, [[.70, .22, .026], [.90, .16, .028], [.92, .14, .02]], C.denim, { side: -1 });
    for (const s of [1, -1]) { strap(b, rows, s, .155, .19, .95, 1.10, C.denim, { w: .038, back: .88 }); b.blob(surface(rows, s * .158, .955, .05), [.03, .03, .016], C.gold, { seg: 10, rows: 5 }); }
    // cepteki havuç
    const cz = surface(rows, 0, .95, .05)[2]; b.blob([.01, .955, cz], [.036, .055, .032], C.ginger, { seg: 10, rows: 6, turn: [0, 0, -12] });
    for (const t of [-28, 0, 26]) b.blob([.02 + Math.sin(rad(t)) * .05, 1.035, cz + .005], [.014, .05, .012], C.leaf, { seg: 7, rows: 5, turn: [0, 0, -t] });
    const hoe = held(n + '_Hoe', -1, p => {
      p.tube([[0, -.36, 0], [.008, 0, .004], [-.006, .4, 0], [0, .80, 0]], () => .032, C.wood, { rows: 10, seg: 8, up: [1, 0, 0] });
      p.tower([[.70, .038, .038], [.71, .05, .05], [.80, .05, .05], [.81, .038, .038]], C.iron, { seg: 10 });
      p.tube([[.02, .765, 0], [.12, .775, 0], [.21, .72, 0]], () => .022, C.iron, { rows: 6, seg: 8 });
      p.grid([[.18, .74, .07], [.235, .65, .13], [.275, .52, .16], [.28, .50, .155]].map(([x, y, w]) => [[x + .014, y + .006, w], [x + .014, y + .006, -w], [x - .014, y - .006, -w], [x - .014, y - .006, w]]), C.steel, q => .2 + (.75 - q[1]) * 1.4);
    });
    return [h, braid, hat, b, hoe, ...limbs(n, { sleeve: C.cream, cuff: C.cream, skin: C.tan, stripe: C.red }, { roll: .47, r: .122, stripes: [.19, .28, .37] }, { pants: C.denim, boot: C.leaf, bootTrim: C.leaf, sole: C.darkLeather }, { boot: .27, r: .142 })];
  },

  // ---------------- MADENCİ ----------------
  Miner() {
    const n = 'Miner', rows = [[.60, .405, .36], [.72, .41, .36], [.84, .415, .35], [.96, .41, .335], [1.08, .37, .29], [1.18, .28, .225], [1.24, .20, .175]];
    const h = head(n, face('tan', 'black'), { nose: .09, brow: .046, tilt: .02, smile: false });
    hairCap(h, C.black, { cut: 1.81 });
    // yanakta kömür izi
    h.blob([-.27, 1.555, .413], [.05, .018, .012], C.black, { turn: [0, -28, 20], seg: 8, rows: 5 }); h.blob([-.30, 1.515, .398], [.032, .013, .012], C.black, { turn: [0, -32, 20], seg: 8, rows: 5 });
    const br = beard(n, C.black, .10, { mouth: C.darkRed, tips: [[.0, 1.03], [.16, 1.06], [.29, 1.12]] });
    // lambalı baret
    const hat = new Part(n + '_Helmet', bone('head'));
    hat.tower([[1.83, .44, .42], [1.80, .50, .485], [1.805, .56, .57, 0, .03], [1.835, .565, .575, 0, .03], [1.86, .51, .50], [1.98, .475, .465], [2.10, .39, .38], [2.18, .26, .25], [2.21, .10, .10]], C.mustard, { seg: 30, e: 2.3, shade: p => .85 - (p[1] - 1.8) * 1.9 });
    for (const x of [-.17, 0, .17]) hat.tube([[x * 1.05, 1.90, .485 - Math.abs(x) * .3], [x, 2.08, .40 - Math.abs(x) * .2], [x * .9, 2.215 - Math.abs(x) * .22, .08], [x * .9, 2.205 - Math.abs(x) * .22, -.10], [x, 2.05, -.42 + Math.abs(x) * .2], [x * 1.05, 1.88, -.49 + Math.abs(x) * .3]], () => [.026, .02], C.mustard, { rows: 16, seg: 6, up: [1, 0, 0], shade: () => .12 });
    const disc = (z0, z1, r0, r1, c, sh) => hat.grid([[z0, r0], [z1, r1]].map(([z, r]) => Array.from({ length: 14 }, (_, i) => [Math.cos(i / 7 * Math.PI) * r, 1.985 + Math.sin(i / 7 * Math.PI) * r, z])), c, sh);
    disc(.42, .56, .10, .125, C.iron, () => .4); disc(.555, .585, .135, .125, C.gold, () => .3); disc(.58, .60, .105, .09, C.glow, () => .05);
    const b = trunk(n, rows, C.grey, C.pants); collar(b, C.grey);
    // yelek
    for (const s of [1, -1]) panel(b, rows, [[.62, .125, .03, s * .235], [.64, .13, .045, s * .235], [.90, .115, .04, s * .24], [1.05, .085, .035, s * .225], [1.12, .06, .025, s * .20]], C.leather, { n: 6, thick: .06 });
    panel(b, rows, [[.62, .36, .03], [.64, .37, .04], [.95, .35, .04], [1.10, .27, .035], [1.15, .2, .02]], C.leather, { side: -1, n: 10 });
    for (const s of [1, -1]) { b.tube([surface(rows, s * .20, 1.08, .02), [s * .235, 1.195, .05], [s * .235, 1.195, -.06], surface(rows, s * .20, 1.06, -.01, -1)], () => [.022, .07], C.leather, { rows: 10, seg: 8, up: [1, 0, 0] }); for (const y of [.76, .88]) b.blob(surface(rows, s * .135, y, .042), [.02, .02, .014], C.gold, { seg: 8, rows: 5 }); }
    band(b, rows, .585, .665, .052, C.darkLeather);
    const bz = surface(rows, 0, .625, .055)[2]; b.blob([0, .625, bz], [.07, .055, .022], C.gold, { e: 4, seg: 12, rows: 6 }); b.blob([0, .625, bz + .014], [.038, .026, .018], C.darkLeather, { e: 4, seg: 10, rows: 6 });
    // kristal dolu kese ve ip kangalı
    b.blob([.335, .55, .24], [.105, .10, .085], C.leather, { turn: [0, 48, 0], e: 2.7, seg: 12 });
    for (const [x, y, z, t, k] of [[.31, .66, .27, 14, 1], [.375, .65, .22, -16, .85], [.33, .65, .20, 0, .75]]) b.tower([[y - .06, .022 * k, .022 * k, x, z], [y + .035 * k, .038 * k, .038 * k, x + t * .0006, z], [y + .10 * k, .004, .004, x - t * .0016, z]], C.crystal, { seg: 6, e: 2, shade: p => .6 - (p[1] - y) * 5 });
    for (let i = 0; i < 3; i++) b.tube(Array.from({ length: 13 }, (_, k) => { const a = k / 12 * 2 * Math.PI, r = .115 - i * .012; return [-.43 - i * .03, .52 + Math.sin(a) * r, .06 + Math.cos(a) * r * .9]; }), () => .021, C.straw, { rows: 14, seg: 6, up: [1, 0, 0], shade: p => .8 - (p[1] - .4) * 2.4 });
    const pick = pickaxe(n);
    return [h, br, hat, b, pick, ...limbs(n, { sleeve: C.grey, cuff: C.grey, skin: C.tan, glove: C.leather, gloveTrim: C.darkLeather }, { roll: .52, r: .142, glove: true }, { pants: C.pants, boot: C.darkLeather, bootTrim: C.leather, sole: C.iron }, { boot: .25, r: .155 })];
  },

  // ---------------- ODUNCU ----------------
  Lumberjack() {
    const n = 'Lumberjack', rows = [[.60, .40, .345], [.72, .405, .34], [.84, .42, .34], [.96, .425, .335], [1.08, .385, .295], [1.18, .285, .23], [1.24, .20, .175]];
    const h = head(n, face('skin', 'ginger'), { nose: .085, brow: .05, smile: false });
    hairCap(h, C.ginger, { cut: 1.83 });
    const br = beard(n, C.ginger, .27, { mouth: C.darkRed, m: 1.25, tips: [[.0, .84], [.15, .90], [.28, 1.0], [.38, 1.12]] });
    // örgü bere
    const hat = new Part(n + '_Beanie', bone('head'));
    hat.tower([[1.84, .44, .42], [1.83, .50, .478], [1.87, .515, .492], [1.95, .505, .482], [1.985, .48, .46], [1.99, .42, .40]], C.teal, { seg: 40, wave: a => 1 + .014 * Math.cos(a * 20), shade: p => .45 - (p[1] - 1.9) * 2 });
    hat.tower([[1.96, .46, .44], [2.05, .455, .435, 0, -.01], [2.16, .39, .37, 0, -.03], [2.25, .27, .26, 0, -.05], [2.30, .12, .12, 0, -.06]], C.teal, { seg: 40, wave: a => 1 + .016 * Math.cos(a * 16), shade: p => .85 - (p[1] - 1.96) * 1.6 });
    hat.blob([0, 2.355, -.06], [.11, .10, .11], C.cream, { seg: 14, rows: 8 });
    for (let i = 0; i < 9; i++) { const a = i * 2.4, y = 1 - (i + .5) / 9 * 1.5, r = Math.sqrt(Math.max(0, 1 - y * y)); hat.blob([Math.cos(a) * r * .085, 2.355 + y * .08, -.06 + Math.sin(a) * r * .085], [.045, .042, .045], C.cream, { seg: 7, rows: 5 }); }
    const b = trunk(n, rows, C.red, C.denim); collar(b, C.red, 1.05);
    for (const y of [.75, .87, .99, 1.10]) band(b, rows, y - .018, y + .018, .007, C.darkRed);
    for (const s of [1, -1]) for (const x of [.09, .25]) for (const side of [1, -1]) b.tube([.67, .8, .93, 1.05, 1.13].map(y => surface(rows, s * x * (y > 1.06 ? .92 : 1), y, .002, side)), () => [.02, .010], C.darkRed, { rows: 8, seg: 6, shade: p => .4 });
    for (const s of [1, -1]) { strap(b, rows, s, .20, .20, .66, 1.08, C.leather, { w: .036 }); b.blob(surface(rows, s * .20, .705, .03), [.036, .036, .018], C.gold, { seg: 10, rows: 5 }); }
    band(b, rows, .59, .665, .028, C.darkLeather); b.blob(surface(rows, 0, .628, .034), [.062, .05, .022], C.gold, { e: 4, seg: 12, rows: 6 });
    // sırtta odun demeti
    const logs = new Part(n + '_Logs', bone('chest'));
    for (const [y, z, r, x] of [[.80, -.475, .105, .02], [.80, -.675, .098, -.03], [.965, -.575, .108, .0], [1.0, -.42, .07, .03]]) {
      const ring = (X, R) => Array.from({ length: 12 }, (_, i) => { const a = i / 12 * 2 * Math.PI, k = 1 + .04 * Math.cos(i * 2.6); return [X, y + Math.sin(a) * R * k, z + Math.cos(a) * R * k]; });
      logs.grid([ring(x - .40, r * .9), ring(x - .385, r), ring(x + .385, r), ring(x + .40, r * .9)], C.leather, p => .5 - (p[1] - y) / r * .4);
      for (const s of [1, -1]) { logs.grid([ring(x + s * .39, r * .84), ring(x + s * .408, r * .82)], C.crust, () => .1); logs.grid([ring(x + s * .40, r * .5), ring(x + s * .412, r * .48)], C.crust, () => .5); logs.grid([ring(x + s * .405, r * .3), ring(x + s * .416, r * .28)], C.crust, () => .1); }
    }
    for (const s of [1, -1]) { const X = s * .2, a = [[.68, -.40], [.675, -.55], [.70, -.76], [.86, -.785], [1.06, -.65], [1.10, -.50], [1.07, -.34], [.85, -.35], [.68, -.40]]; logs.tube(a.map(([y, z]) => [X, y, z]), () => [.014, .028], C.straw, { rows: 26, seg: 6, up: [1, 0, 0], shade: () => .4 }); }
    const axe = woodAxe(n);
    return [h, br, hat, b, logs, axe, ...limbs(n, { sleeve: C.red, cuff: C.red, skin: C.skin, stripe: C.darkRed }, { roll: .52, r: .145, fore: .10, stripes: [.18, .28, .38] }, { pants: C.denim, boot: C.leather, bootTrim: C.cream, sole: C.darkLeather }, { boot: .25, r: .155 })];
  },

  // ---------------- DEMİRCİ ----------------
  Blacksmith() {
    const n = 'Blacksmith', rows = [[.60, .395, .345], [.72, .405, .345], [.84, .43, .35], [.96, .45, .35], [1.08, .41, .315], [1.18, .30, .24], [1.24, .21, .185]];
    const h = head(n, face('dark', 'black'), { nose: .09, brow: .048, tilt: .025, smile: false });
    const br = beard(n, C.black, .05, { mouth: C.darkRed, tips: [[.0, 1.09], [.14, 1.12]], m: .95 });
    // alın bandı ve üstüne kaldırılmış gözlük
    h.tower([[1.80, .44, .42], [1.805, .477, .452], [1.89, .455, .43], [1.895, .40, .38]], C.red, { seg: 28, e: 2.5, shade: () => .4 });
    h.blob([.05, 1.85, -.455], [.05, .045, .04], C.red, { seg: 10, rows: 6 });
    for (const t of [.02, .13]) lock(h, [[t, 1.85, -.46], [t + .05, 1.74, -.51], [t + .08, 1.58, -.50]], .05, .016, C.red);
    for (const s of [1, -1]) {
      const g = (z0, z1, r0, r1, c, sh) => h.grid([[z0, r0], [z1, r1]].map(([z, r]) => Array.from({ length: 14 }, (_, i) => { const a = i / 7 * Math.PI, y = Math.sin(a) * r; return [s * .15 + Math.cos(a) * r, 1.945 + y * .95 + (z - .4) * .25, z - y * .35]; })), c, sh);
      g(.33, .475, .11, .115, C.darkLeather, () => .3); g(.47, .495, .122, .115, C.gold, () => .35); g(.49, .502, .09, .085, C.crystal, q => .7 - (q[1] - 1.9) * 5);
    }
    h.tower([[1.90, .40, .375], [1.903, .468, .442], [1.955, .455, .43], [1.96, .36, .34]], C.darkLeather, { seg: 24, e: 2.5 });
    h.tower([[1.93, .40, .38], [1.935, .435, .41], [1.99, .395, .37], [2.06, .29, .275], [2.105, .17, .16], [2.12, .06, .06]], C.black, { seg: 22, e: 2.4, shade: () => .3 });
    const b = trunk(n, rows, C.sky, C.pants); collar(b, C.sky, 1.05);
    // uzun deri önlük
    const low = [[.18, .385, .36], ...rows.slice(1)];
    panel(b, low, [[.19, .25, .055], [.205, .29, .07], [.45, .31, .05], [.68, .31, .035], [.76, .27, .035], [1.03, .20, .035], [1.05, .185, .022]], C.leather, { n: 10 });
    panel(b, low, [[.185, .26, .066], [.20, .298, .082], [.235, .30, .080], [.24, .28, .06]], C.darkLeather, { n: 10, thick: .04 });
    for (const s of [1, -1]) { strap(b, rows, s, .165, .20, 1.0, 1.10, C.darkLeather, { w: .036, back: .70 }); b.blob(surface(rows, s * .165, 1.0, .045), [.028, .028, .016], C.gold, { seg: 10, rows: 5 }); for (const y of [.36, .48]) b.blob(surface(low, s * .27, y, .055), [.018, .018, .012], C.gold, { seg: 8, rows: 5 }); }
    panel(b, low, [[.80, .11, .046], [.81, .12, .058], [.93, .125, .058], [.94, .11, .046]], C.darkLeather, { n: 5 });
    band(b, rows, .64, .71, .05, C.darkLeather); b.blob(surface(rows, 0, .675, .056), [.066, .052, .024], C.steel, { e: 4, seg: 12, rows: 6 });
    // kemerde maşa
    for (const s of [1, -1]) b.tube([[-.38 + s * .012, .82, .20], [-.40 - s * .012, .66, .24], [-.41 + s * .04, .52, .25], [-.41 + s * .012, .38, .24]], () => .016, C.iron, { rows: 9, seg: 6 });
    b.blob([-.40, .665, .245], [.028, .028, .03], C.steel, { seg: 8, rows: 5 });
    const ham = held(n + '_Hammer', -1, p => {
      p.tube([[0, -.24, 0], [0, .1, 0], [0, .56, 0]], t => t < .25 ? .038 : .032, C.wood, { rows: 10, seg: 8, up: [1, 0, 0] });
      p.tower([[-.12, .036, .036], [-.11, .044, .044], [.05, .044, .044], [.06, .036, .036]], C.darkLeather, { seg: 10 });
      const sq = (x, r) => Array.from({ length: 16 }, (_, i) => { const a = i / 8 * Math.PI, k = c => Math.sign(c) * Math.abs(c) ** .45; return [x, .53 + k(Math.sin(a)) * r, k(Math.cos(a)) * r]; });
      p.grid([sq(-.20, .085), sq(-.185, .10), sq(-.10, .10), sq(-.085, .085), sq(.085, .085), sq(.10, .10), sq(.185, .10), sq(.20, .085)], C.iron, q => .4 - (q[1] - .53) * 3);
      p.grid([sq(.195, .086), sq(.206, .078)], C.steel, () => .2); p.grid([sq(-.195, .086), sq(-.206, .078)], C.steel, () => .2);
      p.grid([sq(-.03, .08), sq(-.03, .096), sq(.03, .096), sq(.03, .08)], C.gold, () => .4);
    });
    return [h, br, b, ham, ...limbs(n, { sleeve: C.sky, cuff: C.sky, skin: C.dark, glove: C.leather, gloveTrim: C.darkLeather }, { roll: .33, r: .15, fore: .125, glove: true }, { pants: C.pants, boot: C.darkLeather, bootTrim: C.iron, sole: C.iron }, { boot: .25, r: .155 })];
  },

  // ---------------- PAZARCI ----------------
  Merchant() {
    const n = 'Merchant', rows = [[.105, .435, .40], [.12, .46, .425], [.22, .445, .41], [.36, .42, .385], [.52, .39, .35], [.64, .345, .30], [.72, .33, .285], [.84, .35, .295], [.96, .355, .29], [1.08, .33, .265], [1.18, .25, .21], [1.24, .18, .165]];
    const h = head(n, face('skin', 'brown'), { lashes: true, nose: .058, brow: .026 });
    hairCap(h, C.brown, { cut: 1.72, low: 1.40, k: 1.01, z: -.05 });
    for (const s of [1, -1]) {
      lock(h, [[s * .01, 1.93, .40], [s * .14, 1.90, .455], [s * .31, 1.80, .42], [s * .43, 1.60, .27]], .085, .04, C.brown);
      h.blob([s * .53, 1.425, .03], [.012, .035, .012], C.gold, { seg: 6, rows: 5 });
      h.tube(Array.from({ length: 11 }, (_, k) => { const a = k / 10 * 2 * Math.PI; return [s * .54 + Math.cos(a) * .012, 1.375 + Math.cos(a) * .045, .03 + Math.sin(a) * .045]; }), () => .012, C.gold, { rows: 12, seg: 6, up: [1, 0, 0], shade: () => .2 });
    }
    // başörtüsü: üstte bant, arkada düğüm ve uçlar
    const sc = new Part(n + '_Headscarf', bone('head')), tilt = (a, y) => -.17 * Math.sin(a) * -1 * (y < 1.95 ? 1 : (2.17 - y) / .22);
    sc.tower([[1.74, .43, .41, 0, -.03], [1.745, .515, .505, 0, -.055], [1.80, .518, .505, 0, -.055], [1.93, .475, .46, 0, -.05], [2.05, .375, .36, 0, -.045], [2.13, .21, .20, 0, -.03], [2.155, .08, .08, 0, -.03]], C.purple, { seg: 32, e: 2.4, lift: tilt, shade: p => .8 - (p[1] - 1.6) * 1.35 });
    sc.tower([[1.745, .46, .44, 0, -.03], [1.75, .528, .519, 0, -.055], [1.795, .530, .520, 0, -.055], [1.80, .46, .44, 0, -.03]], C.mustard, { seg: 32, e: 2.4, lift: tilt, shade: () => .3 });
    for (const [a, y] of [[60, 1.93], [120, 1.93], [90, 2.02], [30, 1.88], [150, 1.88], [0, 1.90], [180, 1.90], [-50, 1.88], [-130, 1.88], [-90, 1.95]]) { const r = rad(a), k = y > 2 ? .385 : a < 0 ? .44 : .465; sc.blob([Math.cos(r) * k * 1.045, y + .11 * Math.sin(r) * (y > 2 ? .7 : 1), Math.sin(r) * k * 1.0 - .05], [.026, .026, .022], C.cream, { seg: 8, rows: 5, shade: () => .1 }); }
    sc.blob([0, 1.56, -.575], [.075, .06, .055], C.purple, { seg: 10, rows: 6 });
    for (const s of [1, -1]) lock(sc, [[s * .02, 1.56, -.585], [s * .10, 1.45, -.625], [s * .16, 1.28, -.59]], .09, .025, C.purple);
    const b = new Part(n + '_Body', torso), fold = (a, y) => 1 + .032 * Math.cos(a * 10) * Math.min(1, Math.max(0, (.62 - y) * 2.2));
    b.tower(rows, C.teal, { seg: 36, wave: fold });
    b.tower([[.092, .452, .415], [.10, .474, .44], [.155, .468, .434], [.165, .445, .41]], C.mustard, { seg: 36, wave: fold, shade: () => .4 });
    // önlük, cepler, korse
    panel(b, rows, [[.20, .20, .035], [.215, .24, .05], [.45, .235, .045], [.66, .20, .035]], C.cream, { n: 10 });
    panel(b, rows, [[.255, .23, .056], [.26, .239, .06], [.29, .239, .058], [.295, .22, .05]], C.red, { n: 10, thick: .02, shade: () => .4 });
    panel(b, rows, [[.37, .10, .06], [.375, .112, .072], [.49, .118, .072], [.50, .105, .055]], C.cream, { n: 5, shade: () => .75 });
    b.tower([[.63, .33, .285], [.64, .372, .327], [.72, .358, .313], [.86, .372, .318], [.90, .374, .315], [.905, .33, .275]], C.leather, { seg: 28, shade: p => .85 - (p[1] - .64) * 2.6 });
    for (const y of [.70, .77, .84]) for (const s of [1, -1]) b.tube([[s * -.05, y - .025, .335], [0, y, .342], [s * .05, y + .025, .335]], () => .010, C.cream, { rows: 3, seg: 6 });
    // krem yaka ve kolye
    b.tower([[1.02, .33, .27], [1.03, .375, .31], [1.10, .355, .29], [1.19, .275, .235], [1.235, .20, .18]], C.cream, { seg: 30, wave: (a, y) => 1 + (y < 1.06 ? .022 * Math.cos(a * 14) : 0), shade: p => .8 - (p[1] - 1.02) * 3 });
    b.tube([[-.17, 1.185, .20], [-.10, 1.09, .305], [0, 1.045, .335], [.10, 1.09, .305], [.17, 1.185, .20]], () => .011, C.gold, { rows: 12, seg: 6, shade: () => .3 }); b.blob([0, 1.02, .338], [.038, .042, .018], C.red, { seg: 10, rows: 6 });
    // para kesesi
    b.blob([.335, .52, .20], [.085, .095, .075], C.mustard, { seg: 12, rows: 7 }); b.blob([.325, .615, .19], [.036, .02, .034], C.red, { seg: 8, rows: 5 }); b.blob([.325, .645, .19], [.055, .025, .05], C.mustard, { seg: 10, rows: 5 });
    b.blob([.385, .515, .262], [.032, .032, .012], C.gold, { turn: [0, 42, 0], seg: 10, rows: 5, shade: () => .1 });
    // sol elde meyve sepeti: sap elde, sepet aşağıda
    const bas = held(n + '_Basket', 1, p => {
      p.tube([[0, -.36, -.21], [0, -.16, -.20], [0, -.02, -.11], [0, .005, 0], [0, -.02, .11], [0, -.16, .20], [0, -.36, .21]], () => [.024, .018], C.wood, { rows: 18, seg: 7, up: [1, 0, 0], shade: () => .3 });
      p.tower([[-.52, .12, .15], [-.51, .14, .17], [-.42, .165, .205], [-.32, .185, .23]], C.crust, { seg: 28, e: 2.3, wave: (a, y) => 1 + .03 * Math.cos(a * 14), shade: q => .85 - (q[1] + .52) * 2.5 });
      for (const y of [-.47, -.405]) p.tower([[y - .015, .13, .165], [y - .008, .158 + (y + .47) * .25, .196 + (y + .47) * .3], [y + .008, .160 + (y + .47) * .25, .198 + (y + .47) * .3], [y + .015, .13, .165]], C.wood, { seg: 24, e: 2.3 });
      p.tower([[-.345, .17, .215], [-.34, .20, .246], [-.31, .20, .246], [-.305, .165, .21]], C.wood, { seg: 28, e: 2.3, shade: () => .2 });
      for (const [x, y, z, c, r] of [[-.07, -.29, -.11, C.red, .075], [.08, -.29, -.09, C.leaf, .072], [.0, -.285, .015, C.red, .08], [-.08, -.29, .10, C.mustard, .074], [.075, -.29, .115, C.red, .072], [.01, -.215, -.055, C.mustard, .068]]) { p.blob([x, y, z], [r, r * .92, r], c, { seg: 10, rows: 7 }); p.tube([[x, y + r * .8, z], [x + .008, y + r * 1.25, z]], () => .008, C.wood, { rows: 2, seg: 5 }); }
      p.blob([.03, -.14, -.05], [.028, .007, .014], C.leaf, { seg: 7, rows: 4, turn: [0, 0, 20] });
    }, HANG);
    return [h, sc, b, bas, ...limbs(n, { sleeve: C.cream, cuff: C.mustard, skin: C.skin }, { roll: .55, r: .125 }, { pants: C.cream, boot: C.leather, bootTrim: C.darkLeather, sole: C.darkLeather }, { boot: .22, r: .12 })];
  },

  // ---------------- TÜCCAR ----------------
  Trader() {
    const n = 'Trader', rows = [[.105, .40, .40], [.12, .42, .42], [.30, .42, .41], [.48, .42, .40], [.60, .42, .385], [.72, .425, .40], [.84, .42, .385], [.96, .40, .345], [1.08, .355, .285], [1.18, .265, .22], [1.24, .19, .17]];
    const h = head(n, face('skin', 'white'), { nose: .085, brow: .042, smile: false });
    hairCap(h, C.white, { cut: 1.85 });
    for (const s of [1, -1]) { moustache(h, s, C.white, 1.15, .05); lock(h, [[s * .465, 1.72, .08], [s * .49, 1.56, .13], [s * .46, 1.36, .19]], .08, .06, C.white, { up: [s, 0, .3] }); }
    h.blob([0, 1.375, .435], [.06, .026, .02], C.darkRed, { seg: 10, rows: 6 });
    // tek gözlük ve zinciri
    const ringAt = (r, k) => Array.from({ length: k + 1 }, (_, i) => { const a = i / k * 2 * Math.PI; return [.168 + Math.cos(a) * r, 1.62 + Math.sin(a) * r, .472 - Math.abs(Math.cos(a)) * .012]; });
    h.tube(ringAt(.105, 14), () => .015, C.gold, { rows: 18, seg: 6, shade: () => .3 });
    h.tube([[.273, 1.60, .455], [.33, 1.46, .40], [.36, 1.30, .36], [.27, 1.17, .33]], () => .008, C.gold, { rows: 10, seg: 5, shade: () => .3 });
    // silindir şapka: kırmızı kuşak, kaldırılmış gözlük ve dişli
    const hat = new Part(n + '_Hat', bone('head'));
    hat.tower([[1.87, .42, .40], [1.862, .60, .575], [1.875, .625, .60], [1.90, .625, .60], [1.915, .59, .565], [1.92, .44, .42]], C.black, { seg: 32, e: 2.2, lift: a => .035 * Math.cos(a * 2), shade: () => .35 });
    hat.tower([[1.88, .445, .425], [2.10, .425, .405], [2.34, .45, .43], [2.42, .465, .445], [2.45, .45, .43], [2.455, .30, .29]], C.black, { seg: 28, e: 2.2, shade: p => .8 - (p[1] - 1.88) * 1.1 });
    hat.tower([[1.925, .43, .41], [1.93, .462, .442], [2.03, .452, .432], [2.035, .41, .39]], C.darkRed, { seg: 28, e: 2.2, shade: () => .2 });
    const disc = (cx, cy, z0, z1, r0, r1, c, sh, k = 14, teeth = 0) => hat.grid([[z0, r0], [z1, r1]].map(([z, r]) => Array.from({ length: k }, (_, i) => { const a = i / k * 2 * Math.PI, R = r * (teeth && i % 2 ? .78 : 1); return [cx + Math.cos(a) * R, cy + Math.sin(a) * R, z]; })), c, () => sh);
    for (const s of [1, -1]) { disc(s * .13, 2.12, .36, .47, .105, .11, C.leather, .5); disc(s * .13, 2.12, .465, .49, .115, .108, C.gold, .3); disc(s * .13, 2.12, .485, .498, .085, .08, C.crystal, .4); }
    hat.tower([[2.09, .40, .38], [2.095, .442, .422], [2.145, .442, .422], [2.15, .40, .38]], C.leather, { seg: 24, e: 2.2 });
    // uzun ceket, önü açık; yelek
    const b = new Part(n + '_Body', torso);
    b.tower([[.37, .24, .28], [.42, .36, .35], [.62, .40, .37], [.70, .38, .35]], C.pants, { seg: 22 });
    b.tower(rows.slice(4), C.cream, { seg: 26 });
    panel(b, rows, [[.66, .20, .02], [.68, .22, .03], [.95, .17, .03], [1.10, .11, .02]], C.mustard, { n: 8 });
    for (const y of [.74, .84, .94]) b.blob(surface(rows, 0, y, .034), [.02, .02, .013], C.darkRed, { seg: 8, rows: 5 });
    for (const s of [1, -1]) {
      panel(b, rows, [[.28, .11, .05, s * .285], [.30, .125, .07, s * .285], [.60, .12, .05, s * .275], [.90, .115, .04, s * .255], [1.08, .09, .035, s * .22], [1.15, .06, .025, s * .19]], C.darkRed, { n: 6, thick: .06 });
      b.tube([surface(rows, s * .15, .70, .055), surface(rows, s * .15, .90, .055), surface(rows, s * .17, 1.05, .055), [s * .17, 1.19, .18]], t => [.022 + .03 * Math.sin(t * 2.6), .02], C.gold, { rows: 10, seg: 6 });
      b.tube([[s * .15, 1.17, .16], [s * .24, 1.205, 0], [s * .15, 1.19, -.13]], () => [.05, .075], C.darkRed, { rows: 8, seg: 8 });
      for (const y of [.62, .74]) b.blob(surface(rows, s * .235, y, .058), [.02, .02, .013], C.gold, { seg: 8, rows: 5 });
      panel(b, rows, [[.42, .07, .068, s * .29], [.43, .08, .082, s * .29], [.50, .08, .076, s * .29], [.51, .07, .055, s * .29]], C.darkRed, { n: 4, shade: () => .9 });
    }
    panel(b, rows, [[.17, .34, .06], [.19, .37, .075], [.60, .41, .035], [.95, .405, .035], [1.10, .33, .03], [1.18, .22, .02]], C.darkRed, { side: -1, n: 12 });
    panel(b, rows, [[.168, .34, .068], [.185, .372, .085], [.22, .374, .082], [.225, .35, .06]], C.gold, { side: -1, n: 12, thick: .03 });
    for (const s of [1, -1]) b.blob([s * .10, .68, -.44], [.022, .022, .014], C.gold, { seg: 8, rows: 5 });
    // boyunbağı ve köstekli saat
    b.tower([[1.13, .21, .185], [1.15, .245, .215], [1.21, .235, .205], [1.235, .19, .165]], C.white, { seg: 20, shade: () => .3 });
    for (const s of [1, -1]) b.blob([s * .06, 1.12, .29], [.065, .042, .032], C.teal, { turn: [0, 0, s * 12], seg: 10, rows: 6 }); b.blob([0, 1.12, .305], [.028, .032, .03], C.teal, { seg: 8, rows: 6 });
    b.tube([surface(rows, 0, .84, .045), surface(rows, .07, .76, .05), surface(rows, .15, .79, .05)], () => .009, C.gold, { rows: 8, seg: 5, shade: () => .2 }); b.blob(surface(rows, .15, .765, .055), [.036, .036, .016], C.gold, { seg: 12, rows: 6, shade: () => .2 });
    // sol elde hesap defteri
    const book = held(n + '_Ledger', 1, p => { const bx = (x0, x1, y0, y1, z, c) => p.tower([[y0, x1 - x0, z, (x0 + x1) / 2], [y0 + .01, (x1 - x0) / 2, z, (x0 + x1) / 2], [y1 - .01, (x1 - x0) / 2, z, (x0 + x1) / 2], [y1, (x1 - x0) / 2, z, (x0 + x1) / 2]].map((r, i) => i ? r : [r[0], (x1 - x0) / 2, r[2], r[3]]), c, { e: 8, seg: 16 }); bx(-.05, .05, -.20, .16, .145, C.leather); bx(-.034, .034, -.188, .148, .155, C.cream); bx(-.054, .054, -.205, -.17, .15, C.gold); bx(-.054, .054, .13, .165, .15, C.gold); }, 90);
    return [h, hat, b, book, ...limbs(n, { sleeve: C.darkRed, cuff: C.gold, skin: C.skin, glove: C.white, gloveTrim: C.white }, { roll: .62, r: .135 }, { pants: C.pants, boot: C.black, bootTrim: C.darkLeather, sole: C.black }, { boot: .17, r: .142 })];
  },

  // ---------------- TAŞIYICI ----------------
  Porter() {
    const n = 'Porter', rows = [[.60, .37, .325], [.72, .37, .315], [.84, .38, .315], [.96, .385, .31], [1.08, .35, .275], [1.18, .265, .22], [1.24, .185, .165]];
    const h = head(n, face('tan', 'brown'), { nose: .065, brow: .034 });
    hairCap(h, C.brown, { cut: 1.82, low: 1.42 });
    for (const [a, m, z] of [[-.05, -.20, -.34], [.02, .10, .22]]) lock(h, [[a, 1.89, .36], [m, 1.85, .445], [z, 1.76, .41]], .08, .04, C.brown);
    // kasket
    const hat = new Part(n + '_Cap', bone('head'));
    hat.tower([[1.84, .44, .42, 0, -.02], [1.845, .492, .475, 0, -.02], [1.90, .49, .47, 0, -.02], [1.91, .45, .43, 0, -.02]], C.leather, { seg: 28, e: 2.4 });
    hat.tower([[1.89, .46, .44, 0, -.02], [1.96, .545, .54, 0, -.01], [2.03, .54, .53, 0, 0], [2.12, .42, .41, 0, 0], [2.165, .22, .22, 0, 0], [2.18, .07, .07, 0, 0]], C.grey, { seg: 32, e: 2.2, wave: a => 1 + .02 * Math.cos(a * 8) });
    hat.blob([0, 2.18, 0], [.045, .03, .045], C.leather, { seg: 8, rows: 5 });
    hat.tower([[1.835, .34, .20, 0, .42], [1.84, .37, .235, 0, .43], [1.865, .37, .235, 0, .43], [1.88, .34, .20, 0, .41]], C.leather, { seg: 22, e: 2.4, lift: a => -.05 * Math.max(0, Math.sin(a)) });
    const b = trunk(n, rows, C.straw, C.pants); collar(b, C.straw);
    for (const s of [1, -1]) { strap(b, rows, s, .17, .19, .66, 1.09, C.darkRed, { w: .034 }); b.blob(surface(rows, s * .17, .70, .03), [.028, .028, .015], C.gold, { seg: 8, rows: 5 }); }
    band(b, rows, .59, .655, .028, C.leather); b.blob(surface(rows, 0, .622, .034), [.05, .042, .02], C.gold, { e: 4, seg: 10, rows: 6 });
    b.tower([[1.12, .235, .205], [1.14, .30, .262], [1.19, .305, .265], [1.235, .235, .20]], C.teal, { seg: 22, wave: a => 1 + .025 * Math.sin(a * 7), shade: p => .8 - (p[1] - 1.12) * 5 });
    for (const s of [1, -1]) lock(b, [[s * .01, 1.13, .30], [s * .05, 1.06, .325], [s * .08, .99, .345]], .045, .02, C.teal); b.blob([0, 1.13, .29], [.045, .04, .04], C.teal, { seg: 10, rows: 6 });
    return [h, hat, b, ...limbs(n, { sleeve: C.straw, cuff: C.straw, skin: C.tan, glove: C.leather, gloveTrim: C.darkLeather }, { roll: .47, r: .13, glove: true }, { pants: C.pants, boot: C.leather, bootTrim: C.darkLeather, sole: C.darkLeather }, { boot: .23, r: .148 })];
  },

  // ---------------- PANODAN TUTULAN İŞÇİLER ----------------
  /** Fırıncının yamağı: düz aşçı kepi, çizgili gömlek, balta */
  BakerHand() {
    const n = 'BakerHand', rows = slim, h = head(n, face('skin', 'ginger'), { nose: .058, brow: .032 });
    hairCap(h, C.ginger, { cut: 1.84, low: 1.42 });
    for (const [a, m, z] of [[.05, .20, .34], [-.04, -.14, -.28]]) lock(h, [[a, 1.88, .37], [m, 1.84, .445], [z, 1.74, .41]], .085, .04, C.ginger);
    for (const s of [1, -1]) for (const [x, y] of [[.22, 1.525], [.27, 1.545], [.255, 1.50]]) h.blob([s * x, y, .428 - (x - .2) * .3], [.011, .011, .008], C.blushTan, { seg: 6, rows: 4 });
    const hat = new Part(n + '_Cap', bone('head'));
    hat.tower([[1.845, .43, .41, 0, -.02], [1.85, .478, .455, 0, -.02], [1.93, .475, .452, 0, -.02], [1.94, .43, .41, 0, -.02]], C.red, { seg: 28, e: 2.4 });
    hat.tower([[1.92, .455, .43, 0, -.02], [2.00, .505, .48, .02, -.02], [2.09, .49, .465, .04, -.02], [2.15, .36, .34, .05, -.02], [2.17, .12, .12, .05, -.02]], C.white, { seg: 32, e: 2.2, wave: a => 1 + .03 * Math.cos(a * 8) });
    const b = trunk(n, rows, C.sky, C.pants); collar(b, C.white);
    for (const y of [.80, .92, 1.04]) band(b, rows, y - .014, y + .014, .006, C.white);
    apron(b, rows, C.cream, C.red);
    return [h, hat, b, woodAxe(n), ...limbs(n, { sleeve: C.sky, cuff: C.white, skin: C.skin, stripe: C.white }, { roll: .48, r: .124, stripes: [.20, .31] }, { pants: C.pants, boot: C.leather, bootTrim: C.darkLeather, sole: C.darkLeather }, { boot: .23, r: .143 })];
  },

  /** Su taşıyıcı: geniş hasır şapka, mavi yelek, sıvanmış paçalar */
  WaterHand() {
    const n = 'WaterHand', rows = slim, h = head(n, face('dark', 'black'), { nose: .066, brow: .036 });
    hairCap(h, C.black, { cut: 1.88, low: 1.44 });
    const hat = new Part(n + '_Hat', bone('head'));
    hat.tower([[1.885, .44, .42], [1.845, .66, .63], [1.85, .71, .68], [1.875, .71, .68], [1.95, .50, .48], [2.06, .33, .31], [2.17, .16, .15], [2.21, .05, .05]], C.straw, { seg: 34, e: 2, wave: a => 1 + .008 * Math.cos(a * 17), shade: p => .8 - (p[1] - 1.85) * 1.7 });
    hat.tower([[1.955, .49, .47], [1.965, .505, .485], [2.01, .435, .41], [2.02, .40, .38]], C.denim, { seg: 28, e: 2, shade: () => .4 });
    const b = trunk(n, rows, C.cream, C.denim); collar(b, C.cream);
    for (const s of [1, -1]) panel(b, rows, [[.62, .115, .03, s * .22], [.64, .12, .042, s * .22], [.90, .105, .038, s * .225], [1.05, .08, .034, s * .21], [1.12, .06, .025, s * .19]], C.denim, { n: 6, thick: .06 });
    panel(b, rows, [[.62, .32, .03], [.64, .33, .04], [.95, .31, .04], [1.10, .24, .035], [1.15, .18, .02]], C.denim, { side: -1, n: 10 });
    for (const s of [1, -1]) b.tube([surface(rows, s * .18, 1.08, .02), [s * .215, 1.195, .05], [s * .215, 1.195, -.06], surface(rows, s * .18, 1.06, -.01, -1)], () => [.022, .06], C.denim, { rows: 10, seg: 8, up: [1, 0, 0] });
    band(b, rows, .59, .655, .05, C.straw); b.blob(surface(rows, .10, .622, .055), [.05, .04, .03], C.straw, { seg: 10, rows: 6 });
    // omzunda ıslak havlu
    b.tube([surface(rows, .22, .82, .055), surface(rows, .23, 1.02, .05), [.25, 1.235, .02], surface(rows, .22, 1.0, .05, -1), surface(rows, .20, .84, .05, -1)], () => [.022, .085], C.sky, { rows: 16, seg: 8, e: 3.5, up: [1, 0, 0], shade: p => .8 - (p[1] - .8) * 1.4 });
    return [h, hat, b, ...limbs(n, { sleeve: C.cream, cuff: C.cream, skin: C.dark }, { roll: .44, r: .124 }, { pants: C.denim, boot: C.leather, bootTrim: C.sky, sole: C.darkLeather }, { boot: .20, r: .145 })];
  },

  /** Bahçıvan: yeşil tulum, çiçekli yumuşak şapka, iki yandan toplu saç */
  Gardener() {
    const n = 'Gardener', rows = slim, h = head(n, face('tan', 'brown'), { lashes: true, nose: .056, brow: .026 });
    hairCap(h, C.brown, { cut: 1.88, low: 1.34 });
    for (const [a, m, z] of [[-.04, .20, .36], [.04, -.18, -.34]]) lock(h, [[a, 1.90, .36], [m, 1.86, .445], [z, 1.70, .40]], .085, .04, C.brown);
    for (const s of [1, -1]) { h.blob([s * .50, 1.42, -.10], [.13, .125, .12], C.brown, { seg: 12, rows: 8 }); h.blob([s * .455, 1.50, -.08], [.05, .05, .05], C.mustard, { seg: 8, rows: 5 }); }
    const hat = new Part(n + '_Hat', bone('head')), lift = (a, y) => y < 1.94 ? -.05 * Math.sin(a) : 0;
    hat.tower([[1.90, .42, .40], [1.85, .60, .57], [1.86, .64, .61], [1.885, .64, .61], [1.945, .46, .44]], C.leaf, { seg: 34, e: 2, lift, wave: a => 1 + .02 * Math.cos(a * 6), shade: p => .8 - (p[1] - 1.8) * 3 });
    hat.tower([[1.91, .45, .43], [1.96, .465, .445], [2.08, .44, .42], [2.17, .33, .31], [2.21, .14, .14]], C.leaf, { seg: 28, e: 2.3, shade: p => .75 - (p[1] - 1.91) * 1.8 });
    hat.tower([[1.935, .45, .43], [1.94, .485, .465], [2.005, .475, .455], [2.01, .43, .41]], C.cream, { seg: 28, e: 2.3, shade: () => .3 });
    for (let i = 0; i < 6; i++) { const a = i / 6 * 2 * Math.PI; hat.blob([.33 + Math.cos(a) * .058, 2.0 + Math.sin(a) * .058, .37], [.034, .034, .02], C.purple, { turn: [0, 38, 0], seg: 8, rows: 5, shade: () => .15 }); }
    hat.blob([.335, 2.0, .385], [.034, .034, .024], C.gold, { seg: 8, rows: 6 });
    const b = trunk(n, rows, C.mustard, C.leaf); collar(b, C.mustard);
    const ov = [[.42, .372, .335], ...rows.slice(1)];
    band(b, ov, .58, .74, .02, C.leaf, { shade: () => .6 });
    panel(b, rows, [[.70, .25, .026], [.72, .25, .032], [.98, .20, .032], [1.0, .19, .022]], C.leaf, { shade: p => .85 - (p[1] - .7) * 1.6 });
    panel(b, rows, [[.70, .22, .026], [.90, .16, .028], [.92, .14, .02]], C.leaf, { side: -1 });
    panel(b, rows, [[.80, .095, .045], [.81, .105, .056], [.93, .11, .056], [.94, .10, .045]], C.leaf, { n: 5, shade: () => .9 });
    for (const s of [1, -1]) { strap(b, rows, s, .155, .19, .95, 1.10, C.leaf, { w: .038, back: .88 }); b.blob(surface(rows, s * .158, .955, .05), [.03, .03, .016], C.gold, { seg: 10, rows: 5 }); }
    const cz = surface(rows, 0, .95, .05)[2]; for (const [x, t] of [[-.03, -20], [.03, 14]]) { b.blob([x, 1.0, cz], [.012, .07, .012], C.leaf, { seg: 7, rows: 5, turn: [0, 0, -t] }); b.blob([x + t * .0014, 1.07, cz], [.03, .03, .024], x < 0 ? C.red : C.white, { seg: 8, rows: 6 }); }
    return [h, hat, b, ...limbs(n, { sleeve: C.mustard, cuff: C.mustard, skin: C.tan, glove: C.cream, gloveTrim: C.leaf }, { roll: .47, r: .122, glove: true }, { pants: C.leaf, boot: C.red, bootTrim: C.darkRed, sole: C.darkLeather }, { boot: .27, r: .142 })];
  },

  /** Demirci çırağı: kırmızı bandana, deri önlük, kazma */
  SmithHand(n = 'SmithHand', tool = pickaxe, shirt = C.grey, cloth = [C.darkRed, C.red]) {
    const rows = slim, h = head(n, face('tan', 'black'), { nose: .07, brow: .044, tilt: .012 });
    hairCap(h, C.black, { cut: 1.80, low: 1.44 });
    h.blob([.27, 1.555, .413], [.05, .018, .012], C.black, { turn: [0, 28, -20], seg: 8, rows: 5 });
    const hat = new Part(n + '_Bandana', bone('head'));
    hat.tower([[1.80, .45, .43], [1.805, .492, .468], [1.90, .49, .465], [2.00, .42, .40], [2.09, .29, .275], [2.125, .12, .12]], cloth[0], { seg: 28, e: 2.4, shade: p => .75 - (p[1] - 1.8) * 1.8 });
    band(hat, [[1.7, .478, .452], [2.0, .478, .452]], 1.80, 1.865, .022, cloth[1], { shade: () => .4 });
    hat.blob([-.12, 1.83, -.47], [.05, .045, .04], cloth[1], { seg: 8, rows: 6 }); for (const t of [0, 1]) lock(hat, [[-.12, 1.82, -.48], [-.17 - t * .06, 1.72, -.52], [-.16 - t * .12, 1.60 + t * .05, -.50]], .05, .018, cloth[1]);
    const b = trunk(n, rows, shirt, C.pants); collar(b, shirt);
    apron(b, rows, C.leather, C.darkLeather); b.blob(surface(rows, 0, .68, .056), [.05, .042, .02], C.steel, { e: 4, seg: 10, rows: 6 });
    return [h, hat, b, tool(n), ...limbs(n, { sleeve: shirt, cuff: shirt, skin: C.tan, glove: C.leather, gloveTrim: C.darkLeather }, { roll: .46, r: .13, glove: true }, { pants: C.pants, boot: C.darkLeather, bootTrim: C.leather, sole: C.iron }, { boot: .25, r: .148 })];
  },

  /** Mobilyacının odun taşıyıcısı: yeşil bandana, balta */
  WoodHand() { return people.SmithHand('WoodHand', woodAxe, C.cream, [C.leaf, C.straw]); },

  // ---------------- MOBİLYACI ----------------
  Carpenter() {
    const n = 'Carpenter', rows = [[.60, .38, .335], [.72, .385, .335], [.84, .395, .335], [.96, .395, .32], [1.08, .36, .285], [1.18, .27, .225], [1.24, .19, .17]];
    const h = head(n, face('skin', 'brown'), { nose: .075, brow: .042, smile: false });
    hairCap(h, C.brown, { cut: 1.85, low: 1.40 });
    for (const s of [1, -1]) { moustache(h, s, C.brown, 1.15, .05); lock(h, [[s * .45, 1.78, .10], [s * .475, 1.62, .13], [s * .455, 1.47, .15]], .07, .04, C.brown); }
    h.blob([0, 1.365, .445], [.05, .016, .014], C.darkRed, { seg: 8, rows: 5, shade: () => .6 });
    // kulağının arkasında kalem
    h.tube([[.525, 1.70, -.10], [.535, 1.74, .10], [.525, 1.775, .27]], () => .021, C.gold, { rows: 4, seg: 6, up: [1, 0, 0], shade: () => .3 });
    h.tube([[.525, 1.775, .265], [.522, 1.783, .31]], t => .02 * (1 - t * .8), C.cream, { rows: 2, seg: 6, up: [1, 0, 0], shade: () => .3 }); h.tube([[.525, 1.70, -.10], [.523, 1.692, -.135]], () => .023, C.red, { rows: 1, seg: 6, up: [1, 0, 0] });
    // sekiz dilimli kasket
    const hat = new Part(n + '_Cap', bone('head'));
    hat.tower([[1.845, .44, .42, 0, -.02], [1.85, .492, .47, 0, -.02], [1.905, .49, .468, 0, -.02], [1.915, .45, .43, 0, -.02]], C.denim, { seg: 30, e: 2.4 });
    hat.tower([[1.89, .47, .45, 0, -.02], [1.95, .56, .535, 0, -.03], [2.02, .575, .55, 0, -.03], [2.09, .50, .48, 0, -.02], [2.145, .33, .32, 0, -.02], [2.165, .10, .10, 0, -.02]], C.denim, { seg: 40, e: 2.1, wave: a => 1 + .022 * Math.abs(Math.sin(a * 4)), shade: p => .85 - (p[1] - 1.89) * 2.6 });
    hat.blob([0, 2.17, -.02], [.05, .035, .05], C.leather, { seg: 10, rows: 5 });
    hat.tower([[1.845, .33, .19, 0, .42], [1.85, .36, .225, 0, .43], [1.875, .36, .225, 0, .43], [1.89, .33, .19, 0, .41]], C.denim, { seg: 22, e: 2.4, lift: a => -.05 * Math.max(0, Math.sin(a)) });
    const b = trunk(n, rows, C.cream, C.pants); collar(b, C.cream, 1.03);
    for (const x of [.08, .22]) for (const s of [1, -1]) for (const side of [1, -1]) b.tube([.67, .8, .93, 1.05, 1.13].map(y => surface(rows, s * x * (y > 1.06 ? .92 : 1), y, .002, side)), () => [.016, .009], C.teal, { rows: 8, seg: 6, shade: () => .35 });
    apron(b, rows, C.leather, C.darkLeather);
    // cepte cetvel ve rende talaşı
    const cz = surface(rows, 0, .93, .07)[2]; b.blob([-.04, .97, cz], [.022, .105, .01], C.gold, { e: 5, seg: 8, rows: 6, turn: [0, 0, 8], shade: () => .25 }); b.blob([.045, .95, cz], [.016, .08, .014], C.red, { e: 3, seg: 8, rows: 6, turn: [0, 0, -10] });
    for (const s of [1, -1]) panel(b, rows, [[.44, .085, .05, s * .15], [.45, .095, .075, s * .15], [.585, .095, .075, s * .15], [.595, .09, .06, s * .15]], C.darkLeather, { n: 5, thick: .04 });
    // kemerde asılı tokmak yuvası yerine sarılı ip
    b.tube([[-.40, .66, .08], [-.45, .56, .14], [-.43, .47, .10], [-.40, .56, .04], [-.40, .66, .08]], () => .022, C.straw, { rows: 14, seg: 6 });
    const mallet = held(n + '_Mallet', -1, p => {
      p.tube([[0, -.24, 0], [0, .1, 0], [0, .56, 0]], t => t < .25 ? .038 : .031, C.wood, { rows: 10, seg: 8, up: [1, 0, 0] });
      const sq = (x, r) => Array.from({ length: 16 }, (_, i) => { const a = i / 8 * Math.PI, k = c => Math.sign(c) * Math.abs(c) ** .5; return [x, .53 + k(Math.sin(a)) * r * 1.1, k(Math.cos(a)) * r]; });
      p.grid([sq(-.20, .095), sq(-.185, .112), sq(.185, .112), sq(.20, .095)], C.crust, q => .45 - (q[1] - .53) * 3);
      for (const x of [-.12, .12]) p.grid([sq(x - .02, .10), sq(x - .018, .121), sq(x + .018, .121), sq(x + .02, .10)], C.darkLeather, () => .4);
    });
    return [h, hat, b, mallet, ...limbs(n, { sleeve: C.cream, cuff: C.cream, skin: C.skin, stripe: C.teal }, { roll: .48, r: .132, stripes: [.20, .31] }, { pants: C.pants, boot: C.leather, bootTrim: C.darkLeather, sole: C.darkLeather }, { boot: .24, r: .148 })];
  },

  /** Tren bakım ustası: çizgili makinist kasketi, gözlük, kot tulum, kırmızı boyunluk, İngiliz anahtarı */
  TrainHand() {
    const n = 'TrainHand', rows = slim, h = head(n, face('tan', 'ginger'), { lashes: true, nose: .056, brow: .028 });
    hairCap(h, C.ginger, { cut: 1.86, low: 1.36 });
    for (const [a, m, z] of [[-.05, .19, .36], [.03, -.17, -.34]]) lock(h, [[a, 1.88, .36], [m, 1.84, .445], [z, 1.68, .40]], .085, .04, C.ginger);
    // ensede topuz
    h.blob([0, 1.50, -.50], [.15, .14, .12], C.ginger, { seg: 14, rows: 9 }); h.blob([0, 1.50, -.425], [.10, .095, .04], C.red, { seg: 12, rows: 6 });
    h.blob([-.255, 1.50, .405], [.055, .016, .012], C.black, { turn: [0, -28, 24], seg: 8, rows: 5 }); // yağ lekesi
    const hat = new Part(n + '_Cap', bone('head')), foot = [[1.835, .44, .42, 0, -.02], [1.84, .492, .475, 0, -.02], [1.915, .49, .47, 0, -.02], [1.925, .45, .43, 0, -.02]];
    hat.tower(foot, C.denim, { seg: 30, e: 2.4 });
    hat.tower([[1.90, .47, .45, 0, -.02], [1.95, .512, .492, 0, -.02], [2.04, .515, .495, 0, -.01], [2.11, .47, .455, 0, 0], [2.155, .36, .35, 0, 0], [2.18, .20, .19, 0, 0], [2.185, .06, .06, 0, 0]], C.cream, { seg: 36, e: 2.2, wave: a => 1 + .014 * Math.cos(a * 12) });
    for (let i = 0; i < 12; i++) { const a = (i + .5) / 12 * 2 * Math.PI, c = Math.cos(a), s = Math.sin(a), k = (Math.abs(c) ** 2.2 + Math.abs(s) ** 2.2) ** (-1 / 2.2), at = (y, x, z) => [c * k * x, y, s * k * z - .02];
      hat.tube([at(1.93, .497, .477), at(1.97, .511, .491), at(2.04, .516, .500), at(2.112, .470, .470), at(2.158, .360, .365), at(2.182, .20, .20)], () => [.026, .012], C.denim, { rows: 8, seg: 6, up: [-s, 0, c] }); }
    hat.tower([[1.835, .34, .20, 0, .42], [1.84, .37, .235, 0, .43], [1.865, .37, .235, 0, .43], [1.88, .34, .20, 0, .41]], C.denim, { seg: 22, e: 2.4, lift: a => -.05 * Math.max(0, Math.sin(a)) });
    // kasketin üstüne kaldırılmış gözlük
    for (const s of [1, -1]) { hat.blob([s * .135, 2.005, .475], [.105, .088, .045], C.leather, { seg: 16, rows: 8 }); hat.blob([s * .135, 2.005, .505], [.076, .062, .03], C.crystal, { seg: 14, rows: 7 }); }
    hat.blob([0, 2.005, .495], [.045, .02, .02], C.gold, { seg: 8, rows: 5 });
    const b = trunk(n, rows, C.mustard, C.denim), ov = [[.42, .372, .335], ...rows.slice(1)];
    band(b, ov, .58, .74, .02, C.denim, { shade: () => .6 });
    panel(b, rows, [[.70, .25, .026], [.72, .25, .032], [.98, .20, .032], [1.0, .19, .022]], C.denim, { shade: p => .85 - (p[1] - .7) * 1.6 });
    panel(b, rows, [[.70, .22, .026], [.90, .16, .028], [.92, .14, .02]], C.denim, { side: -1 });
    panel(b, rows, [[.79, .105, .045], [.80, .115, .056], [.925, .12, .056], [.935, .11, .045]], C.denim, { n: 5, shade: () => .95 });
    for (const s of [1, -1]) { strap(b, rows, s, .155, .19, .95, 1.10, C.denim, { w: .038, back: .88 }); b.blob(surface(rows, s * .158, .955, .05), [.03, .03, .016], C.gold, { seg: 10, rows: 5 }); }
    band(b, rows, .585, .65, .045, C.leather); b.blob(surface(rows, 0, .617, .05), [.05, .042, .02], C.gold, { e: 4, seg: 10, rows: 6 });
    for (const s of [1, -1]) panel(b, rows, [[.46, .075, .03, s * .25], [.47, .085, .06, s * .25], [.60, .085, .062, s * .25], [.61, .08, .05, s * .25]], C.leather, { n: 5, thick: .05 });
    b.tower([[1.12, .235, .205], [1.14, .30, .262], [1.19, .305, .265], [1.235, .235, .20]], C.red, { seg: 22, wave: a => 1 + .025 * Math.sin(a * 7), shade: p => .8 - (p[1] - 1.12) * 5 });
    for (const s of [1, -1]) lock(b, [[s * .01, 1.13, .30], [s * .05, 1.07, .325], [s * .08, 1.02, .345]], .042, .02, C.red); b.blob([0, 1.13, .29], [.045, .04, .04], C.red, { seg: 10, rows: 6 });
    return [h, hat, b, wrench(n), ...limbs(n, { sleeve: C.mustard, cuff: C.mustard, skin: C.tan, glove: C.leather, gloveTrim: C.darkLeather }, { roll: .46, r: .124, glove: true }, { pants: C.denim, boot: C.leather, bootTrim: C.darkLeather, sole: C.darkLeather }, { boot: .25, r: .145 })];
  },
};
const HANG = 90; // bekleme duruşunda el tam aşağı bakar

palette(path.join(outDir, TEX), Object.values(colors), 512);
for (const [name, make] of Object.entries(people)) {
  if (only && only !== name) continue;
  const parts = make(); normalize(parts);
  rig(template, parts, path.join(outDir, name + '.fbx'), TEX, 'villagers_' + name.toLowerCase());
  console.log(name, parts.reduce((s, p) => s + p.tri.length, 0), 'üçgen;', parts.map(p => p.name.replace(name + '_', '') + ' ' + p.tri.length).join(', '));
}
