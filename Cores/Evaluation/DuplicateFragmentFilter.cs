using Kibako.Utilities;

namespace Kibako.Cores.Evaluation
{
    /// <summary>
    /// 長い配列にすっかり含まれる短い配列を見つける<br/>
    /// 群集ではリードの深さから期待コピー数を決められないので、長い配列に 1 回でも現れていれば足りているとみなす
    /// </summary>
    internal static class DuplicateFragmentFilter
    {
        #region 定数

        /// <summary>
        /// これ以上の長さの配列を「長い配列」とし、これ未満の配列を除く候補にする
        /// </summary>
        private const int C_長い配列の最小長 = 500;

        /// <summary>
        /// 端から読み誤りを探す長さ
        /// </summary>
        private const int C_読み誤りを探す端の長さ = 40;

        /// <summary>
        /// 短い配列の端で、同じ塩基がこれ以上続けば読み誤りとみなす
        /// </summary>
        private const int C_読み誤りとみなす同じ塩基の連続 = 7;

        /// <summary>
        /// アンカー k-mer のこの割合以上が長い配列にあれば含まれるとみなす
        /// </summary>
        private const double C_含まれるとみなす割合 = 0.95D;

        #endregion

        #region 公開メソッド

        /// <summary>
        /// C_長い配列の最小長 未満の配列のうち、アンカー k-mer がほぼすべて長い配列にある配列の番号を返す<br/>
        /// 両端の C_読み誤りを探す端の長さ までにある、長い配列に無い k-mer は、同じ塩基の長い連続を含めば読み誤りとみなして数えない
        /// </summary>
        /// <param name="p_配列群">配列</param>
        /// <param name="p_アンカーk長">アンカー k 長</param>
        /// <returns>長い配列と重複した短い配列の番号</returns>
        public static HashSet<int> Get_重複した短い配列(List<string> p_配列群, int p_アンカーk長)
        {
            var l_長い配列のkmer = Get_長い配列のkmer集合(p_配列群, p_アンカーk長);
            return [.. Enumerable.Range(0, p_配列群.Count).Where(x => p_配列群[x].Length < C_長い配列の最小長 && Is長い配列と重複(p_配列群[x], l_長い配列のkmer, p_アンカーk長))];
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 長い配列に現れる k-mer の正規形の集合
        /// </summary>
        /// <param name="p_配列群">配列</param>
        /// <param name="p_アンカーk長">アンカー k 長</param>
        /// <returns>k-mer の正規形の集合</returns>
        private static HashSet<UInt128> Get_長い配列のkmer集合(List<string> p_配列群, int p_アンカーk長)
        {
            HashSet<UInt128> l_集合 = [];
            foreach (var l_配列 in p_配列群.Where(x => x.Length >= C_長い配列の最小長))
            {
                for (var i = 0; i + p_アンカーk長 <= l_配列.Length; i++)
                {
                    if (KmerPacking.Is成功_正規化パック(l_配列, i, p_アンカーk長, out var l_鍵))
                    {
                        _ = l_集合.Add(l_鍵);
                    }
                }
            }

            return l_集合;
        }

        /// <summary>
        /// 短い配列のアンカー k-mer の C_含まれるとみなす割合 以上が長い配列にあるか<br/>
        /// 長い配列に無い k-mer が端から続き、長い配列にある最初 (最後) の k-mer までが C_読み誤りを探す端の長さ 以下で、そこまでに同じ塩基が C_読み誤りとみなす同じ塩基の連続 以上続けば、その端の k-mer は数えない
        /// </summary>
        /// <param name="p_配列">短い配列</param>
        /// <param name="p_長い配列のkmer">長い配列の k-mer の正規形</param>
        /// <param name="p_アンカーk長">アンカー k 長</param>
        /// <returns>含まれていれば true、長い配列にある k-mer が無ければ false</returns>
        private static bool Is長い配列と重複(string p_配列, HashSet<UInt128> p_長い配列のkmer, int p_アンカーk長)
        {
            List<(int A_位置, bool A_Isある)> l_kmer群 = [];
            for (var i = 0; i + p_アンカーk長 <= p_配列.Length; i++)
            {
                if (KmerPacking.Is成功_正規化パック(p_配列, i, p_アンカーk長, out var l_鍵))
                {
                    l_kmer群.Add((i, p_長い配列のkmer.Contains(l_鍵)));
                }
            }

            var l_最初 = l_kmer群.FindIndex(x => x.A_Isある);
            if (l_最初 < 0)
            {
                return false;
            }

            var l_最後 = l_kmer群.FindLastIndex(x => x.A_Isある);
            var l_先頭の長さ = l_kmer群[l_最初].A_位置;
            var l_末尾の開始 = l_kmer群[l_最後].A_位置 + p_アンカーk長;
            var l_始め = l_先頭の長さ <= C_読み誤りを探す端の長さ && Has同じ塩基の連続(p_配列.AsSpan(0, l_先頭の長さ)) ? l_最初 : 0;
            var l_終わり = p_配列.Length - l_末尾の開始 <= C_読み誤りを探す端の長さ && Has同じ塩基の連続(p_配列.AsSpan(l_末尾の開始)) ? l_最後 : l_kmer群.Count - 1;
            var l_数える = l_kmer群[l_始め..(l_終わり + 1)];
            return l_数える.Count(x => x.A_Isある) >= l_数える.Count * C_含まれるとみなす割合;
        }

        /// <summary>
        /// 同じ塩基が C_読み誤りとみなす同じ塩基の連続 以上続く所があるか
        /// </summary>
        /// <param name="p_端">短い配列の端の、長い配列にある k-mer に覆われない部分</param>
        /// <returns>あれば true</returns>
        private static bool Has同じ塩基の連続(ReadOnlySpan<char> p_端)
        {
            var l_連続 = 0;
            for (var i = 0; i < p_端.Length; i++)
            {
                l_連続 = i > 0 && p_端[i] == p_端[i - 1] ? l_連続 + 1 : 1;
                if (l_連続 >= C_読み誤りとみなす同じ塩基の連続)
                {
                    return true;
                }
            }

            return false;
        }

        #endregion
    }
}
