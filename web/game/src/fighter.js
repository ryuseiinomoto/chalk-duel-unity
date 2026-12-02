'use strict';
// キャラクター（スキン・キャラの種類・体の作り）とスキン「墨」
// ================= キャラクター =================
// スキン（見た目）。最初は全員チョーク人形。タイトル画面で選んだスキンは自分のキャラだけに付く（ネット対戦では相手にも見える）
const AV = window.ChalkAvatar || null;
if (AV) AV.init({ scene, renderer, camera });
const SKINS = AV ? ['chalk', 'neko', 'sumi'] : ['chalk', 'sumi'];
let mySkin = 'chalk';
try { const s = localStorage.getItem('chalkduel-skin'); if (SKINS.includes(s)) mySkin = s; } catch (e) {}
// キャラ（性能）。スキン（見た目）とは別に選ぶ。ネット対戦では状態メッセージの cr で相手に送る
//  ken ＝剣士（近距離）：これまでどおり。斬って3連コンボ
//  yumi＝弓使い（遠距離）：地上の攻撃が矢になる（自動で相手をねらう・少し先読みする）。近すぎると弓ではたいて押し返すだけ。体力は少なめ
const CHARAS = {
  ken: { name: '剣士', hp: MAX_HP, note: '近づいて斬る。連打で3連コンボ。体力が多い' },
  yumi: { name: '弓使い', hp: 150, note: '離れて矢を撃つ。近づかれると弱い（はたいて押し返すだけ）。体力は少なめ' },
};
const ARROW = { speed: 38, dmg: 9, r: 0.28, cd: 0.5, lead: 0.5 };  // lead：相手の動きをどれだけ先読みするか（1 で完全に先読み）
const BASH = { dmg: 5, kb: 15, up: 5, cd: 0.5 };                   // 弓ではたく（弱いけど大きく押し返す）
let myChara = 'ken';
try { const s = localStorage.getItem('chalkduel-chara'); if (CHARAS[s]) myChara = s; } catch (e) {}
function refreshWeapon(f) {
  const m = f.m, ink = f.skin === 'sumi', bow = f.chara === 'yumi';
  m.katana.visible = ink && !bow; m.stick.visible = !ink && !bow; m.bow.visible = bow;
}
function applyChara(f, chara) {
  f.chara = CHARAS[chara] ? chara : 'ken'; f.maxHp = CHARAS[f.chara].hp; f.hp = Math.min(f.hp, f.maxHp); refreshWeapon(f);
}
function applySkin(f, skin) {
  f.skin = SKINS.includes(skin) ? skin : 'chalk'; if (AV) AV.setSkin(f.id, f.m, f.skin === 'neko');
  // 墨（笠の浪人）：チョーク人形の体と大きなチョークを隠して、墨の体と刀を出す（見た目だけ。動き・当たり・技は同じ）
  const m = f.m, ink = f.skin === 'sumi';
  m.ink.visible = ink; m.shadow.material.opacity = ink ? 0.4 : 0.3; refreshWeapon(f);
  for (const o of m.fig) o.visible = !ink && !m.avatar;
}
// ---- スキン「墨」：浅く前後に長い墨色の笠・墨色の羽織と袴・帯はプレイヤーの色・刀 ----
const C_INK = 0x1d1d24, C_INK_SOFT = 0x2c2c36, C_SHU = 0xd8432e;
// 墨の体は黒板の上で沈むので、ふち線をチョークの白にする（チョーク人形と逆）
const OUTLINE_CHALK = new THREE.MeshBasicMaterial({ color: C.chalk, side: THREE.BackSide });
function inkLine(mesh, s = 1.08) { const o = new THREE.Mesh(mesh.geometry, OUTLINE_CHALK); o.scale.setScalar(s); mesh.add(o); return mesh; }
function inkSealTex(ch) {
  const cv = document.createElement('canvas'); cv.width = cv.height = 128; const c = cv.getContext('2d');
  c.fillStyle = '#d8432e'; c.beginPath(); if (c.roundRect) c.roundRect(8, 8, 112, 112, 18); else c.rect(8, 8, 112, 112); c.fill();
  c.fillStyle = '#f4f1e6'; c.font = 'bold 72px "Hiragino Mincho ProN","Yu Mincho",serif'; c.textAlign = 'center'; c.textBaseline = 'middle'; c.fillText(ch, 64, 68);
  return new THREE.CanvasTexture(cv);
}
// 体（g に足す。はじめは隠しておく）と刀（pivot に足す）を作る
function makeInkParts(color, g, pivot) {
  const ink = new THREE.Group(); ink.visible = false; g.add(ink);
  const inkM = toon(C_INK), inkSoft = toon(C_INK_SOFT), mine = toon(color), skin = toon(0xf2e6d0), shu = toon(C_SHU), black = new THREE.MeshBasicMaterial({ color: 0x111111 });
  const hakama = inkLine(new THREE.Mesh(new THREE.CylinderGeometry(0.42, 0.68, 0.85, 14), inkM)); hakama.position.y = 0.45; ink.add(hakama);
  const body = inkLine(new THREE.Mesh(new THREE.CapsuleGeometry(0.46, 0.45, 6, 14), inkSoft)); body.position.y = 1.15; ink.add(body);
  for (const sx of [-1, 1]) { const col = new THREE.Mesh(new THREE.BoxGeometry(0.1, 0.55, 0.05), skin); col.position.set(sx * 0.13, 0.18, 0.43); col.rotation.z = sx * 0.45; body.add(col); }  // えり（白い V）
  const back = new THREE.Mesh(new THREE.PlaneGeometry(0.42, 0.42), new THREE.MeshBasicMaterial({ map: inkSealTex('墨'), transparent: true })); back.position.set(0, 0.05, -0.47); back.rotation.y = Math.PI; body.add(back);
  const obi = withOutline(new THREE.Mesh(new THREE.CylinderGeometry(0.5, 0.5, 0.2, 18), mine)); obi.position.y = 0.92; ink.add(obi);
  for (const [x, len, rz] of [[0.12, 0.7, 0.15], [-0.08, 0.55, -0.1]]) {
    const tail = withOutline(new THREE.Mesh(new THREE.BoxGeometry(0.16, len, 0.05), mine)); tail.position.set(x, 0.92 - len / 2, -0.52); tail.rotation.z = rz; tail.rotation.x = -0.25; ink.add(tail);
  }
  const head = withOutline(new THREE.Mesh(new THREE.SphereGeometry(0.4, 18, 14), skin)); head.position.y = 1.9; ink.add(head);
  for (const sx of [-0.15, 0.15]) { const e = new THREE.Mesh(new THREE.BoxGeometry(0.13, 0.035, 0.03), black); e.position.set(sx, -0.02, 0.38); e.rotation.z = sx > 0 ? 0.12 : -0.12; head.add(e); }
  const knot = inkLine(new THREE.Mesh(new THREE.SphereGeometry(0.14, 10, 8), inkM)); knot.position.set(0, 0.1, -0.38); head.add(knot);
  // 笠：浅く平たく、前後に長い（上から見ると長細い楕円）
  const kasa = toon(0x2b2622), kasaIn = toon(0x4a3a2c), kasaLine = toon(0x6b5a48);
  const hat = new THREE.Group(); hat.position.y = 2.22; hat.scale.set(0.95, 1, 1.4); hat.rotation.x = 0.08; ink.add(hat);
  const brim = inkLine(new THREE.Mesh(new THREE.ConeGeometry(1.0, 0.2, 32, 1, true), kasa), 1.04); brim.material.side = THREE.DoubleSide; hat.add(brim);
  const under = new THREE.Mesh(new THREE.ConeGeometry(0.97, 0.18, 32, 1, true), kasaIn); under.material.side = THREE.BackSide; under.position.y = -0.015; hat.add(under);
  for (const r of [0.35, 0.62, 0.88]) { const ring = new THREE.Mesh(new THREE.TorusGeometry(r, 0.012, 4, 40), kasaLine); ring.rotation.x = Math.PI / 2; ring.position.y = 0.105 - r * 0.2; hat.add(ring); }
  for (const sz of [-1, 1]) { const lip = new THREE.Mesh(new THREE.SphereGeometry(0.18, 10, 6), kasa); lip.scale.set(2.2, 0.18, 0.6); lip.position.set(0, -0.11, sz * 0.92); hat.add(lip); }
  const top = new THREE.Mesh(new THREE.CylinderGeometry(0.07, 0.12, 0.06, 12), kasa); top.position.y = 0.12; hat.add(top);
  for (const sx of [-1, 1]) { const tie = new THREE.Mesh(new THREE.BoxGeometry(0.03, 0.42, 0.03), shu); tie.position.set(sx * 0.3, -0.3, 0.06); tie.rotation.z = sx * 0.35; tie.scale.z = 1 / 1.4; hat.add(tie); }
  const saya = inkLine(new THREE.Mesh(new THREE.CylinderGeometry(0.06, 0.06, 1.1, 8), shu), 1.2); saya.position.set(-0.52, 0.85, 0.05); saya.rotation.x = Math.PI / 2 - 0.35; saya.rotation.z = 0.15; ink.add(saya);
  // 刀（チョークと同じ pivot に持つので、振る動きはそのまま）
  const katana = new THREE.Group(); katana.visible = false; pivot.add(katana);
  const tsuka = withOutline(new THREE.Mesh(new THREE.CylinderGeometry(0.06, 0.06, 0.36, 8), inkSoft), 1.25); tsuka.rotation.x = Math.PI / 2; tsuka.position.z = 0.1; katana.add(tsuka);
  const tsuba = withOutline(new THREE.Mesh(new THREE.CylinderGeometry(0.15, 0.15, 0.04, 14), mine), 1.15); tsuba.rotation.x = Math.PI / 2; tsuba.position.z = 0.3; katana.add(tsuba);
  const blade = withOutline(new THREE.Mesh(new THREE.BoxGeometry(0.05, 0.12, 1.45), toon(0xdfe6ea)), 1.12); blade.position.set(0, 0.04, 1.03); blade.rotation.x = -0.08; katana.add(blade);
  return { ink, inkBody: body, inkMat: inkSoft, katana };
}
const bowGeo = new THREE.TorusGeometry(0.75, 0.07, 6, 18, Math.PI).rotateZ(Math.PI / 2).rotateY(Math.PI / 2);  // 上下に長く、前（+z）にふくらむ弧
const bowStringGeo = new THREE.CylinderGeometry(0.015, 0.015, 1.5, 4);
function makeFighterMesh(color) {
  const g = new THREE.Group();
  const white = toon(C.chalk), mine = toon(color), black = new THREE.MeshBasicMaterial({ color: 0x111111 });
  const body = withOutline(new THREE.Mesh(new THREE.CapsuleGeometry(0.5, 0.7, 6, 14), white)); body.position.y = 0.95; g.add(body);
  const head = withOutline(new THREE.Mesh(new THREE.SphereGeometry(0.46, 18, 14), white)); head.position.y = 1.95; g.add(head);
  for (const sx of [-0.16, 0.16]) { const e = new THREE.Mesh(new THREE.SphereGeometry(0.07, 8, 6), black); e.position.set(sx, 2.0, 0.41); e.scale.z = 0.5; g.add(e); }
  const scarf = withOutline(new THREE.Mesh(new THREE.TorusGeometry(0.42, 0.12, 8, 18), mine)); scarf.position.y = 1.55; scarf.rotation.x = Math.PI / 2; g.add(scarf);
  const tail = withOutline(new THREE.Mesh(new THREE.BoxGeometry(0.2, 0.07, 0.75), mine)); tail.position.set(0.15, 1.5, -0.55); g.add(tail);
  const fig = g.children.slice();  // チョーク人形の体（3Dキャラに入れ替わったら隠す）
  // 武器：大きなチョーク
  const pivot = new THREE.Group(); pivot.position.set(0.55, 1.25, 0.05); g.add(pivot);
  const stick = withOutline(new THREE.Mesh(new THREE.CylinderGeometry(0.13, 0.13, 1.6, 10), mine), 1.15);
  stick.rotation.x = Math.PI / 2; stick.position.z = 0.8; pivot.add(stick);
  // 武器：弓（弓使いのときだけ出す。弧はプレイヤーの色、弦はチョークの白）
  const bow = new THREE.Group(); bow.visible = false; bow.position.z = 0.35; pivot.add(bow);
  bow.add(new THREE.Mesh(bowGeo, mine));
  bow.add(new THREE.Mesh(bowStringGeo, white));
  // シールド（チョークで描いた輪）
  const shield = new THREE.Mesh(new THREE.TorusGeometry(1.35, 0.06, 6, 40), new THREE.MeshBasicMaterial({ color: C.shield, transparent: true, opacity: 0.85 }));
  shield.position.y = 1.1; shield.visible = false; g.add(shield);
  const shield2 = shield.clone(); shield2.rotation.y = Math.PI / 2; shield.add(shield2);
  // ため・足元のリング
  const ring = new THREE.Mesh(new THREE.RingGeometry(0.9, 1.05, 32), new THREE.MeshBasicMaterial({ color, transparent: true, opacity: 0.7, side: THREE.DoubleSide }));
  ring.rotation.x = -Math.PI / 2; ring.position.y = 0.03; ring.visible = false; g.add(ring);
  const shadow = new THREE.Mesh(new THREE.CircleGeometry(0.6, 20), new THREE.MeshBasicMaterial({ color: 0x000000, transparent: true, opacity: 0.3 }));
  shadow.rotation.x = -Math.PI / 2;
  scene.add(g); scene.add(shadow);
  return Object.assign({ g, body, head, pivot, stick, bow, shield, ring, shadow, mats: [white], fig, avatar: null }, makeInkParts(color, g, pivot));
}
function makeFighter(id) {
  const color = id ? C.p2 : C.p1;
  return { id, color, css: id ? CSS.p2 : CSS.p1, m: makeFighterMesh(color), skin: 'chalk', chara: 'ken', maxHp: MAX_HP, shot: false,
    pos: new THREE.Vector3(id ? 8 : -8, 0, 0), vel: new THREE.Vector3(), yaw: id ? -Math.PI / 2 : Math.PI / 2,
    hp: MAX_HP, ki: 50, onGround: true, usedBig: false, bigJump: false,
    atkCd: 0, combo: 0, comboT: 0, swing: 0, dashT: 0, dashCd: 0, stun: 0, inv: 1.2, shield: 0, flash: 0, airCd: 0,
    charging: false, ko: false, walk: 0, ai: { t: 0, mx: 0, mz: 0, chargeT: 0, strafe: 1 } };
}
function placeFighter(f, x) {
  f.netInit = false;
  f.pos.set(x, 0, 0); f.vel.set(0, 0, 0); f.yaw = x < 0 ? Math.PI / 2 : -Math.PI / 2;
  Object.assign(f, { hp: f.maxHp, ki: 50, onGround: true, usedBig: false, bigJump: false, atkCd: 0, combo: 0, comboT: 0, swing: 0, shot: false,
    dashT: 0, dashCd: 0, stun: 0, inv: 1.2, shield: 0, flash: 0, airCd: 0, charging: false, ko: false });
}

