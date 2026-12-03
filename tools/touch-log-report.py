#!/usr/bin/env python3
"""タッチのプレイログ（Unity 版）を集計する。設計: docs/touch-log-design.md

使い方:
  python3 tools/touch-log-report.py                 # エディタ・Mac アプリのいちばん新しいセッション
  python3 tools/touch-log-report.py <パス> [...]    # logs フォルダ／セッションのフォルダ／events.jsonl
  python3 tools/touch-log-report.py --all <logs フォルダ>   # その下のセッションをすべてまとめて

Python 3 の標準ライブラリだけで動く（追加のインストールはいらない）。
"""
import json
import math
import os
import sys
from collections import Counter, defaultdict

DEFAULT_ROOT = os.path.expanduser("~/Library/Application Support/DefaultCompany/chalk-duel-unity/logs")

# ---- 線の見分け（Assets/ChalkDuel/Core/Gesture/Gesture.cs と GestureConfig.cs を写したもの）----
NORM_WIDTH = 1600.0
NORM_ASPECT = 16.0 / 9.0
TAP_LEN = 80.0
LINE_STRAIGHT = 0.88
ROUND_MIN_RATIO = 0.4
ROUND_MIN_LEN = 180.0
CIRCLE_CLOSE = 0.6
CIRCLE_TURN = 1.6
RESAMPLE = 22.0
CORNER_ANGLE = 1.4
CORNER_GAP = 2
ZIG_MIN_CORNERS = 2
ZIG_STRAIGHT = 0.6
ZIG_LEN = 250.0

# しきい値（Assets/ChalkDuel/Game/Input/TouchLayout.cs）
CAM_MOVED = 10.0   # CSS ピクセル（前の版のカメラの指。技パッドの前のログを読むとき用）
TAP_SEC = 0.3
HIT_SCALE = 1.15

# 技パッドのはじめの値（Assets/ChalkDuel/Core/Config/PadConfig.cs。端末の「調整」で変えていることがある）
FLICK_SPEED = 650.0  # px/秒
TAP_DIST = 14.0      # px
HOLD_TIME = 0.30     # 秒
PINCH_SHRINK = 0.35  # つかみ：2本の間がこの割合ちぢんだらつかむ（PadConfig.PINCH_SHRINK）
PINCH_TIMEOUT = 0.6  # 秒（PadConfig.PINCH_TIMEOUT）


def recognize(pts, sw, sh):
    """Gesture.Recognize と同じ答え（type, 正規化した長さ）を返す"""
    n = len(pts)
    if n == 0:
        return "tap", 0.0
    k = NORM_WIDTH / max(max(float(sw), sh * NORM_ASPECT), 1.0)
    xs = [p[0] * k for p in pts]
    ys = [p[1] * k for p in pts]

    def dist(a, b):
        return math.hypot(xs[a] - xs[b], ys[a] - ys[b])

    length = sum(dist(i, i - 1) for i in range(1, n))
    if length < TAP_LEN:
        return "tap", length
    d = dist(0, n - 1)
    size = max(max(xs) - min(xs), max(ys) - min(ys))
    if d / length > LINE_STRAIGHT:
        return "line", length
    turn = 0.0
    for i in range(2, n):
        a1 = math.atan2(ys[i - 1] - ys[i - 2], xs[i - 1] - xs[i - 2])
        a2 = math.atan2(ys[i] - ys[i - 1], xs[i] - xs[i - 1])
        da = a2 - a1
        while da > math.pi:
            da -= math.pi * 2
        while da < -math.pi:
            da += math.pi * 2
        turn += da
    roundish = min(max(xs) - min(xs), max(ys) - min(ys)) > size * ROUND_MIN_RATIO and length > ROUND_MIN_LEN
    if roundish and (d < size * CIRCLE_CLOSE or abs(turn) > math.pi * CIRCLE_TURN):
        return "circle", length
    rs = [0]
    acc = 0.0
    for i in range(1, n):
        acc += dist(i, i - 1)
        if acc >= RESAMPLE:
            rs.append(i)
            acc = 0.0
    corners, last_c = 0, -9
    for i in range(2, len(rs) - 2):
        p0, p1, p2 = rs[i - 2], rs[i], rs[i + 2]
        a1 = math.atan2(ys[p1] - ys[p0], xs[p1] - xs[p0])
        a2 = math.atan2(ys[p2] - ys[p1], xs[p2] - xs[p1])
        da = abs(a2 - a1)
        if da > math.pi:
            da = math.pi * 2 - da
        if da > CORNER_ANGLE and i - last_c > CORNER_GAP:
            corners += 1
            last_c = i
    if corners >= ZIG_MIN_CORNERS or (corners >= 1 and d / length < ZIG_STRAIGHT and length > ZIG_LEN):
        return "zigzag", length
    return "none", length


# ---- 読みこみ ----
def session_files(paths, all_sessions):
    files = []
    if not paths:
        paths = [DEFAULT_ROOT]
    for p in paths:
        p = os.path.expanduser(p)
        if os.path.isfile(p):
            files.append(p)
            continue
        if not os.path.isdir(p):
            print("見つからない:", p, file=sys.stderr)
            continue
        if os.path.isfile(os.path.join(p, "events.jsonl")):
            files.append(os.path.join(p, "events.jsonl"))
            continue
        subs = sorted(d for d in os.listdir(p) if os.path.isfile(os.path.join(p, d, "events.jsonl")))
        if not subs:
            print("セッションのフォルダがない:", p, file=sys.stderr)
            continue
        chosen = subs if all_sessions else subs[-1:]
        files.extend(os.path.join(p, d, "events.jsonl") for d in chosen)
    return files


def read_lines(path):
    out, bad = [], 0
    with open(path, encoding="utf-8") as f:
        for line in f:
            line = line.strip()
            if not line:
                continue
            try:
                out.append(json.loads(line))
            except ValueError:
                bad += 1  # アプリが落ちて最後の行が途中で切れたときなど
    return out, bad


# ---- 表示の道具 ----
def pct(xs, q):
    if not xs:
        return float("nan")
    s = sorted(xs)
    i = (len(s) - 1) * q
    lo, hi = int(math.floor(i)), int(math.ceil(i))
    return s[lo] + (s[hi] - s[lo]) * (i - lo)


def spread(xs, unit="", nd=2):
    if not xs:
        return "（なし）"
    f = "{:." + str(nd) + "f}"
    return "n={}  最小 {}  10% {}  中央 {}  90% {}  最大 {}{}".format(
        len(xs), *(f.format(v) for v in (min(xs), pct(xs, 0.1), pct(xs, 0.5), pct(xs, 0.9), max(xs))), unit)


def table(rows, cols, cell):
    w0 = max([len(str(r)) for r in rows] + [6])
    ws = [max(len(str(c)), 4) for c in cols]
    print("  " + " " * w0 + "  " + "  ".join(str(c).rjust(w) for c, w in zip(cols, ws)))
    for r in rows:
        print("  " + str(r).ljust(w0) + "  " + "  ".join(str(cell(r, c)).rjust(w) for c, w in zip(cols, ws)))


def h(title):
    print()
    print("== " + title)


# ---- 集計 ----
def report(lines):
    by = defaultdict(list)
    for d in lines:
        by[d.get("type")].append(d)

    h("セッション")
    for s in by["session_start"]:
        env = s.get("env", {})
        print("  {}  端末 {}  OS {}  画面 {}  dpi {}  cssPx {}  {} Hz  アプリ {}  ルール {}".format(
            s.get("dir"), env.get("model"), env.get("os"), env.get("screen"), env.get("dpi"), env.get("cssPx"),
            env.get("hz"), s.get("app"), s.get("rules")))
    ends = by["session_end"]
    print("  行の数 {}（session_end {}、log_cap {}）  試合 {}（勝ち {} 負け {} やめた {}）".format(
        len(lines), len(ends), len(by["log_cap"]), len(by["match_start"]),
        sum(1 for m in by["match_end"] if m.get("result") == "win"),
        sum(1 for m in by["match_end"] if m.get("result") == "lose"),
        sum(1 for m in by["match_end"] if m.get("result") == "quit")))
    if not ends:
        print("  ※ session_end が無い：アプリが落ちたか、まだ書きこみ中（裏に回したときまでの分は残る）")

    fingers = by["finger"]
    h("指の役目（finger.role）")
    roles = Counter(f.get("role") for f in fingers)
    print("  " + "  ".join("{} {}".format(k, v) for k, v in roles.most_common()) or "  （指の行が無い）")
    print("  終わり方: " + "  ".join("{} {}".format(k, v) for k, v in Counter(f.get("end") for f in fingers).items()))
    tn = sum(f.get("n", 0) for f in fingers)
    tnf = sum(f.get("nf", 0) for f in fingers)
    if tnf:
        print("  コマの間の点: 点 {} ÷ 点があったコマ {} = {:.2f}（1 より大きければ、コマに1回より細かく取れている）  n>nf の指 {}/{}".format(
            tn, tnf, tn / tnf, sum(1 for f in fingers if f.get("n", 0) > f.get("nf", 0)), len(fingers)))
    trunc = sum(1 for f in fingers if f.get("trunc"))
    if trunc:
        print("  点の上限で切った指:", trunc)

    # ---- 1. 思っていない操作 ----
    strokes = by["stroke"]
    taps = by["tap_attack"]
    h("1. 思っていない操作（かもしれないもの）")
    st_tap = [s for s in strokes if s.get("outcome") == "tap"]
    print("  タップ扱いになった線: {} 本（src: {}）".format(len(st_tap), dict(Counter(s.get("src") for s in st_tap))))
    for src in ("draw", "cam", "right-drag"):
        ts = [t for t in taps if t.get("src") == src]
        if not ts:
            continue
        print("  タップ攻撃 src={}: {} 回".format(src, len(ts)))
        print("    動いた距離（CSS px）: " + spread([t.get("dist", 0) for t in ts], nd=1))
        print("    置いていた時間（ms）: " + spread([t.get("ms", 0) for t in ts], nd=0))
        if src == "cam":
            edge = [t for t in ts if t.get("dist", 0) >= CAM_MOVED * 0.7 or t.get("ms", 0) >= TAP_SEC * 1000 * 0.8]
            print("    ぎりぎり（距離 7 px 以上か 240 ms 以上。回すつもりだったかもしれない）: {} 回".format(len(edge)))
    cam = [f for f in fingers if f.get("role") == "cam"]
    if cam:
        print("  カメラの指の結果: " + "  ".join("{} {}".format(k, v) for k, v in Counter(f.get("res") for f in cam).items()))
    near = [f for f in fingers if f.get("near")]
    print("  おしい指（ボタンの半径の {}〜1.6 倍に置いた）: {} 本".format(HIT_SCALE, len(near)))
    if near:
        c = Counter((f["near"].get("btn"), f.get("role")) for f in near)
        for (btn, role), v in c.most_common():
            print("    {} のそば → {} になった: {}".format(btn, role, v))
        print("    ずれ（半径で割った値）: " + spread([f["near"].get("d", 0) for f in near], nd=2))
    for role, label in (("draw-busy", "描くエリアの2本目（何もしない）"), ("none", "どれにもならない"), ("ui", "メニューのボタン")):
        if roles.get(role):
            print("  {}: {}".format(label, roles[role]))
    oc = Counter(s.get("outcome") for s in strokes)
    if oc.get("dropped") or oc.get("ignored"):
        print("  わたらなかった線 dropped {}、動けなかった線 ignored {}".format(oc.get("dropped", 0), oc.get("ignored", 0)))

    # ---- 2. 線の見分け ----
    h("2. 線の見分け（stroke の result × outcome）")
    if strokes:
        results = ["line", "circle", "zigzag", "tap", "none"]
        outcomes = ["cast", "fail", "no-ki", "tap", "ignored", "dropped"]
        cnt = Counter((s.get("result"), s.get("outcome")) for s in strokes)
        table(results + ["計"], outcomes + ["計"],
              lambda r, c: (sum(v for (rr, cc), v in cnt.items() if (r == "計" or rr == r) and (c == "計" or cc == c))))
        print("  src: " + "  ".join("{} {}".format(k, v) for k, v in Counter(s.get("src") for s in strokes).items()))
        print("  描いた時間 ms: " + spread([s.get("ms", 0) for s in strokes if s.get("result") != "tap"], nd=0))
        print("  離す前に止めていた時間 stillMs: " + spread([s.get("stillMs", 0) for s in strokes if s.get("result") != "tap"], nd=0))
        same, diff = 0, []
        for s in strokes:
            pts = s.get("pts") or []
            scr = s.get("screen") or [0, 0]
            r, _ = recognize(pts, scr[0], scr[1])
            if r == s.get("result"):
                same += 1
            else:
                diff.append((s.get("result"), r, s.get("fid")))
        print("  書いた点（pts）で見分け直した答え: 同じ {} / {}".format(same, len(strokes)))
        for a, b, fid in diff[:10]:
            print("    ちがう: ログ {} → 見分け直し {}（fid {}）".format(a, b, fid))
        fails = [s for s in strokes if s.get("result") == "none" and s.get("m")]
        if fails:
            print("  失敗した線の測った値: まっすぐさ " + spread([s["m"].get("straight", 0) for s in fails]) +
                  " / 角 " + spread([s["m"].get("corners", 0) for s in fails], nd=0))
    else:
        print("  （線の行が無い）")

    # ---- ボタン ----
    h("ボタンのまん中からのずれ（半径で割った値。1.15 未満なら押せた扱い）")
    btn = [f for f in fingers if f.get("btn")]
    if btn:
        for name in ("attack", "jump", "dash", "charge"):  # 技パッドの版はジャンプだけ
            fs = [f for f in btn if f.get("role") == name]
            if not fs:
                continue
            dx = [f["btn"].get("dx", 0) for f in fs]
            dy = [f["btn"].get("dy", 0) for f in fs]
            print("  {:7s} {}  かたより 右 {:+.2f} 下 {:+.2f}".format(
                name, spread([f["btn"].get("d", 0) for f in fs]), sum(dx) / len(dx), sum(dy) / len(dy)))
    else:
        print("  （ボタンを押した指が無い）")

    # ---- 技パッド ----
    pad_report(by)
    grab_report(by)
    hit_report(by)
    practice_report(lines)

    # ---- 3. ため ----
    h("3. ため（charge、who=player）")
    ce = [c for c in by["charge"] if c.get("who") == "player" and c.get("phase") == "end"]
    cs = [c for c in by["charge"] if c.get("who") == "player" and c.get("phase") == "start"]
    print("  ためた秒数: " + spread([c.get("sec", 0) for c in ce], " 秒"))
    print("  増えた気:   " + spread([c.get("kiGain", 0) for c in ce]))
    print("  始めの気:   " + spread([c.get("ki", 0) for c in cs]))
    print("  終わりの気: " + spread([c.get("ki", 0) for c in ce]))
    cf = [f for f in fingers if f.get("role") == "charge"]
    if cf:
        print("  ためボタンを押していた時間 ms: " + spread([f.get("ms", 0) for f in cf], nd=0))
    cc = [c for c in by["charge"] if c.get("who") == "cpu" and c.get("phase") == "end"]
    if cc:
        print("  （CPU のため: " + spread([c.get("sec", 0) for c in cc], " 秒") + "）")

    # ---- 4. radius・pressure ----
    h("4. 指の太さ（radius）と押す強さ（pressure）")
    pts = [p for f in fingers for p in (f.get("path") or []) if len(p) >= 6]
    if pts:
        rx = [p[3] for p in pts]
        ry = [p[4] for p in pts]
        pr = [p[5] for p in pts]
        for name, xs in (("radius.x", rx), ("radius.y", ry), ("pressure", pr)):
            nz = [v for v in xs if v != 0]
            print("  {:9s} 0 以外 {}/{}（{:.0%}）  ちがう値 {} 種  {}".format(
                name, len(nz), len(xs), len(nz) / len(xs), len(set(xs)), spread(nz) if nz else ""))
    else:
        print("  （点が無い）")


def pad_report(by):
    """技パッドの指（pad の行）と、Core が出した技（move の行）。docs/thumb-pad-design.md"""
    pads = by["pad"]
    moves = by["move"]
    h("技パッド（pad：右親指の指1本ずつ）")
    if not pads:
        print("  （pad の行が無い。技パッドの前の版のログかもしれない）")
    else:
        res = Counter(p.get("result") for p in pads)
        print("  見分けた結果: " + "  ".join("{} {}".format(k, v) for k, v in res.most_common()))
        dirs = Counter((p.get("result"), p.get("dir")) for p in pads if p.get("dir"))
        if dirs:
            print("  向き: " + "  ".join("{}/{} {}".format(r, d, v) for (r, d), v in sorted(dirs.items())))
        cancels = [p for p in pads if p.get("canceled")]
        print("  スマッシュの取り消し: {} 回（スマッシュ {} 回のうち）".format(len(cancels), res.get("smash", 0) + len(cancels)))
        none = res.get("none", 0)
        if none:
            print("  なし（タップより長く、長押しより短く、動かさずに離した）: {} 回".format(none))
        for r in ("jab", "tilt", "smash", "cancel", "hold", "draw", "none"):
            ps = [p for p in pads if p.get("result") == r]
            if not ps:
                continue
            print("  [{}] {} 本".format(r, len(ps)))
            print("    いちばん速い速さ peak（px/秒）: " + spread([p.get("peak", 0) for p in ps], nd=0))
            if r in ("smash", "cancel"):
                print("    はじいたと決めた速さ decide（px/秒）: " + spread([p.get("decide", 0) for p in ps], nd=0))
                print("    離したときの段: " + stage_counts(ps))
                print("    止めていた時間 stillMs: " + spread([p.get("stillMs", 0) for p in ps], nd=0))
            if r in ("hold", "draw"):
                print("    離したときの段: " + stage_counts(ps))
            print("    遠さ dist（px）: " + spread([p.get("dist", 0) for p in ps], nd=1))
            print("    置いていた時間 ms: " + spread([p.get("ms", 0) for p in ps], nd=0))
        # 分け目のそば（見分けまちがいかもしれないもの）
        near_flick = [p for p in pads if p.get("result") == "tilt" and p.get("peak", 0) >= FLICK_SPEED * 0.8]
        near_tilt = [p for p in pads if p.get("result") == "smash" and p.get("decide", 0) < FLICK_SPEED * 1.2]
        near_tap = [p for p in pads if p.get("result") in ("jab", "tilt") and TAP_DIST * 0.7 <= p.get("dist", 0) <= TAP_DIST * 1.4]
        # ための段に届いた時刻（置いてからのミリ秒）
        for n, name in ((0, "1段"), (1, "2段"), (2, "満タン")):
            ts = [p["stageMs"][n] for p in pads if isinstance(p.get("stageMs"), list) and len(p["stageMs"]) > n]
            if ts:
                print("  {}に届いた時刻（置いてから ms）: {}".format(name, spread(ts, nd=0)))
        # 連打中に置いた指（長押しにならない）
        mash = [p for p in pads if p.get("mash")]
        if mash:
            mres = Counter(p.get("result") for p in mash)
            long_jab = [p for p in mash if p.get("result") == "jab" and p.get("ms", 0) >= HOLD_TIME * 1000]
            print("  連打中に置いた指: {} 本（{}）。うち長押しの時間より長く押したのにタップ {} 本（気ためのつもりだったかもしれない）".format(
                len(mash), "  ".join("{} {}".format(k, v) for k, v in mres.most_common()), len(long_jab)))
        print("  分け目のそば: なでる なのに速さがはじきの 80% 以上 {} / スマッシュ なのに 120% 未満 {} / タップの長さの 0.7〜1.4 倍 {}".format(
            len(near_flick), len(near_tilt), len(near_tap)))
    for who, label in (("player", "自分"), ("cpu", "CPU")):
        h("技（move：Core が出した・出せなかった・取り消した。who={}＝{}）".format(who, label))
        pm = [m for m in moves if m.get("who") == who]
        if not pm:
            print("  （move の行が無い）")
            continue
        cnt = Counter((m.get("move"), m.get("phase")) for m in pm)
        names = sorted(set(str(m.get("move")) for m in pm))
        table(names + ["計"], ["fire", "dropped", "cancel"],
              lambda r, c: sum(v for (mv, ph), v in cnt.items() if (r == "計" or str(mv) == r) and ph == c))
        other = Counter(m.get("phase") for m in pm if m.get("phase") not in ("fire", "dropped", "cancel"))
        if other:
            print("  ほかの phase: " + "  ".join("{} {}".format(k, v) for k, v in other.most_common()))
        sm = [m for m in pm if m.get("phase") == "fire" and m.get("stage") is not None]
        if sm:
            print("  出たスマッシュの段: " + stage_counts(sm))


def grab_report(by):
    """つかみ（grab の行：自分のつかみ1回ずつ）と、右側の2本目の指の数（match_end.grabFingers）。docs/thumb-pad-design.md の 9 章"""
    gs = by["grab"]
    h("つかみ（grab：右側の2本指）")
    gf = Counter()
    for m in by["match_end"]:
        for k, v in (m.get("grabFingers") or {}).items():
            gf[k] += v
    if gf:
        print("  右側の2本目: 構え {}  近すぎ {}  持っている間 {}  3本目 {}  取り消し {}  遅すぎ {}".format(
            gf["stance"], gf["tooClose"], gf["holding"], gf["extra"], gf["cancel"], gf["tooSlow"]))
    if not gs:
        print("  （grab の行が無い）")
        return
    res = Counter(g.get("result") for g in gs)
    print("  結果: " + "  ".join("{} {}".format(k, v) for k, v in res.most_common()))
    print("  まとめ: つかんだ {} 回  つかみ攻撃の合計 {} 回  投げた {} 回  逃げられた {} 回".format(
        sum(1 for g in gs if g.get("hit") is True),
        sum(g.get("attacks") or 0 for g in gs if isinstance(g.get("attacks"), (int, float))),
        sum(1 for g in gs if g.get("result") == "throw"),
        sum(1 for g in gs if g.get("end") == "escaped")))
    tried = [g for g in gs if g.get("hit") is not None]
    if tried:
        hit = sum(1 for g in tried if g.get("hit"))
        print("  当たった: {} / {}  外れた理由: {}".format(hit, len(tried),
              "  ".join("{} {}".format(k, v) for k, v in Counter(g.get("missWhy") for g in tried if not g.get("hit")).items()) or "なし"))
    withp = [g for g in gs if g.get("shrink") is not None]
    if withp:
        print("  置いたときの2本の間（CSS px）: " + spread([g["startDist"] for g in withp], nd=0))
        print("  ちぢんだ割合: " + spread([g["shrink"] for g in withp], nd=2))
        print("  かかった時間 pinchMs: " + spread([g["pinchMs"] for g in withp], nd=0))
        near = [g for g in withp if g.get("result") in ("cancel", "too-slow") and g["shrink"] >= PINCH_SHRINK * 0.7]
        late = [g for g in withp if g.get("lateShrink")]
        print("  おしい取り消し（分け目の 70% 以上ちぢめた）{} 回 / 時間を過ぎてからちぢめた {} 回".format(len(near), len(late)))
    held = [g for g in gs if g.get("holdMs") is not None]
    if held:
        print("  持っていた時間 holdMs: " + spread([g["holdMs"] for g in held], nd=0))
        print("  つかみ攻撃の回数: " + spread([g.get("attacks", 0) for g in held], nd=0))
        rc = [g["recenterMs"] for g in held if g.get("recenterMs", -1) >= 0]
        if rc:
            print("  スティックをまん中に戻すまで recenterMs: " + spread(rc, nd=0))
        th = [g for g in held if g.get("result") == "throw"]
        if th:
            print("  投げた向き: " + "  ".join("{} {}".format(k, v) for k, v in Counter(g.get("throw") for g in th).items()))
            print("  つかんでから投げるまで throwMs: " + spread([g["throwMs"] for g in th], nd=0))
        br = [g for g in held if g.get("result") == "break"]
        if br:
            print("  ふりほどかれた: {} 回（{}）".format(len(br), "  ".join("{} {}".format(k, v) for k, v in Counter(g.get("end") for g in br).items())))


def hit_report(by):
    """当たった（hit）・はじいた（blocked）。前の版のログにはこの行が無い"""
    hits = by["hit"]
    blocked = by["blocked"]
    h("当たり（hit：だれ→だれ、kind）")
    if not hits:
        print("  （hit の行が無い。前の版のログかもしれない）")
    else:
        cnt = Counter(("{}→{}".format(d.get("who"), d.get("target")), str(d.get("kind"))) for d in hits)
        dmg = defaultdict(float)
        for d in hits:
            v = d.get("dmg")
            if isinstance(v, (int, float)):
                dmg["{}→{}".format(d.get("who"), d.get("target"))] += v
        for (pair, kind), v in sorted(cnt.items()):
            print("  {}  {:8s} {} 回".format(pair, kind, v))
        print("  ダメージの合計: " + "  ".join("{} {:.1f}".format(k, v) for k, v in sorted(dmg.items())) +
              "  （全部で {:.1f}）".format(sum(dmg.values())))
    h("ためとアーマー（target=player）")
    into = sum(1 for d in hits if d.get("target") == "player" and d.get("intoCharge") is True)
    armor = sum(1 for d in blocked if d.get("target", d.get("who")) == "player" and d.get("why") == "armor")
    print("  ための間に当てられた: {} 回".format(into))
    print("  アーマーではじいた: {} 回".format(armor))
    if blocked:
        c = Counter((d.get("who"), d.get("why")) for d in blocked)
        print("  はじいた（blocked）全部: " + "  ".join("{}/{} {}".format(w, y, v) for (w, y), v in sorted(c.items(), key=str)))


def practice_report(lines):
    """練習の相手（dummy）と速さ（tempo）。tempo は session_start・match_start と、変えたときの tempo の行に出る"""
    h("練習の相手（dummy）と速さ（tempo）")
    dummies = Counter(d.get("dummy") for d in lines if d.get("dummy") is not None)
    print("  dummy: " + ("  ".join("{} {} 行".format(k, v) for k, v in dummies.most_common()) or "（dummy の出た行が無い）"))
    tempos = Counter(d.get("tempo") for d in lines if d.get("tempo") is not None)
    print("  tempo の値: " + ("  ".join("{} {} 回".format(k, v) for k, v in sorted(tempos.items(), key=str)) or "（tempo の出た行が無い）"))
    cur = None
    matches = []  # [試合の id, 始めの tempo, 途中で変えた tempo, dummy の数]
    by_mid = {}
    for d in lines:
        t = d.get("type")
        if t == "session_start":
            cur = d.get("tempo")
        elif t == "match_start":
            cur = d.get("tempo", cur)
            mid = d.get("matchId", d.get("mid"))
            m = [mid, cur, [], Counter()]
            matches.append(m)
            by_mid[d.get("mid")] = m
            if mid != d.get("mid"):
                by_mid[mid] = m
        elif t == "tempo":
            cur = d.get("tempo")
            m = by_mid.get(d.get("mid"))
            if m is not None:
                m[2].append(cur)
        m = by_mid.get(d.get("mid"))
        if m is not None and d.get("dummy") is not None:
            m[3][d.get("dummy")] += 1
    if not matches:
        print("  （試合が無い）")
        return
    for i, (mid, t0, ch, dm) in enumerate(matches, 1):
        print("  試合 {}: tempo {}{}{}".format(
            i, "（なし）" if t0 is None else t0,
            "  途中で " + " → ".join(str(x) for x in ch) if ch else "",
            "  dummy " + "  ".join("{} {}".format(k, v) for k, v in dm.most_common()) if dm else ""))


def stage_counts(rows):
    """stage（0〜3）の数。0 = ためなし、3 = 満タン"""
    c = Counter(r.get("stage") for r in rows if r.get("stage") is not None)
    if not c:
        return "（なし）"
    return "  ".join("{} {}".format({0: "なし", 1: "1段", 2: "2段", 3: "満タン"}.get(k, k), c[k]) for k in sorted(c))


def main(argv):
    all_sessions = "--all" in argv
    paths = [a for a in argv if a != "--all"]
    files = session_files(paths, all_sessions)
    if not files:
        print("読めるログが無い。", file=sys.stderr)
        return 1
    lines = []
    for p in files:
        ls, bad = read_lines(p)
        print("読んだ: {}（{} 行{}）".format(p, len(ls), "、読めない行 %d" % bad if bad else ""))
        lines.extend(ls)
    report(lines)
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
