// Köylülerin ortak parçaları: baş, yüz, saç, gövde, kol, bacak ve ele tutulan eşya.
const { Part, step, lerp } = require('./shapes');
const bone = b => () => ({ [b]: 1 });
const HEAD = [[1.17, .20, .17], [1.21, .34, .30], [1.29, .425, .385], [1.42, .468, .43], [1.58, .478, .445], [1.74, .468, .44], [1.88, .43, .405], [1.98, .36, .34], [2.05, .26, .245], [2.09, .13, .12]];

/** rows profilinin y yüksekliğindeki [rx, rz] değeri */
function radius(rows, y) {
  let i = 0; while (i < rows.length - 2 && rows[i + 1][0] < y) i++;
  const [a, b] = [rows[i], rows[i + 1]], t = Math.min(1, Math.max(0, (y - a[0]) / (b[0] - a[0])));
  return [lerp(a[1], b[1], t), lerp(a[2], b[2], t)];
}
/** Gövde yüzeyinde nokta. side: 1 ön, -1 arka; off: yüzeyden uzaklık */
function surface(rows, x, y, off = 0, side = 1, e = 2.4) {
  const [rx, rz] = radius(rows, y), k = Math.min(.999, Math.abs(x) / (rx + off));
  return [x, y, side * (rz + off) * (1 - k ** e) ** (1 / e)];
}
/** Gövdeyi saran kalın kumaş (önlük, cep, askılık): list [y, yarım genişlik, uzaklık, x=0] */
function panel(part, rows, list, color, o = {}) {
  const n = o.n || 8, side = o.side || 1, thick = o.thick || .03;
  const rings = list.map(([y, w, off, cx = 0]) => {
    const line = d => Array.from({ length: n + 1 }, (_, i) => surface(rows, cx + lerp(-w, w, i / n), y, d, side));
    return [...line(off), ...line(off - thick).reverse()];
  });
  const ys = list.map(l => l[0]), lo = Math.min(...ys), hi = Math.max(...ys);
  return part.grid(rings, color, o.shade || (p => .8 - (p[1] - lo) / (hi - lo) * .65), o);
}
/** Gövdeyi çepeçevre saran bant (kemer, çizgi) */
function band(part, rows, y0, y1, off, color, o = {}) {
  const r = (y, d) => { const [a, b] = radius(rows, y); return [y, a + d, b + d]; };
  return part.tower([r(y0, -.02), r(y0 + .004, off), r(y1 - .004, off), r(y1, -.02)], color, { seg: 24, shade: p => .7 - (p[1] - y0) / (y1 - y0) * .5, ...o });
}

function head(name, c, o = {}) {
  const p = new Part(name + '_Head', bone('head')), ns = o.nose || .07, fem = o.lashes;
  p.tower(HEAD, c.skin, { e: 2.5, seg: 24, shade: q => .75 - (q[1] - 1.2) / .9 * .7 });
  p.blob([0, 1.53, .465 + ns * .3], [ns, ns * .85, ns], c.blush, { seg: 12, rows: 7, shade: () => .3 });
  for (const s of [1, -1]) {
    p.blob([s * .495, 1.56, 0], [.065, .11, .09], c.skin, { seg: 10, rows: 6, turn: [0, 0, s * -8] });
    p.blob([s * .535, 1.56, .02], [.03, .06, .05], c.blush, { seg: 8, rows: 5 });
    p.blob([s * .165, 1.62, .432], fem ? [.053, .086, .03] : [.047, .078, .03], c.eye, { seg: 12, rows: 7 });
    p.blob([s * .150, 1.652, .459], [.015, .021, .008], c.white, { seg: 8, rows: 5, shade: () => 0 });
    p.blob([s * .285, 1.49, .388], [.072, .046, .032], c.blush, { turn: [0, s * 32, 0], seg: 10, rows: 6, shade: () => .35 });
    if (fem) p.tube([[s * .13, 1.705, .452], [s * .195, 1.70, .448], [s * .25, 1.655, .432], [s * .285, 1.665, .422]], t => .016 * (1 - t * .5), c.eye, { rows: 6, seg: 6 });
    const b = o.brow || .034; // kaş; tilt: + ise içe doğru çatık
    p.tube([[s * .075, 1.775 - (o.tilt || 0), .452], [s * .17, 1.80, .462], [s * .275, 1.765 + (o.tilt || 0) * .5, .425]], t => [b * (.55 + .45 * Math.sin(t * Math.PI)), b * .8], c.hair, { rows: 6, seg: 8 });
  }
  if (o.smile !== false) p.tube([[-.10, 1.405, .422], [-.05, 1.378, .436], [0, 1.37, .44], [.05, 1.378, .436], [.10, 1.405, .422]], t => .008 + .010 * Math.sin(t * Math.PI), c.mouth, { rows: 8, seg: 6, shade: () => .6 });
  return p;
}
/** Arkaya kaydırılmış kabuk: önde alın çizgisini kendisi oluşturur */
function hairCap(p, color, o = {}) {
  const low = o.low || 1.36, top = o.top || 2.12, k = o.k || 1.05, z = o.z || -.075;
  const rows = [[low, .40, .36], [low + .06, .462, .43], [1.58, .478, .45], [1.74, .47, .445], [1.88, .435, .41], [1.99, .36, .345], [top - .03, .24, .23], [top, .10, .10]];
  if (o.cut) { const i = rows.findIndex(r => r[0] > o.cut), [a, b] = radius(rows, o.cut); rows.splice(i, 0, [o.cut, a, b], [o.cut + .025, a, b]); }
  // cut: bu yükseklikten yukarısı şapkanın içinde kalsın diye daralır
  p.tower(rows.map(([y, a, b]) => y > (o.cut || 9) ? [y, a * .86, b * .86, 0, z * .3] : [y, a * k, b * k, 0, z]), color, { e: 2.5, seg: 26, wave: a => 1 + .016 * Math.cos(a * 11), shade: q => .85 - (q[1] - low) / (top - low) * .75 });
}
/** Uca doğru incelen tutam */
const lock = (p, pts, w, d, color, o = {}) => p.tube(pts, t => [w * (t < .2 ? .7 + t * 1.5 : 1) * (t > .5 ? 1 - ((t - .5) / .5) ** 1.8 * .88 : 1), d * (t > .6 ? 1 - (t - .6) * 1.6 : 1)], color, { rows: 7, seg: 8, ...o });
/** Kulaktan kulağa sakal; len: çenenin altına inen boy */
function beard(name, color, len, o = {}) {
  const p = new Part(name + '_Beard', q => { const c = step(1.18, .85, q[1]) * .5; return { head: 1 - c, chest: c }; }), b = 1.20 - len;
  p.tower([[b, .12, .07, 0, .385], [b + len * .35, .24, .13, 0, .37], [1.21, .335, .175, 0, .33], [1.30, .40, .205, 0, .295], [1.40, .445, .215, 0, .25], [1.47, .455, .18, 0, .2]], color, { e: 2.4, seg: 24, wave: a => 1 + .022 * Math.cos(a * 13), shade: q => .85 - (q[1] - b) / (1.5 - b) * .7 });
  for (const s of [1, -1]) {
    p.tube([[s * .455, 1.66, .06], [s * .468, 1.54, .11], [s * .445, 1.42, .15], [s * .40, 1.28, .19]], t => [.085, .05], color, { rows: 6, up: [s, 0, .3] });
    if (o.moustache !== false) moustache(p, s, color, o.m || 1);
    for (const [x, tip] of o.tips || []) lock(p, [[s * x, 1.33, .47 - x * .28], [s * x * .95, 1.24, .51 - x * .3], [s * x * .8, lerp(1.24, tip, .6), .49 - x * .3], [s * x * .6, tip, .42 - x * .2]], .10, .05, color, { shade: q => .1 + (1.33 - q[1]) / (1.33 - tip) * .8 });
  }
  p.blob([0, 1.385, .468], [.07, .024, .02], o.mouth, { seg: 10, rows: 6, shade: () => .7 });
  return p;
}
function moustache(p, s, color, k = 1, curl = 0) {
  p.tube([[s * .012, 1.455, .485], [s * .10, 1.462, .505], [s * .21, 1.415, .475], [s * .29, 1.36 + curl, .42], ...(curl ? [[s * .315, 1.44 + curl, .41]] : [])], t => [lerp(.045, .06, Math.sin(Math.min(1, t * 1.6) * 1.57)) * k * (t > .55 ? 1 - ((t - .55) / .45) ** 1.6 * .8 : 1), .045 * (1 - t * .4)], color, { rows: 9, shade: (_, r) => .1 + r / 9 * .5 });
}

/** Gövdenin kemik ağırlığı; hem pantolon hem uzun etek için */
const torso = q => {
  const k = step(.56, .12, q[1]) * .7, l = step(-.22, .22, q[0]), up = step(.56, .78, q[1]), c = step(.82, .98, q[1]);
  return { hips: (1 - k) * (1 - up), 'upperleg.l': k * l, 'upperleg.r': k * (1 - l), spine: up * (1 - c), chest: up * c };
};
/** roll: kolun bittiği x; bare: kolsuz; stripes: ekose bant rengi */
function arm(name, s, c, o = {}) {
  const l = s > 0 ? 'l' : 'r', end = o.roll || .60, r = o.r || .132;
  const w = q => { const x = Math.abs(q[0]), a = step(.38, .53, x), h = step(.68, .76, x); return { ['upperarm.' + l]: 1 - a, ['lowerarm.' + l]: a * (1 - h), ['hand.' + l]: h }; };
  const p = new Part(name + (s > 0 ? '_ArmLeft' : '_ArmRight'), w), sh = q => .45 - (q[1] - 1.107) * 2.6;
  const ring = (x, a, dy = 0) => Array.from({ length: 14 }, (_, i) => { const t = i / 14 * 2 * Math.PI; return [s * x, 1.107 + dy + Math.sin(t) * a, Math.cos(t) * a]; });
  p.grid([ring(.10, r * .75), ring(.15, r), ring(.24, r * 1.07), ring(.34, r), ring(Math.max(.36, end - .04), r * .97), ring(end, r * .97)], c.sleeve, sh);
  p.grid([ring(end - .03, r * .9), ring(end - .025, r * 1.13), ring(end + .035, r * 1.13), ring(end + .045, r * .85)], c.cuff, sh);
  p.grid([ring(end - .02, .092), ring(lerp(end, .76, .4), (o.fore || .094)), ring(.79, .082)], c.skin, sh);
  for (const x of o.stripes || []) p.grid([ring(x - .022, r * .8), ring(x - .02, r * 1.09), ring(x + .02, r * 1.09), ring(x + .022, r * .8)], c.stripe, sh);
  if (o.glove) { p.grid([ring(.60, .09), ring(.605, .135), ring(.65, .135), ring(.73, .108), ring(.78, .10)], c.glove, sh); p.grid([ring(.60, .10), ring(.602, .146), ring(.635, .146), ring(.64, .10)], c.gloveTrim, sh); }
  const hand = { weight: bone('hand.' + l) }, hc = o.glove ? c.glove : c.skin;
  p.blob([s * .845, 1.098, -.002], [.112, .09, .108], hc, { ...hand, e: 2.8, seg: 12, rows: 7 });
  p.blob([s * .815, 1.085, .112], [.056, .044, .045], hc, { ...hand, e: 2.4, seg: 10, rows: 6, turn: [0, s * -30, 0] });
  return p;
}
function leg(name, s, c, o = {}) {
  const x = s * .171, l = s > 0 ? 'l' : 'r', r = o.r || .15, top = o.boot || .24, br = Math.max(.128, r * lerp(.88, 1, step(.16, .32, top)) + .006);
  const w = q => { const f = step(.24, .14, q[1]), t = step(.07, .14, q[2]) * f, u = step(.22, .36, q[1]); return { ['upperleg.' + l]: u, ['lowerleg.' + l]: (1 - u) * (1 - f), ['foot.' + l]: f - t, ['toes.' + l]: t }; };
  const p = new Part(name + (s > 0 ? '_LegLeft' : '_LegRight'), w);
  p.tower([[top - .06, r * .7, r * .7, x], [top - .02, r * .86, r * .88, x], [Math.max(.30, top + .04), r * .97, r, x], [.42, r * 1.05, r * 1.1, x], [.52, r * 1.0, r * 1.05, x]], c.pants, { seg: 16, shade: q => .9 - q[1] * 1.3 });
  p.tower([[.03, .105, .115, x, -.01], [.12, .115, .125, x, -.01], [top - .01, br, br + .006, x, 0], [top, br - .02, br - .02, x, 0]], c.boot, { seg: 14 });
  p.tower([[top - .035, br - .02, br - .02, x], [top - .032, br + .016, br + .02, x], [top + .012, br + .018, br + .022, x], [top + .016, br - .02, br - .02, x]], c.bootTrim, { seg: 14 });
  p.blob([x, .092, .08], [.125, .095, .2], c.boot, { e: 2.6, seg: 14, rows: 7 });
  p.tower([[0, .118, .19, x, .08], [.012, .132, .207, x, .08], [.04, .132, .207, x, .08], [.05, .12, .195, x, .08]], c.sole, { e: 2.6, seg: 18, shade: () => .85 });
  return p;
}
/** Dik çizilen eşyayı (y yukarı, +x keskin yön) el yuvasına oturtur. hang: elden sarkan eşya (sepet) */
function held(name, s, draw, hang) {
  const l = s > 0 ? 'l' : 'r', p = new Part(name, bone('handslot.' + l)); draw(p);
  const a = hang * Math.PI / 180, C = Math.cos(a), S = Math.sin(a);
  const turn = hang !== undefined ? ([x, y, z]) => [s * (C * x * s - S * y), S * x * s + C * y, z] : s < 0 ? ([x, y, z]) => [-x, z, y] : ([x, y, z]) => [x, -z, y];
  p.v = p.v.map(turn).map(([x, y, z]) => [x + s * .8831, y + 1.0493, z]); p.n = p.n.map(turn);
  return p;
}
const normalize = parts => parts.forEach(p => { p.w = p.w.map(w => { const t = Object.values(w).reduce((a, b) => a + b, 0); return Object.fromEntries(Object.entries(w).filter(([, v]) => v > 0).map(([k, v]) => [k, v / t])); }); });
module.exports = { bone, HEAD, radius, surface, panel, band, head, hairCap, lock, beard, moustache, torso, arm, leg, held, normalize };
