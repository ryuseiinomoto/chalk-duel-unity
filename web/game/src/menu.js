'use strict';
// メニュー（途中でやめる）と試合の終わり
// ---- メニュー（途中でやめる） ----
let paused = false;
const menuBtn = document.getElementById('menuBtn'), menuScreen = document.getElementById('menuScreen');
function openMenu() {
  if (state !== 'play') return; paused = true; L('menu', { a: 'open', online }); try { document.exitPointerLock && document.exitPointerLock(); } catch (e) {}
  for (const k in keys) keys[k] = false; stroke = null; joy = null; chargeHold = null; camTouch = null;
  document.getElementById('menuNote').textContent = online ? 'オンライン対戦中は止まらへんで（相手は動いてる）' : 'ゲームは止まってるで';
  menuScreen.hidden = false;
}
function closeMenu() { L('menu', { a: 'close' }); paused = false; pendingAttack = pendingDash = pendingJump = false;  // 止めている間に押したキー（Space など）で動き出さない
  menuScreen.hidden = true; last = performance.now(); try { glCanvas.focus(); } catch (e) {}
  if (!touchUI) { try { const r = glCanvas.requestPointerLock(); if (r && r.catch) r.catch(() => {}); } catch (e) {} } }
function quitMatch() {
  L('menu', { a: 'quit', online, round: roundNo, score: score.slice() });
  if (T && !T.finished) { T.result = 'quit'; saveLog(false); }
  paused = false; menuScreen.hidden = true;
  if (lobby) { leaveLobby(); setStatus(''); return; }
  if (net) { netSend({ t: 'bye' }); netLost(''); }
  online = false; state = 'title'; menuBtn.hidden = true; document.getElementById('titleScreen').hidden = false;
}
menuBtn.addEventListener('click', openMenu);
// Escでマウス操作を抜けたら、そのままメニューを開く
let wasLocked = false;
document.addEventListener('pointerlockchange', () => {
  const l = isLocked(); if (wasLocked && !l && state === 'play' && !paused) openMenu(); wasLocked = l;
});
document.getElementById('resumeBtn').addEventListener('click', closeMenu);
document.getElementById('quitBtn').addEventListener('click', quitMatch);
addEventListener('keydown', e => { if (e.repeat || state !== 'play') return; if (e.code === 'KeyP' || e.code === 'KeyM') { paused ? closeMenu() : openMenu(); } });

document.querySelectorAll('.logBtn').forEach(b => b.addEventListener('click', async () => {
  if (T) saveLog(false);
  const text = '```json\n' + JSON.stringify(sessionLog) + '\n```';
  const done = () => { const o = b.textContent; b.textContent = 'コピーした！チャットに貼ってな'; setTimeout(() => { b.textContent = 'ログをコピー'; }, 2500); };
  try { await navigator.clipboard.writeText(text); done(); }
  catch (e) { const ta = document.getElementById('logText'); ta.value = text; document.getElementById('logScreen').hidden = false; ta.focus(); ta.select(); }
}));
document.getElementById('logClose').addEventListener('click', () => { document.getElementById('logScreen').hidden = true; });

function endMatch() {
  menuBtn.hidden = true;
  state = 'result'; if (T) { T.result = score[0] > score[1] ? 'win' : 'lose'; L('match_end', { result: T.result, score: score.slice(), sec: +((performance.now() - matchT0) / 1000).toFixed(1), online }); saveLog(true); }
  L('screen', { screen: 'result' });
  try { document.exitPointerLock && document.exitPointerLock(); } catch (e) {}
  const win = score[0] > score[1];
  const rt = document.getElementById('resultText'); rt.textContent = win ? 'しょうり！' : 'まけ…'; rt.style.color = win ? CSS.p1 : CSS.p2;
  document.getElementById('resultScore').textContent = score[0] + ' - ' + score[1];
  document.getElementById('resultScreen').hidden = false;
}

