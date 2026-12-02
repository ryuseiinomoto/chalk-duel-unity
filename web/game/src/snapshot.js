'use strict';
// ログ：状態のスナップショットと重さの記録
// ================= ログ：状態のスナップショット（ログサーバーでは0.1秒おき、それ以外は0.5秒おき）と重さ（5秒おき） =================
let lastPInp = null, snapAcc = 0, perfAcc = 0;
const newFr = () => ({ n: 0, sum: 0, max: 0, slow: 0 });
let fr = newFr(), hist = [0, 0, 0, 0, 0, 0];
const r1 = v => Math.round(v * 10) / 10;
const fSnap = f => ({ pos: vec(f.pos), vel: vec(f.vel), yaw: r2(f.yaw), hp: Math.round(f.hp), ki: Math.round(f.ki), ground: f.onGround, charging: f.charging,
  shield: r2(f.shield), stun: r2(f.stun), inv: r2(f.inv), dash: r2(f.dashT), combo: f.combo, swing: f.swing > 0, ko: f.ko, chara: f.chara });
function logFrame(raw) {
  if (!PL) return;
  frameNo++; PL.tick();
  if (state !== 'play' || fighters.length < 2) { PL.takeInput(); snapAcc = perfAcc = 0; return; }
  const ms = raw * 1000;
  fr.n++; fr.sum += ms; fr.max = Math.max(fr.max, ms); if (ms > 25) fr.slow++;
  hist[ms <= 8 ? 0 : ms <= 17 ? 1 : ms <= 25 ? 2 : ms <= 33 ? 3 : ms <= 50 ? 4 : 5]++;
  snapAcc += raw; perfAcc += raw;
  if (snapAcc >= (PL.mode === 'server' ? 0.1 : 0.5)) {  // ローカルのログサーバー以外では間引く（保存先やメモリを食いすぎないように）
    snapAcc = 0;
    const [p, c] = fighters, sc = c.pos.clone().setY(c.pos.y + 1.2).project(camera), inp = PL.takeInput();
    L('snap', { p: fSnap(p), c: fSnap(c), dist: r2(dist2(p.pos, c.pos)), cpuOnScreen: sc.z < 1 && Math.abs(sc.x) <= 1 && Math.abs(sc.y) <= 1,
      cam: { yaw: r2(camYaw), pitch: r2(camPitch), dist: r2(camDist), aim: aimAssist }, timeScale: r2(timeScale), hitStop: hitStop > 0, roundOver, paused, online, pingMs: online ? Math.round(ping.last) : null, roundTimer: r2(Math.max(0, roundTimer)),
      input: { move: lastPInp ? [r2(lastPInp.mx), r2(lastPInp.mz)] : null, held: inp.held, mouse: inp.mouse, wheel: inp.wheel, locked: isLocked(), drawing: !!stroke, cmdTable: showCmd },
      fx: { bullets: bullets.length, bolts: bolts.length, particles: particles.length },
      frame: { n: fr.n, avgMs: r1(fr.sum / fr.n), maxMs: r1(fr.max), slow: fr.slow } });
    fr = newFr();
  }
  if (perfAcc >= 5) {
    perfAcc = 0; const info = renderer.info, mem = performance.memory;
    L('perf', { frameHist: { le8: hist[0], le17: hist[1], le25: hist[2], le33: hist[3], le50: hist[4], gt50: hist[5] },
      drawCalls: info.render.calls, triangles: info.render.triangles, geometries: info.memory.geometries, textures: info.memory.textures,
      heapMB: mem ? r1(mem.usedJSHeapSize / 1048576) : null, particles: particles.length, view: [Math.round(SW), Math.round(SH)] });
    hist = [0, 0, 0, 0, 0, 0];
  }
}

