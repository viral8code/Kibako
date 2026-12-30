using System.Numerics;

namespace Kibako.Utilities
{
    /// <summary>
    /// 信頼できる k-mer (両方の向き) に出る 14 塩基の並びを、4^14 ビットで覚える表<br/>
    /// 表に無い並びを含む窓は、信頼できる k-mer ではないと分かる (逆は言えない)
    /// </summary>
    internal sealed class 短い並びの表
    {
        #region 定数

        /// <summary>
        /// 並びの長さ (塩基)
        /// </summary>
        public const int C_並びの長さ = 14;

        /// <summary>
        /// 並び 1 つぶんの値を取り出すマスク
        /// </summary>
        public const uint C_マスク = (1U << (2 * C_並びの長さ)) - 1U;

        /// <summary>
        /// 並列に処理するときの 1 束の件数 (大きな配列のヒープに載らない大きさ)
        /// </summary>
        private const int C_束の件数 = 4_096;

        #endregion

        #region 内部変数

        /// <summary>
        /// 並びの値を番号にしたビット列 (32 MiB)
        /// </summary>
        private readonly ulong[] _語 = new ulong[1 << ((2 * C_並びの長さ) - 6)];

        #endregion

        #region プロパティ

        /// <summary>
        /// 表にある並びの種類数
        /// </summary>
        public long A_種類数 { get; private set; }

        /// <summary>
        /// 並びの全種類のうち、表にある割合
        /// </summary>
        public double A_埋まり具合 => (double)this.A_種類数 / (1L << (2 * C_並びの長さ));

        #endregion

        #region 公開メソッド

        /// <summary>
        /// 信頼できる k-mer 集合から表を作る
        /// </summary>
        /// <param name="p_kmerインデックス">信頼できる k-mer 集合</param>
        /// <param name="p_スレッド数">スレッド数</param>
        /// <returns>表 (k が並びの長さより短いか 64 を超えるなら null)</returns>
        public static 短い並びの表? Get_表(TrustedKmerIndex p_kmerインデックス, int p_スレッド数)
        {
            var l_k長 = p_kmerインデックス.A_k長;
            if (l_k長 is < C_並びの長さ or > 64)
            {
                return null;
            }

            var l_表 = new 短い並びの表();
            _ = Parallel.ForEach(p_kmerインデックス.Get_信頼パック値の束群(C_束の件数), new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, p_スレッド数) }, l_束 =>
            {
                foreach (var l_値 in l_束)
                {
                    l_表.V_追加_順鎖(l_値, l_k長);
                }
            });
            l_表.V_足す_逆相補();
            return l_表;
        }

        /// <summary>
        /// 並びが表にあるか
        /// </summary>
        /// <param name="p_並び">1 塩基 2 bit で詰めた並び</param>
        /// <returns>表にあれば true</returns>
        public bool Has並び(uint p_並び)
        {
            return (this._語[p_並び >> 6] & (1UL << (int)(p_並び & 63U))) != 0UL;
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// k-mer の中の並びを、渡された向きのまま入れる (同時に呼んでよい)
        /// </summary>
        /// <param name="p_値">1 塩基 2 bit で詰めた k-mer</param>
        /// <param name="p_k長">k 長</param>
        private void V_追加_順鎖(UInt128 p_値, int p_k長)
        {
            var l_残り = p_値;
            for (var i = 0; i <= p_k長 - C_並びの長さ; i++)
            {
                var l_並び = (uint)l_残り & C_マスク;
                if (!this.Has並び(l_並び))
                {
                    _ = Interlocked.Or(ref this._語[l_並び >> 6], 1UL << (int)(l_並び & 63U));
                }

                l_残り >>= 2;
            }
        }

        /// <summary>
        /// 表にある並びの逆相補を足し、種類数を数える
        /// </summary>
        private void V_足す_逆相補()
        {
            var l_元 = (ulong[])this._語.Clone();
            for (var i = 0; i < l_元.Length; i++)
            {
                for (var l_語 = l_元[i]; l_語 != 0UL; l_語 &= l_語 - 1UL)
                {
                    var l_並び = ((uint)i << 6) | (uint)BitOperations.TrailingZeroCount(l_語);
                    var l_逆 = (uint)TrustedKmerIndex.Get_逆相補_小(l_並び, C_並びの長さ);
                    this._語[l_逆 >> 6] |= 1UL << (int)(l_逆 & 63U);
                }
            }

            this.A_種類数 = this._語.Sum(x => (long)BitOperations.PopCount(x));
        }

        #endregion
    }
}
