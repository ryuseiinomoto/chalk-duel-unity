'use strict';
// ジェスチャー認識（描いた線を技に変える）
// ---- ジェスチャー認識（画面の大きさに合わせて正規化） ----
function recognize(raw) {
  const k = 1600 / Math.max(SW, SH * 16 / 9, 1);
  const pts = raw.map(p => ({ x: p.x * k, y: p.y * k }));
  const d2 = (a, b) => Math.hypot(a.x - b.x, a.y - b.y);
  let len = 0; for (let i = 1; i < pts.length; i++) len += d2(pts[i], pts[i - 1]);
  if (len < 80) return { type: 'tap' };
  const a = pts[0], b = pts[pts.length - 1], d = d2(a, b);
  let minX = 1e9, minY = 1e9, maxX = -1e9, maxY = -1e9;
  pts.forEach(p => { minX = Math.min(minX, p.x); maxX = Math.max(maxX, p.x); minY = Math.min(minY, p.y); maxY = Math.max(maxY, p.y); });
  const size = Math.max(maxX - minX, maxY - minY);
  if (d / len > 0.88) return { type: 'line' };
  let turn = 0;
  for (let i = 2; i < pts.length; i++) {
    const a1 = Math.atan2(pts[i - 1].y - pts[i - 2].y, pts[i - 1].x - pts[i - 2].x), a2 = Math.atan2(pts[i].y - pts[i - 1].y, pts[i].x - pts[i - 1].x);
    let da = a2 - a1; while (da > Math.PI) da -= Math.PI * 2; while (da < -Math.PI) da += Math.PI * 2; turn += da;
  }
  const roundish = Math.min(maxX - minX, maxY - minY) > size * 0.4 && len > 180;
  if (roundish && (d < size * 0.6 || Math.abs(turn) > Math.PI * 1.6)) return { type: 'circle' };
  const rs = [pts[0]]; let acc = 0;
  for (let i = 1; i < pts.length; i++) { acc += d2(pts[i], pts[i - 1]); if (acc >= 22) { rs.push(pts[i]); acc = 0; } }
  let corners = 0, lastC = -9;
  for (let i = 2; i < rs.length - 2; i++) {
    const a1 = Math.atan2(rs[i].y - rs[i - 2].y, rs[i].x - rs[i - 2].x), a2 = Math.atan2(rs[i + 2].y - rs[i].y, rs[i + 2].x - rs[i].x);
    let da = Math.abs(a2 - a1); if (da > Math.PI) da = Math.PI * 2 - da;
    if (da > 1.4 && i - lastC > 2) { corners++; lastC = i; }
  }
  if (corners >= 2 || (corners >= 1 && d / len < 0.6 && len > 250)) return { type: 'zigzag' };
  return { type: 'none', m: { len: Math.round(len), straight: +(d / len).toFixed(2), closeRatio: +(d / size).toFixed(2), corners, turnDeg: Math.round(turn * 180 / Math.PI) } };
}
function finishStroke(s) {
  const me = fighters[0]; if (!me || me.ko || roundOver) return;
  const g = recognize(s.pts);
  if (T) T.strokes[g.type]++; if (RS) RS.strokes[g.type]++;
  const t0 = s.t0 || performance.now(), last = s.pts[s.pts.length - 1];
  const SL = outcome => L('stroke', { src: s.id === 'key' ? 'q-key' : s.id === 'mouse' ? 'right-drag' : 'touch', result: g.type, outcome, m: g.m || null,
    n: s.pts.length, ms: Math.round((last.ms || t0) - t0), holdMs: Math.round(performance.now() - t0), ki: Math.round(me.ki), screen: [Math.round(SW), Math.round(SH)],
    pts: s.pts.map(p => [Math.round(p.x), Math.round(p.y), Math.round((p.ms || t0) - t0)]) });
  if (g.type === 'tap') { SL('tap'); if (s.id === 'key') popup(me, 'Qを押したままマウスで描いてな', CSS.dim, 20); else pendingAttack = true; return; }
  if (g.type === 'none') {
    SL('fail');
    if (T && T.failedStrokes.length < 20) { const st = Math.max(1, Math.ceil(s.pts.length / 24)); T.failedStrokes.push({ m: g.m, pts: s.pts.filter((_, i) => i % st === 0).map(p => [Math.round(p.x), Math.round(p.y)]) }); }
    popup(me, 'しっぱい…', CSS.dim); sfx('fizzle'); return;
  }
  if (me.ki < SKILL_COST) { SL('no-ki'); if (T) T.strokes.noKi++; if (RS) RS.strokes.noKi++; popup(me, '気が足りへん！', CSS.dim); sfx('fizzle'); return; }
  SL('cast'); cast(me, g.type);
}

