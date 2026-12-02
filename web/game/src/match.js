'use strict';
// 待合と、試合・ラウンドの始まり
// ---- 待合：部屋を作ったら、すぐマップに入って友達を待つ（待ってる間は自由に動ける） ----
let lobby = false, lobbyCode = '';
function clearShots() {
  for (const b of bullets) scene.remove(b.m); bullets = [];
  for (const b of bolts) { scene.remove(b.ring); if (b.line) scene.remove(b.line); } bolts = [];
}
function startLobby(code) {
  lobby = true; lobbyCode = String(code); online = false; score = [0, 0]; T = null; RS = null; resetFloor();
  if (!fighters.length) fighters = [makeFighter(0), makeFighter(1)];
  applySkin(fighters[0], mySkin); applyChara(fighters[0], myChara);
  placeFighter(fighters[0], -8); placeFighter(fighters[1], 8); fighters[1].pos.set(0, -200, 0); fighters[1].netT = null;  // 相手はまだおらん
  clearShots(); roundOver = false; roundTimer = 0; roundMsg = ''; camYaw = Math.PI / 2; stroke = null; timeScale = 1; state = 'play';
  document.getElementById('titleScreen').hidden = true; document.getElementById('resultScreen').hidden = true;
  paused = false; menuBtn.hidden = false; document.getElementById('menuScreen').hidden = true;
  L('screen', { screen: 'lobby', code: lobbyCode }); audio(); try { glCanvas.focus(); } catch (e) {}
}
function leaveLobby() {
  if (!lobby) return; lobby = false; state = 'title'; paused = false;
  document.getElementById('menuScreen').hidden = true; menuBtn.hidden = true; try { document.exitPointerLock && document.exitPointerLock(); } catch (e) {}
  document.getElementById('titleScreen').hidden = false; L('screen', { screen: 'title' });
  if (curPeer) { try { curPeer.destroy(); } catch (e) {} } curPeer = null; hostCode = null;
  if (localRoom) { try { localRoom.close(); } catch (e) {} localRoom = null; }
}
function startMatch(d, isOnline) {
  lobby = false;
  online = !!isOnline && !!net; difficulty = d; score = [0, 0]; roundNo = 0; lastHeard = performance.now(); resetFloor(); telemetryStart();
  T.chara = myChara; L('match_start', { difficulty: T.difficulty, matchId: T.matchId, chara: myChara, online, role: online ? (net.host ? 'host' : 'guest') : null }); L('screen', { screen: 'play' });
  if (!fighters.length) fighters = [makeFighter(0), makeFighter(1)];
  applySkin(fighters[0], mySkin); applyChara(fighters[0], myChara); if (!online) { applySkin(fighters[1], 'chalk'); applyChara(fighters[1], 'ken'); }
  startRound(); state = 'play';
  document.getElementById('titleScreen').hidden = true; document.getElementById('resultScreen').hidden = true;
  paused = false; menuBtn.hidden = false; document.getElementById('menuScreen').hidden = true;
  audio(); try { glCanvas.focus(); } catch (e) {}
}
function startRound() {
  const side = online && !net.host ? 8 : -8;
  placeFighter(fighters[0], side); placeFighter(fighters[1], -side); fighters[1].netT = null;
  clearShots();
  roundOver = false; roundMsg = 'ラウンド ' + (score[0] + score[1] + 1); roundTimer = 1.3; camYaw = side < 0 ? Math.PI / 2 : -Math.PI / 2; stroke = null;
  camTarget.set(fighters[0].pos.x, 1.4, fighters[0].pos.z); aimPrevBearing = null; aimVel = 0; aimManualOff = false;  // エイム補助：前のラウンドの位置・動きを引きずらない
  roundStatsStart(); roundNo++;
  L('round_start', { round: roundNo, score: score.slice() });
}

