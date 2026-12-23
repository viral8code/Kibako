using Kibako.Commons;
using Kibako.Cores.UnitigBuilding;
using Kibako.IO;
using Kibako.Models.Foundation;
using Kibako.Utilities;

namespace Kibako.Tests.Core
{
    /// <summary>
    /// 隣より浅すぎる短い枝を消す処理 (LocalDepthPruner) の検証
    /// </summary>
    public class LocalDepthPrunerTests : IDisposable
    {
        #region 定数

        /// <summary>
        /// k 長
        /// </summary>
        private const int C_k長 = 15;

        /// <summary>
        /// 配列の長さ
        /// </summary>
        private const int C_配列長 = 300;

        #endregion

        #region 内部変数

        /// <summary>
        /// 一時ディレクトリのパス
        /// </summary>
        private readonly string _作業ディレクトリ;

        #endregion

        #region コンストラクタ

        /// <summary>
        /// 検証用の状態を初期化する
        /// </summary>
        public LocalDepthPrunerTests()
        {
            this._作業ディレクトリ = Path.Combine(Path.GetTempPath(), "kibako_local_depth_pruner_tests_" + Guid.NewGuid().ToString("N"));
            _ = Directory.CreateDirectory(this._作業ディレクトリ);
            ConfigurationManager.A_実行時引数 = new Parameters
            {
                A_k長 = C_k長,
                A_スレッド数 = 1
            };
        }

        #endregion

        #region 公開メソッド

        /// <summary>
        /// 一時ディレクトリを片付ける
        /// </summary>
        public void Dispose()
        {
            if (Directory.Exists(this._作業ディレクトリ))
            {
                Directory.Delete(this._作業ディレクトリ, recursive: true);
            }
        }

        /// <summary>
        /// 濃い経路から生えた浅い行き止まりは消え、経路は残る
        /// </summary>
        [Fact]
        public void V_濃い経路の浅い行き止まりを消す()
        {
            var l_乱数 = new Random(11);
            var l_主 = Get_乱数配列(l_乱数, C_配列長);
            var l_分岐元 = l_主.Substring(100, C_k長 - 1);
            var l_tip = l_分岐元 + (l_主[100 + C_k長 - 1] == 'A' ? "C" : "A") + Get_乱数配列(l_乱数, 10);
            using var l_索引 = this.Get_索引((l_主, 50), (l_tip, 2));
            var l_消した数 = LocalDepthPruner.V_除去_局所で浅い枝(l_索引, C_k長, 10UL, this._作業ディレクトリ);
            Assert.Equal(11, l_消した数);
            Assert.True(Is全kmerあり(l_索引, l_主));
            Assert.True(File.Exists(Path.Combine(this._作業ディレクトリ, $"local_depth_pruned_k{C_k長}.tsv")));
        }

        /// <summary>
        /// どこにもつながらない薄い配列は、全体の足切りより浅くても残す
        /// </summary>
        [Fact]
        public void V_孤立した薄い配列は残す()
        {
            var l_乱数 = new Random(12);
            var l_濃い = Get_乱数配列(l_乱数, C_配列長);
            var l_薄い = Get_乱数配列(l_乱数, C_配列長);
            using var l_索引 = this.Get_索引((l_濃い, 50), (l_薄い, 3));
            Assert.Equal(0, LocalDepthPruner.V_除去_局所で浅い枝(l_索引, C_k長, 10UL, null));
            Assert.True(Is全kmerあり(l_索引, l_薄い));
        }

        /// <summary>
        /// 2 つの種の途中を 1 断片だけが渡す橋は消え、両方の種の配列は残る。全体の足切り以上の深さなら消さない
        /// </summary>
        /// <param name="p_全体の足切り">全体の足切り</param>
        /// <param name="p_Is消える">橋が消えるはずか</param>
        [Theory]
        [InlineData(4UL, true)]
        [InlineData(2UL, false)]
        public void V_1断片だけの橋を消す(ulong p_全体の足切り, bool p_Is消える)
        {
            var l_乱数 = new Random(13);
            var l_種A = Get_乱数配列(l_乱数, C_配列長);
            var l_種B = Get_乱数配列(l_乱数, C_配列長);
            var l_橋 = l_種A.Substring(150 - (C_k長 - 1), C_k長 - 1) + l_種B.Substring(150, C_k長 - 1);
            using var l_索引 = this.Get_索引((l_種A, 8), (l_種B, 8), (l_橋, 2));
            var l_消した数 = LocalDepthPruner.V_除去_局所で浅い枝(l_索引, C_k長, p_全体の足切り, null);
            Assert.Equal(p_Is消える ? C_k長 - 1 : 0, l_消した数);
            Assert.True(Is全kmerあり(l_索引, l_種A));
            Assert.True(Is全kmerあり(l_索引, l_種B));
            Assert.Equal(!p_Is消える, Is全kmerあり(l_索引, l_橋));
        }

        /// <summary>
        /// 隣と同じくらい深い短い橋は消さない
        /// </summary>
        [Fact]
        public void V_隣並みの橋は残す()
        {
            var l_乱数 = new Random(14);
            var l_種A = Get_乱数配列(l_乱数, C_配列長);
            var l_種B = Get_乱数配列(l_乱数, C_配列長);
            var l_橋 = l_種A.Substring(150 - (C_k長 - 1), C_k長 - 1) + l_種B.Substring(150, C_k長 - 1);
            using var l_索引 = this.Get_索引((l_種A, 8), (l_種B, 8), (l_橋, 6));
            Assert.Equal(0, LocalDepthPruner.V_除去_局所で浅い枝(l_索引, C_k長, 10UL, null));
        }

        /// <summary>
        /// 2 つの配列をまたぐ継ぎ目を、1 つの断片の R1 と R2 だけが読むなら、継ぎ目の k-mer だけが消える。
        /// ほかの断片も読むなら、出現回数が同じ 2 でも、増えて 3 でも残る
        /// </summary>
        /// <param name="p_k長">k 長 (キーの型が違う経路を通す)</param>
        /// <param name="p_同じ断片の回数">1 つの断片の中で継ぎ目を読む回数 (2 なら R1 と R2 が重なる)</param>
        /// <param name="p_ほかの断片の数">継ぎ目を 1 回ずつ読む、ほかの断片の数</param>
        /// <param name="p_Is消える">継ぎ目の k-mer が消えるはずか</param>
        [Theory]
        [InlineData(15, 2, 0, true)]
        [InlineData(15, 1, 1, false)]
        [InlineData(15, 2, 1, false)]
        [InlineData(45, 2, 0, true)]
        [InlineData(45, 2, 1, false)]
        [InlineData(71, 2, 0, true)]
        [InlineData(71, 2, 1, false)]
        [InlineData(141, 2, 0, true)]
        [InlineData(141, 2, 1, false)]
        public void V_1断片だけが読む継ぎ目を消す(int p_k長, int p_同じ断片の回数, int p_ほかの断片の数, bool p_Is消える)
        {
            var l_乱数 = new Random(21);
            var l_種A = Get_乱数配列(l_乱数, C_配列長);
            var l_種B = Get_乱数配列(l_乱数, C_配列長);
            var l_継ぎ目 = l_種A[..150][^(p_k長 - 1)..] + l_種B[150..][..(p_k長 - 1)];
            List<(string A_順リード, string A_逆リード)> l_断片群 = [(l_継ぎ目, p_同じ断片の回数 == 2 ? Util.V_逆相補(l_継ぎ目) : "")];
            l_断片群.AddRange(Enumerable.Repeat((l_継ぎ目, ""), p_ほかの断片の数));
            l_断片群.AddRange([(l_種A, ""), (l_種A, ""), (l_種B, ""), (l_種B, "")]);
            using var l_索引 = this.Get_索引_断片から(p_k長, l_断片群);
            var l_消した数 = LocalDepthPruner.V_除去_1断片だけのkmer(l_索引, p_k長, () => l_断片群, 2);
            Assert.Equal(p_Is消える ? p_k長 - 1 : 0, l_消した数);
            Assert.True(Is全kmerあり(l_索引, l_種A, p_k長));
            Assert.True(Is全kmerあり(l_索引, l_種B, p_k長));
            Assert.Equal(!p_Is消える, Is全kmerあり(l_索引, l_継ぎ目, p_k長));
        }

        /// <summary>
        /// 1 本のリードの中に 2 回出て、ほかのどこにも無い k-mer は消える。断片の下限が 1 なら何も消さない
        /// </summary>
        /// <param name="p_最小断片数">k-mer に要る断片の数</param>
        /// <param name="p_期待">消えるはずの k-mer の数</param>
        [Theory]
        [InlineData(2, 26)]
        [InlineData(1, 0)]
        public void V_1本のリードの中の繰り返しも1断片と数える(int p_最小断片数, int p_期待)
        {
            var l_乱数 = new Random(22);
            var l_繰り返し = Get_乱数配列(l_乱数, 40);
            List<(string A_順リード, string A_逆リード)> l_断片群 = [(l_繰り返し + Get_乱数配列(l_乱数, 30) + l_繰り返し, "")];
            using var l_索引 = this.Get_索引_断片から(C_k長, l_断片群);
            Assert.Equal(26, l_索引.A_信頼kmer数);
            Assert.Equal(p_期待, LocalDepthPruner.V_除去_1断片だけのkmer(l_索引, C_k長, () => l_断片群, p_最小断片数));
        }

        /// <summary>
        /// 断片を流す順が違っても、消したあとの集合は並びまで同じになる
        /// </summary>
        [Fact]
        public void V_消したあとの並びは断片の順によらない()
        {
            var l_乱数 = new Random(23);
            var l_薄い = Enumerable.Range(0, 200).Select(_ => Get_乱数配列(l_乱数, 60)).ToArray();
            List<(string A_順リード, string A_逆リード)> l_断片群 = [.. l_薄い.Select(x => (x, Util.V_逆相補(x)))];
            l_断片群.AddRange(l_薄い.Take(100).Select(x => (x, "")));
            List<(string A_順リード, string A_逆リード)> l_逆順 = [.. Enumerable.Reverse(l_断片群)];
            using var l_索引1 = this.Get_索引_断片から(C_k長, l_断片群);
            using var l_索引2 = this.Get_索引_断片から(C_k長, l_断片群);
            ConfigurationManager.A_実行時引数.A_スレッド数 = 4;
            Assert.Equal(100 * 46, LocalDepthPruner.V_除去_1断片だけのkmer(l_索引1, C_k長, () => l_断片群, 2));
            Assert.Equal(100 * 46, LocalDepthPruner.V_除去_1断片だけのkmer(l_索引2, C_k長, () => l_逆順, 2));
            foreach (var l_配列 in Enumerable.Range(0, 20).Select(_ => Get_乱数配列(l_乱数, C_k長)))
            {
                var l_塩基列 = Util.V_変換_塩基列(l_配列);
                Assert.Equal(l_索引1.Is成功_追加_信頼kmer(l_塩基列, 5UL), l_索引2.Is成功_追加_信頼kmer(l_塩基列, 5UL));
            }

            Assert.Equal(l_索引1.Get_信頼kmer一覧().Select(Convert.ToHexString), l_索引2.Get_信頼kmer一覧().Select(Convert.ToHexString));
        }

        /// <summary>
        /// 品質が下限に届かない塩基は、数え上げと同じように伏せて流す
        /// </summary>
        [Fact]
        public void V_低品質の塩基を伏せて流す()
        {
            var l_順 = Path.Combine(this._作業ディレクトリ, "r1.fastq");
            var l_逆 = Path.Combine(this._作業ディレクトリ, "r2.fastq");
            File.WriteAllText(l_順, "@a\nACGT\n+\nI!I5\n@b\nGGCC\n+\nIIII\n");
            File.WriteAllText(l_逆, "@a\nTTTT\n+\nIIII\n@b\nCCAA\n+\n!III\n");
            Assert.Equal([("ANGN", "TTTT"), ("GGCC", "NCAA")], FastqReader.Get_ペア塩基列_低品質を伏せる(l_順, l_逆, 33 + 21));
            Assert.Equal([("ANGT", ""), ("GGCC", "")], FastqReader.Get_ペア塩基列_低品質を伏せる(l_順, null, 33 + 1));
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 断片の全 k-mer を 1 回ずつ登録し、2 回以上の k-mer を残した索引を作る
        /// </summary>
        /// <param name="p_k長"></param>
        /// <param name="p_断片群"></param>
        /// <returns></returns>
        private TrustedKmerIndex Get_索引_断片から(int p_k長, IEnumerable<(string A_順リード, string A_逆リード)> p_断片群)
        {
            var l_索引 = new TrustedKmerIndex(this._作業ディレクトリ, p_k長);
            foreach (var l_リード in p_断片群.SelectMany(x => new[] { x.A_順リード, x.A_逆リード }))
            {
                var l_塩基列 = Util.V_変換_塩基列(l_リード);
                for (var i = 0; i + p_k長 <= l_塩基列.Length; i++)
                {
                    l_索引.V_登録(l_塩基列.AsSpan(i, p_k長));
                }
            }

            l_索引.V_適用_カットオフ(2UL);
            return l_索引;
        }

        /// <summary>
        /// 配列ごとに指定の回数だけ全 k-mer を登録し、2 回以上の k-mer を残した索引を作る
        /// </summary>
        /// <param name="p_配列群">配列と登録する回数</param>
        /// <returns></returns>
        private TrustedKmerIndex Get_索引(params (string A_配列, int A_回数)[] p_配列群)
        {
            var l_索引 = new TrustedKmerIndex(this._作業ディレクトリ, C_k長);
            foreach (var (l_配列, l_回数) in p_配列群)
            {
                var l_塩基列 = Util.V_変換_塩基列(l_配列);
                for (var i = 0; i + C_k長 <= l_塩基列.Length; i++)
                {
                    for (var j = 0; j < l_回数; j++)
                    {
                        l_索引.V_登録(l_塩基列.AsSpan(i, C_k長));
                    }
                }
            }

            l_索引.V_適用_カットオフ(2UL);
            return l_索引;
        }

        /// <summary>
        /// 配列の k-mer がすべて索引にあるか
        /// </summary>
        /// <param name="p_索引"></param>
        /// <param name="p_配列"></param>
        /// <param name="p_k長"></param>
        /// <returns></returns>
        private static bool Is全kmerあり(TrustedKmerIndex p_索引, string p_配列, int p_k長 = C_k長)
        {
            var l_塩基列 = Util.V_変換_塩基列(p_配列);
            for (var i = 0; i + p_k長 <= l_塩基列.Length; i++)
            {
                if (!p_索引.Haskmer(l_塩基列.AsSpan(i, p_k長)))
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// 乱数で塩基配列を作る
        /// </summary>
        /// <param name="p_乱数"></param>
        /// <param name="p_長さ"></param>
        /// <returns></returns>
        private static string Get_乱数配列(Random p_乱数, int p_長さ)
        {
            return string.Concat(Enumerable.Range(0, p_長さ).Select(_ => Consts.塩基文字[p_乱数.Next(4)]));
        }

        #endregion
    }
}
