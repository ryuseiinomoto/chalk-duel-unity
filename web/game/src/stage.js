'use strict';
// 描画の準備（three.js の場面・光・輪郭）と床の黒板
// ================= 描画の準備 =================
const glCanvas = document.getElementById('gl'), ui = document.getElementById('ui'), ui2d = ui.getContext('2d');
let u = ui2d;
const renderer = new THREE.WebGLRenderer({ canvas: glCanvas, antialias: true });
renderer.setPixelRatio(Math.min(devicePixelRatio || 1, 2));
const scene = new THREE.Scene();
scene.background = new THREE.Color(0x14261d);
scene.fog = new THREE.Fog(0x14261d, 30, 70);
const camera = new THREE.PerspectiveCamera(60, 1, 0.1, 200);
let SW = 1, SH = 1, UDPR = 1;
function resize() {
  const r = glCanvas.getBoundingClientRect(); SW = Math.max(1, r.width); SH = Math.max(1, r.height);
  renderer.setSize(SW, SH, false); camera.aspect = SW / SH;
  // 縦向き（スマホを立てて持つ）は横がせまいので、縦の視野を少し広げて横を見えるようにする（横向き・PCは今までどおり60度）
  camera.fov = SW < SH ? clamp(2 * Math.atan(Math.tan(26 * Math.PI / 180) * SH / SW) * 180 / Math.PI, 60, 80) : 60; camera.updateProjectionMatrix();
  UDPR = Math.min(devicePixelRatio || 1, 2); ui.width = SW * UDPR; ui.height = SH * UDPR;
}
addEventListener('resize', resize);

scene.add(new THREE.HemisphereLight(0xffffff, 0x2a4a3a, 0.75));
const sun = new THREE.DirectionalLight(0xffffff, 0.7); sun.position.set(8, 20, 6); scene.add(sun);

// トゥーン調の3段階グラデーション
const gradMap = new THREE.DataTexture(new Uint8Array([90, 170, 255]), 3, 1, THREE.RedFormat);
gradMap.minFilter = gradMap.magFilter = THREE.NearestFilter; gradMap.needsUpdate = true;
const toon = (color) => new THREE.MeshToonMaterial({ color, gradientMap: gradMap });
const OUTLINE = new THREE.MeshBasicMaterial({ color: 0x0b1610, side: THREE.BackSide });
function withOutline(mesh, s = 1.08) { const o = new THREE.Mesh(mesh.geometry, OUTLINE); o.scale.setScalar(s); mesh.add(o); return mesh; }

// ---- 床：大きな黒板（落書きとチョークの跡が残る） ----
const FLOOR_SIZE = 2 * R + 6, FT = 1024;
const floorCv = document.createElement('canvas'); floorCv.width = floorCv.height = FT;
const fctx = floorCv.getContext('2d');
const floorTex = new THREE.CanvasTexture(floorCv);
floorTex.anisotropy = 4;
const toFloor = (x, z) => ({ x: (x / FLOOR_SIZE + 0.5) * FT, y: (z / FLOOR_SIZE + 0.5) * FT });
function scribble(text, x, y, size, rot, alpha) {
  fctx.save(); fctx.translate(x, y); fctx.rotate(rot); fctx.globalAlpha = alpha; fctx.fillStyle = CSS.chalk;
  fctx.font = `bold ${size}px "Hiragino Maru Gothic ProN",sans-serif`; fctx.textAlign = 'center'; fctx.fillText(text, 0, 0); fctx.restore();
}
function resetFloor() {
  fctx.fillStyle = '#1f3a2e'; fctx.fillRect(0, 0, FT, FT);
  // 消し跡のムラ
  for (let i = 0; i < 40; i++) { fctx.fillStyle = `rgba(255,255,255,${rand(0.01, 0.035)})`; fctx.fillRect(rand(0, FT), rand(0, FT), rand(80, 260), rand(20, 60)); }
  // 黒板の落書き（授業のあと）
  const notes = ['1 + 1 = 2', 'x² + y² = r²', '今日の日直', 'あいうえお', 'E = mc²', '宿題 p.42', '3.14159…', '静かに！', '△ABC ≡ △DEF', '6 × 7 = 42'];
  notes.forEach((t, i) => { const a = i / notes.length * Math.PI * 2; scribble(t, FT / 2 + Math.cos(a) * FT * 0.33, FT / 2 + Math.sin(a) * FT * 0.33, rand(26, 40), a + Math.PI / 2, 0.22); });
  // 闘技場の白線
  fctx.strokeStyle = 'rgba(244,241,230,0.55)'; fctx.lineWidth = 5;
  fctx.beginPath(); fctx.arc(FT / 2, FT / 2, R / FLOOR_SIZE * FT, 0, 7); fctx.stroke();
  fctx.lineWidth = 3; fctx.beginPath(); fctx.arc(FT / 2, FT / 2, 2.5 / FLOOR_SIZE * FT, 0, 7); fctx.stroke();
  fctx.beginPath(); fctx.moveTo(FT / 2 - 0.35 * FT * R / FLOOR_SIZE * 2, FT / 2); fctx.lineTo(FT / 2 - 3 / FLOOR_SIZE * FT, FT / 2);
  fctx.moveTo(FT / 2 + 3 / FLOOR_SIZE * FT, FT / 2); fctx.lineTo(FT / 2 + 0.35 * FT * R / FLOOR_SIZE * 2, FT / 2); fctx.stroke();
  floorTex.needsUpdate = true; splatN = 0; splatMesh.count = 0;
}
// チョークの跡。前は当たるたびに床の絵（1024×1024）をまるごと送り直していて、スマホでは一瞬止まる原因やった。
// 今は丸い板を並べるだけ（全部まとめて1回で描ける。古いものから上書き）
const SPLAT_MAX = 600, tmpM = new THREE.Matrix4(), tmpC = new THREE.Color();
const splatMesh = new THREE.InstancedMesh(new THREE.CircleGeometry(1, 16),
  new THREE.MeshBasicMaterial({ transparent: true, opacity: 0.3, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 }), SPLAT_MAX);
splatMesh.rotation.x = -Math.PI / 2; splatMesh.position.y = 0.01; splatMesh.frustumCulled = false; splatMesh.count = 0; splatMesh.renderOrder = -1;
splatMesh.setColorAt(0, tmpC.set(0xffffff)); scene.add(splatMesh);
let splatN = 0;
function splat(x, z, color, size = 1) {
  tmpC.set(color);
  for (let i = 0; i < 10; i++) {
    const k = splatN++ % SPLAT_MAX, r = rand(size * 0.08, size * 0.35);
    tmpM.makeScale(r, r, 1).setPosition(x + rand(-size, size), -(z + rand(-size, size)), 0);
    splatMesh.setMatrixAt(k, tmpM); splatMesh.setColorAt(k, tmpC);
  }
  splatMesh.count = Math.min(splatN, SPLAT_MAX); splatMesh.instanceMatrix.needsUpdate = true; splatMesh.instanceColor.needsUpdate = true;
}
const floor = new THREE.Mesh(new THREE.PlaneGeometry(FLOOR_SIZE, FLOOR_SIZE), new THREE.MeshLambertMaterial({ map: floorTex }));
floor.rotation.x = -Math.PI / 2; scene.add(floor);
// 外側：教室の床（木）とチョーク置きの柵
const outer = new THREE.Mesh(new THREE.RingGeometry(FLOOR_SIZE / 2 * 0.98, 80, 48), new THREE.MeshLambertMaterial({ color: 0x3a2716 }));
outer.rotation.x = -Math.PI / 2; outer.position.y = -0.01; scene.add(outer);
const posts = 36;
{ // 36本をまとめて描く（1本ずつやと72回ぶん描くことになって重い）
  const geo = new THREE.CylinderGeometry(0.22, 0.22, 1.2, 10), chalkColors = [C.chalk, C.chalk, C.p1, C.p2, 0x9fd8ff];
  const sticks = new THREE.InstancedMesh(geo, toon(0xffffff), posts), lines = new THREE.InstancedMesh(geo, OUTLINE, posts);
  for (let i = 0; i < posts; i++) {
    const a = i / posts * Math.PI * 2, x = Math.cos(a) * (R + 0.8), z = Math.sin(a) * (R + 0.8);
    sticks.setMatrixAt(i, tmpM.makeScale(1, 1, 1).setPosition(x, 0.6, z)); sticks.setColorAt(i, tmpC.set(chalkColors[i % chalkColors.length]));
    lines.setMatrixAt(i, tmpM.makeScale(1.12, 1.12, 1.12).setPosition(x, 0.6, z));
  }
  scene.add(sticks, lines);
}
// 遠くの大きな黒板の壁
const wallCv = document.createElement('canvas'); wallCv.width = 2048; wallCv.height = 256;
{ const w = wallCv.getContext('2d'); w.fillStyle = '#18302a'; w.fillRect(0, 0, 2048, 256);
  w.fillStyle = 'rgba(244,241,230,0.18)'; w.font = 'bold 54px sans-serif';
  ['こくばん', 'けんか禁止', '1-2', 'Σ', '起立・礼', 'がんばろう', 'π', '下校は5時'].forEach((t, i) => w.fillText(t, 60 + i * 250, 100 + (i % 2) * 90)); }
const wallTex = new THREE.CanvasTexture(wallCv); wallTex.wrapS = THREE.RepeatWrapping; wallTex.repeat.x = -2;
const wall = new THREE.Mesh(new THREE.CylinderGeometry(48, 48, 18, 48, 1, true), new THREE.MeshBasicMaterial({ map: wallTex, side: THREE.BackSide, fog: false }));
wall.position.y = 7; scene.add(wall);

