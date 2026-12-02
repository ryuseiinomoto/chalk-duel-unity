'use strict';
// 毎フレームの更新（キャラ・弾・効果）
// ================= 更新 =================
function updateFighter(f, inp, dt) {
  const o = fighters[1 - f.id], st = S(f);
  for (const k of ['atkCd', 'comboT', 'swing', 'dashT', 'dashCd', 'stun', 'inv', 'shield', 'flash', 'airCd']) f[k] = Math.max(0, f[k] - dt);
  if (f.ko) { f.vel.multiplyScalar(0.9); f.pos.addScaledVector(f.vel, dt); f.pos.y = Math.max(0, f.pos.y); return; }
  if (!roundOver) f.ki = Math.min(KI_MAX, f.ki + 5 * dt);
  const busy = f.stun > 0 || (roundTimer > 0 && !roundOver);
  const wasCharging = f.charging;
  f.charging = !busy && inp.charge && f.onGround && f.dashT <= 0;
  if (f.charging && !wasCharging) { f._chg = { t: performance.now(), ki: f.ki }; L('charge', { who: who(f), phase: 'start', ki: Math.round(f.ki) }); }
  else if (!f.charging && wasCharging && f._chg) { L('charge', { who: who(f), phase: 'end', sec: r2((performance.now() - f._chg.t) / 1000), kiGain: Math.round(f.ki - f._chg.ki), ki: Math.round(f.ki) }); f._chg = null; }
  if (f.charging) { f.ki = Math.min(KI_MAX, f.ki + 55 * dt); if (st) st.chargeSec += dt; if (Math.random() < 0.4) dust(f.pos.clone().add(new THREE.Vector3(rand(-0.8, 0.8), 0.1, rand(-0.8, 0.8))), f.color, 1, 0.5, 5); }
  const toO = Math.atan2(o.pos.x - f.pos.x, o.pos.z - f.pos.z), dO = f.pos.distanceTo(o.pos);
  if (!busy && !f.charging) {
    if (inp.jump) {
      if (f.onGround) { f.vel.y = JUMP_V; f.onGround = false; f.usedBig = false; sfx('jump'); if (st) st.jumps++; L('jump', { who: who(f), pos: vec(f.pos), ki: Math.round(f.ki) }); }
      else if (!f.usedBig && f.ki >= BIG_JUMP_COST) {
        f.vel.y = BIG_JUMP_V; f.usedBig = true; f.bigJump = true; f.ki -= BIG_JUMP_COST; sfx('cast'); if (st) st.bigJumps++; L('big_jump', { who: who(f), pos: vec(f.pos), ki: Math.round(f.ki) });
        dust(f.pos.clone(), f.color, 18, 6, 2); popup(f, '大ジャンプ！', f.css, 22);
      }
    }
    if (inp.dash && f.dashCd <= 0) {
      let dx = inp.mx, dz = inp.mz; if (!dx && !dz) { dx = Math.sin(f.yaw); dz = Math.cos(f.yaw); }
      const m = Math.hypot(dx, dz); f.vel.x = dx / m * DASH; f.vel.z = dz / m * DASH; f.dashT = 0.16; f.dashCd = 0.55; sfx('dash'); if (st) st.dashes++; if (f.id === 0 && st && st.dashes <= 2) popup(f, 'ダッシュ！（一瞬むてき）', f.css, 20);
      L('dash', { who: who(f), dir: [r2(dx / m), r2(dz / m)], pos: vec(f.pos), dist: r2(dO) });
      dust(f.pos.clone().setY(0.2), C.chalk, 6, 3, 1);
    }
    if (inp.attack) {
      if (!f.onGround) {
        if (f.airCd <= 0) { f.airCd = f.id === 1 && !online ? [1.3, 0.9, 0.5][difficulty] : 0.4; f.yaw = toO; spawnBullet(f, o, 26, 9, 0.3, 'air'); sfx('shot'); if (st) st.airShots++; L('air_shot', { who: who(f), pos: vec(f.pos), dist: r2(dO) }); }
      } else if (f.atkCd <= 0 && f.chara === 'yumi') {
        // 弓使い：自動で相手を向いて矢を撃つ（撃つあいだは足がおそくなり、少し後ろに下がる）。近すぎるときは弓ではたいて押し返す
        f.yaw = toO; f.combo = 0; f.comboT = 0; f.swing = 0.2;
        const near = dO < 2.6 && Math.abs(o.pos.y - f.pos.y) < 1.6;
        if (near) {
          f.shot = false; f.atkCd = BASH.cd; sfx('swing'); if (st) st.bashes++;
          if (online && f.id === 0) netSend({ t: 'slash', k: 'bash', combo: 0, yaw: f.yaw, p: f.pos.toArray() });
          const hit = damage(o, f, BASH.dmg, { x: Math.sin(f.yaw) * BASH.kb, z: Math.cos(f.yaw) * BASH.kb, y: BASH.up }, 'bash');
          L('bash', { who: who(f), dist: r2(dO), hit: online && f.id === 0 ? null : hit });
        } else {
          f.shot = true; f.atkCd = f.id === 1 && !online ? [1.1, 0.8, 0.55][difficulty] : ARROW.cd; sfx('shot'); if (st) st.arrows++;
          f.vel.x -= Math.sin(f.yaw) * 3; f.vel.z -= Math.cos(f.yaw) * 3;
          spawnBullet(f, o, ARROW.speed, ARROW.dmg, ARROW.r, 'arrow', ARROW.lead);
          L('arrow', { who: who(f), pos: vec(f.pos), dist: r2(dO) });
        }
      } else if (f.atkCd <= 0) {
        f.shot = false;
        if (dO < 9) f.yaw = toO;  // 近ければ自動で相手の方を向く
        f.combo = f.comboT > 0 ? (f.combo + 1) % 3 : 0; f.comboT = 0.65; f.atkCd = f.combo === 2 ? 0.45 : 0.24; f.swing = 0.2; sfx('swing'); if (st) st.attacks++;
        f.vel.x += Math.sin(f.yaw) * 6; f.vel.z += Math.cos(f.yaw) * 6;
        if (online && f.id === 0) netSend({ t: 'slash', combo: f.combo, yaw: f.yaw, p: f.pos.toArray() });
        let da = Math.abs(toO - f.yaw); if (da > Math.PI) da = Math.PI * 2 - da;
        const inReach = dO < 2.6 && da < 1.2 && Math.abs(o.pos.y - f.pos.y) < 1.6; let hit = false;
        if (inReach) {
          const dmg = [8, 9, 15][f.combo], kb = f.combo === 2 ? 14 : 4;
          hit = damage(o, f, dmg, { x: Math.sin(f.yaw) * kb, z: Math.cos(f.yaw) * kb, y: f.combo === 2 ? 7 : 0 }, 'slash');
        }
        L('attack', { who: who(f), combo: f.combo + 1, dist: r2(dO), angle: r2(da), inReach, hit: online && f.id === 0 ? null : hit });  // オンラインでは当たりは相手が決めるので、ここでは分からない（hit_confirmed を見る）
      }
    }
    if (f.dashT <= 0) {
      const spd = f.swing > 0 ? 2.5 : MOVE, ctrl = f.onGround ? 12 : 4;
      f.vel.x += (inp.mx * spd - f.vel.x) * Math.min(1, dt * ctrl);
      f.vel.z += (inp.mz * spd - f.vel.z) * Math.min(1, dt * ctrl);
      if (Math.hypot(inp.mx, inp.mz) > 0.2 && f.swing <= 0) {
        const want = Math.atan2(inp.mx, inp.mz); let dy = want - f.yaw; while (dy > Math.PI) dy -= Math.PI * 2; while (dy < -Math.PI) dy += Math.PI * 2;
        f.yaw += dy * Math.min(1, dt * 14);
      }
    }
  } else if (f.charging) { f.vel.x *= 0.8; f.vel.z *= 0.8; }
  else { f.vel.x *= 0.92; f.vel.z *= 0.92; }
  if (!f.onGround) f.vel.y -= GRAV * dt;
  f.pos.addScaledVector(f.vel, dt);
  if (f.pos.y <= 0) {
    if (!f.onGround) {
      f.onGround = true; f.vel.y = 0; f.pos.y = 0; sfx('land');
      const bigLand = f.bigJump, landHit = bigLand && dist2(f.pos, o.pos) < 3.6 && o.pos.y < 1.2;
      L('land', { who: who(f), big: bigLand, inRange: landHit, pos: vec(f.pos) });
      if (f.bigJump) {  // 大ジャンプの着地でチョークが飛び散る
        if (online && f.id === 0) netSend({ t: 'land', x: f.pos.x, z: f.pos.z });
        f.bigJump = false; shake = 0.35; dust(f.pos.clone(), f.color, 30, 10, 4); splat(f.pos.x, f.pos.z, f.css, 3.5);
        if (dist2(f.pos, o.pos) < 3.6 && o.pos.y < 1.2) damage(o, f, 14, { x: (o.pos.x - f.pos.x) * 3, z: (o.pos.z - f.pos.z) * 3, y: 6 }, 'land');
      }
    }
    f.pos.y = 0;
  }
  const r = Math.hypot(f.pos.x, f.pos.z), lim = R - 0.6; if (r > lim) { f.pos.x *= lim / r; f.pos.z *= lim / r; }
  const sep = dist2(f.pos, o.pos); if (sep < 1.2 && sep > 0 && !o.ko && Math.abs(f.pos.y - o.pos.y) < 1.5) { const p = (1.2 - sep) / 2; f.pos.x -= (o.pos.x - f.pos.x) / sep * p; f.pos.z -= (o.pos.z - f.pos.z) / sep * p; }
  f.walk += Math.hypot(f.vel.x, f.vel.z) * dt * 1.4;
}
function syncMesh(f, now) {
  const m = f.m; m.g.position.copy(f.pos); m.g.rotation.y = f.yaw;
  const moving = Math.hypot(f.vel.x, f.vel.z) > 1 && f.onGround;
  m.body.position.y = 0.95 + (moving ? Math.abs(Math.sin(f.walk)) * 0.12 : 0); m.inkBody.position.y = 1.15 + (moving ? Math.abs(Math.sin(f.walk)) * 0.12 : 0);
  m.g.rotation.z = moving ? Math.sin(f.walk) * 0.06 : 0;
  m.g.rotation.x = f.ko ? -1.3 : (f.charging ? 0.15 : 0);
  // 振りのアニメ
  if (f.swing > 0 && f.shot) { const t = 1 - f.swing / 0.2; m.pivot.rotation.y = 0; m.pivot.rotation.x = 0; m.bow.position.z = 0.35 - Math.sin(t * Math.PI) * 0.22; }  // 矢を撃つ：弓を正面にかまえて、はねる
  else if (f.swing > 0) { const t = 1 - f.swing / 0.2, dir = f.combo % 2 ? -1 : 1; m.pivot.rotation.y = dir * (1.4 - t * 2.8); m.pivot.rotation.x = f.combo === 2 ? -1 + t * 1.6 : 0; }
  else if (f.chara === 'yumi') { m.pivot.rotation.y = 0.2; m.pivot.rotation.x = -0.1; m.bow.position.z = 0.35; }
  else { m.pivot.rotation.y = 0.5; m.pivot.rotation.x = -0.4; }
  m.shield.visible = f.shield > 0; if (f.shield > 0) { m.shield.rotation.y += 0.08; m.shield.material.opacity = 0.5 + 0.35 * Math.sin(now / 60); }
  m.ring.visible = f.charging; if (f.charging) m.ring.scale.setScalar(1 + 0.15 * Math.sin(now / 50));
  m.g.visible = !(f.inv > 0 && Math.floor(f.inv * 15) % 2) && !(lobby && f.id === 1); m.shadow.visible = !(lobby && f.id === 1);
  m.mats[0].color.setHex(f.flash > 0 ? 0xffffff : C.chalk); m.mats[0].emissive && m.mats[0].emissive.setHex(f.flash > 0 ? 0x666666 : 0);
  m.inkMat.color.setHex(f.flash > 0 ? 0xffffff : C_INK_SOFT);  // 墨のスキンも当たると白く光る
  m.shadow.position.set(f.pos.x, 0.02, f.pos.z); m.shadow.scale.setScalar(Math.max(0.4, 1 - f.pos.y * 0.08));
  if (m.avatar) { m.g.rotation.z = 0; m.avatar.sync(f, now); }
}
function update(rawDt) {
  updateParticles(rawDt);
  for (const p of popups) { p.p.y += 1.2 * rawDt; p.life -= rawDt; } popups = popups.filter(p => p.life > 0);
  shake = Math.max(0, shake - rawDt * 1.5);
  if (state !== 'play') return;
  if (paused && !online) return;
  if (hitStop > 0) { hitStop -= rawDt; return; }
  const drawing = stroke && stroke.pts.length > 3;
  timeScale += ((roundOver ? 0.25 : drawing && !online ? 0.3 : 1) - timeScale) * Math.min(1, rawDt * 10);
  const dt = rawDt * timeScale;
  if (roundTimer > 0) {
    roundTimer -= rawDt;
    if (roundTimer <= 0 && roundOver) {
      if (score[0] >= WIN_POINTS || score[1] >= WIN_POINTS) { endMatch(); return; }
      startRound(); return;
    }
  }
  const [p, c] = fighters;
  updateFighter(p, lastPInp = playerInput(), dt);
  if (online) {
    updateRemote(c, dt);
    netTick -= rawDt;
    ping.timer -= rawDt; if (ping.timer <= 0) { ping.timer = 2; netSend({ t: 'ping', ts: performance.now() }); }
    if (netTick <= 0) { netTick = 0.05; netSend({ t: 's', p: p.pos.toArray(), v: p.vel.toArray(), yaw: p.yaw, hp: p.hp, ki: p.ki, sh: p.shield, inv: p.inv, ch: p.charging, g: p.onGround, sk: mySkin, cr: myChara }); }
    if (performance.now() - lastHeard > 6000) { netLost('相手との接続が切れたで'); return; }
  } else if (!lobby) updateFighter(c, roundOver || roundTimer > 0 ? { mx: 0, mz: 0 } : cpuInput(c, p, dt), dt);
  for (const b of bullets) {
    b.m.position.addScaledVector(b.v, dt); b.life -= dt;
    if (Math.random() < 0.5) dust(b.m.position.clone(), fighters[b.owner].color, 1, 0.5, 0.5);
    const t = fighters[1 - b.owner], tc = t.pos.clone().setY(t.pos.y + 1.1);
    if (!t.ko && !(online && t.id === 1) && b.m.position.distanceTo(tc) < b.r + 0.75) {
      if (t.shield > 0) { b.owner = t.id; b.v.multiplyScalar(-1.15); if (b.kind === 'arrow') aimArrow(b); if (online) netSend({ t: 'reflect', id: b.id, p: b.m.position.toArray(), v: b.v.toArray() }); b.m.material = bulletMat(t.id); const sr = S(t); if (sr) sr.reflects++; L('reflect', { who: who(t), bullet: b.lid, kind: b.kind }); sfx('block'); popup(t, 'はね返し！', CSS.shield, 24); }
      else if (damage(t, fighters[b.owner], b.dmg, { x: b.v.x * 0.25, z: b.v.z * 0.25 }, b.kind)) { b.life = 0; b.end = 'hit'; if (online) netSend({ t: 'bgone', id: b.id }); }
    }
    const bp = b.m.position;
    if (bp.y < 0.1 || Math.hypot(bp.x, bp.z) > R + 2) { b.life = 0; b.end = b.end || (bp.y < 0.1 ? 'ground' : 'out'); splat(bp.x, bp.z, fighters[b.owner].css, b.r * 2.5); dust(bp.clone(), fighters[b.owner].color, 6, 3); }
  }
  bullets = bullets.filter(b => { if (b.life > 0) return true; L('bullet_end', { bullet: b.lid, netId: b.id, from: who(fighters[b.src]), owner: who(fighters[b.owner]), kind: b.kind, end: b.end || 'expired', pos: vec(b.m.position) }); scene.remove(b.m); return false; });
  for (const b of bolts) {
    b.t -= dt;
    if (b.t > 0) { b.ring.material.opacity = 0.35 + 0.35 * Math.sin(performance.now() / 40); }
    else if (!b.line) {
      sfx('zap'); shake = 0.4; b.flash = 0.3;
      const pts = []; for (let y = 16; y > 0; y -= 2) pts.push(new THREE.Vector3(b.x + rand(-0.8, 0.8), y, b.z + rand(-0.8, 0.8))); pts.push(new THREE.Vector3(b.x, 0, b.z));
      b.line = new THREE.Mesh(new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pts, false, 'catmullrom', 0), 40, 0.18, 5), boltLineMat);
      scene.add(b.line);
      const t = fighters[1 - b.owner], bd = Math.hypot(t.pos.x - b.x, t.pos.z - b.z); let bh = false; if (bd < 2.9) bh = damage(t, fighters[b.owner], 24, null, 'zigzag');
      L('bolt_strike', { from: who(fighters[b.owner]), dist: r2(bd), hit: bh });
      dust(new THREE.Vector3(b.x, 0.2, b.z), C.bolt, 22, 10, 6); splat(b.x, b.z, '#fff7a8', 2.8);
    } else b.flash -= rawDt;
  }
  bolts = bolts.filter(b => { if (!b.line || b.flash > 0) return true; scene.remove(b.ring); scene.remove(b.line); b.line.geometry.dispose(); return false; });
}
