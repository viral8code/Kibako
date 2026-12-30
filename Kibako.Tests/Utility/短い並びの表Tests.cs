using Kibako.Commons;
using Kibako.Core;
using Kibako.Models.Foundation;
using Kibako.Utilities;

namespace Kibako.Tests.Utility
{
    /// <summary>
    /// 短い並びの表に、信頼できる k-mer の並びが両方の向きで過不足なく入ることの確認
    /// </summary>
    public class 短い並びの表Tests : IDisposable
    {
        #region 内部変数

        /// <summary>
        /// 一時ディレクトリ
        /// </summary>
        private readonly string _一時ディレクトリ = Directory.CreateTempSubdirectory("kibako_words_").FullName;

        #endregion

        #region 公開メソッド

        /// <summary>
        /// 一時ディレクトリを片付ける
        /// </summary>
        public void Dispose()
        {
            Directory.Delete(this._一時ディレクトリ, recursive: true);
            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// 15 塩基の k-mer 1 つからは、14 塩基の並び 2 つと、その逆相補 2 つだけが入る
        /// </summary>
        [Fact]
        public void V_kmer1つの並びと逆相補だけが入る()
        {
            using var l_インデックス = this.Get_インデックス("ACGGTTACAGATCCA", 15);
            var l_表 = 短い並びの表.Get_表(l_インデックス, p_スレッド数: 1)!;
            Assert.Equal(4L, l_表.A_種類数);
            Assert.True(l_表.Has並び(Get_並び("ACGGTTACAGATCC")));
            Assert.True(l_表.Has並び(Get_並び("CGGTTACAGATCCA")));
            Assert.True(l_表.Has並び(Get_並び("GGATCTGTAACCGT")));
            Assert.True(l_表.Has並び(Get_並び("TGGATCTGTAACCG")));
            Assert.False(l_表.Has並び(Get_並び("ACGGTTACAGATCA")));
        }

        /// <summary>
        /// 長い配列でも、素朴に集めた並びの集合と一致し、スレッド数によらない
        /// </summary>
        /// <param name="p_k長">k 長</param>
        [Theory]
        [InlineData(14)]
        [InlineData(32)]
        [InlineData(33)]
        [InlineData(63)]
        [InlineData(64)]
        public void V_素朴に集めた並びと一致する(int p_k長)
        {
            var l_乱数 = new Random(p_k長);
            var l_配列 = string.Concat(Enumerable.Range(0, 20_000).Select(_ => Consts.塩基文字[l_乱数.Next(4)]));
            using var l_インデックス = this.Get_インデックス(l_配列, p_k長);
            HashSet<uint> l_正解 = [];
            foreach (var l_向き in new[] { l_配列, Get_逆相補(l_配列) })
            {
                for (var i = 0; i + 短い並びの表.C_並びの長さ <= l_向き.Length; i++)
                {
                    _ = l_正解.Add(Get_並び(l_向き.Substring(i, 短い並びの表.C_並びの長さ)));
                }
            }

            foreach (var l_スレッド数 in new[] { 1, 4 })
            {
                var l_表 = 短い並びの表.Get_表(l_インデックス, l_スレッド数)!;
                Assert.Equal(l_正解.Count, l_表.A_種類数);
                Assert.All(l_正解, x => Assert.True(l_表.Has並び(x)));
            }
        }

        /// <summary>
        /// 並びより短い k と、64 を超える k では表を作らない
        /// </summary>
        /// <param name="p_k長">k 長</param>
        [Theory]
        [InlineData(13)]
        [InlineData(65)]
        public void V_扱えないkでは表を作らない(int p_k長)
        {
            using var l_インデックス = this.Get_インデックス(string.Concat(Enumerable.Repeat("ACGGTTACAGATCCA", 10)), p_k長);
            Assert.Null(短い並びの表.Get_表(l_インデックス, p_スレッド数: 1));
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 14 塩基の並びを番号にする
        /// </summary>
        /// <param name="p_配列">並び</param>
        /// <returns>番号</returns>
        private static uint Get_並び(string p_配列)
        {
            return p_配列.Aggregate(0U, (x, c) => (x << 2) | (uint)(Util.Get_塩基ID(c) - 1));
        }

        /// <summary>
        /// 逆相補の並びを返す
        /// </summary>
        /// <param name="p_配列">元の並び</param>
        /// <returns>逆相補</returns>
        private static string Get_逆相補(string p_配列)
        {
            return new string([..p_配列.Reverse().Select(static x => Consts.塩基文字[4 - Util.Get_塩基ID(x)])]);
        }

        /// <summary>
        /// 与えた配列の k-mer をすべて信頼できるものとして入れた集合を作る
        /// </summary>
        /// <param name="p_配列">配列</param>
        /// <param name="p_k長">k 長</param>
        /// <returns>信頼できる k-mer 集合</returns>
        private TrustedKmerIndex Get_インデックス(string p_配列, int p_k長)
        {
            ConfigurationManager.A_実行時引数 = new Parameters { A_k長 = p_k長, A_スレッド数 = 1 };
            var l_インデックス = new TrustedKmerIndex(this._一時ディレクトリ, p_k長);
            byte[] l_塩基列 = [..p_配列.Select(Util.Get_塩基ID)];
            for (var i = 0; i + p_k長 <= l_塩基列.Length; i++)
            {
                l_インデックス.V_登録(l_塩基列.AsSpan(i, p_k長));
            }

            _ = l_インデックス.V_カットオフ(p_カットオフ: 1UL);
            return l_インデックス;
        }

        #endregion
    }
}
