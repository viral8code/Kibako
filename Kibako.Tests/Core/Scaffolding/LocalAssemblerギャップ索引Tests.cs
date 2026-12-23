using Kibako.Cores.Scaffolding;
using Kibako.Models.Foundation;

namespace Kibako.Tests.Core
{
    /// <summary>
    /// k-mer からギャップの番号を引く索引が、k-mer ごとに一覧を持つ素直な作りと同じ答えを同じ順で返すことの検証
    /// </summary>
    public class LocalAssemblerギャップ索引Tests
    {
        #region 公開メソッド

        /// <summary>
        /// 番号は登録した順に返り、同じ番号の重ねての登録は 1 回に数え、無い k-mer では集合を作らない
        /// </summary>
        [Fact]
        public void V_集める_登録した順に重複なく返す()
        {
            var l_索引 = new LocalAssembler.ギャップ索引();
            var l_鍵 = new KmerKey("ACGTA".AsSpan());
            foreach (var l_番号 in new[] { 5, 5, 0, 7, 0, 5, })
            {
                l_索引.V_登録(l_鍵, l_番号);
            }

            HashSet<int>? l_集合 = null;
            l_索引.V_集める(new KmerKey("CCCCC".AsSpan()), ref l_集合);
            Assert.Null(l_集合);
            l_索引.V_集める(l_鍵, ref l_集合);
            Assert.Equal([5, 0, 7], l_集合!.ToArray());
            Assert.Equal(1, l_索引.A_件数);
        }

        /// <summary>
        /// 乱数で作った登録でも、k-mer ごとに一覧を持つ作りと、番号も順も同じになる (64 塩基以下と、語の配列を持つ長い k-mer)
        /// </summary>
        /// <param name="p_k長">k 長</param>
        [Theory]
        [InlineData(5)]
        [InlineData(40)]
        [InlineData(93)]
        public void V_集める_素直な作りと同じ(int p_k長)
        {
            var l_乱数 = new Random(20_261_223);
            KmerKey[] l_鍵群 = [.. Enumerable.Range(0, 50).Select(_ => new KmerKey(new string([.. Enumerable.Range(0, p_k長).Select(_ => "ACGT"[l_乱数.Next(4)])]).AsSpan()))];
            var l_索引 = new LocalAssembler.ギャップ索引();
            Dictionary<KmerKey, List<int>> l_素直 = [];
            for (var n = 0; n < 400; n++)
            {
                var l_鍵 = l_鍵群[l_乱数.Next(l_鍵群.Length)];
                var l_番号 = l_乱数.Next(12);
                l_索引.V_登録(l_鍵, l_番号);
                if (!l_素直.TryGetValue(l_鍵, out var l_一覧))
                {
                    l_素直[l_鍵] = l_一覧 = [];
                }

                if (!l_一覧.Contains(l_番号))
                {
                    l_一覧.Add(l_番号);
                }
            }

            Assert.Equal(l_素直.Count, l_索引.A_件数);
            foreach (var (l_鍵, l_一覧) in l_素直)
            {
                HashSet<int>? l_集合 = null;
                l_索引.V_集める(l_鍵, ref l_集合);
                Assert.Equal(l_一覧.ToArray(), l_集合!.ToArray());
            }
        }

        #endregion
    }
}
