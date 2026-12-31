// Yumuşak, köşeleri yuvarlatılmış temel şekiller ve renk paleti dokusu.
const fs = require('fs'), zlib = require('zlib');
const add = (a, b) => a.map((v, i) => v + b[i]), sub = (a, b) => a.map((v, i) => v - b[i]), mul = (a, k) => a.map(v => v * k);
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const len = a => Math.hypot(...a), norm = a => mul(a, 1 / (len(a) || 1)), lerp = (a, b, t) => a + (b - a) * t;
const step = (a, b, x) => { const t = Math.min(1, Math.max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t); };
const COLS = 8, ROWS = 4;

class Part {
  constructor(name, weight) { this.name = name; this.weight = weight; this.v = []; this.n = []; this.uv = []; this.tri = []; this.w = []; }

  /** rings: aynı uzunlukta nokta halkaları (dıştan bakınca saat yönü tersine). shade(p,ring) → 0 açık … 1 koyu */
  grid(rings, color, shade, o = {}) {
    const base = this.v.length, m = rings[0].length, pts = rings.flat(), tri = [];
    const id = (r, i) => r * m + (i % m);
    for (let r = 0; r + 1 < rings.length; r++) for (let i = 0; i < m; i++) tri.push([id(r, i), id(r, i + 1), id(r + 1, i + 1)], [id(r, i), id(r + 1, i + 1), id(r + 1, i)]);
    const cap = (r, flip) => { const c = pts.length; pts.push(mul(rings[r].reduce(add), 1 / m)); for (let i = 0; i < m; i++) tri.push(flip ? [c, id(r, i + 1), id(r, i)] : [c, id(r, i), id(r, i + 1)]); };
    if (o.start !== false) cap(0, true);
    if (o.end !== false) cap(rings.length - 1, false);
    // hacim negatifse yönü çevir
    const vol = tri.reduce((s, [a, b, c]) => s + pts[a].reduce((q, x, i) => q + x * cross(pts[b], pts[c])[i], 0), 0);
    if ((vol < 0) !== !!o.inside) tri.forEach(t => t.reverse());
    const nn = pts.map(() => [0, 0, 0]);
    for (const t of tri) { const f = cross(sub(pts[t[1]], pts[t[0]]), sub(pts[t[2]], pts[t[0]])); t.forEach(i => { nn[i] = add(nn[i], f); }); }
    const cx = color % COLS, cy = Math.floor(color / COLS);
    pts.forEach((p, i) => {
      const s = Math.min(1, Math.max(0, shade(p, Math.floor(i / m)))) * 0.88 + 0.06;
      this.v.push(p); this.n.push(norm(nn[i])); this.uv.push([(cx + 0.5) / COLS, 1 - (cy + s) / ROWS]); this.w.push((o.weight || this.weight)(p));
    });
    tri.forEach(t => { if (len(cross(sub(pts[t[1]], pts[t[0]]), sub(pts[t[2]], pts[t[0]]))) > 1e-9) this.tri.push(t.map(i => i + base)); });
    return this;
  }
  /** Dikey gövde: rows [y, rx, rz, cx=0, cz=0]; e: 2 elips, 3-4 köşeli */
  tower(rows, color, o = {}) {
    const seg = o.seg || 24, e = o.e || 2.4, y0 = rows[0][0], y1 = rows[rows.length - 1][0];
    const rings = rows.map(([y, rx, rz, cx = 0, cz = 0]) => Array.from({ length: seg }, (_, i) => {
      const a = i / seg * 2 * Math.PI, c = Math.cos(a), s = Math.sin(a), k = o.wave ? o.wave(a, y) : 1;
      return [cx + Math.sign(c) * Math.abs(c) ** (2 / e) * rx * k, y + (o.lift ? o.lift(a, y) : 0), cz + Math.sign(s) * Math.abs(s) ** (2 / e) * rz * k];
    }));
    return this.grid(rings, color, o.shade || (p => 1 - (p[1] - Math.min(y0, y1)) / Math.abs(y1 - y0)), o);
  }
  /** Yuvarlatılmış kutu/küre; turn: [x,y,z] derece */
  blob(c, r, color, o = {}) {
    const seg = o.seg || 12, rows = o.rows || 7, e = o.e || 2, R = euler(o.turn || [0, 0, 0]), pw = (x) => Math.sign(x) * Math.abs(x) ** (2 / e);
    const rings = [];
    for (let j = 1; j < rows; j++) { const f = -Math.PI / 2 + j / rows * Math.PI; rings.push(Array.from({ length: seg }, (_, i) => { const a = i / seg * 2 * Math.PI; return add(c, R([pw(Math.cos(f)) * pw(Math.cos(a)) * r[0], pw(Math.sin(f)) * r[1], pw(Math.cos(f)) * pw(Math.sin(a)) * r[2]])); })); }
    const h = r[1];
    // kutuplar düz kalmasın: uç halkaları küçült
    const g = this.grid([rings[0].map(p => add(mul(sub(p, add(c, R([0, -r[1], 0]))), 0.35), add(c, R([0, -r[1], 0])))), ...rings, rings[rings.length - 1].map(p => add(mul(sub(p, add(c, R([0, r[1], 0]))), 0.35), add(c, R([0, r[1], 0]))))], color, o.shade || (p => 0.5 - (p[1] - c[1]) / h * 0.4), o);
    return g;
  }
  /** Eğri boyunca tüp: pts [[x,y,z]], rad(t) → [genişlik, kalınlık]; up: kalınlık yönü */
  tube(pts, rad, color, o = {}) {
    const seg = o.seg || 8, n = o.rows || 10, up0 = o.up || [0, 0, 1], e = o.e || 2.2, C = curve(pts), rings = [];
    for (let j = 0; j <= n; j++) {
      const t = j / n, p = C(t), d = norm(sub(C(Math.min(1, t + 0.01)), C(Math.max(0, t - 0.01))));
      const side = norm(cross(d, up0)), up = norm(cross(side, d)), [a, b] = pair(rad(t));
      rings.push(Array.from({ length: seg }, (_, i) => { const q = i / seg * 2 * Math.PI, c = Math.cos(q), s = Math.sin(q); return add(p, add(mul(side, Math.sign(c) * Math.abs(c) ** (2 / e) * a), mul(up, Math.sign(s) * Math.abs(s) ** (2 / e) * b))); }));
    }
    return this.grid(rings, color, o.shade || ((p, r) => 0.1 + 0.75 * r / n), o);
  }
}
const pair = r => Array.isArray(r) ? r : [r, r];
function euler(d) { const [x, y, z] = d.map(v => v * Math.PI / 180); return ([a, b, c]) => { [b, c] = [b * Math.cos(x) - c * Math.sin(x), b * Math.sin(x) + c * Math.cos(x)]; [a, c] = [a * Math.cos(y) + c * Math.sin(y), -a * Math.sin(y) + c * Math.cos(y)]; [a, b] = [a * Math.cos(z) - b * Math.sin(z), a * Math.sin(z) + b * Math.cos(z)]; return [a, b, c]; }; }
function curve(p) { // Catmull-Rom
  return t => { const n = p.length - 1, f = Math.min(n - 1e-6, t * n), i = Math.floor(f), u = f - i, q = k => p[k] || (k < 0 ? sub(mul(p[0], 2), p[1]) : sub(mul(p[n], 2), p[n - 1]));
    return [0, 1, 2].map(a => { const [A, B, C, D] = [q(i - 1)[a], q(i)[a], q(i + 1)[a], q(i + 2)[a]]; return 0.5 * (2 * B + (C - A) * u + (2 * A - 5 * B + 4 * C - D) * u * u + (3 * B - A - 3 * C + D) * u ** 3); }); };
}

/** colors: ['#açık','#orta','#koyu'] listesi → KayKit düzeninde 8x4 renk geçişli PNG */
function palette(file, colors, size = 1024) {
  const hex = h => [1, 3, 5].map(i => parseInt(h.substr(i, 2), 16)), raw = Buffer.alloc((size * 3 + 1) * size);
  for (let y = 0; y < size; y++) for (let x = 0; x < size; x++) {
    const c = colors[Math.floor(y / (size / ROWS)) * COLS + Math.floor(x / (size / COLS))] || ['#888888', '#888888', '#888888'];
    const t = (y % (size / ROWS)) / (size / ROWS) * 2, k = Math.min(1, Math.floor(t)), a = hex(c[k]), b = hex(c[k + 1]);
    for (let i = 0; i < 3; i++) raw[y * (size * 3 + 1) + 1 + x * 3 + i] = Math.round(lerp(a[i], b[i], t - k));
  }
  const table = Array.from({ length: 256 }, (_, n) => { for (let k = 0; k < 8; k++) n = n & 1 ? 0xedb88320 ^ (n >>> 1) : n >>> 1; return n >>> 0; });
  const chunk = (t, d) => { const x = Buffer.concat([Buffer.from(t), d]); let c = 0xffffffff; for (const b of x) c = table[(c ^ b) & 255] ^ (c >>> 8); const o = Buffer.alloc(x.length + 8); o.writeUInt32BE(d.length, 0); x.copy(o, 4); o.writeUInt32BE((c ^ 0xffffffff) >>> 0, x.length + 4); return o; };
  const h = Buffer.alloc(13); h.writeUInt32BE(size, 0); h.writeUInt32BE(size, 4); h[8] = 8; h[9] = 2;
  fs.writeFileSync(file, Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', h), chunk('IDAT', zlib.deflateSync(raw, { level: 9 })), chunk('IEND', Buffer.alloc(0))]));
}
module.exports = { Part, palette, step, lerp, curve };
