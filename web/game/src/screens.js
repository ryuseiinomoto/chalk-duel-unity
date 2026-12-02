'use strict';
// 画面遷移（タイトルと結果の画面のボタン：スキン・キャラ選び、もう一回、もどる）
// ================= 画面遷移 =================
// スキン選択（選んだら覚えておく。3Dキャラは選んだときに読み込みはじめる）
if (SKINS.length > 1) {
  const row = document.getElementById('skinRow'); row.hidden = false;
  row.querySelectorAll('button').forEach(b => { b.hidden = !SKINS.includes(b.dataset.skin); });  // 3Dキャラが読めないときは「ねこ耳パーカー」を出さない
  const show = () => row.querySelectorAll('button').forEach(b => b.classList.toggle('on', b.dataset.skin === mySkin));
  row.querySelectorAll('button').forEach(b => b.addEventListener('click', () => {
    mySkin = b.dataset.skin; try { localStorage.setItem('chalkduel-skin', mySkin); } catch (e) {}
    if (mySkin === 'neko') AV.load(0); show(); L('skin', { skin: mySkin });
  }));
  show(); if (mySkin === 'neko') AV.load(0);
}
{ // キャラ選択（選んだら覚えておく）
  const row = document.getElementById('charaRow'), note = document.getElementById('charaNote');
  const show = () => { row.querySelectorAll('button').forEach(b => b.classList.toggle('on', b.dataset.chara === myChara)); note.textContent = CHARAS[myChara].name + '：' + CHARAS[myChara].note; };
  row.querySelectorAll('button').forEach(b => b.addEventListener('click', () => {
    myChara = b.dataset.chara; try { localStorage.setItem('chalkduel-chara', myChara); } catch (e) {} show(); L('chara', { chara: myChara });
  }));
  show();
}
document.querySelectorAll('#titleScreen button[data-d]').forEach(b => b.addEventListener('click', () => startMatch(+b.dataset.d)));
document.getElementById('againBtn').addEventListener('click', () => { if (net) { netSend({ t: 'rematch' }); startMatch(0, true); } else startMatch(difficulty); });
document.getElementById('backBtn').addEventListener('click', () => {
  if (net) netLost('');
  state = 'title'; L('screen', { screen: 'title' }); document.getElementById('resultScreen').hidden = true; document.getElementById('titleScreen').hidden = false;
});

