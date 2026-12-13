using Kibako.Commons;
using Kibako.Cores.UnitigBuilding;
using Kibako.Models.Foundation;

namespace Kibako.Tests.Core
{
    /// <summary>
    /// UnitigKmer索引 が、正逆の両鎖を 1 件ずつ辞書へ登録していた以前の作りと同じ結果を返すことの検証
    /// </summary>
    public class UnitigKmer索引Tests
    {
        #region 定数

        /// <summary>
        /// 曖昧な k-mer の番兵
        /// </summary>
        private const int C_番兵 = int.MinValue;

        /// <summary>
        /// 塩基
        /// </summary>
        private const string C_塩基 = "ACGT";

        #endregion

        #region テストメソッド

        /// <summary>
        /// 反復・逆相補の反復・k 未満の unitig を含む乱数の unitig 群で、全 k-mer (両鎖) と乱数の k-mer の引いた結果、曖昧な登録の数、グラフの辺が以前の辞書と一致する
        /// </summary>
        /// <param name="p_k長">k-mer 長 (偶数は自分自身が逆相補の k-mer を含む、32・33・64・65 は語の境目)</param>
        /// <param name="p_種">乱数の種</param>
        [Theory]
        [InlineData(4, 1)]
        [InlineData(5, 2)]
        [InlineData(6, 3)]
        [InlineData(21, 4)]
        [InlineData(29, 5)]
        [InlineData(32, 6)]
        [InlineData(33, 7)]
        [InlineData(63, 8)]
        [InlineData(64, 9)]
        [InlineData(65, 10)]
        [InlineData(93, 11)]
        [InlineData(130, 12)]
        public void TryGetValue_以前の辞書と同じ結果を返す(int p_k長, int p_種)
        {
            var l_乱数 = new Random(p_種);
            var l_unitig配列 = Get_unitig群(l_乱数, p_k長);
            var (l_辞書, l_曖昧数) = Get_以前の辞書(l_unitig配列, p_k長);
            var l_索引 = new UnitigKmer索引(l_unitig配列, p_k長, C_番兵);
            Assert.Equal(l_曖昧数, l_索引.A_曖昧登録数);
            Assert.Equal(l_辞書.Count, 2 * l_索引.A_件数 - Get_回文数(l_辞書, p_k長));
            var l_照合数 = 0;
            for (var l_頂点 = 2; l_頂点 < l_unitig配列.Count; l_頂点++)
            {
                var l_配列 = l_unitig配列[l_頂点];
                for (var i = 0; i + p_k長 <= l_配列.Length; i++)
                {
                    V_照合(l_辞書, l_索引, l_配列.Substring(i, p_k長));
                    l_照合数++;
                }
            }

            for (var n = 0; n < 2000; n++)
            {
                V_照合(l_辞書, l_索引, Get_乱数配列(l_乱数, p_k長));
            }

            Assert.True(l_照合数 > 0);
            var l_以前のグラフ = UnitigGraph.Get_グラフ(l_unitig配列, l_辞書, p_k長, C_番兵);
            var l_新しいグラフ = UnitigGraph.Get_グラフ(l_unitig配列, l_索引.TryGetValue, p_k長, C_番兵);
            Assert.Equal(l_以前のグラフ.A_出辺.Count, l_新しいグラフ.A_出辺.Count);
            for (var v = 0; v < l_以前のグラフ.A_出辺.Count; v++)
            {
                Assert.Equal(l_以前のグラフ.A_出辺[v], l_新しいグラフ.A_出辺[v]);
            }

            Assert.Equal(l_以前のグラフ.A_自己ループ.Order(), l_新しいグラフ.A_自己ループ.Order());
        }

        /// <summary>
        /// 放したあとはどの k-mer も引けない
        /// </summary>
        [Fact]
        public void V_解放_放したあとは引けない()
        {
            var l_unitig配列 = new List<string> { string.Empty, string.Empty, "ACGTTGCAAT", Util.V_逆相補("ACGTTGCAAT") };
            var l_索引 = new UnitigKmer索引(l_unitig配列, 5, C_番兵);
            Assert.True(l_索引.TryGetValue(Get_塩基ID列("ACGTT"), out var l_値));
            Assert.Equal((1, 0), l_値);
            Assert.True(l_索引.TryGetValue(Get_塩基ID列("AACGT"), out l_値));
            Assert.Equal((-1, 5), l_値);
            l_索引.V_解放();
            Assert.False(l_索引.TryGetValue(Get_塩基ID列("ACGTT"), out _));
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 1 つの k-mer を以前の辞書と索引の両方で引いて比べる
        /// </summary>
        /// <param name="p_辞書"></param>
        /// <param name="p_索引"></param>
        /// <param name="p_kmer"></param>
        private static void V_照合(Dictionary<KmerKey, (int A_unitigID, int A_開始位置)> p_辞書, UnitigKmer索引 p_索引, string p_kmer)
        {
            var l_Hasあり = p_辞書.TryGetValue(new KmerKey(p_kmer.AsSpan()), out var l_期待);
            var l_窓 = new UnitigKmer索引.両鎖転がし(p_kmer.Length);
            var l_Isそろった = false;
            foreach (var l_塩基 in p_kmer)
            {
                l_Isそろった = l_窓.Is成功_追加(l_塩基);
            }

            Assert.True(l_Isそろった);
            Assert.Equal(l_Hasあり, p_索引.TryGetValue(l_窓, out var l_実際));
            Assert.Equal(l_期待, l_実際);
            Assert.Equal(l_Hasあり, p_索引.TryGetValue(Get_塩基ID列(p_kmer), out l_実際));
            Assert.Equal(l_期待, l_実際);
        }

        /// <summary>
        /// 以前の ContigMaker のコンストラクタと同じ規則で辞書を作る
        /// </summary>
        /// <param name="p_unitig配列"></param>
        /// <param name="p_k長"></param>
        /// <returns>辞書と曖昧になった登録の数</returns>
        private static (Dictionary<KmerKey, (int A_unitigID, int A_開始位置)> A_辞書, int A_曖昧数) Get_以前の辞書(List<string> p_unitig配列, int p_k長)
        {
            Dictionary<KmerKey, (int A_unitigID, int A_開始位置)> l_辞書 = [];
            var l_曖昧数 = 0;
            for (var l_頂点 = 2; l_頂点 < p_unitig配列.Count; l_頂点 += 2)
            {
                var l_ID = l_頂点 >> 1;
                var l_配列 = p_unitig配列[l_頂点];
                for (var l_開始位置 = 0; l_開始位置 + p_k長 <= l_配列.Length; l_開始位置++)
                {
                    var l_順鎖 = new KmerKey(l_配列.AsSpan(l_開始位置, p_k長));
                    l_曖昧数 += V_登録(l_辞書, l_順鎖, l_ID, l_開始位置);
                    l_曖昧数 += V_登録(l_辞書, l_順鎖.Get_逆相補(), -l_ID, l_配列.Length - p_k長 - l_開始位置);
                }
            }

            return (l_辞書, l_曖昧数);
        }

        /// <summary>
        /// 以前の作りの 1 件の登録
        /// </summary>
        /// <param name="p_辞書"></param>
        /// <param name="p_キー"></param>
        /// <param name="p_ID"></param>
        /// <param name="p_位置"></param>
        /// <returns>曖昧になれば 1</returns>
        private static int V_登録(Dictionary<KmerKey, (int A_unitigID, int A_開始位置)> p_辞書, KmerKey p_キー, int p_ID, int p_位置)
        {
            if (p_辞書.TryGetValue(p_キー, out var l_既存))
            {
                if (l_既存.A_unitigID == C_番兵 || l_既存.A_unitigID == p_ID)
                {
                    return 0;
                }

                p_辞書[p_キー] = (C_番兵, 0);
                return 1;
            }

            p_辞書[p_キー] = (p_ID, p_位置);
            return 0;
        }

        /// <summary>
        /// 自分自身が逆相補の k-mer の数 (辞書では 1 件、索引でも 1 件)
        /// </summary>
        /// <param name="p_辞書"></param>
        /// <param name="p_k長"></param>
        /// <returns></returns>
        private static int Get_回文数(Dictionary<KmerKey, (int A_unitigID, int A_開始位置)> p_辞書, int p_k長)
        {
            return p_辞書.Keys.Count(x => x.Equals(x.Get_逆相補()));
        }

        /// <summary>
        /// 反復・逆相補の反復・k 未満の配列を混ぜた unitig 群 (頂点番号の並び)
        /// </summary>
        /// <param name="p_乱数"></param>
        /// <param name="p_k長"></param>
        /// <returns></returns>
        private static List<string> Get_unitig群(Random p_乱数, int p_k長)
        {
            var l_反復の種 = Enumerable.Range(0, 6).Select(_ => Get_乱数配列(p_乱数, p_k長 + p_乱数.Next(0, 8))).ToList();
            List<string> l_unitig配列 = [string.Empty, string.Empty];
            for (var n = 0; n < 60; n++)
            {
                var l_組み立て = new System.Text.StringBuilder();
                var l_部品数 = p_乱数.Next(1, 5);
                for (var j = 0; j < l_部品数; j++)
                {
                    var l_選択 = p_乱数.Next(0, 6);
                    if (l_選択 < 2)
                    {
                        _ = l_組み立て.Append(l_反復の種[p_乱数.Next(l_反復の種.Count)]);
                    }
                    else if (l_選択 == 2)
                    {
                        _ = l_組み立て.Append(Util.V_逆相補(l_反復の種[p_乱数.Next(l_反復の種.Count)]));
                    }
                    else if (l_選択 == 3)
                    {
                        // 短い塩基の繰り返し (偶数 k では回文になりやすい AT・GC の繰り返しも入る)
                        var l_単位 = new[] { "AT", "GC", "A", "CG", "ACGT" }[p_乱数.Next(5)];
                        for (var r = 0; r < p_k長 / l_単位.Length + 2; r++)
                        {
                            _ = l_組み立て.Append(l_単位);
                        }
                    }
                    else
                    {
                        _ = l_組み立て.Append(Get_乱数配列(p_乱数, p_乱数.Next(1, 3 * p_k長)));
                    }
                }

                var l_配列 = n % 13 == 0 ? Get_乱数配列(p_乱数, Math.Max(1, p_k長 - 1)) : l_組み立て.ToString();
                l_unitig配列.Add(l_配列);
                l_unitig配列.Add(Util.V_逆相補(l_配列));
            }

            return l_unitig配列;
        }

        /// <summary>
        /// 乱数の塩基配列
        /// </summary>
        /// <param name="p_乱数"></param>
        /// <param name="p_長さ"></param>
        /// <returns></returns>
        private static string Get_乱数配列(Random p_乱数, int p_長さ)
        {
            return new string([.. Enumerable.Range(0, p_長さ).Select(_ => C_塩基[p_乱数.Next(4)])]);
        }

        /// <summary>
        /// 塩基 ID 列にする
        /// </summary>
        /// <param name="p_配列"></param>
        /// <returns></returns>
        private static byte[] Get_塩基ID列(string p_配列)
        {
            return [.. p_配列.Select(Util.Get_塩基ID)];
        }

        #endregion
    }
}
