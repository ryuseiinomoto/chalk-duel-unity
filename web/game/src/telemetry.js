'use strict';
// プレイ記録（改善用データ）と詳しいプレイログ
// ---- プレイ記録（改善用データ） ----
let db = null;
(async () => { try { db = window.claude && window.claude.use ? await window.claude.use('db') : null; } catch (e) { db = null; } })();
let T = null, RS = null, saving = Promise.resolve();
let matchT0 = 0;
const sessionLog = { app: 'chalk-duel', page: location.hostname || 'file', openedAt: new Date().toISOString(), netEvents: [], matches: [] };
// 前に開いたときの記録も引き継ぐ（読み込み直しても消えへん。試合は最新30件まで）
try { const old = JSON.parse(localStorage.getItem('chalkduel-log') || 'null');
  if (old && Array.isArray(old.matches)) sessionLog.matches = old.matches.slice(-29);
  if (old && Array.isArray(old.netEvents)) sessionLog.netEvents = old.netEvents.slice(-120);
} catch (e) {}
function persistLog() { try { localStorage.setItem('chalkduel-log', JSON.stringify(sessionLog)); } catch (e) {} }
const netEvent = (ev, extra) => { if (sessionLog.netEvents.length >= 200) sessionLog.netEvents.shift(); sessionLog.netEvents.push(Object.assign({ at: new Date().toISOString().slice(5, 23), ev }, extra || {})); persistLog(); L('net', Object.assign({ ev }, extra || {})); };
let ping = { n: 0, sum: 0, max: 0, last: 0, timer: 0 };
const newSide = () => ({ dmgDealt: 0, dmgTaken: 0, attacks: 0, hits: 0, dashes: 0, jumps: 0, bigJumps: 0, airShots: 0, airHits: 0, landHits: 0, arrows: 0, arrowHits: 0, bashes: 0, bashHits: 0,
  chargeSec: 0, blocked: 0, casts: { line: 0, circle: 0, zigzag: 0 }, castHits: { line: 0, zigzag: 0 }, reflects: 0, maxCombo: 0 });
const newStrokes = () => ({ tap: 0, line: 0, circle: 0, zigzag: 0, none: 0, noKi: 0 });
function telemetryStart() {
  T = { matchId: Date.now().toString(36) + Math.random().toString(36).slice(2, 6), startedAt: new Date().toISOString(), version: GAME_VERSION,
    sessionId: PL ? PL.sid : null, difficulty: online ? 'オンライン対戦' : ['やさしい', 'ふつう', 'つよい'][difficulty],
    device: { touch: touchUI, w: innerWidth, h: innerHeight, dpr: devicePixelRatio || 1, ua: navigator.userAgent.slice(0, 140),
      cores: navigator.hardwareConcurrency || null, mem: navigator.deviceMemory || null, gpu: GPU_NAME },
    input: { pointerLock: 0, dragCam: 0, keysMove: 0, wheelCam: 0, pinchZoom: 0 }, rounds: [], strokes: newStrokes(),
    failedStrokes: [], errors: [], finished: false, result: null, durationSec: 0 };
  matchT0 = performance.now();
  if (online) { ping = { n: 0, sum: 0, max: 0, last: 0, timer: 0 }; T.net = { role: net.host ? 'host' : 'guest', pingAvgMs: null, pingMaxMs: null, pingSamples: 0, stateMsgs: 0, maxGapMs: 0, gapsOver300ms: 0, hitsSent: 0, hitsReported: 0 }; }
  sessionLog.matches.push(T); if (sessionLog.matches.length > 30) sessionLog.matches.shift();
}
function roundStatsStart() { RS = { t0: performance.now(), p: newSide(), c: newSide(), koBy: null, lastHitKind: null, fpsMin: 999, frames: 0, slowFrames: 0, strokes: newStrokes() }; }
function saveLog(final) {
  if (!T) return; T.updatedAt = new Date().toISOString(); T.score = score.slice(); if (final) T.finished = true;
  T.durationSec = +((performance.now() - matchT0) / 1000).toFixed(1);
  if (T.net && ping.n) { T.net.pingAvgMs = Math.round(ping.sum / ping.n); T.net.pingMaxMs = Math.round(ping.max); T.net.pingSamples = ping.n; }
  try { localStorage.setItem('chalkduel-log', JSON.stringify(sessionLog)); } catch (e) {}
  const data = JSON.parse(JSON.stringify(T));
  L('match_summary', { final: !!final, summary: data });
  if (!db) return;
  saving = saving.then(() => db.collection('playlogs').doc(T.matchId).set(data)).catch(() => {});
}
function logRoundEnd(winner) {
  if (!T || !RS) return;
  const rd = { n: T.rounds.length + 1, winner: winner === 0 ? 'player' : 'cpu', sec: +((performance.now() - RS.t0) / 1000).toFixed(1),
    koBy: RS.koBy, hpLeft: fighters.map(f => Math.round(f.hp)), player: RS.p, cpu: RS.c,
    fpsMin: RS.fpsMin === 999 ? null : RS.fpsMin, slowFramePct: RS.frames ? +(RS.slowFrames / RS.frames * 100).toFixed(1) : 0, strokes: RS.strokes };
  T.rounds.push(rd);
  L('round_end', { winner: rd.winner, sec: rd.sec, koBy: rd.koBy, hpLeft: rd.hpLeft, score: score.slice() });
  setTimeout(() => saveLog(false), 700);  // 保存は少し重いので、KOの瞬間を外す
}
const S = f => f && RS ? (f.id === 0 ? RS.p : RS.c) : null;

// ---- 詳しいプレイログ（docs/logging-design.md）。PlayLog が無くてもゲームは動く ----
const PL = window.PlayLog || null;
function L(type, data) { if (PL) try { PL.ev(type, data); } catch (_) {} }
const GPU_NAME = (() => { try { const gl = renderer.getContext(), ext = gl.getExtension('WEBGL_debug_renderer_info'); return ext ? gl.getParameter(ext.UNMASKED_RENDERER_WEBGL) : null; } catch (_) { return null; } })();
let frameNo = 0, roundNo = 0;
const who = f => f.id === 0 ? 'player' : online ? 'opponent' : 'cpu';  // オンラインでは相手は人
const r2 = v => Math.round(v * 100) / 100;
const vec = v => [r2(v.x), r2(v.y), r2(v.z)];
if (PL) { PL.setContext(() => ({ f: frameNo, mid: T && state !== 'title' ? T.matchId : null, r: T && state === 'play' ? roundNo : null })); PL.start(GAME_VERSION); }
addEventListener('error', e => { if (T && T.errors.length < 10) { const src = e.filename ? ' @' + String(e.filename).split('/').pop() + ':' + e.lineno + ':' + e.colno : ' @外のスクリプト';
  T.errors.push((String(e.message) + src).slice(0, 200)); L('error', { msg: String(e.message).slice(0, 200), file: e.filename || null, line: e.lineno || null, round: roundNo }); } });
document.addEventListener('visibilitychange', () => { if (document.hidden && T && !T.finished && state === 'play') { T.result = 'left-midway'; L('left_midway', { round: roundNo, score: score.slice() }); saveLog(false); } });

