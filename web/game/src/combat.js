'use strict';
// わざとダメージ
// ================= わざ・ダメージ =================
function cast(f, type) {
  const o = fighters[1 - f.id];
  L('cast', { who: who(f), skill: type, kiBefore: Math.round(f.ki), dist: r2(dist2(f.pos, o.pos)) });
  f.ki -= SKILL_COST; sfx('cast'); const st = S(f); if (st) st.casts[type]++;
  if (online && f.id === 0) netSend({ t: 'cast', type });
  if (type === 'circle') { f.shield = 2.5; popup(f, 'シールド！', CSS.shield); }
  else if (type === 'line') { spawnBullet(f, o, 30, 28, 0.55, 'line'); popup(f, 'チョーク砲！', f.css); }
  else if (type === 'zigzag') { spawnBolt(f, o); popup(f, 'いなずま！', '#fff7a8'); }
  dust(f.pos.clone().setY(1), f.color, 14, 7);
}
function damage(t, src, dmg, kb, kind) {
  if (lobby) return false;
  if (online && t.id === 1) return false;  // オンラインでは、当たったかどうかは受けた側が決める
  if (t.ko || roundOver) return false;
  if (t.inv > 0 || t.dashT > 0) { L('damage_blocked', { from: src ? who(src) : null, to: who(t), dmg, kind, reason: t.dashT > 0 ? 'dash' : 'invincible' }); return false; }
  if (t.shield > 0) { L('damage_blocked', { from: src ? who(src) : null, to: who(t), dmg, kind, reason: 'shield' }); const sb = S(t); if (sb) sb.blocked++; sfx('block'); dust(t.pos.clone().setY(1.2), C.shield, 6); popup(t, 'ガード', CSS.shield, 22); return false; }
  const A = S(src), B = S(t);
  if (A) { A.dmgDealt += dmg; if (kind === 'slash') A.hits++; else if (kind === 'air') A.airHits++; else if (kind === 'land') A.landHits++; else if (kind === 'arrow') A.arrowHits++; else if (kind === 'bash') A.bashHits++; else A.castHits[kind]++; }
  if (B) B.dmgTaken += dmg;
  if (t.hp - dmg <= 0 && RS) RS.koBy = kind;
  if (kind === 'slash' && A) A.maxCombo = Math.max(A.maxCombo, src.combo + 1);
  L('damage', { from: src ? who(src) : null, to: who(t), dmg, kind, combo: kind === 'slash' ? src.combo + 1 : null, hpBefore: Math.round(t.hp), hpAfter: Math.max(0, Math.round(t.hp - dmg)), pos: vec(t.pos) });
  t.hp -= dmg; t.stun = 0.22; t.flash = 0.15; t.charging = false;
  if (kb) { t.vel.x += kb.x; t.vel.z += kb.z; if (kb.y) { t.vel.y = kb.y; t.onGround = false; } }
  shake = Math.min(0.5, 0.15 + dmg * 0.012); hitStop = 0.05;
  if (src) src.ki = Math.min(KI_MAX, src.ki + 10);
  sfx('hit'); dust(t.pos.clone().setY(1.2), t.color, 12, 8); splat(t.pos.x, t.pos.z, t.css, 1.2);
  popups.push({ p: t.pos.clone().add(new THREE.Vector3(rand(-0.3, 0.3), 2.5, 0)), text: '-' + dmg, color: CSS.chalk, life: 0.8, size: 24 });
  if (online) { netSend({ t: 'hit', dmg, kind }); if (T && T.net) T.net.hitsSent++; }
  if (t.hp <= 0) { t.hp = 0; knockOut(t); }
  return true;
}
function knockOut(t) {
  L('ko', { who: who(t), by: RS ? RS.koBy : null, score: score.slice() });
  t.ko = true; roundOver = true; sfx('ko'); shake = 0.6; timeScale = 0.25;
  const w = 1 - t.id; score[w]++; logRoundEnd(w);
  if (online && t.id === 0) netSend({ t: 'ko', score: [score[1], score[0]] });
  dust(t.pos.clone().setY(1), t.color, 40, 12, 8); splat(t.pos.x, t.pos.z, t.css, 3);
  roundMsg = w === 0 ? '一本！' : '一本とられた…'; roundTimer = 2.4; setTimeout(() => sfx('point'), 300);
}

