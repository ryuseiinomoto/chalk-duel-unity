'use strict';
// 画面の表示（HP・気・技の表・タッチボタン）
function txt(t, x, y, size, color, align = 'center', weight = 'bold') {
  u.font = `${weight} ${size}px "Hiragino Maru Gothic ProN","Hiragino Sans","Yu Gothic",sans-serif`;
  u.textAlign = align; u.textBaseline = 'middle'; u.fillStyle = color; u.fillText(t, x, y);
}
function bar(x, y, w, h, v, color, right) {
  u.strokeStyle = CSS.chalk; u.lineWidth = 2; u.strokeRect(x, y, w, h); u.fillStyle = color; const fw = w * clamp(v, 0, 1); u.fillRect(right ? x + w - fw : x, y, fw, h);
}
function drawUI() {
  u.setTransform(UDPR, 0, 0, UDPR, 0, 0); u.clearRect(0, 0, SW, SH);
  if (state === 'title' || !fighters.length) return;
  const [p, c] = fighters, s = clamp(Math.min(SW, SH * 1.6) / 900, 0.55, 1.4), pad = 16, bw = Math.min(SW * 0.36, 460);
  txt('あなた（' + CHARAS[p.chara].name + '）', pad, 22 * s, 20 * s, CSS.p1, 'left'); if (!lobby) txt(online ? 'あいて（' + CHARAS[c.chara].name + '）' : 'CPU（' + ['やさしい', 'ふつう', 'つよい'][difficulty] + '）', SW - pad, 22 * s, 20 * s, CSS.p2, 'right');
  bar(pad, 38 * s, bw, 16 * s, p.hp / p.maxHp, CSS.p1); if (!lobby) bar(SW - pad - bw, 38 * s, bw, 16 * s, c.hp / c.maxHp, CSS.p2, true);
  bar(pad, 60 * s, bw * 0.55, 8 * s, p.ki / KI_MAX, p.ki >= SKILL_COST ? CSS.shield : CSS.dim);
  if (!lobby) bar(SW - pad - bw * 0.55, 60 * s, bw * 0.55, 8 * s, c.ki / KI_MAX, c.ki >= SKILL_COST ? CSS.shield : CSS.dim, true);
  u.fillStyle = CSS.chalk; u.fillRect(pad + bw * 0.55 * 0.5, 57 * s, 2, 14 * s); txt('気', pad + bw * 0.55 + 8, 64 * s, 14 * s, CSS.chalk, 'left');
  if (!lobby) for (let i = 0; i < WIN_POINTS; i++) { txt(i < score[0] ? '★' : '☆', SW / 2 - 40 * s - i * 26 * s, 46 * s, 22 * s, CSS.p1); txt(i < score[1] ? '★' : '☆', SW / 2 + 40 * s + i * 26 * s, 46 * s, 22 * s, CSS.p2); }
  if (!lobby) txt('VS', SW / 2, 46 * s, 18 * s, CSS.chalk);
  if (lobby) {  // 待合：部屋番号を右上に大きく出す
    const big = clamp(SW * 0.13, 44, 96), blink = 0.55 + 0.45 * Math.abs(Math.sin(performance.now() / 500));
    txt('部屋コード', SW - pad, 14 * s + 4, Math.max(12, 16 * s), CSS.chalk, 'right');
    txt(lobbyCode, SW - pad, 14 * s + 14 + big * 0.55, big, CSS.p1, 'right');
    u.globalAlpha = blink; txt('友達に伝えて待っててな', SW - pad, 14 * s + 26 + big * 1.1, Math.max(11, 14 * s), CSS.chalk, 'right'); u.globalAlpha = 1;
  }
  if (online && ping.n) txt('通信 ' + Math.round(ping.last) + 'ms', SW - pad, 80 * s, 12 * s, ping.last > 200 ? CSS.p2 : CSS.dim, 'right', 'normal');
  // 相手が画面外なら矢印で知らせる
  const sc = c.pos.clone().setY(c.pos.y + 1.2).project(camera);
  if (!lobby && !c.ko && (sc.z > 1 || Math.abs(sc.x) > 1 || Math.abs(sc.y) > 1)) {
    let ax = sc.x, ay = sc.y; if (sc.z > 1) { ax = -ax; ay = -ay; } const ang = Math.atan2(-ay, ax);
    const ex = SW / 2 + Math.cos(ang) * SW * 0.4, ey = SH / 2 + Math.sin(ang) * SH * 0.38;
    u.save(); u.translate(ex, ey); u.rotate(ang); u.fillStyle = CSS.p2; u.beginPath(); u.moveTo(16, 0); u.lineTo(-8, -10); u.lineTo(-8, 10); u.fill(); u.restore();
  }
  for (const pp of popups) {
    const v = pp.p.clone().project(camera); if (v.z > 1) continue;
    u.globalAlpha = Math.min(1, pp.life * 2); txt(pp.text, (v.x + 1) / 2 * SW, (1 - v.y) / 2 * SH, pp.size * s, pp.color);
  } u.globalAlpha = 1;
  // 描いている線
  if (stroke && stroke.pts.length > 1) {
    u.strokeStyle = p.ki >= SKILL_COST ? CSS.p1 : CSS.dim; u.lineWidth = 6; u.lineCap = u.lineJoin = 'round'; u.globalAlpha = 0.9;
    u.beginPath(); stroke.pts.forEach((q, i) => i ? u.lineTo(q.x, q.y) : u.moveTo(q.x, q.y)); u.stroke(); u.globalAlpha = 1;
  }
  if (stroke && stroke.pts.length > 3) txt('まっすぐ＝砲　まる＝シールド　ジグザグ＝いなずま', SW / 2, SH * 0.2, 16 * s, CSS.p1);
  drawCommands(p, s, pad);
  // よけ方のヒント：いなずまの輪の中にいる／弾が飛んできているとき
  if (!roundOver && !p.ko) {
    const inBolt = bolts.some(b => b.owner !== 0 && !b.line && Math.hypot(b.x - p.pos.x, b.z - p.pos.z) < 3.2);
    // 弾は「こっちに向かってきている」ときだけ（通りすぎた弾や、はね返した弾では出さない）
    const shot = bullets.some(b => { if (b.owner === 0 || b.kind !== 'line') return false; const q = b.m.position, dx = p.pos.x - q.x, dz = p.pos.z - q.z; return dx * dx + dz * dz < 144 && dx * b.v.x + dz * b.v.z > 0; });
    const hint = inBolt || shot;
    if (hint) {
      const blink = Math.sin(performance.now() / 70) > -0.3;
      if (blink) txt(touchUI ? '「ダッシュ」でよけろ！' : 'Shift（ダッシュ）でよけろ！', SW / 2, touchUI ? SH * 0.4 : SH * 0.72, 24 * s, '#fff7a8');
    }
    // 回数は「出はじめた回数」で数える（前は出ている間ずっと毎コマ足していて、数が何百にもなっていた）
    if (hint && !hintOn && T) { T.input.dodgeHints = (T.input.dodgeHints || 0) + 1; L('dodge_hint', { by: inBolt ? 'bolt' : 'shot' }); }
    hintOn = hint;
  } else hintOn = false;
  // 照準の点
  if (!touchUI) { u.fillStyle = 'rgba(244,241,230,0.6)'; u.beginPath(); u.arc(SW / 2, SH / 2, 2.5, 0, 7); u.fill(); }
  if (touchUI) drawTouch(s);
  else if (!isLocked()) txt('クリックでマウス操作（Escでメニュー）　Q押しながら描く', SW / 2, SH - 22, 14 * s, CSS.dim);
  if (roundTimer > 0) { u.fillStyle = 'rgba(0,0,0,0.3)'; u.fillRect(0, SH / 2 - 50 * s, SW, 100 * s); txt(roundMsg, SW / 2, SH / 2, 56 * s, roundMsg === '一本とられた…' ? CSS.p2 : CSS.p1); }
}
// 技のコマンド表（常に表示。Hキーで小さくできる）
let showCmd = true, hintOn = false;
addEventListener('keydown', e => { if (e.code === 'KeyH' && !e.repeat) showCmd = !showCmd; });
function glyph(kind, x, y, r, color) {
  u.strokeStyle = color; u.lineWidth = 2.5; u.lineCap = u.lineJoin = 'round'; u.beginPath();
  if (kind === 'line') { u.moveTo(x - r, y + r * 0.5); u.lineTo(x + r, y - r * 0.5); }
  else if (kind === 'circle') { u.arc(x, y, r * 0.8, 0.3, Math.PI * 2 + 0.1); }
  else { u.moveTo(x - r, y + r * 0.6); u.lineTo(x - r * 0.4, y - r * 0.6); u.lineTo(x + r * 0.2, y + r * 0.6); u.lineTo(x + r, y - r * 0.6); }
  u.stroke();
}
// 文字が多くて毎コマ描くと重いので、別の紙に描いておいて、中身が変わったときだけ描き直す
const cmdCv = document.createElement('canvas'), cmdCtx = cmdCv.getContext('2d'); let cmdKey = '';
function drawCommands(p, s, pad) {
  const key = [touchUI, showCmd, p.ki >= SKILL_COST, p.ki >= BIG_JUMP_COST, SW, SH, UDPR, p.chara].join();
  if (key !== cmdKey) {
    cmdKey = key; cmdCv.width = Math.ceil(Math.min(SW, 420 * Math.max(1, s)) * UDPR); cmdCv.height = Math.ceil(Math.min(SH, 84 * s + 360 * Math.max(1, s)) * UDPR);
    u = cmdCtx; u.setTransform(UDPR, 0, 0, UDPR, 0, 0); u.clearRect(0, 0, SW, SH);
    try { paintCommands(p, s, pad); } finally { u = ui2d; }
  }
  u.drawImage(cmdCv, 0, 0, cmdCv.width / UDPR, cmdCv.height / UDPR);
}
function paintCommands(p, s, pad) {
  const fs = touchUI ? Math.max(9, 10 * s) : Math.max(11, 13 * s), lh = fs * 1.55, x0 = pad, y0 = 84 * s;
  const canSkill = p.ki >= SKILL_COST, canBig = p.ki >= BIG_JUMP_COST;
  if (!showCmd) { txt('H：技の表を出す', x0, y0 + lh / 2, fs, CSS.dim, 'left', 'normal'); return; }
  const skills = touchUI
    ? [['line', '上に まっすぐ描く', 'チョーク砲'], ['circle', '上に まる描く', 'シールド'], ['zigzag', '上に ジグザグ描く', 'いなずま']]
    : [['line', 'Q押しながら まっすぐ', 'チョーク砲'], ['circle', 'Q押しながら まる', 'シールド'], ['zigzag', 'Q押しながら ジグザグ', 'いなずま']];
  const yumi = p.chara === 'yumi';
  const basics = touchUI
    ? [...(yumi ? [['攻撃', '矢を撃つ'], ['近くで攻撃', 'はたいて押し返す']] : []), ['空中で攻撃', 'チョーク弾'], ['空中でジャンプ', '大ジャンプ（気20）'], ['ため 長押し', '気をためる']]
    : [['二本指スワイプ', '視界を回す'], ...(yumi ? [['左クリック', '矢を撃つ'], ['近くで左クリック', 'はたいて押し返す']] : [['左クリック連打', '3連コンボ']]), ['空中で左クリック', 'チョーク弾'], ['Space ×2', '大ジャンプ（気20）'], ['Shift', 'ダッシュ（むてき）'], ['E 長押し', '気をためる']];
  const w = fs * 19, h = lh * (skills.length + basics.length + 2) + 10;
  u.fillStyle = 'rgba(10,22,16,0.55)'; u.fillRect(x0 - 6, y0, w, h);
  u.strokeStyle = 'rgba(244,241,230,0.35)'; u.lineWidth = 1.5; u.strokeRect(x0 - 6, y0, w, h);
  let y = y0 + lh * 0.75;
  txt(canSkill ? '◆ 気の技（今出せる！）' : '◆ 気の技（気が半分いる）', x0, y, fs, canSkill ? CSS.p1 : CSS.dim, 'left'); y += lh;
  for (const [k, cmd, name] of skills) {
    const col = canSkill ? CSS.chalk : CSS.dim;
    glyph(k, x0 + fs * 0.8, y, fs * 0.6, canSkill ? CSS.p1 : CSS.dim);
    txt(cmd, x0 + fs * 2, y, fs, col, 'left', 'normal'); txt(name, x0 + w - 16, y, fs, col, 'right'); y += lh;
  }
  txt('◆ きほん', x0, y, fs, CSS.dim, 'left'); y += lh;
  for (const [cmd, name] of basics) {
    const dim = name.startsWith('大ジャンプ') && !canBig;
    txt(cmd, x0 + fs * 0.4, y, fs, dim ? CSS.dim : CSS.chalk, 'left', 'normal'); txt(name, x0 + w - 16, y, fs, dim ? CSS.dim : CSS.chalk, 'right'); y += lh;
  }
  if (!touchUI) txt('H：この表をかくす　Esc：メニュー・やめる', x0 + w - 16, y0 + h + fs, fs * 0.85, CSS.dim, 'right', 'normal');
}
function drawTouch(s) {
  const B = touchButtons(); u.globalAlpha = 0.6; u.lineWidth = 3;
  for (const k in B) {
    const b = B[k]; u.strokeStyle = CSS.chalk; u.beginPath(); u.arc(b.x, b.y, b.r, 0, 7); u.stroke();
    if (k === 'charge' && chargeHold !== null) { u.fillStyle = 'rgba(255,227,107,0.5)'; u.fill(); }
    txt(b.label, b.x, b.y, Math.max(11, b.r * 0.42), CSS.chalk);
  }
  if (joy) { const R0 = Math.min(SW, SH) * 0.12; u.strokeStyle = CSS.chalk; u.beginPath(); u.arc(joy.ox, joy.oy, R0, 0, 7); u.stroke();
    const jx = joy.x - joy.ox, jy = joy.y - joy.oy, m = Math.hypot(jx, jy), k = m > R0 ? R0 / m : 1; u.fillStyle = CSS.chalk; u.beginPath(); u.arc(joy.ox + jx * k, joy.oy + jy * k, R0 * 0.35, 0, 7); u.fill(); }
  else txt('ここで移動', SW * 0.18, SH * 0.78, 16 * s, CSS.dim);
  // 描くエリアの境目（この線より上に指で描くと技）
  const zy = drawZoneY(), ready = fighters[0].ki >= SKILL_COST;
  u.globalAlpha = stroke ? 0.2 : ready ? 0.55 : 0.3; u.strokeStyle = ready ? CSS.p1 : CSS.chalk; u.lineWidth = 1.5; u.setLineDash([6, 8]);
  u.beginPath(); u.moveTo(0, zy); u.lineTo(SW, zy); u.stroke(); u.setLineDash([]);
  if (!stroke) txt(ready ? '↑ ここより上に指で描くと技！' : '↑ ここより上に描くと技（気が半分いる）', SW - 10, zy - 11, Math.max(10, 13 * s), ready ? CSS.p1 : CSS.chalk, 'right');
  u.globalAlpha = 1;
}

