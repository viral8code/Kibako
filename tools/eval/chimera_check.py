#!/usr/bin/env python3
"""キメラ検出の物差し (Kibako 評価用)。

コンティグを群集の参照ゲノム全部に minimap2 で当て、各コンティグを端から窓ごとに
「どのゲノムに一番よく合うか」で塗り分ける。ゲノムを乗り換えるたびに罰点を払うので、
乗り換えた方が罰点以上によく合うときだけ乗り換える。2つ以上のゲノムに十分な長さで
塗られたコンティグを、ゲノムをまたぐキメラとして数える。

標準ライブラリだけで動く。minimap2 が PATH にあること(--paf で既存の PAF も渡せる)。
使い方は同じフォルダの README.md を参照。
"""

from __future__ import annotations

import argparse
import bisect
import gzip
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
from dataclasses import dataclass, field

FASTA_EXTS = (".fa", ".fasta", ".fna", ".fas", ".ffn", ".fa.gz", ".fasta.gz", ".fna.gz", ".fas.gz")
CS_RE = re.compile(r"(:[0-9]+|\*[a-z][a-z]|[+\-][a-z]+|=[A-Za-z]+|~[a-z]{2}[0-9]+[a-z]{2})")
INDEL_CAP = 10


# ---------------------------------------------------------------- FASTA

def open_text(path):
    if path.endswith(".gz"):
        return gzip.open(path, "rt")
    return open(path, "rt")


def fasta_lengths(path):
    """(名前, 長さ) を順に返す。名前は '>' の後の最初の空白まで。"""
    name, n = None, 0
    with open_text(path) as f:
        for line in f:
            if line.startswith(">"):
                if name is not None:
                    yield name, n
                name, n = line[1:].split(None, 1)[0] if line[1:].strip() else "", 0
            else:
                n += len(line.strip())
    if name is not None:
        yield name, n


def strip_ext(fname):
    base = os.path.basename(fname)
    for ext in sorted(FASTA_EXTS, key=len, reverse=True):
        if base.lower().endswith(ext):
            return base[: -len(ext)]
    return base


def collect_ref_files(paths):
    files = []
    for p in paths:
        if os.path.isdir(p):
            for fn in sorted(os.listdir(p)):
                if fn.lower().endswith(FASTA_EXTS):
                    files.append(os.path.join(p, fn))
        else:
            files.append(p)
    if not files:
        sys.exit("参照の FASTA が見つかりません")
    return files


@dataclass
class RefSet:
    genome_of: dict  # 参照配列名 (minimap2 に渡した名前) -> ゲノム名
    seq_len: dict  # 参照配列名 -> 長さ
    display: dict  # 参照配列名 -> 元の配列名
    genome_len: dict  # ゲノム名 -> 長さ合計
    target_fasta: str  # minimap2 に渡すファイル


def build_refset(paths, ref_map, sep, workdir):
    files = collect_ref_files(paths)
    mapping = {}
    if ref_map:
        with open(ref_map) as f:
            for line in f:
                line = line.rstrip("\n")
                if not line or line.startswith("#"):
                    continue
                cols = line.split("\t")
                if len(cols) >= 2:
                    mapping[cols[0]] = cols[1]
    genome_of, seq_len, display = {}, {}, {}
    single = len(files) == 1
    if single:
        target = files[0]
        for name, n in fasta_lengths(target):
            if name in mapping:
                g = mapping[name]
            elif sep and sep in name:
                g = name.split(sep, 1)[0]
            elif ref_map or sep:
                g = name
            else:
                g = strip_ext(target)
            genome_of[name], seq_len[name], display[name] = g, n, name
    else:
        # 複数ファイルは名前の衝突を避けるため「ファイル番号::配列名」に付け替えて1つにまとめる
        target = os.path.join(workdir, "refs_combined.fa")
        with open(target, "w") as out:
            for i, path in enumerate(files):
                g_file = strip_ext(path)
                with open_text(path) as f:
                    for line in f:
                        if line.startswith(">"):
                            orig = line[1:].split(None, 1)[0]
                            new = f"r{i}::{orig}"
                            g = mapping.get(orig, g_file)
                            genome_of[new], seq_len[new], display[new] = g, 0, orig
                            out.write(f">{new}\n")
                            cur = new
                        else:
                            s = line.strip()
                            seq_len[cur] += len(s)
                            out.write(s + "\n")
    genome_len = {}
    for name, g in genome_of.items():
        genome_len[g] = genome_len.get(g, 0) + seq_len[name]
    return RefSet(genome_of, seq_len, display, genome_len, target)


# ---------------------------------------------------------------- PAF

@dataclass
class Aln:
    genome: str
    tname: str
    strand: str
    qs: int
    qe: int
    ts: int
    te: int
    matches: int
    block: int
    q_anchor: list = field(default_factory=list)  # 前向きのコンティグ座標
    t_anchor: list = field(default_factory=list)  # 対応する参照座標
    win_cov: dict = field(default_factory=dict)  # 窓番号 -> 当たった塩基数
    win_edit: dict = field(default_factory=dict)  # 窓番号 -> 違いの点数

    @property
    def identity(self):
        return self.matches / self.block if self.block else 0.0

    def to_target(self, q):
        """前向きのコンティグ座標 q を参照座標に写す(近い錨の間を直線で補う)。"""
        qa, ta = self.q_anchor, self.t_anchor
        i = bisect.bisect_right(qa, q) - 1
        i = max(0, min(i, len(qa) - 2))
        q0, q1, t0, t1 = qa[i], qa[i + 1], ta[i], ta[i + 1]
        if q1 == q0:
            return t0
        return int(round(t0 + (t1 - t0) * (q - q0) / (q1 - q0)))


def add_span(d, lo, hi, w):
    """コンティグ座標 [lo, hi) の塩基数を窓ごとに d へ足す。"""
    while lo < hi:
        k = lo // w
        end = min(hi, (k + 1) * w)
        d[k] = d.get(k, 0) + (end - lo)
        lo = end


def parse_cs(aln, cs, w):
    """cs タグ(短い形)をたどって、窓ごとの当たり塩基数・違いの点数・座標の錨を作る。"""
    fwd = aln.strand == "+"
    q = aln.qs if fwd else aln.qe
    t = aln.ts
    anchors = [(q, t)]
    for tok in CS_RE.findall(cs):
        op = tok[0]
        if op == ":" or op == "=":
            n = int(tok[1:]) if op == ":" else len(tok) - 1
            lo, hi = (q, q + n) if fwd else (q - n, q)
            add_span(aln.win_cov, lo, hi, w)
            q = hi if fwd else lo
            t += n
        elif op == "*":
            lo, hi = (q, q + 1) if fwd else (q - 1, q)
            add_span(aln.win_cov, lo, hi, w)
            k = lo // w
            aln.win_edit[k] = aln.win_edit.get(k, 0) + 1
            q = hi if fwd else lo
            t += 1
        elif op == "+":  # コンティグ側にだけある塩基
            n = len(tok) - 1
            lo, hi = (q, q + n) if fwd else (q - n, q)
            k = lo // w
            aln.win_edit[k] = aln.win_edit.get(k, 0) + min(n, INDEL_CAP)
            q = hi if fwd else lo
        elif op == "-":  # 参照側にだけある塩基
            n = len(tok) - 1
            pos = q if fwd else max(q - 1, 0)
            k = pos // w
            aln.win_edit[k] = aln.win_edit.get(k, 0) + min(n, INDEL_CAP)
            t += n
        elif op == "~":  # スプライス(本来は出ない)。参照を飛ばすだけ
            t += int(tok[3:-2])
        anchors.append((q, t))
    anchors.sort()
    aln.q_anchor = [a[0] for a in anchors]
    aln.t_anchor = [a[1] for a in anchors]


def read_paf(path, refs, w, min_aln_len, min_identity):
    """PAF を読んで、コンティグ名 -> Aln のリスト、コンティグ名 -> 長さ を返す。"""
    by_q, qlen = {}, {}
    n_skip_cs = 0
    with open_text(path) as f:
        for line in f:
            cols = line.rstrip("\n").split("\t")
            if len(cols) < 12:
                continue
            qname = cols[0]
            qlen[qname] = int(cols[1])
            tname = cols[5]
            if tname not in refs.genome_of:
                continue
            block = int(cols[10])
            matches = int(cols[9])
            if block < min_aln_len or (block and matches / block < min_identity):
                continue
            cs = None
            for tag in cols[12:]:
                if tag.startswith("cs:Z:"):
                    cs = tag[5:]
                    break
            if cs is None:
                n_skip_cs += 1
                continue
            a = Aln(refs.genome_of[tname], tname, cols[4], int(cols[2]), int(cols[3]),
                    int(cols[7]), int(cols[8]), matches, block)
            parse_cs(a, cs, w)
            by_q.setdefault(qname, []).append(a)
    if n_skip_cs:
        print(f"注意: cs タグの無い当たり {n_skip_cs} 本を飛ばしました (minimap2 に --cs を付けてください)",
              file=sys.stderr)
    return by_q, qlen


def run_minimap2(minimap2, preset, threads, target, contigs, out_paf):
    cmd = [minimap2, "-x", preset, "-c", "--cs", "--secondary=yes", "-N", "100", "-p", "0.5",
           "-t", str(threads), target, contigs]
    print("実行: " + " ".join(cmd), file=sys.stderr)
    with open(out_paf, "w") as out:
        r = subprocess.run(cmd, stdout=out, stderr=subprocess.PIPE, text=True)
    if r.returncode != 0:
        sys.exit("minimap2 が失敗しました:\n" + r.stderr[-2000:])


# ---------------------------------------------------------------- 塗り分け

@dataclass
class Seg:
    genome: str
    w0: int  # 最初の窓
    w1: int  # 最後の窓の次


def classify_contig(name, length, alns, p):
    w = p.window
    nwin = (length + w - 1) // w
    wlen = [min(w, length - k * w) for k in range(nwin)]
    u = 1.0 - p.min_identity  # 当たらない塩基1つの点数

    genomes = sorted({a.genome for a in alns})
    by_g = {g: [a for a in alns if a.genome == g] for g in genomes}

    # cost[g][k]: 窓 k をゲノム g とみなしたときの点数(当たらない分は u/塩基、悪い当たりも上限 u/塩基)
    cost, best_aln, cov = {}, {}, {}
    for g in genomes:
        cg, bg, vg = [0.0] * nwin, [None] * nwin, [0] * nwin
        for k in range(nwin):
            cap = wlen[k] * u
            best, ba, bc = cap, None, 0
            for a in by_g[g]:
                c = a.win_cov.get(k, 0)
                e = a.win_edit.get(k, 0)
                if c == 0 and e == 0:
                    continue
                val = e + (wlen[k] - c) * u
                if val < best:
                    best, ba, bc = val, a, c
            cg[k], bg[k], vg[k] = best, ba, bc
        cost[g], best_aln[g], cov[g] = cg, bg, vg

    if not genomes:
        return dict(name=name, length=length, segs=[], junctions=[], unaligned=length,
                    shared=0, assign={}, target_iv=[])

    # 乗り換えに罰点を付けた最短経路 (Viterbi)
    S = p.switch_penalty
    G = len(genomes)
    score = [cost[g][0] for g in genomes]
    back = []
    for k in range(1, nwin):
        bi = min(range(G), key=lambda i: score[i])
        bval = score[bi]
        bk, new = [0] * G, [0.0] * G
        for i, g in enumerate(genomes):
            if score[i] <= bval + S:
                prev, val = i, score[i]
            else:
                prev, val = bi, bval + S
            bk[i], new[i] = prev, val + cost[g][k]
        back.append(bk)
        score = new
    i = min(range(G), key=lambda j: score[j])
    path = [0] * nwin
    path[-1] = i
    for k in range(nwin - 1, 0, -1):
        i = back[k - 1][i]
        path[k - 1] = i
    label = [genomes[i] for i in path]

    # 区間にまとめる
    segs = []
    for k, g in enumerate(label):
        if segs and segs[-1].genome == g:
            segs[-1].w1 = k + 1
        else:
            segs.append(Seg(g, k, k + 1))

    def seg_bp(s):
        return min(s.w1 * w, length) - s.w0 * w

    unaligned = shared = 0
    assign = {}
    target_iv = []  # (参照配列名, 始, 終)
    for k, g in enumerate(label):
        a = best_aln[g][k]
        c = cov[g][k] if a is not None else 0
        unaligned += wlen[k] - c
        if a is None:
            continue
        assign[g] = assign.get(g, 0) + c
        if any(h != g and cost[h][k] <= cost[g][k] for h in genomes):
            shared += c
        q0, q1 = k * w, k * w + wlen[k]
        q0, q1 = max(q0, a.qs), min(q1, a.qe)
        if q1 > q0:
            t0, t1 = a.to_target(q0), a.to_target(q1)
            target_iv.append((a.tname, min(t0, t1), max(t0, t1)))

    # 十分長い区間だけでキメラのつなぎ目を作る
    major = [s for s in segs if seg_bp(s) >= p.min_block]
    junctions = []
    for left, right in zip(major, major[1:]):
        if left.genome == right.genome:
            continue
        g, h = left.genome, right.genome
        lw = left.w0
        for k in range(left.w1 - 1, left.w0 - 1, -1):
            if cost[g][k] < cost[h][k]:
                lw = k + 1
                break
        rw = right.w1
        for k in range(right.w0, right.w1):
            if cost[h][k] < cost[g][k]:
                rw = k
                break
        j_lo, j_hi = lw * w, min(rw * w, length)
        if j_hi < j_lo:
            j_lo, j_hi = j_hi, j_lo

        def cross(seg, other):
            n = sum(1 for k in range(seg.w0, seg.w1) if best_aln[other][k] is not None)
            return n / (seg.w1 - seg.w0)

        cl, cr = cross(left, h), cross(right, g)

        def ref_pos(genome, q):
            k = min(max(q // w, 0), nwin - 1)
            a = best_aln[genome][k]
            if a is None:
                return None
            q = min(max(q, a.qs), a.qe)
            return (a.tname, a.to_target(q) + 1, a.strand)

        junctions.append(dict(
            left_genome=g, right_genome=h,
            start=j_lo, end=j_hi,
            left_ref=ref_pos(g, max(j_lo - 1, 0)), right_ref=ref_pos(h, j_hi),
            left_block=seg_bp(left), right_block=seg_bp(right),
            kind="close" if min(cl, cr) >= 0.5 else "distant",
            cross_left=round(cl, 3), cross_right=round(cr, 3),
        ))
    return dict(name=name, length=length, segs=[(s.genome, s.w0 * w, min(s.w1 * w, length)) for s in segs],
                junctions=junctions, unaligned=unaligned, shared=shared, assign=assign,
                target_iv=target_iv)


def merged_len(ivs):
    total, cur_s, cur_e = 0, None, None
    for s, e in sorted(ivs):
        if cur_e is None or s > cur_e:
            if cur_e is not None:
                total += cur_e - cur_s
            cur_s, cur_e = s, e
        else:
            cur_e = max(cur_e, e)
    if cur_e is not None:
        total += cur_e - cur_s
    return total


# ---------------------------------------------------------------- 出力

def write_outputs(results, refs, p, outdir):
    os.makedirs(outdir, exist_ok=True)
    contigs_tsv = os.path.join(outdir, "contigs.tsv")
    junctions_tsv = os.path.join(outdir, "junctions.tsv")
    genomes_tsv = os.path.join(outdir, "genomes.tsv")

    n_chim = chim_bp = total_bp = unaligned_bp = shared_bp = 0
    n_close = n_distant = 0
    gstat = {g: dict(ivs={}, assigned=0, contigs=0) for g in refs.genome_len}

    with open(contigs_tsv, "w") as fc, open(junctions_tsv, "w") as fj:
        fc.write("contig\tlength\tstatus\tgenomes\tunaligned_bp\tshared_bp\tn_junctions\tsegments\n")
        fj.write("contig\tcontig_length\tjunction_left\tjunction_right\tjunction_width\tleft_genome\tright_genome"
                 "\tkind\tleft_block_bp\tright_block_bp\tleft_ref\tright_ref\tcross_left\tcross_right\n")
        for r in results:
            total_bp += r["length"]
            unaligned_bp += r["unaligned"]
            shared_bp += r["shared"]
            if not r["assign"]:
                status = "unaligned"
            elif r["junctions"]:
                status = "chimera"
                n_chim += 1
                chim_bp += r["length"]
            else:
                status = "single"
            for g, bp in r["assign"].items():
                gstat[g]["assigned"] += bp
                gstat[g]["contigs"] += 1
            for tname, s, e in r["target_iv"]:
                gstat[refs.genome_of[tname]]["ivs"].setdefault(tname, []).append((s, e))
            gtxt = ";".join(f"{g}:{bp}" for g, bp in sorted(r["assign"].items(), key=lambda x: -x[1]))
            stxt = ";".join(f"{g}:{s + 1}-{e}" for g, s, e in r["segs"])
            fc.write(f"{r['name']}\t{r['length']}\t{status}\t{gtxt}\t{r['unaligned']}\t{r['shared']}"
                     f"\t{len(r['junctions'])}\t{stxt}\n")
            for j in r["junctions"]:
                if j["kind"] == "close":
                    n_close += 1
                else:
                    n_distant += 1
                fj.write(f"{r['name']}\t{r['length']}\t{j['start']}\t{j['end'] + 1}\t{j['end'] - j['start']}"
                         f"\t{j['left_genome']}\t{j['right_genome']}\t{j['kind']}\t{j['left_block']}"
                         f"\t{j['right_block']}\t{j['left_ref']}\t{j['right_ref']}"
                         f"\t{j['cross_left']}\t{j['cross_right']}\n")

    genome_rows = []
    with open(genomes_tsv, "w") as fg:
        fg.write("genome\tlength\tcovered_bp\tcovered_frac\tassigned_contig_bp\tn_contigs\n")
        for g in sorted(refs.genome_len):
            cov = sum(merged_len(v) for v in gstat[g]["ivs"].values())
            L = refs.genome_len[g]
            frac = cov / L if L else 0.0
            genome_rows.append(dict(genome=g, length=L, covered_bp=cov, covered_frac=round(frac, 5),
                                    assigned_contig_bp=gstat[g]["assigned"], n_contigs=gstat[g]["contigs"]))
            fg.write(f"{g}\t{L}\t{cov}\t{frac:.5f}\t{gstat[g]['assigned']}\t{gstat[g]['contigs']}\n")

    summary = dict(
        n_contigs=len(results), total_bp=total_bp,
        n_chimeric_contigs=n_chim, chimeric_bp=chim_bp,
        chimeric_bp_frac=round(chim_bp / total_bp, 6) if total_bp else 0.0,
        n_junctions=n_close + n_distant, n_junctions_close=n_close, n_junctions_distant=n_distant,
        unaligned_bp=unaligned_bp, unaligned_frac=round(unaligned_bp / total_bp, 6) if total_bp else 0.0,
        shared_bp=shared_bp,
        params=dict(preset=p.preset, min_identity=p.min_identity, min_aln_len=p.min_aln_len,
                    window=p.window, switch_penalty=p.switch_penalty, min_block=p.min_block),
        genomes=genome_rows,
    )
    with open(os.path.join(outdir, "summary.json"), "w") as f:
        json.dump(summary, f, ensure_ascii=False, indent=2)

    md = []
    md.append("# キメラ検出の結果\n")
    md.append(f"- コンティグ: {len(results)} 本, {total_bp:,} bp")
    md.append(f"- ゲノムをまたぐキメラ: {n_chim} 本, {chim_bp:,} bp ({summary['chimeric_bp_frac']:.3%})")
    md.append(f"- つなぎ目: {n_close + n_distant} か所 (近縁どうし {n_close}, 離れたゲノムどうし {n_distant})")
    md.append(f"- 参照に当たらない塩基: {unaligned_bp:,} bp ({summary['unaligned_frac']:.3%})")
    md.append(f"- 複数のゲノムに同じくらいよく合い、どちらか区別できない塩基 (共有配列や近縁株の同じ部分): {shared_bp:,} bp\n")
    md.append("## ゲノムごと\n")
    md.append("| ゲノム | 長さ | 覆われた割合 | 割り当てられたコンティグ bp | コンティグ数 |")
    md.append("|---|---:|---:|---:|---:|")
    for row in genome_rows:
        md.append(f"| {row['genome']} | {row['length']:,} | {row['covered_frac']:.2%} | "
                  f"{row['assigned_contig_bp']:,} | {row['n_contigs']} |")
    md.append("")
    chims = [r for r in results if r["junctions"]]
    if chims:
        md.append("## キメラ (長い順、最大30本)\n")
        md.append("| コンティグ | 長さ | つなぎ目 (コンティグ上の位置、1始まり) | 左 → 右 | 種類 |")
        md.append("|---|---:|---|---|---|")
        for r in sorted(chims, key=lambda x: -x["length"])[:30]:
            for j in r["junctions"]:
                md.append(f"| {r['name']} | {r['length']:,} | {j['start']:,} と {j['end'] + 1:,} の間 | "
                          f"{j['left_genome']} → {j['right_genome']} | "
                          f"{'近縁' if j['kind'] == 'close' else '離れた'} |")
        md.append("")
    md.append("## 使った閾値\n")
    for k, v in summary["params"].items():
        md.append(f"- {k}: {v}")
    with open(os.path.join(outdir, "summary.md"), "w") as f:
        f.write("\n".join(md) + "\n")
    return summary


# ---------------------------------------------------------------- main

def parse_args(argv=None):
    ap = argparse.ArgumentParser(description="コンティグのゲノムをまたぐキメラを数える (Kibako 評価用)")
    ap.add_argument("-a", "--assembly", required=True, help="コンティグの FASTA")
    ap.add_argument("-r", "--refs", nargs="+", required=True,
                    help="参照: ゲノムごとの FASTA かそのフォルダ (ファイル1つ=ゲノム1つ)、またはまとめた FASTA 1つ")
    ap.add_argument("--ref-map", help="参照配列名<TAB>ゲノム名 の表 (まとめた FASTA のとき)")
    ap.add_argument("--name-sep", default="",
                    help="まとめた FASTA で、配列名のこの文字より前をゲノム名とする (例 '|')")
    ap.add_argument("-o", "--outdir", required=True, help="出力フォルダ")
    ap.add_argument("--paf", help="既存の PAF (minimap2 -c --cs の出力) を使い、minimap2 を走らせない")
    ap.add_argument("--minimap2", default="minimap2", help="minimap2 の場所")
    ap.add_argument("-t", "--threads", type=int, default=4)
    ap.add_argument("--preset", default="asm10",
                    help="minimap2 の -x (既定 asm10: 約10%%違いまで当たり、95%%の線より緩い)")
    ap.add_argument("--min-identity", type=float, default=0.95,
                    help="これより一致率の低い当たりは使わず、区間の点数もこの線で頭打ち (既定 0.95 = 種の境目のANI)")
    ap.add_argument("--min-aln-len", type=int, default=200, help="これより短い当たりは使わない (既定 200)")
    ap.add_argument("--window", type=int, default=100, help="塗り分けの窓の幅 bp (既定 100)")
    ap.add_argument("--switch-penalty", type=float, default=20.0,
                    help="ゲノムを乗り換える罰点。違い何個ぶん良くなれば乗り換えるか (既定 20)")
    ap.add_argument("--min-block", type=int, default=500,
                    help="キメラの片側として数える最小の長さ bp (既定 500)")
    ap.add_argument("--keep-paf", action="store_true", help="minimap2 の PAF を出力フォルダに残す")
    return ap.parse_args(argv)


def main(argv=None):
    p = parse_args(argv)
    os.makedirs(p.outdir, exist_ok=True)
    with tempfile.TemporaryDirectory() as work:
        refs = build_refset(p.refs, p.ref_map, p.name_sep, work)
        if p.paf:
            paf = p.paf
        else:
            mm2 = shutil.which(p.minimap2) or p.minimap2
            paf = os.path.join(p.outdir if p.keep_paf else work, "contigs_vs_refs.paf")
            run_minimap2(mm2, p.preset, p.threads, refs.target_fasta, p.assembly, paf)
        by_q, _ = read_paf(paf, refs, p.window, p.min_aln_len, p.min_identity)
        results = []
        for name, length in fasta_lengths(p.assembly):
            if length == 0:
                continue
            results.append(classify_contig(name, length, by_q.get(name, []), p))
    for r in results:  # 参照の位置を「元の配列名:位置:向き」の文字にする
        for j in r["junctions"]:
            for key in ("left_ref", "right_ref"):
                v = j[key]
                j[key] = f"{refs.display.get(v[0], v[0])}:{v[1]}:{v[2]}" if v else ""
    s = write_outputs(results, refs, p, p.outdir)
    print(f"コンティグ {s['n_contigs']} 本, キメラ {s['n_chimeric_contigs']} 本 "
          f"(つなぎ目 {s['n_junctions']} か所), 参照に当たらない {s['unaligned_frac']:.2%} "
          f"→ {p.outdir}/summary.md", file=sys.stderr)
    return s


if __name__ == "__main__":
    main()
