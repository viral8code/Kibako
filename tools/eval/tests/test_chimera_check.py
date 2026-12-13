"""chimera_check.py の小さな試験。

人工の参照ゲノム (A、A の近縁株 C、別系統の B、A・B・C が全く同じ形で持つ 5 kb の共有配列 R) から、
正しいコンティグと人工的につないだ偽キメラを作り、判定が合うかを確かめる。
minimap2 が PATH に無いときは飛ばす。

    python3 -m unittest discover -s tools/eval/tests -v
"""

import csv
import json
import os
import random
import shutil
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
TOOL = os.path.join(HERE, "..", "chimera_check.py")

COMP = str.maketrans("ACGT", "TGCA")


def rc(s):
    return s.translate(COMP)[::-1]


def rand_seq(rng, n):
    return "".join(rng.choice("ACGT") for _ in range(n))


def mutate(rng, s, rate):
    """置換だけを入れる(座標がずれないので、同じ場所での株キメラが作れる)。"""
    out = list(s)
    for i in range(len(out)):
        if rng.random() < rate:
            out[i] = rng.choice([b for b in "ACGT" if b != out[i]])
    return "".join(out)


def write_fasta(path, records):
    with open(path, "w") as f:
        for name, seq in records:
            f.write(f">{name}\n")
            for i in range(0, len(seq), 80):
                f.write(seq[i:i + 80] + "\n")


def read_tsv(path):
    with open(path) as f:
        return {row[next(iter(row))]: row for row in csv.DictReader(f, delimiter="\t")}


@unittest.skipIf(shutil.which("minimap2") is None, "minimap2 が PATH にありません")
class ChimeraCheckTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        rng = random.Random(8)
        cls.tmp = tempfile.mkdtemp(prefix="chimera_test_")
        A0 = rand_seq(rng, 300_000)
        B0 = rand_seq(rng, 300_000)
        R = rand_seq(rng, 5_000)  # 共有配列 (rRNA のようなもの)
        C0 = mutate(rng, A0, 0.01)  # A の近縁株 (ANI 約 99%)
        A = A0[:100_000] + R + A0[100_000:]
        C = C0[:100_000] + R + C0[100_000:]
        B = B0[:150_000] + R + B0[150_000:]
        cls.A, cls.B, cls.C = A, B, C

        refdir = os.path.join(cls.tmp, "refs")
        os.makedirs(refdir)
        write_fasta(os.path.join(refdir, "genA.fa"), [("chrA", A)])
        write_fasta(os.path.join(refdir, "genB.fa"), [("chrB", B)])
        write_fasta(os.path.join(refdir, "genC.fa"), [("chrC", C)])
        cls.refdir = refdir
        write_fasta(os.path.join(cls.tmp, "combined.fa"),
                    [("genA|chrA", A), ("genB|chrB", B), ("genC|chrC", C)])

        def err(s):  # 組み立ての誤りを 2 kb に 1 個ほど入れる
            return mutate(rng, s, 0.0005)

        contigs = [
            ("good_A", err(A[10_000:40_000])),
            ("good_B_rc", err(rc(B[200_000:230_000]))),
            ("good_C", err(C[50_000:80_000])),
            ("good_A_with_R", err(A[90_000:120_000])),  # 共有配列を含むが A だけのもの
            ("chim_AB", err(A[200_000:210_000] + B[20_000:30_000])),
            ("chim_AC_other_place", err(A[150_000:160_000] + C[220_000:230_000])),
            ("chim_AC_same_place", err(A[150_000:160_000] + C[160_000:170_000])),
            ("chim_A_R_B", err(A[85_000:105_000] + B[155_000:170_000])),  # 共有配列 R を通ってつながる
            ("chim_AB_via_junk", err(A[60_000:66_000] + rand_seq(rng, 300) + rc(B[60_000:66_000]))),
            ("short_B_tail", err(A[10_000:20_000] + B[50_000:50_300])),  # 片側が短すぎる
            ("A_plus_junk", err(A[250_000:260_000] + rand_seq(rng, 2_000))),
            ("junk", rand_seq(rng, 5_000)),
        ]
        cls.asm = os.path.join(cls.tmp, "asm.fa")
        write_fasta(cls.asm, contigs)

        cls.out = os.path.join(cls.tmp, "out")
        cls.run_tool(["-a", cls.asm, "-r", refdir, "-o", cls.out, "-t", "2"])
        cls.contigs = read_tsv(os.path.join(cls.out, "contigs.tsv"))
        with open(os.path.join(cls.out, "junctions.tsv")) as f:
            cls.junctions = list(csv.DictReader(f, delimiter="\t"))
        with open(os.path.join(cls.out, "summary.json")) as f:
            cls.summary = json.load(f)

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.tmp, ignore_errors=True)

    @staticmethod
    def run_tool(args):
        r = subprocess.run([sys.executable, "-I", TOOL] + args, capture_output=True, text=True)
        if r.returncode != 0:
            raise AssertionError(r.stderr)

    def status(self, name):
        return self.contigs[name]["status"]

    def junction(self, name):
        js = [j for j in self.junctions if j["contig"] == name]
        self.assertEqual(len(js), 1, f"{name} のつなぎ目は1か所のはず: {js}")
        return js[0]

    def test_correct_contigs_are_single(self):
        for name in ["good_A", "good_B_rc", "good_C", "good_A_with_R", "short_B_tail", "A_plus_junk"]:
            with self.subTest(name=name):
                self.assertEqual(self.status(name), "single")

    def test_strain_contigs_go_to_right_strain(self):
        self.assertTrue(self.contigs["good_A"]["genomes"].startswith("genA:"))
        self.assertTrue(self.contigs["good_C"]["genomes"].startswith("genC:"))

    def test_shared_sequence_is_not_a_chimera(self):
        row = self.contigs["good_A_with_R"]
        self.assertEqual(row["n_junctions"], "0")
        self.assertGreaterEqual(int(row["shared_bp"]), 4_500)

    def test_distant_chimera(self):
        self.assertEqual(self.status("chim_AB"), "chimera")
        j = self.junction("chim_AB")
        self.assertEqual((j["left_genome"], j["right_genome"]), ("genA", "genB"))
        self.assertEqual(j["kind"], "distant")
        self.assertLessEqual(abs(int(j["junction_left"]) - 10_000), 200)

    def test_close_strain_chimeras(self):
        for name in ["chim_AC_other_place", "chim_AC_same_place"]:
            with self.subTest(name=name):
                self.assertEqual(self.status(name), "chimera")
                j = self.junction(name)
                self.assertEqual((j["left_genome"], j["right_genome"]), ("genA", "genC"))
                self.assertEqual(j["kind"], "close")
                mid = (int(j["junction_left"]) + int(j["junction_right"])) / 2
                self.assertLessEqual(abs(mid - 10_000), 500)

    def test_chimera_through_shared_sequence(self):
        self.assertEqual(self.status("chim_A_R_B"), "chimera")
        j = self.junction("chim_A_R_B")
        # A だと確かな最後の位置は R の手前 (15,000)、B だと確かな最初の位置は R の後 (20,001)
        self.assertLessEqual(abs(int(j["junction_left"]) - 15_000), 200)
        self.assertLessEqual(abs(int(j["junction_right"]) - 20_001), 200)

    def test_chimera_with_junk_between(self):
        self.assertEqual(self.status("chim_AB_via_junk"), "chimera")
        j = self.junction("chim_AB_via_junk")
        self.assertEqual(j["right_ref"].split(":")[2], "-")
        self.assertGreaterEqual(int(j["junction_width"]), 200)

    def test_unaligned(self):
        self.assertEqual(self.status("junk"), "unaligned")
        self.assertEqual(self.contigs["junk"]["unaligned_bp"], "5000")
        self.assertAlmostEqual(int(self.contigs["A_plus_junk"]["unaligned_bp"]), 2_000, delta=150)

    def test_summary_counts(self):
        s = self.summary
        self.assertEqual(s["n_contigs"], 12)
        self.assertEqual(s["n_chimeric_contigs"], 5)
        self.assertEqual(s["n_junctions_close"], 2)
        self.assertEqual(s["n_junctions_distant"], 3)

    def test_genome_coverage(self):
        g = {row["genome"]: row for row in self.summary["genomes"]}
        self.assertEqual(g["genA"]["length"], len(self.A))
        # A に割り当てられる範囲: 10-40k, 85-120k, 150-160k(2回), 200-210k, 250-260k, 60-66k → 重なりを除いて約 101 kb
        self.assertAlmostEqual(g["genA"]["covered_bp"], 101_000, delta=1_500)

    def test_combined_reference_gives_same_result(self):
        out2 = os.path.join(self.tmp, "out_combined")
        self.run_tool(["-a", self.asm, "-r", os.path.join(self.tmp, "combined.fa"), "--name-sep", "|",
                       "-o", out2, "-t", "2"])
        c2 = read_tsv(os.path.join(out2, "contigs.tsv"))
        for name, row in self.contigs.items():
            self.assertEqual(c2[name]["status"], row["status"], name)
            self.assertEqual(c2[name]["genomes"], row["genomes"], name)


if __name__ == "__main__":
    unittest.main()
