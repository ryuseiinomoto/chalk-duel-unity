#!/usr/bin/env node
// 手元の確認をまとめて走らせ、PR にそのまま貼れる「確認表」を出す（Unity 版）。
//
//   git fetch origin                     # 先に origin/dev を新しくしておく（比べる相手は origin/dev。無ければ origin/main）
//   node tools/check.mjs                 # Unity を使わない確認だけ（数秒）。前に走らせた Unity の結果が新しければ表に入れる
//   node tools/check.mjs --unity         # tools/unity-check.sh も走らせる（コンパイル・EditMode・PlayMode。数分）
//   node tools/check.mjs --base <ref>    # 比べる相手を変える
//   node tools/check.mjs --no-save       # Logs/checks/ に保存しない
//
// 確認するもの
//   1. 差分の書式       … git diff --check（衝突マーカー・行末の空白）と、まだ追跡していない新しいファイル
//   2. .meta の組       … Assets/ の下のファイル・フォルダに .meta があるか、中身のない .meta が残っていないか
//   3. Core の決まり    … Assets/ChalkDuel/Core/ の .cs が UnityEngine を使っていないか（素の C# にする決まり）
//   4. Unity の版       … ProjectSettings/ProjectVersion.txt が変わっていたら「要確認」（版をそろえる決まり）
//   5. テストの増減     … [Test]／[UnityTest]／[TestCase] の付いたメソッドを、分かれ目と今とで比べる
//   6. Unity コンパイル・EditMode・PlayMode … tools/unity-check.sh の結果（Logs/unity-check/）を読む
//
// 結果は標準出力に Markdown で出し、Logs/checks/<日時>_<ブランチ>.md にも残す（Logs/ は git に入らない）。
// 1 つでも「失敗」があれば終了コード 1。

import { execFileSync, spawnSync } from 'node:child_process';
import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';

const argv = process.argv.slice(2);
const opt = (name) => {
  const i = argv.indexOf(name);
  return i >= 0 && argv[i + 1] && !argv[i + 1].startsWith('--') ? argv[i + 1] : undefined;
};
const save = !argv.includes('--no-save');
const runUnity = argv.includes('--unity');

const MAXBUF = 64 * 1024 * 1024;
const git = (...a) => execFileSync('git', a, { encoding: 'utf8', maxBuffer: MAXBUF });
const gitTry = (...a) => spawnSync('git', a, { encoding: 'utf8', maxBuffer: MAXBUF });
const lines = (s) => s.split('\n').filter(Boolean);

const root = git('rev-parse', '--show-toplevel').trim();
process.chdir(root);

const branch = git('rev-parse', '--abbrev-ref', 'HEAD').trim();
const head = git('rev-parse', '--short', 'HEAD').trim();
const dirty = git('status', '--porcelain').trim() !== '';

// 比べる相手は chalk-duel-unity の dev（作業の本線。PR は dev に向けて出す）。dev が手元に無ければ main。
// Web 版のリポジトリと git を共有していて origin が Web 版のときは、URL に chalk-duel-unity を含む remote を選ぶ
function defaultBase() {
  const remotes = lines(git('remote', '-v')).map((l) => l.split(/\s+/));
  const unity = remotes.find(([, url]) => /chalk-duel-unity(\.git)?$/.test(url));
  const remote = unity ? unity[0] : 'origin';
  const hasDev = gitTry('rev-parse', '--verify', '--quiet', `${remote}/dev^{commit}`).status === 0;
  return `${remote}/${hasDev ? 'dev' : 'main'}`;
}
const base = opt('--base') ?? defaultBase();
let baseSha = null;
let baseDate = null;
let mergeBase = null;
{
  const r = gitTry('rev-parse', '--verify', '--quiet', `${base}^{commit}`);
  if (r.status === 0) {
    baseSha = r.stdout.trim();
    baseDate = git('log', '-1', '--format=%cd', '--date=format:%Y-%m-%d %H:%M', baseSha).trim();
    const m = gitTry('merge-base', baseSha, 'HEAD');
    if (m.status === 0) mergeBase = m.stdout.trim();
  }
}

const results = []; // { name, how, status: 'pass'|'fail'|'warn'|'skip', detail }
const add = (name, how, status, detail = '') => results.push({ name, how, status, detail });

const untracked = lines(git('ls-files', '--others', '--exclude-standard')).filter((f) => fs.existsSync(f));
const files = [...lines(git('ls-files')), ...untracked].filter((f) => fs.existsSync(f) && fs.statSync(f).isFile());

// 変わったファイル（分かれ目から作業ツリーまで。まだコミットしていないもの・新しいファイルも含む）
const changes = []; // { st, file, from }
if (mergeBase) {
  for (const l of lines(git('diff', '-M', '--name-status', mergeBase))) {
    const [st, a, b] = l.split('\t');
    if (st.startsWith('R')) changes.push({ st: 'R', file: b, from: a });
    else changes.push({ st: st[0], file: a });
  }
  for (const f of untracked) if (!changes.some((c) => c.file === f)) changes.push({ st: 'A', file: f });
  changes.sort((x, y) => x.file.localeCompare(y.file));
}
const changedSet = new Set(changes.filter((c) => c.st !== 'D').map((c) => c.file));
const deletedSet = new Set([...changes.filter((c) => c.st === 'D').map((c) => c.file), ...changes.filter((c) => c.from).map((c) => c.from)]);
const showBase = (f) => (mergeBase ? gitTry('show', `${mergeBase}:${f}`) : { status: 1 });

// 問題を「この差分で変えたところ」と「もとからあるところ」に分けて、結果を決める
function judge(name, how, bad, mineOf) {
  if (!bad.length) return add(name, how, 'pass');
  const mine = bad.filter((b) => !mergeBase || mineOf(b));
  const old = bad.filter((b) => mergeBase && !mineOf(b));
  const show = [...mine.map((b) => b.text), ...old.map((b) => `${b.text}（この差分では変えていないところ）`)];
  const detail = show.slice(0, 10).join('<br>') + (show.length > 10 ? `<br>ほか ${show.length - 10} 件` : '');
  add(name, how, mine.length ? 'fail' : 'warn', detail);
}

// ---- 1. 差分の書式 ----
if (mergeBase) {
  const found = []; // { file, line, kind: 'conflict'|'conflict-mid'|'space' }
  const fileLines = {};
  const lineText = (f, n) => {
    if (!(f in fileLines)) fileLines[f] = fs.existsSync(f) ? fs.readFileSync(f, 'utf8').split('\n') : [];
    return fileLines[f][n - 1] ?? '';
  };
  // 出力は「ファイル:行: 内容」。行末の空白のときだけ次に「+その行」が付く（衝突マーカーには付かない）
  const r = gitTry('diff', '--check', mergeBase, '--', '.', ':(exclude)*.meta', ':(exclude)*.asset', ':(exclude)*.mat', ':(exclude)*.unity', ':(exclude)*.prefab');
  for (const l of lines(r.stdout || '')) {
    const h = l.match(/^(.+?):(\d+): (.+)$/);
    if (!h || l.startsWith('+')) continue;
    const kind = /conflict marker/i.test(h[3]) ? (/^={7}/.test(lineText(h[1], +h[2])) ? 'conflict-mid' : 'conflict') : 'space';
    found.push({ file: h[1], line: h[2], kind });
  }
  // git diff は追跡していない新しいファイルを見ないので、そこだけ自分で見る（Unity が書く YAML は除く）
  for (const f of untracked) {
    if (/\.(meta|asset|mat|unity|prefab|vrm|png|jpg|ttf|otf)$/i.test(f) || fs.statSync(f).size > 4 * 1024 * 1024) continue;
    const text = fs.readFileSync(f, 'utf8');
    if (text.includes('\0')) continue; // バイナリ
    text.split('\n').forEach((l, i) => {
      if (/^(<{7}|>{7})( |\r?$)/.test(l)) found.push({ file: f, line: i + 1, kind: 'conflict' });
      else if (/^={7}\r?$/.test(l)) found.push({ file: f, line: i + 1, kind: 'conflict-mid' });
      else if (/[ \t]+\r?$/.test(l)) found.push({ file: f, line: i + 1, kind: 'space' });
    });
  }
  // 「=======」だけの行は Markdown の見出しの下線でも使うので、同じファイルに <<<<<<< か >>>>>>> があるときだけ衝突とみなす
  const realConflict = new Set(found.filter((x) => x.kind === 'conflict').map((x) => x.file));
  const label = (x) =>
    x.kind === 'space' ? '行末の空白' : x.kind === 'conflict' || realConflict.has(x.file) ? '衝突マーカー' : '「=======」の行（見出しの下線なら問題なし）';
  const conflict = found.some((x) => x.kind === 'conflict');
  const shown = found.slice(0, 8).map((x) => `\`${x.file}:${x.line}\` ${label(x)}`);
  if (found.length > 8) shown.push(`ほか ${found.length - 8} か所`);
  add(
    '差分の書式（衝突マーカー・行末の空白）',
    '`git diff --check`＋追跡していない新しいファイル（Unity が書く YAML は除く）',
    !found.length ? 'pass' : conflict ? 'fail' : 'warn',
    found.length ? `${found.length} か所: ` + shown.join('<br>') : '',
  );
} else {
  add('差分の書式（衝突マーカー・行末の空白）', '`git diff --check`', 'skip', `\`${base}\` との分かれ目が見つからない（\`git fetch\` してから \`--base\` を指定）`);
}

// ---- 2. .meta の組 ----
{
  // Unity が読まないもの：「.」で始まる・「~」で終わる名前、cvs、*.tmp
  const unityIgnores = (p) => p.split('/').some((s) => s.startsWith('.') || s.endsWith('~') || s.toLowerCase() === 'cvs' || s.endsWith('.tmp'));
  const inAssets = files.filter((f) => f.startsWith('Assets/') && !unityIgnores(f));
  const have = new Set(inAssets);
  const dirs = new Set();
  for (const f of inAssets) {
    const parts = f.split('/');
    for (let i = 2; i < parts.length; i++) dirs.add(parts.slice(0, i).join('/'));
  }
  const bad = [];
  for (const f of inAssets.filter((f) => !f.endsWith('.meta'))) {
    if (!have.has(f + '.meta')) bad.push({ text: `\`${f}\` の .meta がない`, mine: changedSet.has(f) });
  }
  for (const d of dirs) {
    if (!have.has(d + '.meta')) bad.push({ text: `フォルダ \`${d}/\` の .meta がない`, mine: [...changedSet].some((c) => c.startsWith(d + '/')) });
  }
  for (const m of inAssets.filter((f) => f.endsWith('.meta'))) {
    const target = m.slice(0, -5);
    if (!have.has(target) && !dirs.has(target)) {
      bad.push({ text: `\`${m}\` だけ残っている（\`${target}\` がない。空のフォルダは git に入らない）`, mine: changedSet.has(m) || deletedSet.has(target) });
    }
  }
  judge('.meta の組', '`Assets/` の下のファイル・フォルダと `.meta` を突き合わせる（' + inAssets.length + ' ファイル）', bad, (b) => b.mine);
}

// ---- 3. Core の決まり ----
{
  const core = files.filter((f) => f.startsWith('Assets/ChalkDuel/Core/') && f.endsWith('.cs'));
  const bad = [];
  for (const f of core) {
    fs.readFileSync(f, 'utf8')
      .split('\n')
      .forEach((l, i) => {
        const code = l.replace(/\/\/.*$/, '');
        if (/\bUnityEngine\b/.test(code)) bad.push({ text: `\`${f}:${i + 1}\` UnityEngine を使っている`, file: f });
      });
  }
  judge('Core が UnityEngine を使っていない', '`Assets/ChalkDuel/Core/` の .cs を読む（' + core.length + ' ファイル）', bad, (b) => changedSet.has(b.file));
}

// ---- 4. Unity の版 ----
const pvPath = 'ProjectSettings/ProjectVersion.txt';
const verOf = (text) => (text.match(/m_EditorVersion:\s*(\S+)/) || [])[1];
const projectVersion = fs.existsSync(pvPath) ? verOf(fs.readFileSync(pvPath, 'utf8')) : undefined;
if (mergeBase) {
  const prev = showBase(pvPath);
  const before = prev.status === 0 ? verOf(prev.stdout) : undefined;
  add(
    'Unity の版',
    '`' + pvPath + '` を分かれ目と比べる',
    before === projectVersion ? 'pass' : 'warn',
    before === projectVersion ? `${projectVersion} のまま` : `${before ?? '（なし）'} → ${projectVersion ?? '（なし）'}（版を変えるなら README も直し、みんなに知らせる）`,
  );
}

// ---- 5. テストの増減 ----
function testsIn(text) {
  const out = new Set();
  const classes = [...text.matchAll(/\bclass\s+(\w+)/g)].map((m) => ({ at: m.index, name: m[1] }));
  // 属性の中の [] は 1 段まで（[TestCase(new[] { 1 })] など）
  const attr = String.raw`\[(?:[^\[\]]|\[[^\[\]]*\])*\]`;
  const re = new RegExp(
    String.raw`\[(?:Test|UnityTest|TestCase|TestCaseSource)\b(?:[^\[\]]|\[[^\[\]]*\])*\](?:\s*${attr})*\s*(?:(?:public|internal|private|protected|static|async)\s+)*[\w.<>\[\],]+\s+(\w+)\s*\(`,
    'g',
  );
  for (const m of text.matchAll(re)) {
    const cls = classes.filter((c) => c.at < m.index).pop();
    out.add(`${cls ? cls.name + '.' : ''}${m[1]}`);
  }
  return out;
}
{
  const isTestFile = (f) => f.startsWith('Assets/') && f.endsWith('.cs');
  const now = new Set();
  for (const f of files.filter(isTestFile)) for (const t of testsIn(fs.readFileSync(f, 'utf8'))) now.add(t);
  if (mergeBase) {
    const before = new Set();
    for (const f of lines(git('ls-tree', '-r', '--name-only', mergeBase, '--', 'Assets')).filter(isTestFile)) {
      const r = showBase(f);
      if (r.status === 0) for (const t of testsIn(r.stdout)) before.add(t);
    }
    const added = [...now].filter((t) => !before.has(t)).sort();
    const removed = [...before].filter((t) => !now.has(t)).sort();
    const detail = [
      `${before.size} → ${now.size}`,
      added.length ? '足した: ' + added.map((t) => `\`${t}\``).join('、') : '',
      removed.length ? '消した: ' + removed.map((t) => `\`${t}\``).join('、') : '',
    ].filter(Boolean);
    add(
      'テストの増減',
      '`[Test]`・`[UnityTest]`・`[TestCase]` の付いたメソッドを分かれ目と比べる',
      removed.length ? 'warn' : 'pass',
      detail.join('<br>') + (removed.length ? '<br>消した理由を PR に書く' : ''),
    );
  }
}

// ---- 6. Unity コンパイル・EditMode・PlayMode ----
const outDir = path.join('Logs', 'unity-check');
const stampFile = path.join(outDir, 'check-stamp.json');
const unityPath = process.env.UNITY || `/Applications/Unity/Hub/Editor/${projectVersion}/Unity.app/Contents/MacOS/Unity`;

// Unity に渡す中身（Assets・Packages・ProjectSettings）の指紋。HEAD の木＋コミットしていない差分＋新しいファイル。
// ファイルの時刻は Unity が走るときに書きかえるので使わない
const UNITY_DIRS = ['Assets', 'Packages', 'ProjectSettings'];
function fingerprint() {
  const h = crypto.createHash('sha1');
  for (const p of UNITY_DIRS) h.update(`${p}:${(gitTry('rev-parse', `HEAD:${p}`).stdout || '').trim()}\n`);
  h.update(execFileSync('git', ['diff', 'HEAD', '--binary', '--', ...UNITY_DIRS], { maxBuffer: MAXBUF }));
  const fresh = lines(git('ls-files', '--others', '--exclude-standard', '--', ...UNITY_DIRS)).filter((f) => fs.existsSync(f)).sort();
  for (const f of fresh) {
    h.update(`\n${f}\n`);
    h.update(fs.readFileSync(f));
  }
  return h.digest('hex');
}
const fmt = (ms) => {
  const d = new Date(ms);
  const p = (n) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())} ${p(d.getHours())}:${p(d.getMinutes())}`;
};

const editXml = path.join(outDir, 'editmode.xml');
const editLog = path.join(outDir, 'editmode.log');
const playXml = path.join(outDir, 'playmode.xml');
const playLog = path.join(outDir, 'playmode.log');
// 結果のファイルの時刻と大きさ。--unity のあとで tools/unity-check.sh を直接走らせて結果が入れかわったら、指紋の記録は使わない
const resultSig = () =>
  [editXml, editLog, playXml, playLog].map((f) => (fs.existsSync(f) ? `${fs.statSync(f).mtimeMs}:${fs.statSync(f).size}` : '-')).join('|');

const fpNow = fingerprint();
let unityNote = null; // 結果を使えない理由
let when = ''; // 前に走らせた結果を使うときの前書き
if (runUnity) {
  if (!fs.existsSync(unityPath)) {
    unityNote = `Unity ${projectVersion} が \`${unityPath}\` にない`;
  } else {
    process.stderr.write('tools/unity-check.sh を走らせている（数分かかる）…\n');
    fs.rmSync(stampFile, { force: true });
    const r = spawnSync('bash', ['tools/unity-check.sh', outDir], { encoding: 'utf8', maxBuffer: MAXBUF, env: { ...process.env, UNITY: unityPath } });
    process.stderr.write((r.stdout || '') + (r.stderr || ''));
    if (r.status === 2 || r.status === null) unityNote = '走らせられなかった: ' + (lines(r.stdout || '').pop() || r.error?.message || '?');
    // 走らせる前の中身の指紋を残す（あとで --unity なしで走らせたとき、同じ中身なら結果を使う）
    else fs.writeFileSync(stampFile, JSON.stringify({ fingerprint: fpNow, results: resultSig(), at: Date.now(), head }, null, 2));
  }
} else if (!fs.existsSync(stampFile)) {
  unityNote = fs.existsSync(path.join(outDir, 'editmode.log'))
    ? '前の結果がどの中身で走らせたものか分からない（`tools/unity-check.sh` を直接走らせた）'
    : 'まだ走らせていない';
} else {
  const stamp = JSON.parse(fs.readFileSync(stampFile, 'utf8'));
  if (stamp.results !== resultSig()) unityNote = '前の結果がどの中身で走らせたものか分からない（`--unity` のあとで `tools/unity-check.sh` を直接走らせた）';
  else if (stamp.fingerprint !== fpNow) unityNote = `前の結果（${fmt(stamp.at)}・\`${stamp.head}\`）のあとで中身が変わった`;
  else when = `前に走らせた結果（${fmt(stamp.at)}、中身は今と同じ）。`;
}

function readRun(xml) {
  if (!fs.existsSync(xml)) return null;
  const s = fs.readFileSync(xml, 'utf8');
  const top = s.match(/<test-run\b[^>]*>/);
  if (!top) return null;
  const at = (k) => +((top[0].match(new RegExp(`\\b${k}="(\\d+)"`)) || [])[1] ?? 0);
  const failed = [...s.matchAll(/<test-case\b[^>]*\bfullname="([^"]+)"[^>]*\bresult="(Failed|Inconclusive)"/g)].map((m) => m[1]);
  return { total: at('total'), passed: at('passed'), failed: at('failed'), skipped: at('skipped'), failedNames: failed };
}

{
  const how = runUnity ? '`tools/unity-check.sh`（このとき走らせた）' : '`tools/unity-check.sh` の結果を読む';
  if (unityNote) {
    const tail = runUnity ? '' : '。`node tools/check.mjs --unity` で走らせる';
    add('Unity コンパイル', how, 'skip', `未コンパイル（${unityNote}${tail}）`);
    add('EditMode テスト', how, 'skip', unityNote);
    add('PlayMode テスト（場面の絵）', how, 'skip', unityNote);
  } else {
    const log = fs.existsSync(editLog) ? fs.readFileSync(editLog, 'utf8') : '';
    const cs = [...new Set(lines(log).filter((l) => /error CS\d+/.test(l)).map((l) => l.replace(/^.*?(Assets\/)/, '$1').trim()))];
    const shader = [...new Set(lines(log).filter((l) => /Shader error/.test(l)).map((l) => l.trim()))];
    const edit = readRun(editXml);
    if (cs.length) add('Unity コンパイル', how, 'fail', when + cs.slice(0, 6).map((l) => `\`${l}\``).join('<br>') + (cs.length > 6 ? `<br>ほか ${cs.length - 6} 件` : ''));
    else if (!log) add('Unity コンパイル', how, 'skip', '未コンパイル（ログがない）');
    else if (!edit) add('Unity コンパイル', how, 'warn', when + 'エラー CS は出ていないが、テストが動いていない。`' + editLog + '` を見る');
    else add('Unity コンパイル', how, shader.length ? 'warn' : 'pass', when + (shader.length ? 'シェーダーのエラー: ' + shader.slice(0, 3).join('<br>') : 'エラー CS なし'));

    const row = (name, run, extra = '') => {
      if (!run) return add(name, how, cs.length ? 'skip' : 'warn', cs.length ? 'コンパイルエラーで動かなかった' : '結果のファイルがない');
      const list = run.failedNames.slice(0, 5).map((n) => `\`${n}\``).join('<br>');
      add(
        name,
        how,
        run.failed ? 'fail' : run.total ? 'pass' : 'warn',
        `${when}${run.passed} / ${run.total} 通過（失敗 ${run.failed}・とばした ${run.skipped}）` + (list ? '<br>' + list : '') + extra,
      );
    };
    row('EditMode テスト', edit);
    const shots = path.join(outDir, 'shots');
    const n = fs.existsSync(shots) ? fs.readdirSync(shots).filter((f) => /\.png$/i.test(f)).length : 0;
    const playLogText = fs.existsSync(playLog) ? fs.readFileSync(playLog, 'utf8') : '';
    const ex = [...new Set(lines(playLogText).filter((l) => /^(NullReferenceException|\S*Exception:)/.test(l)))].slice(0, 3);
    row('PlayMode テスト（場面の絵）', readRun(playXml), (n ? `<br>絵 ${n} 枚: \`${shots}/\`` : '') + (ex.length ? '<br>ログの例外: ' + ex.map((e) => `\`${e}\``).join('<br>') : ''));
  }
}

// ---- 表を組み立てる ----
const mark = { pass: '✅ 通った', fail: '❌ 失敗', warn: '⚠️ 要確認', skip: '⏭ 未実施' };
const nowDate = new Date();
const pad = (n) => String(n).padStart(2, '0');
const ymd = `${nowDate.getFullYear()}-${pad(nowDate.getMonth() + 1)}-${pad(nowDate.getDate())}`;
const hms = `${pad(nowDate.getHours())}:${pad(nowDate.getMinutes())}:${pad(nowDate.getSeconds())}`;
const stLabel = { A: '追加', M: '変更', D: '削除', R: '移動', C: '複製', T: '種類変更' };
const cell = (s) => s.replaceAll('|', '\\|').replaceAll('\n', ' ');

const out = [];
out.push(`### 自動チェック（\`node tools/check.mjs${runUnity ? ' --unity' : ''}\`）`);
out.push('');
out.push(`- 実行: ${ymd} ${hms} / ブランチ \`${branch}\` @ \`${head}\`${dirty ? '（コミットしていない変更あり）' : ''} / Unity ${projectVersion ?? '?'} / Node ${process.version}`);
out.push(
  baseSha
    ? `- 比べた相手: \`${base}\` = \`${baseSha.slice(0, 7)}\`（${baseDate}）、分かれ目 \`${mergeBase ? mergeBase.slice(0, 7) : 'なし'}\``
    : `- 比べた相手: \`${base}\` が見つからない`,
);
out.push('');
out.push('| 確認 | やり方 | 結果 | 詳細 |');
out.push('| --- | --- | --- | --- |');
for (const r of results) out.push(`| ${r.name} | ${r.how} | ${mark[r.status]} | ${cell(r.detail)} |`);
out.push('');
if (mergeBase) {
  const shown = changes.filter((c) => !c.file.endsWith('.meta'));
  const metas = changes.length - shown.length;
  out.push(`<details><summary>変わったファイル（${shown.length}${metas ? `、ほかに .meta ${metas}` : ''}）</summary>`);
  out.push('');
  for (const c of shown) out.push(`- ${stLabel[c.st] ?? c.st}: \`${c.file}\`${c.from ? `（← \`${c.from}\`）` : ''}`);
  out.push('');
  out.push('</details>');
  out.push('');
}
out.push('> 自動チェックが見るのは、コンパイル・テスト・決まりごとまで。エディタで遊んで確かめたこと・iPhone の実機で見たことは、PR の「手で確かめたこと」の表に書く。');

const report = out.join('\n') + '\n';
process.stdout.write(report);

if (save) {
  const dir = path.join(root, 'Logs', 'checks');
  fs.mkdirSync(dir, { recursive: true });
  const name = `${ymd.replaceAll('-', '')}-${hms.replaceAll(':', '')}_${branch.replace(/[^\w.-]+/g, '-')}.md`;
  fs.writeFileSync(path.join(dir, name), report);
  process.stderr.write(`\n保存: Logs/checks/${name}\n`);
}

process.exit(results.some((r) => r.status === 'fail') ? 1 : 0);
