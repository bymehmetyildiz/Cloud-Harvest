// Küçük ikili FBX 7.4 okuyucu/yazıcı ve KayKit iskeletine model bağlama.
const fs = require('fs'), zlib = require('zlib');

function read(file) {
  const b = fs.readFileSync(file);
  if (b.readUInt32LE(23) >= 7500) throw new Error('Yalnızca FBX 7.4 desteklenir');
  let o = 27;
  const one = {
    Y: () => (o += 2, b.readInt16LE(o - 2)), C: () => b[o++], I: () => (o += 4, b.readInt32LE(o - 4)),
    F: () => (o += 4, b.readFloatLE(o - 4)), D: () => (o += 8, b.readDoubleLE(o - 8)), L: () => (o += 8, b.readBigInt64LE(o - 8)),
  };
  function node() {
    const end = b.readUInt32LE(o), count = b.readUInt32LE(o + 4), nl = b[o + 12];
    const name = b.toString('latin1', o + 13, o + 13 + nl);
    o += 13 + nl;
    if (!end) return null;
    const props = [], kids = [];
    for (let i = 0; i < count; i++) {
      const t = String.fromCharCode(b[o++]);
      if (one[t]) props.push({ t, v: one[t]() });
      else if (t === 'S' || t === 'R') {
        const l = b.readUInt32LE(o); o += 4;
        props.push({ t, v: t === 'S' ? b.toString('latin1', o, o + l) : Buffer.from(b.subarray(o, o + l)) }); o += l;
      } else {
        const n = b.readUInt32LE(o), enc = b.readUInt32LE(o + 4), len = b.readUInt32LE(o + 8); o += 12;
        let d = b.subarray(o, o + len); o += len;
        if (enc) d = zlib.inflateSync(d);
        const get = { d: i => d.readDoubleLE(i * 8), f: i => d.readFloatLE(i * 4), i: i => d.readInt32LE(i * 4), l: i => d.readBigInt64LE(i * 8), b: i => d[i] }[t];
        props.push({ t, v: Array.from({ length: n }, (_, i) => get(i)) });
      }
    }
    while (o < end) { const k = node(); if (!k) break; kids.push(k); }
    o = end;
    return { name, props, kids };
  }
  const top = [];
  for (let n; (n = node());) top.push(n);
  return { top, footId: Buffer.from(b.subarray(o, o + 16)), magic: Buffer.from(b.subarray(b.length - 16)) };
}

function write(file, doc) {
  const out = []; let o = 0;
  const put = x => { out.push(x); o += x.length; };
  const num = (n, m, v) => { const x = Buffer.alloc(n); x[m](v); return x; };
  const u32 = v => num(4, 'writeUInt32LE', v);
  const enc = p => {
    const h = Buffer.from(p.t, 'latin1');
    const s = { Y: [2, 'writeInt16LE'], C: [1, 'writeUInt8'], I: [4, 'writeInt32LE'], F: [4, 'writeFloatLE'], D: [8, 'writeDoubleLE'], L: [8, 'writeBigInt64LE'] }[p.t];
    if (s) return Buffer.concat([h, num(s[0], s[1], p.v)]);
    if (p.t === 'S' || p.t === 'R') { const d = p.t === 'S' ? Buffer.from(p.v, 'latin1') : p.v; return Buffer.concat([h, u32(d.length), d]); }
    const [z, m] = { d: [8, 'writeDoubleLE'], f: [4, 'writeFloatLE'], i: [4, 'writeInt32LE'], l: [8, 'writeBigInt64LE'], b: [1, 'writeUInt8'] }[p.t];
    const d = Buffer.alloc(p.v.length * z); p.v.forEach((v, i) => d[m](v, i * z));
    const c = zlib.deflateSync(d);
    return Buffer.concat([h, u32(p.v.length), u32(1), u32(c.length), c]);
  };
  function node(n) {
    const props = Buffer.concat(n.props.map(enc)), head = Buffer.alloc(13 + n.name.length);
    head.writeUInt32LE(n.props.length, 4); head.writeUInt32LE(props.length, 8); head[12] = n.name.length; head.write(n.name, 13, 'latin1');
    put(head); put(props);
    if (n.kids.length || !n.props.length) { n.kids.forEach(node); put(Buffer.alloc(13)); }
    head.writeUInt32LE(o, 0);
  }
  const h = Buffer.alloc(27); h.write('Kaydara FBX Binary  \0\x1a\0', 'latin1'); h.writeUInt32LE(7400, 23); put(h);
  doc.top.forEach(node);
  put(Buffer.alloc(13)); put(doc.footId); put(Buffer.alloc(16 - o % 16)); put(Buffer.alloc(4)); put(u32(7400)); put(Buffer.alloc(120)); put(doc.magic);
  fs.writeFileSync(file, Buffer.concat(out));
}

const clone = n => ({ name: n.name, props: n.props.map(p => ({ t: p.t, v: Array.isArray(p.v) ? p.v.slice() : p.v })), kids: n.kids.map(clone) });
const kid = (n, name) => n.kids.find(k => k.name === name);
const label = n => n.props[1].v.split('\0')[0];
const rename = (n, s) => { n.props[1].v = s + '\0' + n.props[1].v.split('\0')[1]; };

/** template'in iskeletini aynen alır, eski modelleri atar, parts'ı bağlar.
 *  part: { name, v:[[x,y,z]], n:[[..]], uv:[[u,v]], tri:[[a,b,c]], w:[{kemik:ağırlık}] } */
function rig(template, parts, out, textureFile, materialName) {
  const doc = read(template), obj = doc.top.find(t => t.name === 'Objects'), con = doc.top.find(t => t.name === 'Connections');
  const byId = new Map(obj.kids.map(k => [k.props[0].v, k]));
  const children = id => con.kids.filter(c => c.props[2].v === id).map(c => byId.get(c.props[1].v));
  const kindOf = n => n.props[2] && n.props[2].v;
  const meshes = obj.kids.filter(k => k.name === 'Model' && kindOf(k) === 'Mesh');
  const model0 = meshes[0], geo0 = children(model0.props[0].v).find(k => k.name === 'Geometry');
  const skin0 = children(geo0.props[0].v).find(k => k.name === 'Deformer'), pose0 = obj.kids.find(k => k.name === 'Pose' && kid(k, 'PoseNode') && k.kids.some(p => p.name === 'PoseNode' && kid(p, 'Node').props[0].v === model0.props[0].v));
  const clusters = new Map(), boneId = new Map();
  for (const s of obj.kids.filter(k => k.name === 'Deformer' && kindOf(k) === 'Cluster')) {
    const bone = children(s.props[0].v).find(k => k.name === 'Model');
    if (!clusters.has(label(bone))) { clusters.set(label(bone), s); boneId.set(label(bone), bone.props[0].v); }
  }
  const parent = con.kids.filter(c => c.props[1].v === model0.props[0].v && c.props[0].v === 'OO').map(c => c.props[2].v);
  const material = obj.kids.find(k => k.name === 'Material');
  const gone = new Set(obj.kids.filter(k => ['Geometry', 'Deformer', 'Pose'].includes(k.name) || meshes.includes(k)).map(k => k.props[0].v));
  obj.kids = obj.kids.filter(k => !gone.has(k.props[0].v));
  con.kids = con.kids.filter(c => !gone.has(c.props[1].v) && !gone.has(c.props[2].v));

  let next = 1000000001n;
  const link = (a, b) => con.kids.push({ name: 'C', props: [{ t: 'S', v: 'OO' }, { t: 'L', v: a }, { t: 'L', v: b }], kids: [] });
  const add = (src, name) => { const n = clone(src); n.props[0].v = next++; rename(n, name); obj.kids.push(n); return n; };
  for (const p of parts) {
    const geo = add(geo0, p.name), model = add(model0, p.name), skin = add(skin0, p.name);
    const gid = geo.props[0].v, mid = model.props[0].v;
    geo.kids = geo.kids.filter(k => k.name !== 'Edges');
    kid(geo, 'Vertices').props[0].v = p.v.flat();
    kid(geo, 'PolygonVertexIndex').props[0].v = p.tri.flatMap(([a, b, c]) => [a, b, -c - 1]);
    kid(kid(geo, 'LayerElementNormal'), 'Normals').props[0].v = p.tri.flat().flatMap(i => p.n[i]);
    const uv = kid(geo, 'LayerElementUV');
    kid(uv, 'UV').props[0].v = p.uv.flat();
    kid(uv, 'UVIndex').props[0].v = p.tri.flat();
    parent.forEach(id => link(mid, id)); link(gid, mid); link(material.props[0].v, mid); link(skin.props[0].v, gid);
    for (const [bone, src] of clusters) {
      const idx = [], val = [];
      p.w.forEach((w, i) => { if (w[bone] > 0.001) { idx.push(i); val.push(w[bone]); } });
      const c = add(src, bone);
      c.kids = c.kids.filter(k => k.name !== 'Indexes' && k.name !== 'Weights');
      if (idx.length) c.kids.splice(2, 0, { name: 'Indexes', props: [{ t: 'i', v: idx }], kids: [] }, { name: 'Weights', props: [{ t: 'd', v: val }], kids: [] });
      link(c.props[0].v, skin.props[0].v); link(boneId.get(bone), c.props[0].v);
    }
    const pose = add(pose0, p.name);
    for (const q of pose.kids.filter(k => k.name === 'PoseNode')) { const n = kid(q, 'Node').props[0]; if (n.v === model0.props[0].v) n.v = mid; }
  }
  rename(material, materialName);
  const tex = obj.kids.find(k => k.name === 'Texture'), vid = obj.kids.find(k => k.name === 'Video');
  rename(vid, textureFile);
  kid(tex, 'Media').props[0].v = vid.props[1].v;
  for (const n of ['FileName', 'RelativeFilename']) kid(tex, n).props[0].v = textureFile;
  for (const n of ['Filename', 'RelativeFilename']) kid(vid, n).props[0].v = textureFile;
  (function paths(n) { n.kids.forEach(k => { k.props.forEach(q => { if (n !== vid && k.name === 'P' && q.t === 'S' && /^[A-Z]:\\/.test(q.v)) q.v = textureFile; }); paths(k); }); })({ kids: [vid, tex] });
  for (const t of doc.top.find(t => t.name === 'Definitions').kids.filter(k => k.name === 'ObjectType'))
    if (t.props[0].v !== 'GlobalSettings') kid(t, 'Count').props[0].v = obj.kids.filter(k => k.name === t.props[0].v).length;
  kid(doc.top.find(t => t.name === 'Definitions'), 'Count').props[0].v = obj.kids.length + 1;
  write(out, doc);
}
module.exports = { read, write, rig };
