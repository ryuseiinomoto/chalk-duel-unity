'use strict';
// 入力（キーボード・マウス・タッチ・パッド）
// ================= 入力 =================
const keys = {};
let pendingAttack = false, pendingDash = false, pendingJump = false;
let stroke = null, touchUI = !!(window.matchMedia && matchMedia('(pointer: coarse)').matches);
let joy = null, camTouch = null, chargeHold = null, mouseL = null;
// iPhone の Safari は user-scalable=no を無視してページを拡大することがあるので、試合中は止める
for (const ev of ['gesturestart', 'gesturechange']) document.addEventListener(ev, e => { if (state === 'play') e.preventDefault(); }, { passive: false });
let virt = { x: 0, y: 0 }, lastMouse = null;
const capture = e => { try { glCanvas.setPointerCapture(e.pointerId); } catch (_) {} };
const isLocked = () => document.pointerLockElement === glCanvas;
addEventListener('keydown', e => {
  if (e.repeat) { keys[e.code] = true; return; }
  keys[e.code] = true;
  if (['Space', 'ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Tab'].includes(e.code)) e.preventDefault();
  if (state !== 'play') return;
  if (e.code === 'Space') pendingJump = true;
  if (e.code === 'ShiftLeft' || e.code === 'ShiftRight' || e.code === 'KeyK') pendingDash = true;
  if (e.code === 'KeyJ') pendingAttack = true;
  if (e.code === 'KeyQ' && !stroke) { virt = { x: SW / 2, y: SH / 2 }; if (!isLocked() && lastMouse) virt = { x: lastMouse.x, y: lastMouse.y }; stroke = { id: 'key', t0: performance.now(), pts: [{ x: virt.x, y: virt.y }] }; if (T) T.input.qDraw = (T.input.qDraw || 0) + 1; }
  if (T && /Key[WASD]/.test(e.code)) T.input.keysMove++;
});
addEventListener('keyup', e => { keys[e.code] = false; if (e.code === 'KeyQ' && stroke && stroke.id === 'key') { finishStroke(stroke); stroke = null; } });
addEventListener('blur', () => { for (const k in keys) keys[k] = false; });
glCanvas.addEventListener('contextmenu', e => e.preventDefault());

// ボタン（画面座標、右下基準）
function touchButtons() {
  const s = Math.min(SW, SH) / 400;
  const b = (label, dx, dy, r) => ({ label, x: SW - dx * s, y: SH - dy * s, r: r * s });
  return { attack: b('攻撃', 70, 80, 44), jump: b('ジャンプ', 160, 60, 36), dash: b('ダッシュ', 80, 175, 34), charge: b('ため', 170, 150, 30) };
}
// スマホ：この線より上から指を動かし始めたら「描く」、下からなら左がスティック・右がカメラ。
// 指を置いた場所で役目が決まるので、視点を回す操作と技を描く操作がぶつからへん
const drawZoneY = () => SH * 0.45;
const hitBtn = (p, b) => Math.hypot(p.x - b.x, p.y - b.y) < b.r * 1.15;
const local = e => { const r = glCanvas.getBoundingClientRect(); return { x: e.clientX - r.left, y: e.clientY - r.top }; };

glCanvas.addEventListener('pointerdown', e => {
  if (state !== 'play') return;
  e.preventDefault(); audio(); try { window.focus(); glCanvas.focus({ preventScroll: true }); } catch (_) {}
  const p = local(e);
  if (e.pointerType === 'touch') {
    touchUI = true; capture(e);
    const B = touchButtons();
    if (hitBtn(p, B.jump)) { pendingJump = true; return; }
    if (hitBtn(p, B.attack)) { pendingAttack = true; return; }
    if (hitBtn(p, B.dash)) { pendingDash = true; return; }
    if (hitBtn(p, B.charge)) { chargeHold = e.pointerId; return; }
    if (p.y < drawZoneY()) { if (!stroke) stroke = { id: e.pointerId, t0: performance.now(), pts: [p] }; return; }  // ちょんと触るだけなら攻撃になる
    if (p.x < SW * 0.4 && !joy) { joy = { id: e.pointerId, ox: p.x, oy: p.y, x: p.x, y: p.y }; return; }
    if (!camTouch) camTouch = { id: e.pointerId, x: p.x, y: p.y, sx: p.x, sy: p.y, t: performance.now(), moved: false };
    return;
  }
  // マウス
  if (e.button === 2) { stroke = { id: 'mouse', t0: performance.now(), pts: [isLocked() ? { x: virt.x = SW / 2, y: virt.y = SH / 2 } : p] }; virt = { x: SW / 2, y: SH / 2 }; if (!isLocked()) capture(e); return; }
  if (e.button === 0) {
    if (isLocked()) { pendingAttack = true; return; }
    try { const r = glCanvas.requestPointerLock(); if (r && r.catch) r.catch(() => {}); } catch (_) {}
    mouseL = { x: p.x, y: p.y, moved: false }; capture(e);
  }
});
glCanvas.addEventListener('pointermove', e => {
  if (state !== 'play') return;
  const p = local(e);
  if (e.pointerType === 'touch') {
    if (joy && e.pointerId === joy.id) { joy.x = p.x; joy.y = p.y; }
    if (stroke && e.pointerId === stroke.id) addStrokePt(p);
    if (camTouch && e.pointerId === camTouch.id) {
      const dx = p.x - camTouch.x, dy = p.y - camTouch.y; camTouch.x = p.x; camTouch.y = p.y;
      if (Math.hypot(p.x - camTouch.sx, p.y - camTouch.sy) > 10) camTouch.moved = true;
      rotateCam(dx * 0.006, dy * 0.004, camTouch.moved ? 'touch' : null);
    }
    return;
  }
  if (isLocked()) {
    if (stroke) { virt.x = clamp(virt.x + e.movementX, 0, SW); virt.y = clamp(virt.y + e.movementY, 0, SH); addStrokePt({ x: virt.x, y: virt.y }); }
    else { rotateCam(e.movementX * 0.0028, e.movementY * 0.0022, 'mouse'); if (T) T.input.pointerLock++; }
    return;
  }
  lastMouse = p;
  if (stroke) { addStrokePt(p); return; }
  if (mouseL) {
    const dx = p.x - mouseL.x, dy = p.y - mouseL.y;
    if (Math.abs(dx) + Math.abs(dy) > 2) { mouseL.moved = true; rotateCam(dx * 0.005, dy * 0.004, 'mouse'); mouseL.x = p.x; mouseL.y = p.y; if (T) T.input.dragCam++; }
  }
});
function endPointer(e) {
  if (e.pointerType === 'touch') {
    if (joy && e.pointerId === joy.id) joy = null;
    if (chargeHold === e.pointerId) chargeHold = null;
    if (stroke && e.pointerId === stroke.id) { finishStroke(stroke); stroke = null; }
    if (camTouch && e.pointerId === camTouch.id) { if (!camTouch.moved && performance.now() - camTouch.t < 300) pendingAttack = true; camTouch = null; }
    return;
  }
  if (e.button === 2 && stroke) { finishStroke(stroke); stroke = null; return; }
  if (e.button === 0 && mouseL) { if (!mouseL.moved && !isLocked()) pendingAttack = true; else if (!mouseL.moved && isLocked()) pendingAttack = true; mouseL = null; }
}
glCanvas.addEventListener('pointerup', endPointer);
glCanvas.addEventListener('pointercancel', endPointer);
let lastPadWheel = -1e9;
// トラックパッド：二本指スワイプで視界を回す、ピンチで寄る/引く（Macでは wheel イベントとして届く）
addEventListener('wheel', e => {
  if (state !== 'play' || paused) return;
  e.preventDefault();  // ページのスクロールやブラウザの拡大を止める
  const k = e.deltaMode === 1 ? 16 : e.deltaMode === 2 ? SH : 1;  // 行単位・ページ単位のホイールをピクセルにそろえる
  const dx = e.deltaX * k, dy = e.deltaY * k;
  // ふつうのマウスのホイール（カチカチ回る方）は視界を回さず、寄る/引くだけにする。
  // 見分け方：行/ページ単位、または横の動きなしで 120 の倍数ずつ届く。直前までトラックパッドらしい細かい動きが来ていたら二本指として扱う。
  const wd = e.wheelDeltaY || 0, nowW = performance.now();
  const notch = e.deltaMode !== 0 || (e.deltaX === 0 && wd !== 0 && wd % 120 === 0);
  if (!notch) lastPadWheel = nowW;
  if (notch && !e.ctrlKey && nowW - lastPadWheel > 400) { camDist = clamp(camDist + Math.sign(dy) * 0.6, 4.5, 12); if (T) T.input.wheelZoom = (T.input.wheelZoom || 0) + 1; return; }
  if (e.ctrlKey) { camDist = clamp(camDist + dy * 0.03, 4.5, 12); if (T) T.input.pinchZoom = (T.input.pinchZoom || 0) + 1; return; }
  // 指を動かした向きに視界が回る（ナチュラルスクロールが既定のMacに合わせる）
  rotateCam(-dx * 0.004, -dy * 0.003, 'pad');
  if (T) T.input.wheelCam = (T.input.wheelCam || 0) + 1;
}, { passive: false });
function addStrokePt(p) { const l = stroke.pts[stroke.pts.length - 1]; if (Math.hypot(p.x - l.x, p.y - l.y) > 3) { p.ms = performance.now(); stroke.pts.push(p); } }
// dev：どの道具で回したか（'mouse'／'pad'／'touch'）。エイム補助はこれで「自分で回している」と見て止まる。null は数えない（タップのぶれ）
function rotateCam(dx, dy, dev) { dx = clamp(dx, -0.5, 0.5); dy = clamp(dy, -0.4, 0.4); if (dev && Math.abs(dx) > 0.002) markManualCam(dev); camYaw -= dx; camPitch = clamp(camPitch + dy, -0.05, 0.95); }

