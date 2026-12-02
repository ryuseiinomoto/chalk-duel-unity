'use strict';
// カメラとエイム補助
// ================= カメラ・描画 =================
const camTarget = new THREE.Vector3(-8, 1.4, 0);
// ---- エイム補助：ロックオンではなく「画面に入れておく」程度の手伝い。左右だけで、上下は動かさない ----
// ① 追う：画面の中の相手が照準から離れる向きに動いたら、その動きの一部（follow）だけカメラもついていく
// ② 戻す：相手が keep の線（画面の横幅の真ん中から 55%）より外（画面の端・画面の外）に出たら、その線までゆっくり回して戻す（なめらかに速くなり、maxSpd まで）
// 近い間合い（near より近い）は何もしない（斬る・消すは自動で相手を向くため）。追うは near〜far、戻すは near〜farPull で少しずつ効きはじめる
// （戻すは早めに全力にする：後ろや画面の外の相手が見えないままになりやすいのは中くらいの間合いなので）。
// 自分でカメラを動かしている間は止め、手を止めて quiet 秒たってから fade 秒かけて戻る（強さ・待ち時間は最後にカメラを動かした道具ごと）。
// 自分で相手を画面の外に出したとき（わざと目をそらした）は、戻すのを lookAway 秒待つ。相手から走って逃げている間は戻さない（追うのは続ける）。
const AIM = { near: 4.5, far: 8, farPull: 6, keep: 0.55, keepMin: 0.2, pull: 2.5, maxSpd: 1.6, maxSpdBack: 1.2, accel: 5, lookAway: 1.2, awayHold: 0.4,
  dev: { mouse: { follow: 0.5, pull: 2.5, quiet: 0.35, fade: 0.6 },   // マウス
         pad: { follow: 0.5, pull: 2.5, quiet: 0.6, fade: 0.6 },      // トラックパッド（指を離しても慣性のスクロールが少し続く）
         touch: { follow: 0.65, pull: 3, quiet: 0.15, fade: 0.4 } } }; // スマホ（親指がスティックでふさがるので少し強め）
let aimAssist = (() => { try { return localStorage.getItem('chalkduel-aim') !== 'off'; } catch (e) { return true; } })();
let lastManualCam = -1e9, aimPrevBearing = null, camDev = touchUI ? 'touch' : 'mouse', aimVel = 0, aimManualOff = false, aimAwayUntil = 0;
const wrapA = a => { while (a > Math.PI) a -= Math.PI * 2; while (a < -Math.PI) a += Math.PI * 2; return a; };
function markManualCam(dev) { lastManualCam = performance.now(); camDev = dev; aimVel = 0; }
function aimAssistStep(dt) {
  const [p, o] = fighters, now = performance.now();
  if (!aimAssist || lobby || !p || !o || state !== 'play' || paused || stroke || p.ko || o.ko) { aimPrevBearing = null; aimVel = 0; return; }
  if ((camTouch && (camTouch.moved || now - camTouch.t > 300))) markManualCam('touch');  // 視界の指を置いている間はカメラを持っている（タップの攻撃は数えない）
  const D = AIM.dev[camDev] || AIM.dev.mouse;
  const ox = o.pos.x - p.pos.x, oz = o.pos.z - p.pos.z, d = Math.hypot(ox, oz);
  const bearingP = Math.atan2(ox, oz);  // 自分から見た相手の向き（カメラを回しても変わらない）
  const dB = aimPrevBearing === null ? 0 : wrapA(bearingP - aimPrevBearing); aimPrevBearing = bearingP;
  // カメラの位置から見た相手の向きと、カメラの向きのずれ（画面の左右の位置）
  const fx = Math.sin(camYaw), fz = Math.cos(camYaw), cp = Math.cos(camPitch);
  const cx = camTarget.x - fx * camDist * cp, cz = camTarget.z - fz * camDist * cp;
  const errP = wrapA(bearingP - camYaw);  // 自分から見た相手の向きと、カメラの向きのずれ
  // 相手が自分より後ろ（カメラと自分の間も含む）にいると、カメラからは前に見えても画面の下にはみ出して映らない。そのときは自分から見た向きで回す
  const err = ox * fx + oz * fz < 0 ? errP : wrapA(Math.atan2(o.pos.x - cx, o.pos.z - cz) - camYaw);
  const halfH = Math.atan(Math.tan(camera.fov * Math.PI / 360) * camera.aspect), tH = Math.tan(halfH);
  const u = Math.abs(err) >= Math.PI / 2 - 0.01 ? 9 : Math.tan(Math.abs(err)) / tH;  // 画面の上の左右の位置（1 が画面の端、1 より大きいと画面の外）
  const keepRad = Math.max(Math.atan(AIM.keep * tH), Math.min(0.8 * halfH, AIM.keepMin));  // keep の線の角度。縦向きのスマホ（画面がせまい）でも戻しすぎないように下限をつける
  const since = (now - lastManualCam) / 1000;
  if (since < 0.1) aimManualOff = u > 1;  // 手で回している最中に相手を画面の外に出した＝わざと目をそらした
  // 自分の動き（WASD／スティック）が相手の方か、相手から逃げる方か
  const mv = lastPInp, mm = mv ? Math.hypot(mv.mx, mv.mz) : 0, dot = mm > 0.3 && d > 0.01 ? (mv.mx * ox + mv.mz * oz) / (mm * d) : 0;
  if (dot > 0.3) aimManualOff = false;
  if (dot < -0.5 || (mm > 0.3 && Math.abs(errP) > 1.2)) aimAwayUntil = now + AIM.awayHold * 1000;  // 相手から逃げている／相手に背を向けて動いている間は戻さない（走る向きをねじ曲げない）
  const ramp = far => { const k = clamp((d - AIM.near) / (far - AIM.near), 0, 1); return k * k * (3 - 2 * k); };
  const wF = ramp(AIM.far) * clamp((since - D.quiet) / D.fade, 0, 1);
  const wP = now < aimAwayUntil ? 0 : ramp(AIM.farPull) * clamp((since - (aimManualOff ? AIM.lookAway : D.quiet)) / D.fade, 0, 1);
  let turn = 0;
  if (u < 1 && dB * err > 0) turn += clamp(dB, -0.05, 0.05) * D.follow * wF;  // ①
  const over = Math.abs(err) - keepRad;  // ②（急に回り出さないよう、速さを accel でならす）
  const target = over > 0 ? Math.sign(err) * Math.min(Math.abs(err) > 1.75 ? AIM.maxSpdBack : AIM.maxSpd, over * D.pull) * wP : 0;
  aimVel += clamp(target - aimVel, -AIM.accel * dt, AIM.accel * dt); turn += aimVel * dt;
  camYaw += turn;
  if (T && Math.abs(turn) > 1e-4) T.input.aimAssist = (T.input.aimAssist || 0) + 1;
}
function setAimAssist(on, save = true) {
  aimAssist = on; aimPrevBearing = null;
  if (save) { try { localStorage.setItem('chalkduel-aim', on ? 'on' : 'off'); } catch (e) {} }
  document.querySelectorAll('.aimBtn').forEach(b => { b.setAttribute('aria-checked', String(on)); b.textContent = 'エイム補助：' + (on ? 'ON' : 'OFF'); });
  if (save) L('aim_assist', { on });
}
document.querySelectorAll('.aimBtn').forEach(b => b.addEventListener('click', () => setAimAssist(!aimAssist)));
setAimAssist(aimAssist, false);
function updateCamera(dt) {
  const p = fighters[0]; if (!p) { // タイトル画面：ゆっくり回る
    const t = performance.now() / 6000; camera.position.set(Math.cos(t) * 18, 8, Math.sin(t) * 18); camera.lookAt(0, 0, 0); return;
  }
  camTarget.lerp(new THREE.Vector3(p.pos.x, p.pos.y * 0.6 + 1.4, p.pos.z), Math.min(1, dt * 10));
  aimAssistStep(dt);
  const fx = Math.sin(camYaw), fz = Math.cos(camYaw), cp = Math.cos(camPitch), sp = Math.sin(camPitch);
  camera.position.set(camTarget.x - fx * camDist * cp, camTarget.y + camDist * sp + 0.6, camTarget.z - fz * camDist * cp);
  if (shake > 0) camera.position.add(new THREE.Vector3(rand(-shake, shake), rand(-shake, shake), rand(-shake, shake)));
  camera.lookAt(camTarget.x + fx * 3, camTarget.y + 0.4, camTarget.z + fz * 3);
}
