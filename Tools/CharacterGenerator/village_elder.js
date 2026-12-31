// Köyün Yaşlısı. Çalıştırma: node village_elder.js <KayKit Mage.fbx> <çıktı klasörü>
const path = require('path'), { rig } = require('./fbx'), { Part, palette, step, lerp } = require('./shapes');
const [, , template, outDir] = process.argv;

const palettes = [
  ['#f9cfae', '#f3bb95', '#e59a74'], // 0 ten
  ['#ffffff', '#eef1f4', '#b9c6d2'], // 1 ak saç, sakal
  ['#2c2a33', '#17151c', '#060508'], // 2 göz
  ['#6fa35a', '#3f7a4d', '#1f4a3d'], // 3 cübbe yeşili
  ['#ffe9b0', '#f0c976', '#c58f43'], // 4 krem şerit
  ['#d98a4a', '#b4602f', '#74331f'], // 5 omuz atkısı
  ['#b98556', '#8f5d3a', '#553122'], // 6 asa ahşabı
  ['#8a5a3c', '#63402d', '#38241d'], // 7 deri
  ['#fff6b8', '#ffd45e', '#ff9d2e'], // 8 fener ışığı
  ['#6b7480', '#474e59', '#292d36'], // 9 demir
  ['#d4e86a', '#7fbf4d', '#3c8a4a'], // 10 yaprak
  ['#f6b79a', '#ee9c84', '#dd7a68'], // 11 burun, yanak
  ['#f7ecd4', '#e6d2ac', '#bd9c70'], // 12 iç gömlek
];
const SKIN = 0, HAIR = 1, EYE = 2, ROBE = 3, TRIM = 4, SCARF = 5, WOOD = 6, LEATHER = 7, GLOW = 8, IRON = 9, LEAF = 10, BLUSH = 11, SHIRT = 12;
const bone = b => () => ({ [b]: 1 });

// ---- Baş ----
const head = new Part('Elder_Head', bone('head'));
head.tower([[1.17, .20, .17], [1.21, .34, .30], [1.29, .425, .385], [1.42, .468, .43], [1.58, .478, .445], [1.74, .468, .44], [1.88, .43, .405], [1.98, .36, .34], [2.05, .26, .245], [2.09, .13, .12]], SKIN, { e: 2.5, seg: 28, shade: p => .75 - (p[1] - 1.2) / .9 * .7 });
for (const s of [1, -1]) {
  head.blob([s * .495, 1.56, 0], [.065, .115, .095], SKIN, { turn: [0, 0, s * -8] });
  head.blob([s * .535, 1.56, .02], [.03, .065, .055], BLUSH, { seg: 10, rows: 6 });
  head.blob([s * .165, 1.625, .432], [.047, .078, .03], EYE, { seg: 14, rows: 8 });
  head.blob([s * .152, 1.655, .459], [.013, .018, .008], HAIR, { seg: 8, rows: 5, shade: () => 0 });
  head.blob([s * .285, 1.50, .385], [.075, .05, .035], BLUSH, { turn: [0, s * 32, 0], seg: 12, rows: 6, shade: () => .35 });
  // kalın, dışa doğru sarkan kaşlar
  head.tube([[s * .045, 1.775, .455], [s * .16, 1.815, .475], [s * .285, 1.775, .425], [s * .36, 1.69, .365]], t => [lerp(.045, .052, Math.sin(t * Math.PI)) * (t > .8 ? 1 - (t - .8) * 3.6 : 1), .038], HAIR, { rows: 9 });
}
head.blob([0, 1.535, .495], [.095, .085, .085], BLUSH, { seg: 14, rows: 8 });

// kulaktan kulağa ak saç: üst üste binen kalın tutamlar
const lock = (a, top, bot, r, w, out) => { const p = (y, k) => [Math.sin(a) * .485 * k, y, -Math.cos(a) * .455 * k];
  head.tube([p(top + .03, .93), p(lerp(top, bot, .3), 1.05), p(lerp(top, bot, .7), 1.08), p(bot, out)], t => [w * (t < .15 ? .6 + t * 2.6 : 1) * (t > .55 ? 1 - ((t - .55) / .45) ** 2 * .85 : 1), r * (t > .6 ? 1 - (t - .6) * 1.6 : 1)], HAIR, { rows: 7, up: [Math.sin(a), 0, -Math.cos(a)], shade: p2 => .15 + (top - p2[1]) / (top - bot) * .7 }); };
for (let i = -5; i <= 5; i++) { const a = i / 5 * 1.38, e = Math.abs(i) / 5; lock(a, 1.80 - e * .02 + (i % 2 ? .03 : 0), 1.30 + e * .10 - (i % 2 ? .05 : 0), .07, .125, 1.1); }

// ---- Sakal ----
const beard = new Part('Elder_Beard', p => { const c = step(1.18, .8, p[1]) * .55; return { head: 1 - c, chest: c }; });
beard.tower([[.93, .10, .06, 0, .43], [1.03, .20, .105, 0, .42], [1.16, .30, .15, 0, .39], [1.29, .375, .195, 0, .335], [1.40, .435, .22, 0, .27], [1.48, .455, .19, 0, .21]], HAIR, { e: 2.3, seg: 26, shade: p => .85 - (p[1] - .9) / .6 * .7 });
const strand = (x, top, tip, w, z, x1) => beard.tube([[x, top, z], [lerp(x, x1, .3), lerp(top, tip, .35), z + .075], [lerp(x, x1, .75), lerp(top, tip, .75), z + .06], [x1, tip, z + .015]], t => [w * (t < .2 ? .7 + t * 1.5 : 1) * (t > .45 ? 1 - ((t - .45) / .55) ** 1.7 * .92 : 1), .06 * (t > .6 ? 1 - (t - .6) * 1.7 : 1)], HAIR, { rows: 8, shade: p => .08 + (top - p[1]) / (top - tip) * .8 });
strand(0, 1.36, .72, .125, .455, .015);
for (const s of [1, -1]) {
  strand(s * .14, 1.37, .83, .115, .425, s * .10);
  strand(s * .265, 1.40, .99, .105, .355, s * .20);
  strand(s * .375, 1.45, 1.13, .09, .245, s * .315);
  beard.tube([[s * .445, 1.60, .09], [s * .46, 1.50, .13], [s * .44, 1.38, .17], [s * .40, 1.24, .2]], t => [.09 * (1 - t * .4), .06 * (1 - t * .5)], HAIR, { rows: 8, up: [s, 0, .3], shade: p => .1 + (1.6 - p[1]) * 1.2 });
  // bıyık
  beard.tube([[s * .015, 1.455, .50], [s * .11, 1.462, .515], [s * .23, 1.405, .475], [s * .315, 1.29, .41]], t => [lerp(.052, .07, Math.sin(Math.min(1, t * 1.6) * Math.PI / 2)) * (t > .55 ? 1 - ((t - .55) / .45) ** 1.6 * .9 : 1), .05 * (1 - t * .5)], HAIR, { rows: 12, shade: (p, r) => r / 12 * .55 });
}
beard.blob([0, 1.375, .468], [.075, .026, .02], LEATHER, { seg: 12, rows: 6, shade: () => .7 }); // gülümseme

// ---- Gövde: uzun cübbe ----
const skirt = p => { const k = step(.56, .12, p[1]) * .7, l = step(-.22, .22, p[0]), up = step(.56, .78, p[1]);
  return { hips: (1 - k) * (1 - up), 'upperleg.l': k * l, 'upperleg.r': k * (1 - l), spine: up * (1 - step(.82, .98, p[1])), chest: up * step(.82, .98, p[1]) }; };
const body = new Part('Elder_Body', skirt);
const fold = (a, y) => 1 + .028 * Math.cos(a * 9) * step(.62, .15, y);
body.tower([[.105, .435, .395], [.12, .462, .42], [.22, .452, .408], [.36, .425, .383], [.52, .398, .355], [.66, .378, .325], [.80, .385, .32], [.95, .385, .31], [1.08, .35, .275], [1.18, .27, .225], [1.25, .19, .17]], ROBE, { seg: 36, wave: fold });
body.tower([[.095, .452, .412], [.10, .478, .438], [.165, .474, .432], [.18, .455, .412]], TRIM, { seg: 36, wave: fold, shade: p => .75 - (p[1] - .095) * 6 });
// önü açık, içten görünen krem gömlek ve şeritleri
body.tower([[.17, .125, .03, 0, .395], [.36, .105, .03, 0, .368], [.55, .085, .03, 0, .338], [.70, .075, .03, 0, .312], [.95, .10, .03, 0, .295], [1.12, .12, .03, 0, .25]], SHIRT, { e: 4, seg: 12 });
for (const s of [1, -1]) body.tube([[s * .145, .15, .405], [s * .122, .36, .385], [s * .10, .55, .355], [s * .09, .70, .33], [s * .115, .92, .315], [s * .14, 1.12, .262]], () => [.026, .024], TRIM, { rows: 14, seg: 8, e: 3 });
// halat kuşak, düğüm, uçları, kese
body.tower([[.625, .372, .33], [.635, .402, .36], [.665, .412, .37], [.695, .402, .358], [.705, .372, .328]], LEATHER, { seg: 32, shade: p => .8 - (p[1] - .625) * 8 });
body.blob([.0, .665, .382], [.062, .052, .04], TRIM, { e: 2.6 });
body.tube([[.02, .64, .39], [.045, .55, .405], [.04, .44, .415]], t => .02 + t * .008, TRIM, { rows: 6, seg: 8 });
body.tube([[-.02, .64, .39], [-.05, .57, .40], [-.06, .49, .41]], t => .02 + t * .008, TRIM, { rows: 6, seg: 8 });
body.blob([.33, .565, .215], [.09, .10, .07], LEATHER, { turn: [0, 50, 0], e: 2.7 });
body.blob([.335, .615, .22], [.097, .045, .078], WOOD, { turn: [0, 50, 0], e: 2.7 });
body.blob([.383, .59, .258], [.018, .018, .018], TRIM, { seg: 8, rows: 6 });

// ---- Omuz atkısı ----
const scarf = new Part('Elder_Shawl', bone('chest'));
const drape = a => 1 + .035 * Math.cos(a * 8);
scarf.tower([[.925, .43, .345], [.915, .455, .37], [.96, .452, .368], [1.04, .432, .35], [1.12, .385, .31], [1.19, .30, .25], [1.24, .22, .2]], SCARF, { seg: 32, e: 2.3, wave: drape, lift: (a, y) => y < 1 ? .035 * Math.cos(a * 8) + .05 * Math.abs(Math.cos(a)) : 0 });
scarf.tower([[1.125, .27, .23, 0, -.01], [1.14, .335, .29, 0, 0], [1.185, .365, .315, 0, 0], [1.235, .345, .295, 0, -.01], [1.265, .27, .24, 0, -.02]], SCARF, { seg: 28, wave: a => 1 + .03 * Math.sin(a * 5), shade: p => .6 - (p[1] - 1.12) * 4 });
for (const s of [1, -1]) scarf.blob([s * .045 + .13, 1.075, .345], [.05, .032, .02], LEAF, { turn: [0, 15, s * 35], seg: 10 });

// ---- Kollar ----
function arm(s, l) {
  const w = p => { const x = Math.abs(p[0]), a = step(.38, .53, x), h = step(.66, .74, x); return { ['upperarm.' + l]: 1 - a, ['lowerarm.' + l]: a * (1 - h), ['hand.' + l]: h }; };
  const part = new Part(s > 0 ? 'Elder_ArmLeft' : 'Elder_ArmRight', w);
  const ring = (x, r, rz = r, dy = 0) => Array.from({ length: 14 }, (_, i) => { const a = i / 14 * 2 * Math.PI; return [s * x, 1.107 + dy + Math.sin(a) * r, Math.cos(a) * rz]; });
  const sh = p => .45 - (p[1] - 1.107) * 2.6;
  part.grid([ring(.10, .10), ring(.15, .135), ring(.24, .142), ring(.36, .132), ring(.46, .13), ring(.57, .142, .142, -.008), ring(.665, .162, .16, -.018)], ROBE, sh);
  part.grid([ring(.655, .150, .15, -.018), ring(.66, .177, .175, -.018), ring(.71, .182, .18, -.02), ring(.715, .155, .155, -.02), ring(.69, .125, .125, -.02)], TRIM, sh);
  part.grid([ring(.63, .085), ring(.72, .082), ring(.76, .078)], SHIRT, sh);
  const hand = { weight: bone('hand.' + l) };
  part.blob([s * .845, 1.098, -.002], [.115, .092, .112], SKIN, { ...hand, e: 2.8, seg: 14, rows: 8 });
  part.blob([s * .815, 1.085, .115], [.058, .045, .045], SKIN, { ...hand, e: 2.4, turn: [0, s * -30, 0] });
  return part;
}

// ---- Ayaklar ----
function leg(s, l) {
  const x = s * .171, w = p => { const f = step(.24, .14, p[1]), t = step(.07, .14, p[2]) * f, u = step(.24, .36, p[1]); return { ['upperleg.' + l]: u, ['lowerleg.' + l]: (1 - u) * (1 - f), ['foot.' + l]: f - t, ['toes.' + l]: t }; };
  const part = new Part(s > 0 ? 'Elder_LegLeft' : 'Elder_LegRight', w);
  part.tower([[.03, .10, .11, x, -.01], [.12, .105, .115, x, -.01], [.25, .10, .105, x, 0], [.45, .11, .115, x, 0]], LEATHER, { seg: 14 });
  part.blob([x, .092, .08], [.122, .092, .2], LEATHER, { e: 2.6, seg: 14, rows: 8 });
  part.tower([[0, .118, .19, x, .08], [.012, .13, .205, x, .08], [.04, .13, .205, x, .08], [.05, .12, .195, x, .08]], WOOD, { e: 2.6, seg: 20, shade: () => .85 });
  return part;
}

// ---- Asa: dik çizilir, sonra sağ el yuvasının yönüne çevrilir ----
const staff = new Part('Elder_Staff', bone('handslot.r'));
staff.tube([[.0, -.62, 0], [.015, -.3, .01], [-.012, 0, 0], [.012, .35, -.01], [-.01, .75, .005], [.0, 1.0, 0], [.015, 1.17, .05], [.0, 1.27, .17], [.0, 1.22, .30], [.0, 1.10, .33], [.0, 1.03, .27]], t => .036 + .010 * Math.sin(t * 34) * .5 + (t < .03 ? -.01 : 0) + (t > .55 && t < .72 ? .012 : 0) - (t > .85 ? (t - .85) * .1 : 0), WOOD, { rows: 38, seg: 7, up: [1, 0, 0], shade: p => .7 - (p[1] + .6) / 1.9 * .65 });
staff.tower([[-.63, .038, .038], [-.62, .046, .046], [-.55, .046, .046], [-.54, .038, .038]], IRON, { seg: 10 });
staff.tower([[.80, .045, .045], [.81, .056, .056], [.85, .058, .058], [.89, .056, .056], [.90, .045, .045]], SCARF, { seg: 12 });
for (const [y, a, k] of [[1.00, 40, 1], [1.06, -130, .85], [.94, 165, .8]]) { const r = a * Math.PI / 180; staff.blob([Math.cos(r) * .085 * k, y + .035, Math.sin(r) * .085 * k], [.075 * k, .014, .036 * k], LEAF, { turn: [0, -a, 28], seg: 10, rows: 6 }); }
// kancadan sarkan fener
staff.tube([[0, 1.215, .305], [0, 1.09, .305], [0, .985, .305]], () => .009, IRON, { rows: 3, seg: 6, up: [1, 0, 0] });
staff.tower([[.905, .072, .072, 0, .305], [.93, .066, .066, 0, .305], [.965, .035, .035, 0, .305], [.985, .012, .012, 0, .305]], IRON, { seg: 10 });
staff.tower([[.745, .045, .045, 0, .305], [.765, .056, .056, 0, .305], [.83, .06, .06, 0, .305], [.905, .052, .052, 0, .305]], GLOW, { seg: 10, shade: p => .5 });
staff.tower([[.715, .05, .05, 0, .305], [.722, .068, .068, 0, .305], [.745, .066, .066, 0, .305], [.752, .05, .05, 0, .305]], IRON, { seg: 10 });
for (let i = 0; i < 4; i++) { const a = i * Math.PI / 2 + .785; staff.tube([[Math.cos(a) * .058, .745, .305 + Math.sin(a) * .058], [Math.cos(a) * .058, .91, .305 + Math.sin(a) * .058]], () => .009, IRON, { rows: 1, seg: 6, up: [Math.cos(a), 0, Math.sin(a)] }); }
const slot = [-.8831, 1.0493, 0], turn = ([x, y, z]) => [-x, z, y];
staff.v = staff.v.map(p => turn(p).map((c, i) => c + slot[i]));
staff.n = staff.n.map(turn);

const parts = [head, beard, body, scarf, arm(1, 'l'), arm(-1, 'r'), leg(1, 'l'), leg(-1, 'r'), staff];
for (const p of parts) p.w = p.w.map(w => { const s = Object.values(w).reduce((a, b) => a + b, 0); return Object.fromEntries(Object.entries(w).map(([k, v]) => [k, v / s])); });
palette(path.join(outDir, 'village_elder_texture.png'), palettes);
rig(template, parts, path.join(outDir, 'VillageElder.fbx'), 'village_elder_texture.png', 'village_elder');
console.log(parts.map(p => `${p.name} ${p.v.length}v ${p.tri.length}t`).join('\n'), '\ntoplam', parts.reduce((s, p) => s + p.tri.length, 0));
