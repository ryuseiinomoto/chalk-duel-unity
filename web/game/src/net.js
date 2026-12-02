'use strict';
// ネット対戦（PeerJS）
// ================= ネット対戦 =================
function netSend(o) { if (net) { try { net.send(o); } catch (e) {} } }
const setStatus = t => { document.getElementById('netStatus').textContent = t; if (t) netEvent('status', { text: t }); };
function updateRemote(f, dt) {
  for (const k of ['swing', 'flash', 'stun', 'comboT']) f[k] = Math.max(0, f[k] - dt);
  if (f.netT) {
    f.netT.addScaledVector(f.netV, dt); if (f.netT.y < 0) f.netT.y = 0;
    f.pos.lerp(f.netT, Math.min(1, dt * 18)); f.vel.copy(f.netV);
    let dy = f.netYaw - f.yaw; while (dy > Math.PI) dy -= Math.PI * 2; while (dy < -Math.PI) dy += Math.PI * 2; f.yaw += dy * Math.min(1, dt * 18);
  }
  f.walk += Math.hypot(f.vel.x, f.vel.z) * dt * 1.4;
}
function onNet(m) {
  if (!m || typeof m !== 'object') return;
  const nowT = performance.now();
  if (m.t === 'ping') { netSend({ t: 'pong', ts: m.ts }); return; }
  if (m.t === 'pong') { const rtt = nowT - m.ts; if (rtt >= 0 && rtt < 10000) { ping.n++; ping.sum += rtt; ping.max = Math.max(ping.max, rtt); ping.last = rtt; L('ping', { rttMs: Math.round(rtt) }); } return; }
  if (m.t === 's' && T && T.net && online && state === 'play') { const gap = nowT - lastHeard; T.net.stateMsgs++; if (gap > T.net.maxGapMs) T.net.maxGapMs = Math.round(gap); if (gap > 300) T.net.gapsOver300ms++; }
  if (m.t === 'hit' && T && T.net) T.net.hitsReported++;
  lastHeard = nowT;
  if (m.t === 'start') { if (net && !net.host) startMatch(0, true); return; }
  if (m.t === 'rematch') { if (net) startMatch(0, true); return; }
  if (m.t === 'bye') { netLost('相手が対戦をやめたで'); return; }
  if (!online || state === 'title' || fighters.length < 2) return;
  const me = fighters[0], r = fighters[1], num = (x, d = 0) => (typeof x === 'number' && isFinite(x) ? x : d);
  const vec = a => new THREE.Vector3(num(a && a[0]), num(a && a[1]), num(a && a[2]));
  if (m.t === 's') {
    r.netT = vec(m.p); r.netV = vec(m.v); r.netYaw = num(m.yaw); if (!r.netInit) { r.pos.copy(r.netT); r.netInit = true; }
    if ((CHARAS[m.cr] ? m.cr : 'ken') !== r.chara) applyChara(r, m.cr);
    r.hp = clamp(num(m.hp), 0, r.maxHp); r.ki = clamp(num(m.ki), 0, KI_MAX); r.shield = num(m.sh); r.inv = num(m.inv); r.charging = !!m.ch; r.onGround = !!m.g;
    if ((m.sk || 'chalk') !== r.skin) applySkin(r, m.sk);
  } else if (m.t === 'slash') {
    const bash = m.k === 'bash';
    r.swing = 0.2; r.shot = false; r.combo = bash ? 0 : clamp(num(m.combo) | 0, 0, 2); r.yaw = num(m.yaw); sfx('swing'); if (S(r)) { if (bash) S(r).bashes++; else S(r).attacks++; }
    const p = vec(m.p), d = p.distanceTo(me.pos); let da = Math.abs(Math.atan2(me.pos.x - p.x, me.pos.z - p.z) - r.yaw); if (da > Math.PI) da = Math.PI * 2 - da;
    if (bash) { if (d < 3 && da < 1.2 && Math.abs(me.pos.y - p.y) < 1.6) damage(me, r, BASH.dmg, { x: Math.sin(r.yaw) * BASH.kb, z: Math.cos(r.yaw) * BASH.kb, y: BASH.up }, 'bash'); }
    else if (d < 2.6 && da < 1.2 && Math.abs(me.pos.y - p.y) < 1.6) { const kb = r.combo === 2 ? 14 : 4; damage(me, r, [8, 9, 15][r.combo], { x: Math.sin(r.yaw) * kb, z: Math.cos(r.yaw) * kb, y: r.combo === 2 ? 7 : 0 }, 'slash'); }
  } else if (m.t === 'bullet') {
    const kind = m.kind === 'line' || m.kind === 'arrow' ? m.kind : 'air'; if (kind === 'air' && S(r)) S(r).airShots++;
    if (kind === 'arrow') { r.swing = 0.2; r.shot = true; if (S(r)) S(r).arrows++; }  // 相手の弓もはねて見える
    addBullet(1, vec(m.p), vec(m.v), kind === 'line' ? 28 : kind === 'arrow' ? ARROW.dmg : 9, kind === 'line' ? 0.55 : kind === 'arrow' ? ARROW.r : 0.3, kind, String(m.id)); sfx('shot');
  } else if (m.t === 'reflect') {
    const b = bullets.find(b => b.id === m.id); if (b) { b.owner = 1; b.m.position.copy(vec(m.p)); b.v.copy(vec(m.v)); if (b.kind === 'arrow') aimArrow(b); b.m.material = bulletMat(1); b.life = 2; sfx('block'); popup(r, 'はね返し！', CSS.shield, 24); }
  } else if (m.t === 'bgone') {
    const b = bullets.find(b => b.id === m.id); if (b) b.life = 0;
  } else if (m.t === 'bolt') { addBolt(1, clamp(num(m.x), -R, R), clamp(num(m.z), -R, R)); }
  else if (m.t === 'cast') {
    sfx('cast'); dust(r.pos.clone().setY(1), r.color, 14, 7); if (S(r) && S(r).casts[m.type] !== undefined) S(r).casts[m.type]++;
    popup(r, m.type === 'circle' ? 'シールド！' : m.type === 'line' ? 'チョーク砲！' : 'いなずま！', m.type === 'circle' ? CSS.shield : r.css);
  } else if (m.t === 'land') {
    const x = num(m.x), z = num(m.z); dust(new THREE.Vector3(x, 0, z), r.color, 30, 10, 4); splat(x, z, r.css, 3.5);
    if (Math.hypot(me.pos.x - x, me.pos.z - z) < 3.6 && me.pos.y < 1.2) damage(me, r, 14, { x: (me.pos.x - x) * 3, z: (me.pos.z - z) * 3, y: 6 }, 'land');
  } else if (m.t === 'hit') {  // 自分の攻撃が当たった知らせ
    const dmg = clamp(num(m.dmg), 0, 40), A = S(me), B = S(r);
    L('hit_confirmed', { dmg, kind: String(m.kind || ''), oppHp: Math.round(r.hp) });
    me.ki = Math.min(KI_MAX, me.ki + 10); r.flash = 0.15; sfx('hit'); shake = Math.max(shake, 0.12); hitStop = 0.04;
    if (A) { A.dmgDealt += dmg; if (m.kind === 'slash') A.hits++; else if (m.kind === 'air') A.airHits++; else if (m.kind === 'land') A.landHits++; else if (m.kind === 'arrow') A.arrowHits++; else if (m.kind === 'bash') A.bashHits++; else if (A.castHits[m.kind] !== undefined) A.castHits[m.kind]++;
      if (m.kind === 'slash') A.maxCombo = Math.max(A.maxCombo, me.combo + 1); } if (B) B.dmgTaken += dmg;
    if (RS) RS.lastHitKind = String(m.kind || '') || null;  // 相手を倒した技（KOは相手側が決めるので、最後に当たった技を覚えておく）
    dust(r.pos.clone().setY(1.2), r.color, 12, 8); splat(r.pos.x, r.pos.z, r.css, 1.2);
    popups.push({ p: r.pos.clone().add(new THREE.Vector3(0, 2.5, 0)), text: '-' + dmg, color: CSS.chalk, life: 0.8, size: 24 });
  } else if (m.t === 'ko' && !roundOver) {
    if (RS) RS.koBy = RS.lastHitKind;
    L('ko', { who: 'opponent', by: RS ? RS.koBy : null, score: Array.isArray(m.score) ? m.score.slice(0, 2) : null });
    r.ko = true; r.hp = 0; roundOver = true; sfx('ko'); shake = 0.6; timeScale = 0.25;
    if (Array.isArray(m.score)) score = [clamp(num(m.score[0]) | 0, 0, WIN_POINTS), clamp(num(m.score[1]) | 0, 0, WIN_POINTS)]; else score[0]++;
    logRoundEnd(0); dust(r.pos.clone().setY(1), r.color, 40, 12, 8); splat(r.pos.x, r.pos.z, r.css, 3);
    roundMsg = '一本！'; roundTimer = 2.4; setTimeout(() => sfx('point'), 300);
  }
}
function netLost(msg) {
  netEvent('lost', { msg: msg || 'quit', state, online }); if (T && !T.finished && online) { T.result = T.result || 'disconnected'; saveLog(false); }
  const was = online; online = false; if (net) { try { net.close(); } catch (e) {} } net = null;
  if (was || state !== 'play') { state = 'title'; paused = false; document.getElementById('menuScreen').hidden = true; document.getElementById('menuBtn').hidden = true; try { document.exitPointerLock && document.exitPointerLock(); } catch (e) {}
    document.getElementById('resultScreen').hidden = true; document.getElementById('titleScreen').hidden = false; }
  setStatus(msg || '');
}
function netReady(tr) {
  netEvent('connected', { role: tr.host ? 'host' : 'guest' });
  net = tr; lastHeard = performance.now();
  if (tr.host) { netSend({ t: 'start' }); startMatch(0, true); } else setStatus('つながった！はじまるで…');
}
// 今ひらいている部屋（つなぎ口）。新しく部屋を作る／入るときは、前のを必ず閉じる。
// 閉じへんと、自分で作った部屋に自分で入れてしまって、自分の分身と対戦になる
let curPeer = null, hostCode = null, localRoom = null;
function openRoom(code, host) {
  if (net) { try { net.close(); } catch (e) {} net = null; }
  if (curPeer) { try { curPeer.destroy(); } catch (e) {} curPeer = null; }
  if (localRoom) { try { localRoom.close(); } catch (e) {} localRoom = null; }
  hostCode = host ? code : null;
  if (new URLSearchParams(location.search).get('local')) {  // テスト用：同じブラウザの別タブ同士でつなぐ
    const ch = new BroadcastChannel('chalkduel-' + code); let done = false, timer = null;
    const tr = { send: o => ch.postMessage(o), close: () => { clearInterval(timer); ch.close(); }, host };
    ch.onmessage = e => { const d = e.data;
      if (d && d.t === 'hello') { if (host) { ch.postMessage({ t: 'welcome' }); if (!done) { done = true; netReady(tr); } } return; }
      if (d && d.t === 'welcome') { if (!host && !done) { done = true; clearInterval(timer); netReady(tr); } return; }
      onNet(d); };
    if (!host) timer = setInterval(() => ch.postMessage({ t: 'hello' }), 300);
    localRoom = tr; setStatus(host ? `部屋コード ${code}　相手が入るのを待ってるで…` : '部屋をさがしてる…'); if (host) startLobby(code); return;
  }
  if (typeof Peer === 'undefined') { setStatus('ネット対戦はこのページでは使われへん。公開URL版で遊んでな'); return; }
  const id = 'chalkduel-v1-' + code, peer = host ? new Peer(id) : new Peer();
  curPeer = peer; const live = () => peer === curPeer;  // 前の部屋から遅れて届いた知らせは無視する
  const wire = c => {
    c.on('open', () => { if (!live()) { try { c.close(); } catch (e) {} return; } netReady({ send: o => c.send(o), close: () => { try { c.close(); } catch (e) {} try { peer.destroy(); } catch (e) {} if (live()) { curPeer = null; hostCode = null; } }, host }); });
    c.on('data', m => { if (live()) onNet(m); }); c.on('close', () => { if (live()) netLost('相手との接続が切れたで'); }); c.on('error', () => { if (live()) netLost('通信エラーが起きたで'); });
  };
  setStatus(host ? '部屋を作ってる…' : '部屋をさがしてる…');
  peer.on('open', () => { if (!live()) return; if (host) setStatus(`部屋コード ${code}　これを友達に伝えてな。入ってくるのを待ってるで…`); if (host) startLobby(code); else wire(peer.connect(id, { reliable: true })); });
  if (host) peer.on('connection', c => { if (net || !live()) { c.close(); return; } wire(c); });
  peer.on('disconnected', () => { if (live()) netEvent('signal-disconnected'); });
  peer.on('error', e => { if (!live()) return; const t = e && e.type; netEvent('peer-error', { type: t }); if (lobby && t !== 'peer-unavailable') leaveLobby();  // 待合の途中で部屋がこわれたらタイトルに戻す
    setStatus(t === 'unavailable-id' ? 'その部屋コードは使われてる。もう一回押してな' : t === 'peer-unavailable' ? 'その部屋が見つからへん。コードを確かめてな' : 'つながらへんかった（' + (t || 'エラー') + '）'); });
}
document.getElementById('hostBtn').addEventListener('click', () => { audio(); openRoom(String(Math.floor(1000 + Math.random() * 9000)), true); });
document.getElementById('joinBtn').addEventListener('click', () => { audio(); const c = document.getElementById('roomInput').value.replace(/\D/g, ''); if (c.length !== 4) { setStatus('4けたの部屋コードを入れてな'); return; }
  if (c === hostCode && !net) { setStatus(`${c} は自分の部屋のコードやで。友達に入れてもらってな（このまま待ってたらええ）`); return; }
  openRoom(c, false); });
document.getElementById('roomInput').addEventListener('keydown', e => e.stopPropagation());

