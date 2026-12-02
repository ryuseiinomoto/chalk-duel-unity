'use strict';
// CPU の動きと、プレイヤーの入力まとめ（playerInput）
// ================= CPU =================
const AI = [
  { react: 0.3, aggro: 0.6, skill: 0.35, guard: 0.25, speed: 0.85, jump: 0.15 },
  { react: 0.26, aggro: 0.65, skill: 0.4, guard: 0.35, speed: 0.9, jump: 0.2 },
  { react: 0.14, aggro: 0.85, skill: 0.75, guard: 0.7, speed: 1, jump: 0.4 },
];
function cpuInput(f, o, dt) {
  const P = AI[difficulty], s = f.ai, inp = { mx: s.mx, mz: s.mz, attack: false, dash: false, jump: false, charge: false };
  s.t -= dt;
  if (s.chargeT > 0) { s.chargeT -= dt; inp.charge = true; inp.mx = inp.mz = 0; if (dist2(f.pos, o.pos) < 5) s.chargeT = 0; return inp; }
  if (s.t > 0) return inp;
  s.t = P.react * rand(0.7, 1.3);
  const d = dist2(f.pos, o.pos), dx = (o.pos.x - f.pos.x) / (d || 1), dz = (o.pos.z - f.pos.z) / (d || 1);
  // ログ：行動が変わったとき・攻撃や技を出したときだけ記録
  const dec = (tag) => { const act = inp.attack || inp.dash || inp.jump || tag.startsWith('cast') || tag === 'threat-shield' || tag === 'charge';
    if (tag !== s.lastTag || act) L('ai', { tag, dist: r2(d), ki: Math.round(f.ki), hp: Math.round(f.hp), act: { attack: inp.attack, dash: inp.dash, jump: inp.jump } });
    s.lastTag = tag; return inp; };
  const threat = bullets.find(b => b.owner !== f.id && b.m.position.distanceTo(f.pos) < 9 && ((f.pos.x - b.m.position.x) * b.v.x + (f.pos.z - b.m.position.z) * b.v.z) > 0);
  if (threat) {
    if (f.ki >= SKILL_COST && Math.random() < P.guard) { cast(f, 'circle'); return dec('threat-shield'); }
    if (Math.random() < P.guard) { if (Math.random() < 0.5) inp.jump = true; else { inp.dash = true; inp.mx = -threat.v.z; inp.mz = threat.v.x; const m = Math.hypot(inp.mx, inp.mz) || 1; inp.mx /= m; inp.mz /= m; } return dec(inp.jump ? 'threat-jump' : 'threat-dash'); }
  }
  if (bolts.some(b => b.owner !== f.id && Math.hypot(b.x - f.pos.x, b.z - f.pos.z) < 3) && Math.random() < P.guard) { inp.dash = true; inp.mx = -dx; inp.mz = -dz; return dec('bolt-dodge'); }
  let tag = '';
  if (!f.onGround && d > 3 && Math.random() < P.aggro) { inp.attack = true; tag = 'air-attack'; }
  if (f.ki >= SKILL_COST && Math.random() < P.skill * 0.35) {
    if (d > 7) { cast(f, 'line'); return dec('cast-line'); }
    if (Math.random() < 0.5) { cast(f, 'zigzag'); return dec('cast-zigzag'); }
  }
  if (d > 11 && f.ki < SKILL_COST && Math.random() < 0.35) { s.chargeT = rand(0.6, 1.2); return dec('charge'); }
  if (Math.random() < 0.25) s.strafe *= -1;
  if (Math.random() < P.jump * 0.3) inp.jump = true;
  if (d > 2.2) {
    s.mx = dx * P.speed - dz * 0.35 * s.strafe; s.mz = dz * P.speed + dx * 0.35 * s.strafe;
    if (d > 8 && Math.random() < 0.15 * P.aggro) inp.dash = true;
    tag = tag || (inp.dash ? 'approach-dash' : 'approach');
  } else {
    s.mx = -dz * 0.3 * s.strafe; s.mz = dx * 0.3 * s.strafe;
    if (Math.random() < P.aggro) { inp.attack = true; tag = tag || 'close-attack'; } else if (Math.random() < 0.3) { s.mx = -dx; s.mz = -dz; tag = tag || 'back-off'; } else tag = tag || 'strafe';
  }
  const m = Math.hypot(s.mx, s.mz); if (m > 1) { s.mx /= m; s.mz /= m; }
  inp.mx = s.mx; inp.mz = s.mz; return dec(tag);
}
function playerInput() {
  let ix = 0, iy = 0;
  if (keys.KeyA || keys.ArrowLeft) ix -= 1; if (keys.KeyD || keys.ArrowRight) ix += 1;
  if (keys.KeyW || keys.ArrowUp) iy += 1; if (keys.KeyS || keys.ArrowDown) iy -= 1;
  if (joy) { const jx = joy.x - joy.ox, jy = joy.y - joy.oy, m = Math.hypot(jx, jy), R0 = Math.min(SW, SH) * 0.12; if (m > 6) { ix = jx / Math.max(m, R0); iy = -jy / Math.max(m, R0); } }
  // カメラの向きに合わせる
  const fx = Math.sin(camYaw), fz = Math.cos(camYaw), rx = -fz, rz = fx;
  let mx = fx * iy + rx * ix, mz = fz * iy + rz * ix; const m = Math.hypot(mx, mz); if (m > 1) { mx /= m; mz /= m; }
  if (paused) { pendingAttack = pendingDash = pendingJump = false; return { mx: 0, mz: 0 }; }
  const inp = { mx, mz, attack: pendingAttack, dash: pendingDash, jump: pendingJump, charge: !!(keys.KeyE || keys.KeyC || keys.KeyL || chargeHold !== null) };
  pendingAttack = pendingDash = pendingJump = false; return inp;
}

