using Kibako.Commons;
using Kibako.Cores.Evaluation;

namespace Kibako.Tests.Core
{
    /// <summary>
    /// 長い配列と重複した短い配列を見つける処理の検証
    /// </summary>
    public class DuplicateFragmentFilterTests
    {
        #region 定数

        /// <summary>
        /// アンカー k 長
        /// </summary>
        private const int C_アンカーk長 = 31;

        #endregion

        #region 公開メソッド

        /// <summary>
        /// 長い配列に含まれる短い配列だけを、重複した短い配列として返すこと
        /// </summary>
        [Fact]
        public void V_長い配列と重複した短い配列だけを返す()
        {
            var l_長い = V_生成_乱数配列(600, p_シード: 671);
            var l_別の長い = V_生成_乱数配列(1_000, p_シード: 673);
            List<string> l_配列群 = [l_長い, l_長い[100..400], V_生成_乱数配列(300, p_シード: 672), l_別の長い, l_別の長い[..500]];
            var l_結果 = DuplicateFragmentFilter.Get_重複した短い配列(l_配列群, C_アンカーk長);
            Assert.Equal([1], l_結果.Order());
        }

        /// <summary>
        /// 端から 40 bp までの読み誤りは数えずに、長い配列と重複した短い配列とみなすこと
        /// </summary>
        /// <param name="p_先頭の誤り">短い配列の先頭に付ける G の数</param>
        /// <param name="p_末尾の誤り">短い配列の末尾に付ける C の数</param>
        /// <param name="p_期待">重複した短い配列とみなす番号 (無ければ空)</param>
        [Theory]
        [InlineData(21, 0, new[] { 1 })]
        [InlineData(0, 34, new[] { 1 })]
        [InlineData(40, 40, new[] { 1 })]
        [InlineData(41, 0, new int[0])]
        [InlineData(0, 41, new int[0])]
        public void V_端の読み誤りは数えずに重複とみなす(int p_先頭の誤り, int p_末尾の誤り, int[] p_期待)
        {
            var l_長い = V_置換_塩基(V_置換_塩基(V_生成_乱数配列(600, p_シード: 674), 99, Consts.塩基コード.A), 300, Consts.塩基コード.A);
            var l_短い = new string(Consts.塩基コード.G, p_先頭の誤り) + l_長い[100..300] + new string(Consts.塩基コード.C, p_末尾の誤り);
            var l_結果 = DuplicateFragmentFilter.Get_重複した短い配列([l_長い, l_短い], C_アンカーk長);
            Assert.Equal(p_期待, l_結果.Order());
        }

        /// <summary>
        /// 端の長い配列に無い部分に同じ塩基が 7 以上続くときだけ、その端を数えずに重複とみなすこと
        /// </summary>
        /// <param name="p_先頭">短い配列の先頭に付ける配列</param>
        /// <param name="p_末尾">短い配列の末尾に付ける配列</param>
        /// <param name="p_期待">重複した短い配列とみなす番号 (無ければ空)</param>
        [Theory]
        [InlineData("TACGTACGTACGTACGTACGT", "", new int[0])]
        [InlineData("TACGTAGGGGGGGTACGTACT", "", new[] { 1 })]
        [InlineData("TACGTAGGGGGGTACGTACTT", "", new int[0])]
        [InlineData("", "GTACGTACGTACGTACGTACG", new int[0])]
        [InlineData("", "GTACGTCCCCCCCGTACGTAC", new[] { 1 })]
        public void V_端の違いが同じ塩基の長い連続でなければ重複とみなさない(string p_先頭, string p_末尾, int[] p_期待)
        {
            var l_長い = V_置換_塩基(V_置換_塩基(V_生成_乱数配列(600, p_シード: 674), 99, Consts.塩基コード.A), 300, Consts.塩基コード.A);
            var l_結果 = DuplicateFragmentFilter.Get_重複した短い配列([l_長い, p_先頭 + l_長い[100..300] + p_末尾], C_アンカーk長);
            Assert.Equal(p_期待, l_結果.Order());
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 種を決めた乱数から塩基配列を作る
        /// </summary>
        /// <param name="p_長さ">作る長さ</param>
        /// <param name="p_シード">乱数の種</param>
        /// <returns>塩基配列</returns>
        private static string V_生成_乱数配列(int p_長さ, int p_シード)
        {
            var l_乱数 = new Random(p_シード);
            return string.Concat(Enumerable.Range(0, p_長さ).Select(_ => Consts.塩基文字[l_乱数.Next(4)]));
        }

        /// <summary>
        /// 配列の 1 か所の塩基を置き換える
        /// </summary>
        /// <param name="p_配列">元の配列</param>
        /// <param name="p_位置">置き換える位置</param>
        /// <param name="p_塩基">置き換え後の塩基</param>
        /// <returns>置き換えた配列</returns>
        private static string V_置換_塩基(string p_配列, int p_位置, char p_塩基)
        {
            var l_文字 = p_配列.ToCharArray();
            l_文字[p_位置] = p_塩基;
            return new string(l_文字);
        }

        #endregion
    }
}
