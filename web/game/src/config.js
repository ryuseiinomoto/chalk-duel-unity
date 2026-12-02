'use strict';
// 設定（アリーナの大きさ・数値・色・小さな道具）
// ================= 設定 =================
const R = 15;                         // アリーナ半径
const WIN_POINTS = 3, MAX_HP = 180, KI_MAX = 100, SKILL_COST = 50, BIG_JUMP_COST = 20;
const GRAV = 32, JUMP_V = 11.5, BIG_JUMP_V = 16, MOVE = 7.5, DASH = 24;
const C = { chalk: 0xf4f1e6, p1: 0xffe36b, p2: 0xff8fb8, board: 0x1f3a2e, shield: 0xbfe9ff, bolt: 0xfff7a8, wood: 0x6b4526 };
const CSS = { chalk: '#f4f1e6', p1: '#ffe36b', p2: '#ff8fb8', dim: 'rgba(244,241,230,0.4)', shield: '#bfe9ff' };
const rand = (a, b) => a + Math.random() * (b - a);
const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
const dist2 = (a, b) => Math.hypot(a.x - b.x, a.z - b.z);

