using System.Runtime.InteropServices;
using Kibako.Commons;
using Kibako.Models.Foundation;
using Kibako.Models.UnitigBuilding;
using Kibako.Utilities;

namespace Kibako.Cores.UnitigBuilding
{
    /// <summary>
    /// 信頼できる k-mer 集合の中を walk して、分岐を持たない 1 本の配列を作る
    /// </summary>
    /// <param name="p_kmerインデックス">信頼できる k-mer 集合</param>
    internal class UnitigMaker(TrustedKmerIndex p_kmerインデックス)
    {
        #region 内部変数

        /// <summary>
        /// kmer インデックス
        /// </summary>
        private readonly TrustedKmerIndex _kmerインデックス = p_kmerインデックス;

        /// <summary>
        /// 訪問済み (k &lt;= 64、正規形のパック値)
        /// </summary>
        private readonly HashSet<UInt128> _訪問済み_パック = [];

        /// <summary>
        /// 訪問済み (k &gt; 64、正規形)
        /// </summary>
        private readonly HashSet<KmerKey> _訪問済み_大 = [];

        #endregion

        #region 公開メソッド

        /// <summary>
        /// 各開始 k-mer からの walk を並列に実行し、開始 k-mer と同じ順で結果を返す
        /// </summary>
        /// <param name="p_kmerインデックス"></param>
        /// <param name="p_開始kmer"></param>
        /// <returns></returns>
        public static string[] Get_walk結果(TrustedKmerIndex p_kmerインデックス, IReadOnlyList<byte[]> p_開始kmer)
        {
            var l_結果 = new string[p_開始kmer.Count];
            var l_スレッド数 = Math.Max(1, ConfigurationManager.A_実行時引数.A_スレッド数);
            _ = Parallel.For(0, p_開始kmer.Count, new ParallelOptions { MaxDegreeOfParallelism = l_スレッド数 }, () => new 走査状態(p_kmerインデックス), (i, _, l_状態) =>
            {
                l_結果[i] = l_状態.Get_配列(p_開始kmer[i]);
                return l_状態;
            }, _ =>
            {
            });
            return l_結果;
        }

        /// <summary>
        /// 開始 k-mer から walk して unitig を返す
        /// </summary>
        /// <param name="p_開始kmer">walk を始める k-mer</param>
        /// <returns>組み上がった unitig</returns>
        public Unitig Get_Unitig(Span<byte> p_開始kmer)
        {
            var l_k長 = this._kmerインデックス.A_k長;
            var l_Isパック経路使用 = l_k長 <= 64;
            this._訪問済み_パック.Clear();
            this._訪問済み_大.Clear();
            List<byte> l_配列 = [.. p_開始kmer];
            while (true)
            {
                var l_現在のkmer = CollectionsMarshal.AsSpan(l_配列)[(l_配列.Count - l_k長)..];
                // 同じ k-mer は向きによらず 1 回しか通らない (回文の真ん中では次が自分の逆相補になるので、そこで止まる)
                var l_Is未訪問 = l_Isパック経路使用 ? this._訪問済み_パック.Add(TrustedKmerIndex.Get_正規形_値(l_現在のkmer).A_下位) : this._訪問済み_大.Add(KmerKey.Get_正規形(l_現在のkmer));
                if (!l_Is未訪問)
                {
                    l_配列.RemoveAt(l_配列.Count - 1);
                    break;
                }

                l_配列.Add(0);
                byte l_次の塩基 = 0;
                var l_候補数 = 0;
                for (var i = Consts.塩基ID.A; i <= Consts.塩基ID.T; i++)
                {
                    l_配列[^1] = i;
                    if (this._kmerインデックス.Haskmer(CollectionsMarshal.AsSpan(l_配列)[(l_配列.Count - l_k長)..]))
                    {
                        l_候補数++;
                        if (l_候補数 > 1)
                        {
                            break;
                        }

                        l_次の塩基 = i;
                    }
                }

                if (l_候補数 != 1)
                {
                    l_配列.RemoveAt(l_配列.Count - 1);
                    break;
                }

                l_配列[^1] = l_次の塩基;
                if (this._kmerインデックス.Get_入次数(CollectionsMarshal.AsSpan(l_配列)[(l_配列.Count - l_k長)..]) != 1)
                {
                    l_配列.RemoveAt(l_配列.Count - 1);
                    break;
                }
            }

            return new Unitig(l_配列.GetHashCode(), string.Join(string.Empty, l_配列.Select(Util.V_変換_塩基文字)));
        }

        #endregion
    }
}
