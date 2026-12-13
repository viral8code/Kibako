namespace Kibako.Models.Evaluation
{
    /// <summary>
    /// 信頼できる k-mer のうち、アセンブリに現れなかったものを数えた検査結果
    /// </summary>
    /// <param name="A_信頼kmer数">カットオフを通過した k-mer の数</param>
    /// <param name="A_取りこぼし数">そのうちアセンブリに一度も現れなかった数</param>
    internal readonly record struct 整合性検査結果(long A_信頼kmer数, long A_取りこぼし数)
    {
        #region カスタムプロパティ

        /// <summary>
        /// 信頼できる k-mer のうち、アセンブリに現れなかった割合
        /// </summary>
        public double A_取りこぼし率 => this.A_信頼kmer数 == 0L ? 0D : 100D * this.A_取りこぼし数 / this.A_信頼kmer数;

        #endregion
    }
}
