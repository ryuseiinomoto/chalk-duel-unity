'use strict';
// ループ・版の確認・window.__game
// ================= ループ =================
resize(); resetFloor();
let last = performance.now();
function loop(now) {
  const raw = (now - last) / 1000, dt = Math.min(0.033, raw); last = now;
  if (RS && state === 'play') { RS.frames++; if (raw > 0.025) RS.slowFrames++; RS.fpsMin = Math.min(RS.fpsMin, Math.round(1 / Math.max(raw, 0.001))); }
  update(dt);
  for (const f of fighters) syncMesh(f, now);
  updateCamera(dt);
  renderer.render(scene, camera); drawUI();
  logFrame(raw);
  requestAnimationFrame(loop);
}
requestAnimationFrame(loop);
// ---- 古い版が残らんように：開いたとき（と戻ってきたとき）に最新の版を確かめて、古かったら自動で読み込み直す ----
document.getElementById('verNote').textContent = 'v' + GAME_VERSION;
async function checkVersion() {
  try {
    if (!/^https?:$/.test(location.protocol) || state !== 'title' || net || curPeer || localRoom) return;
    const r = await fetch(location.pathname + '?t=' + Date.now(), { cache: 'no-store' }); if (!r.ok) return;
    const m = (await r.text()).match(/GAME_VERSION = '([^']+)'/); if (!m || m[1] === GAME_VERSION) return;
    const q = new URLSearchParams(location.search);
    if (q.get('v') === m[1] || state !== 'title' || net || curPeer || localRoom) { document.getElementById('verNote').textContent = 'v' + GAME_VERSION + '（新しい版 ' + m[1] + ' があるで。ページを開き直してな）'; return; }
    q.set('v', m[1]); L('version_reload', { from: GAME_VERSION, to: m[1] }); location.replace(location.pathname + '?' + q.toString());
  } catch (e) {}
}
checkVersion();
document.addEventListener('visibilitychange', () => { if (!document.hidden) checkVersion(); });
window.__game = { get playlog() { return PL; }, get state() { return state; }, get fighters() { return fighters; }, get chara() { return myChara; }, get bullets() { return bullets; }, get score() { return score; }, recognize, startMatch, get cam() { return { camYaw, camPitch }; }, set camYaw(v) { camYaw = v; }, get aimAssist() { return aimAssist; }, set aimAssist(v) { setAimAssist(!!v, false); } };
