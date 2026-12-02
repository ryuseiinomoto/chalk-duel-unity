// game/index.html を claude.ai の Artifact 用に変換する
// Artifact は <!doctype>/<html>/<head>/<body> を自分で付けるので、中身（title・style・本文）だけを出す。
// css/game.css は <style> に入れる（<head> の版の番号付きの読み込みは使わない）。src/*.js は index.html の読み込みリストの順につないで、
// 前と同じ形（(() => { 'use strict'; … })(); でくるんだ1つの <script>）にする。
// three.js と playlog.js は同じ相対パスのまま一緒に公開する（publish 時に files で渡す）。
// 使い方: node tools/build-artifact.mjs  → dist/artifact/index.html
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const GAME = path.join(ROOT, 'game');
const src = fs.readFileSync(path.join(GAME, 'index.html'), 'utf8');
const pick = (re, name) => { const m = src.match(re); if (!m) throw new Error(`${name} が見つかりません`); return m[1].trim(); };

const body = pick(/<body>([\s\S]*?)<\/body>/i, '<body>');
const title = pick(/(<title>[\s\S]*?<\/title>)/i, '<title>');
const styles = `<style>\n${fs.readFileSync(path.join(GAME, 'css/game.css'), 'utf8')}</style>`;

// 版の番号の行（GAME_VERSION）は <head> の <script> にある。ページのどこにあっても拾い、ゲーム本体の頭に入れる
const verLine = src.match(/^const GAME_VERSION = .*$/m);
if (!verLine) throw new Error('GAME_VERSION の行が見つかりません');
// <body> の読み込み係の <script>（src/ のファイルのリスト）を、ゲーム本体を全部入れた1つの <script> に置きかえる
const loader = body.match(/<script>\n(?:(?!<\/script>)[\s\S])*?for \(const f of \[[\s\S]*?<\/script>/);
if (!loader) throw new Error('読み込み係の <script> が見つかりません');
const list = loader[0].match(/for \(const f of \[([^\]]*)\]\)/);
if (!list) throw new Error('src/ のファイルのリストが見つかりません');
const files = [...list[1].matchAll(/'([^']+)'/g)].map(m => m[1]);
const code = files.map(f => {
  const lines = fs.readFileSync(path.join(GAME, 'src', f + '.js'), 'utf8').split('\n');
  if (lines[0] !== "'use strict';") throw new Error(`src/${f}.js の1行目が 'use strict'; ではありません`);
  return lines.slice(2).join('\n');  // 頭の2行（'use strict'; と説明のコメント）は外す
}).join('');
const script = `<script>\n(() => {\n'use strict';\n${verLine[0]}\n${code}})();\n</script>`;
let bodyOut = body.replace(loader[0], () => script);

// 3Dキャラのモデルは Artifact に置けない種類のファイルなので、文字にして .js として一緒に公開する（files で models/girl.vrm.js を渡す）
const modelPath = path.join(GAME, 'models/girl.vrm');
if (fs.existsSync(modelPath) && body.includes('vendor/avatar.bundle.js')) {
  fs.mkdirSync(path.join(ROOT, 'dist/artifact/models'), { recursive: true });
  fs.writeFileSync(path.join(ROOT, 'dist/artifact/models/girl.vrm.js'), `window.CHALK_MODEL_B64="${fs.readFileSync(modelPath).toString('base64')}";\n`);
  bodyOut = bodyOut.replace('<script src="vendor/avatar.bundle.js"></script>', '<script src="models/girl.vrm.js"></script>\n<script src="vendor/avatar.bundle.js"></script>');
}
const out = `${title}\n${styles}\n${bodyOut}\n`;
const dir = path.join(ROOT, 'dist/artifact');
fs.mkdirSync(dir, { recursive: true });
fs.writeFileSync(path.join(dir, 'index.html'), out);
console.log(`dist/artifact/index.html (${(out.length / 1024).toFixed(1)} KB, src ${files.length} ファイル)`);
