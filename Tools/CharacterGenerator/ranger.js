// Ada korucusu: kukuletalı yeşil pelerin, sırtında sadak. Arbaleti Unity'de ele takılır.
// Çalıştırma: node ranger.js <KayKit Mage.fbx> <çıktı klasörü>
const path = require('path'), { rig } = require('./fbx'), { Part, palette, lerp, step } = require('./shapes');
const { bone, HEAD, surface, panel, band, head, hairCap, lock, arm, leg, torso, normalize } = require('./person');
const [, , template, outDir] = process.argv, TEX = 'island_ranger_texture.png';
const colors = {
  skin: ['#f9cfae', '#f3bb95', '#e59a74'], blush: ['#f6b79a', '#ee9c84', '#dd7a68'], eye: ['#2c2a33', '#17151c', '#060508'], white: ['#ffffff', '#f3f3f0', '#c6ccd4'],
  hair: ['#b9653a', '#8f4527', '#562719'], mouth: ['#8f2f36', '#6e2230', '#451723'], cloak: ['#6fa35a', '#45763f', '#24482f'], lining: ['#3f6a44', '#2b4c36', '#182e25'],
  tunic: ['#e6cf9f', '#caa871', '#8f6d45'], pants: ['#7a6a58', '#5a4c42', '#372e2c'], leather: ['#9a6644', '#704831', '#402a21'], darkLeather: ['#5d4338', '#412e29', '#241a1a'],
  gold: ['#ffe07a', '#f0b03c', '#b36f22'], wood: ['#c79461', '#9c6a42', '#5f3926'], red: ['#ee6b55', '#cc4238', '#8c2733'], cream: ['#f7ecd4', '#e6d2ac', '#bd9c70'],
};
const C = Object.fromEntries(Object.keys(colors).map((k, i) => [k, i])), n = 'IslandRanger';
const rows = [[.60, .365, .32], [.72, .36, .31], [.84, .37, .305], [.96, .375, .30], [1.08, .345, .27], [1.18, .26, .218], [1.24, .185, .165]];

const h = head(n, { skin: C.skin, blush: C.blush, eye: C.eye, white: C.white, mouth: C.mouth, hair: C.hair }, { nose: .066, brow: .036 });
hairCap(h, C.hair, { k: 1.0, z: -.05, cut: 1.94 });
// kukuletanın altından taşan kâhkül
for (const [a, m, z, y] of [[.10, -.10, -.27, 1.66], [-.02, .16, .31, 1.70], [.16, .30, .40, 1.58]]) lock(h, [[a, 1.93, .33], [lerp(a, m, .7), 1.875, .43], [m, 1.80, .455], [z, y, .40]], .095, .045, C.hair);
for (const s of [1, -1]) lock(h, [[s * .37, 1.80, .27], [s * .425, 1.62, .27], [s * .41, 1.44, .28]], .07, .06, C.hair);

// Kukuleta: yüzün çevresinde açık kalan kabuk, ucu arkaya sarkar
const hood = new Part(n + '_Hood', bone('head'));
{
  // [z, genişleme, ölçek, ortanın yüksekliği, alttan kapanma]; arkada daralıp sarkan uca dönüşür
  const N = 24, prof = [[.30, 0, 1, 1.60, .8], [.33, .03, 1, 1.60, .8], [.20, .045, 1, 1.60, .8], [0, .055, 1, 1.60, .82], [-.20, .045, .99, 1.60, .9], [-.36, .02, .93, 1.61, 1.1], [-.50, 0, .80, 1.635, 1.35], [-.62, 0, .62, 1.655, 1.5], [-.73, 0, .44, 1.64, 1.56], [-.82, 0, .28, 1.57, 1.56], [-.87, 0, .16, 1.47, 1.56], [-.875, 0, .05, 1.37, 1.56]];
  const ring = ([z, g, k, yc, ext], inner) => Array.from({ length: N + 1 }, (_, i) => {
    const a = lerp(-ext, Math.PI + ext, i / N), up = Math.sin(a), r = .52 + g - inner;
    return [Math.cos(a) * r * k, yc + (up * (r + (up > 0 ? .02 : -.02)) + (up > .8 ? (up - .8) * .22 : 0)) * k, z - Math.max(0, -up) * .10 * (z > -.3 ? 1 : .5)];
  });
  hood.grid(prof.map(s => [...ring(s, 0), ...ring(s, .055).reverse()]), C.cloak, p => .72 - (p[1] - 1.2) * .62);
  // yüz kenarındaki kalın şerit
  const rim = Array.from({ length: 13 }, (_, i) => { const a = lerp(-.72, Math.PI + .72, i / 12), up = Math.sin(a); return [Math.cos(a) * .545, 1.60 + up * (up > 0 ? .56 : .52) + (up > .8 ? (up - .8) * .22 : 0), .325 - Math.max(0, -up) * .10]; });
  hood.tube(rim, () => [.034, .034], C.lining, { rows: 40, seg: 7, up: [0, 0, 1], shade: () => .3 });
}

const b = new Part(n + '_Body', torso);
b.tower([[.33, .40, .36], [.34, .425, .385], [.46, .40, .36], [.60, .375, .33], [.68, .33, .29]], C.tunic, { seg: 28, wave: (a, y) => 1 + .02 * Math.cos(a * 9) * step(.6, .35, y), shade: p => .9 - (p[1] - .33) * 1.4 });
b.tower(rows, C.tunic, { seg: 28 });
// deri göğüslük ve kemer
panel(b, rows, [[.70, .24, .03], [.72, .26, .04], [.95, .235, .04], [1.08, .16, .035], [1.10, .14, .02]], C.leather, { n: 10, thick: .05 });
for (const y of [.80, .90, 1.0]) for (const s of [1, -1]) b.tube([surface(rows, s * -.045, y - .03, .045), surface(rows, s * .045, y + .03, .045)], () => .011, C.cream, { rows: 3, seg: 5, shade: () => .3 });
band(b, rows, .60, .685, .045, C.darkLeather);
{ const z = surface(rows, 0, .642, .05)[2]; b.blob([0, .642, z], [.065, .055, .02], C.gold, { e: 4, seg: 12, rows: 6 }); b.blob([0, .642, z + .013], [.035, .026, .016], C.darkLeather, { e: 4, seg: 10, rows: 6 }); }
b.blob([.335, .53, .20], [.095, .095, .075], C.leather, { turn: [0, 55, 0], e: 2.8, seg: 12 }); b.blob([.36, .57, .215], [.09, .05, .075], C.darkLeather, { turn: [0, 55, 0], e: 2.8, seg: 12 });

// Omuzları örten pelerin yakası ve arkadan inen pelerin
const cw = q => { const d = step(.95, .45, q[1]), x = Math.abs(q[0]), a = step(.24, .46, x) * step(.9, 1.1, q[1]) * .45, l = q[0] > 0 ? 'l' : 'r'; return { ['upperarm.' + l]: a, chest: (1 - a) * (1 - d), spine: (1 - a) * d * .4, hips: (1 - a) * d * .6 }; };
const cloak = new Part(n + '_Cloak', cw);
cloak.tower([[.90, .44, .385], [.885, .485, .425], [.91, .492, .43], [1.02, .452, .375], [1.13, .36, .30], [1.21, .27, .24], [1.245, .24, .22], [1.25, .17, .16]], C.cloak, { seg: 44, wave: (a, y) => 1 + .035 * Math.cos(a * 11) * step(1.12, .9, y), lift: (a, y) => y < 1.0 ? -.05 * Math.max(0, Math.sin(a)) + .02 * Math.cos(a * 11) : 0, shade: p => .95 - (p[1] - .88) * 2 });
{
  const at = (y, t, off) => { const k = step(1.12, .16, y), w = lerp(1.0, 1.28, k), a = -Math.PI / 2 + t * w, r = lerp(.36, .53, k) + .018 * Math.cos(t * 17) * k; return [Math.cos(a) * (r - off), y + (y < .3 ? .025 * Math.cos(t * 17) : 0), Math.sin(a) * (lerp(.30, .50, k) + .018 * Math.cos(t * 17) * k - off)]; };
  const M = 26, line = (y, off) => Array.from({ length: M + 1 }, (_, i) => at(y, lerp(-1, 1, i / M), off)), ys = [.15, .17, .30, .46, .62, .78, .94, 1.08, 1.12];
  cloak.grid(ys.map((y, i) => [...line(y, i === 0 ? .012 : 0), ...line(y, i === 0 ? .022 : .035).reverse()]), C.cloak, p => .98 - (p[1] - .15) * .78);
}
cloak.blob([0, 1.15, .31], [.055, .055, .025], C.gold, { seg: 12, rows: 7, shade: () => .3 }); cloak.blob([0, 1.15, .33], [.028, .028, .018], C.red, { seg: 10, rows: 6, shade: () => .3 });

// Sadak
const quiver = new Part(n + '_Quiver', bone('chest'));
{
  const o = [-.14, .60, -.505], d = [.26, .55, .08], at = (t, r, a) => { const L = Math.hypot(...d), u = d.map(v => v / L), s = [u[1], -u[0], 0].map(v => v / Math.hypot(u[1], u[0])), w = [u[1] * s[2] - u[2] * s[1], u[2] * s[0] - u[0] * s[2], u[0] * s[1] - u[1] * s[0]]; return o.map((v, i) => v + d[i] * t + (s[i] * Math.cos(a) + w[i] * Math.sin(a)) * r); };
  const ring = (t, r) => Array.from({ length: 12 }, (_, i) => at(t, r, i / 6 * Math.PI));
  quiver.grid([ring(-.02, .07), ring(0, .098), ring(.8, .118), ring(.81, .09)], C.leather, p => .9 - (p[1] - .7) * 1.2);
  for (const t of [.10, .70]) quiver.grid([ring(t - .045, .095), ring(t - .04, .128), ring(t + .04, .128), ring(t + .045, .095)], C.darkLeather, () => .3);
  for (const [a, r, e] of [[0, .05, 1.12], [1.7, .055, 1.05], [3.3, .055, 1.15], [4.9, .05, 1.02], [2.5, .0, 1.18]]) {
    quiver.tube([at(.6, r, a), at(e, r * 1.3, a)], () => .012, C.wood, { rows: 3, seg: 5 });
    quiver.tube([at(e - .17, r * 1.25, a), at(e - .13, r * 1.3, a), at(e + .02, r * 1.35, a)], t => [.012 + .032 * Math.sin(Math.min(1, t * 1.4) * Math.PI / 2), .010], a > 3 ? C.red : C.cream, { rows: 5, seg: 6, shade: () => .25 });
  }
  quiver.tube([[.27, 1.17, -.30], [.18, 1.255, .02], [.02, 1.10, .345], [-.16, .92, .405], [-.36, .76, .22]], () => [.013, .035], C.darkLeather, { rows: 18, seg: 6, up: [.3, .4, 1], shade: () => .3 });
}

const sleeve = { sleeve: C.lining, cuff: C.leather, skin: C.skin, glove: C.leather, gloveTrim: C.darkLeather }, ao = { roll: .52, r: .128, glove: true };
const boots = { pants: C.pants, boot: C.leather, bootTrim: C.darkLeather, sole: C.darkLeather }, lo = { boot: .29, r: .142 };
const parts = [h, hood, b, cloak, quiver, arm(n, 1, sleeve, ao), arm(n, -1, sleeve, ao), leg(n, 1, boots, lo), leg(n, -1, boots, lo)];
palette(path.join(outDir, TEX), Object.values(colors), 512); normalize(parts);
rig(template, parts, path.join(outDir, n + '.fbx'), TEX, 'island_ranger');
console.log(n, parts.reduce((s, p) => s + p.tri.length, 0), 'üçgen');
