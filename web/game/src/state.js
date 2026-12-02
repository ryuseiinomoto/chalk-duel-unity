'use strict';
// ゲーム状態（試合の進み具合を入れる変数）
// ================= ゲーム状態 =================
let state = 'title', difficulty = 1, fighters = [], score = [0, 0];
let roundOver = false, roundTimer = 0, roundMsg = '', shake = 0, timeScale = 1, hitStop = 0;
let camYaw = Math.PI / 2, camPitch = 0.32, camDist = 7.5;
let online = false, net = null, netTick = 0, lastHeard = 0;

