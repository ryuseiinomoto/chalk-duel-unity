'use strict';
// サウンド（効果音）
// ================= サウンド =================
let actx = null, swingBuf = null;
function audio() { if (!actx) { try { actx = new (window.AudioContext || window.webkitAudioContext)(); } catch (e) {} } return actx; }
function sfx(type) {
  const a = audio(); if (!a) return; const t = a.currentTime;
  if (type === 'swing') {
    if (!swingBuf) { swingBuf = a.createBuffer(1, a.sampleRate * 0.08, a.sampleRate); const d = swingBuf.getChannelData(0);
      for (let i = 0; i < d.length; i++) d[i] = (Math.random() * 2 - 1) * (1 - i / d.length); }
    const s = a.createBufferSource(); s.buffer = swingBuf; const fl = a.createBiquadFilter(); fl.type = 'bandpass'; fl.frequency.value = 2500;
    const g = a.createGain(); g.gain.value = 0.22; s.connect(fl).connect(g).connect(a.destination); s.start(t); return;
  }
  const P = { hit: [180, 60, 0.12, 'square', 0.2], block: [700, 500, 0.1, 'triangle', 0.2], cast: [400, 900, 0.2, 'sawtooth', 0.12],
    zap: [1200, 80, 0.3, 'sawtooth', 0.18], ko: [300, 40, 0.6, 'square', 0.25], point: [523, 1046, 0.3, 'triangle', 0.2],
    fizzle: [200, 120, 0.15, 'sine', 0.15], dash: [300, 600, 0.08, 'sine', 0.12], jump: [250, 500, 0.12, 'sine', 0.12],
    land: [120, 50, 0.2, 'square', 0.2], shot: [600, 300, 0.08, 'triangle', 0.12] }[type];
  if (!P) return; const o = a.createOscillator(), g = a.createGain();
  o.type = P[3]; o.frequency.setValueAtTime(P[0], t); o.frequency.exponentialRampToValueAtTime(P[1], t + P[2]);
  g.gain.setValueAtTime(P[4], t); g.gain.exponentialRampToValueAtTime(0.001, t + P[2]); o.connect(g).connect(a.destination); o.start(t); o.stop(t + P[2]);
}

