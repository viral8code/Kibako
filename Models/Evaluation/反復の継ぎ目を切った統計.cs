namespace Kibako.Models.Evaluation
{
    /// <summary>
    /// 最終配列を、裏付けの無い反復の継ぎ目で切った結果の統計 (UnsupportedRepeatJunctionCutter)
    /// </summary>
    /// <param name="A_裏付けの無い区間の数">リードに 1 度も出てこない r-mer が続く区間の数</param>
    /// <param name="A_切った所の数">別の前後関係のリードが多いので切った区間の数</param>
    /// <param name="A_切った配列の数">1 か所以上で切った配列の数</param>
    /// <param name="A_落とした片の数">リード長より短いので落とした片の数</param>
    /// <param name="A_落とした長さ">落とした片の長さの合計 (bp)</param>
    internal readonly record struct 反復の継ぎ目を切った統計(int A_裏付けの無い区間の数, int A_切った所の数, int A_切った配列の数, int A_落とした片の数, long A_落とした長さ);
}
