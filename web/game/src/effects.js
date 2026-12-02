'use strict';
// 効果（粒・弾・いなずま・数字のポップアップ）
// ================= 効果（粒・弾・いなずま） =================
// 粒は全部まとめて1回で描く（前は1粒ずつ別々に描いていて、多いときは350回ぶんになって重かった）
const partGeo = new THREE.BoxGeometry(0.12, 0.12, 0.12), PART_MAX = 350;
const partMesh = new THREE.InstancedMesh(partGeo, new THREE.MeshBasicMaterial(), PART_MAX);
partMesh.frustumCulled = false; partMesh.count = 0; partMesh.setColorAt(0, tmpC.set(0xffffff)); scene.add(partMesh);
const particles = [], partColors = {};
function dust(p, color, n = 10, spd = 6, up = 4) {
  const c = partColors[color] || (partColors[color] = new THREE.Color(color));
  for (let i = 0; i < n; i++) {
    if (particles.length >= PART_MAX) break;
    const a = rand(0, Math.PI * 2), s = rand(spd * 0.3, spd);
    particles.push({ x: p.x, y: p.y, z: p.z, vx: Math.cos(a) * s, vy: rand(0, up), vz: Math.sin(a) * s, life: rand(0.35, 0.8), c });
  }
}
function updateParticles(dt) {
  const M = partMesh.instanceMatrix.array, K = partMesh.instanceColor.array; let n = 0;
  for (let i = 0; i < particles.length; i++) {
    const p = particles[i]; p.life -= dt; if (p.life <= 0) continue;
    p.vy -= 14 * dt; p.x += p.vx * dt; p.y += p.vy * dt; p.z += p.vz * dt;
    if (p.y < 0.05) { p.y = 0.05; p.vx *= 0.5; p.vy *= 0.5; p.vz *= 0.5; }
    const s = Math.max(0.1, p.life * 1.5), o = n * 16, k = n * 3;
    M[o] = s; M[o + 1] = 0; M[o + 2] = 0; M[o + 3] = 0; M[o + 4] = 0; M[o + 5] = s; M[o + 6] = 0; M[o + 7] = 0;
    M[o + 8] = 0; M[o + 9] = 0; M[o + 10] = s; M[o + 11] = 0; M[o + 12] = p.x; M[o + 13] = p.y; M[o + 14] = p.z; M[o + 15] = 1;
    K[k] = p.c.r; K[k + 1] = p.c.g; K[k + 2] = p.c.b;
    particles[n++] = p;
  }
  particles.length = n; partMesh.count = n;
  if (n) { partMesh.instanceMatrix.needsUpdate = true; partMesh.instanceColor.needsUpdate = true; }
}
let bullets = [], bolts = [], popups = [];
const bulletGeo = new THREE.SphereGeometry(1, 14, 10), bulletMats = [];
const arrowGeo = new THREE.CylinderGeometry(0.02, 0.3, 1, 6).rotateX(Math.PI / 2);  // 矢：先（+z）がとがった細長い形。飛ぶ向きに向ける
const aimArrow = b => { const p = b.m.position; b.m.lookAt(p.x + b.v.x, p.y + b.v.y, p.z + b.v.z); };
const bulletMat = id => bulletMats[id] || (bulletMats[id] = toon(id ? C.p2 : C.p1));  // 弾の色は使い回す（撃つたびに作らない）
// いなずまの形と色は使い回す（撃つたびに作ると、初回に一瞬止まる）
const boltRingGeo = new THREE.RingGeometry(2.4, 2.8, 40);
const boltRingMat = new THREE.MeshBasicMaterial({ color: C.bolt, transparent: true, opacity: 0.6, side: THREE.DoubleSide });
const boltLineMat = new THREE.MeshBasicMaterial({ color: C.bolt });
// 開いたときに、効果の絵の準備を先にすませる
function warmUpEffects() {
  const tmp = new THREE.Group();
  tmp.add(new THREE.Mesh(boltRingGeo, boltRingMat), new THREE.Mesh(partGeo, boltLineMat));
  tmp.add(new THREE.Mesh(bulletGeo, bulletMat(0)), new THREE.Mesh(bulletGeo, OUTLINE), new THREE.Mesh(arrowGeo, bulletMat(1)));
  scene.add(tmp);
  const pc = partMesh.count, sc = splatMesh.count; partMesh.count = splatMesh.count = 1;
  try { renderer.compile(scene, camera); } catch (e) {}
  partMesh.count = pc; splatMesh.count = sc;
  scene.remove(tmp);
}
warmUpEffects();
function spawnBullet(f, target, speed, dmg, r, kind, lead = 0) {
  const from = f.pos.clone().add(new THREE.Vector3(0, 1.3, 0));
  const to = target.pos.clone().add(new THREE.Vector3(0, 1.0, 0));
  if (lead) { const tt = from.distanceTo(to) / speed * lead; to.x += target.vel.x * tt; to.z += target.vel.z * tt; }  // 少し先をねらう
  if (f.id === 1 && !online) { const e = (kind === 'air' ? [3.2, 2.2, 0.9] : [1.8, 1.2, 0.4])[difficulty]; to.x += rand(-e, e); to.z += rand(-e, e); }  // CPUはねらいを少し外す
  const v = to.sub(from).normalize().multiplyScalar(speed);
  const id = online && f.id === 0 ? (net.host ? 'h' : 'g') + (bulletSeq++) : null;
  addBullet(f.id, from, v, dmg, r, kind, id);
  if (id) netSend({ t: 'bullet', id, p: from.toArray(), v: v.toArray(), dmg, r, kind });
}
let bulletSeq = 0, logBulletSeq = 0;
function addBullet(owner, from, v, dmg, r, kind, id) {
  const arrow = kind === 'arrow', m = withOutline(new THREE.Mesh(arrow ? arrowGeo : bulletGeo, bulletMat(owner)), 1.15); m.position.copy(from); scene.add(m);
  if (arrow) m.scale.set(r * 1.6, r * 1.6, 2.2); else m.scale.setScalar(r);
  const b = { m, v, owner, dmg, r, kind, life: 2.2, id, lid: ++logBulletSeq, src: owner }; if (arrow) aimArrow(b);
  bullets.push(b);
}
function spawnBolt(f, target) {
  if (online && f.id === 0) netSend({ t: 'bolt', x: target.pos.x, z: target.pos.z });
  addBolt(f.id, target.pos.x, target.pos.z);
}
function addBolt(owner, x, z) {
  const ring = new THREE.Mesh(boltRingGeo, boltRingMat);
  ring.rotation.x = -Math.PI / 2; ring.position.set(x, 0.05, z); scene.add(ring);
  bolts.push({ x, z, t: 0.8, owner, ring, line: null, flash: 0 });
}
function popup(f, text, color, size = 28) { popups.push({ p: f.pos.clone().add(new THREE.Vector3(0, 2.8, 0)), text, color, life: 1, size }); }

