using Kibako.Commons;
using Kibako.Cores.Evaluation;
using Kibako.Models.Evaluation;
using Kibako.Models.Foundation;

namespace Kibako.Tests.Core
{
    /// <summary>
    /// 裏付けの無い反復の継ぎ目で最終配列を切る段の検証
    /// </summary>
    public class UnsupportedRepeatJunctionCutterTests
    {
        #region 定数

        /// <summary>
        /// 項目 SEQ1
        /// </summary>
        private const string C_項目_SEQ1 = "SEQ1";

        /// <summary>
        /// 項目 SEQ1 の 1 本目の片
        /// </summary>
        private const string C_項目_SEQ1_1 = "SEQ1_1";

        /// <summary>
        /// 項目 SEQ1 の 2 本目の片
        /// </summary>
        private const string C_項目_SEQ1_2 = "SEQ1_2";

        /// <summary>
        /// 項目 環状の SEQ1
        /// </summary>
        private const string C_項目_SEQ1_circular = "SEQ1_circular";

        /// <summary>
        /// 塩基 A
        /// </summary>
        private const string C_項目_A = "A";

        /// <summary>
        /// 塩基 C
        /// </summary>
        private const string C_項目_C = "C";

        /// <summary>
        /// 塩基 G
        /// </summary>
        private const string C_項目_G = "G";

        /// <summary>
        /// 塩基 T
        /// </summary>
        private const string C_項目_T = "T";

        /// <summary>
        /// この検証で使う r-mer 長
        /// </summary>
        private const int C_r長 = 31;

        /// <summary>
        /// この検証で使うリード長
        /// </summary>
        private const int C_リード長 = 60;

        /// <summary>
        /// 継ぎ目の共有の長さ
        /// </summary>
        private const int C_共有長 = 25;

        #endregion

        #region コンストラクタ

        /// <summary>
        /// 検証用の状態を初期化する
        /// </summary>
        public UnsupportedRepeatJunctionCutterTests()
        {
            ConfigurationManager.A_実行時引数 = new Parameters
            {
                A_スレッド数 = 1
            };
        }

        #endregion

        #region 公開メソッド

        /// <summary>
        /// 2 つの種が共有する配列で別の種へ渡った継ぎ目は、共有の配列を両方の片に残して切る
        /// </summary>
        [Fact]
        public void Get_切った配列群_共有の配列で別の種へ渡った継ぎ目を切る()
        {
            var (l_A1, l_S, l_A2, l_B1, l_B2) = Get_2種();
            var l_リード = Get_覆うリード(l_A1 + l_S + l_A2, 1).Concat(Get_覆うリード(l_B1 + l_S + l_B2, 1).Select(Get_逆相補)).ToList();
            var l_片群 = UnsupportedRepeatJunctionCutter.Get_切った配列群([(C_項目_SEQ1, l_A1 + l_S + l_B2)], () => l_リード, C_r長, C_リード長, out var l_統計);
            Assert.Equal([(C_項目_SEQ1_1, l_A1 + l_S, C_項目_SEQ1, 0), (C_項目_SEQ1_2, l_S + l_B2, C_項目_SEQ1, l_A1.Length)], l_片群);
            Assert.Equal(new 反復の継ぎ目を切った統計(1, 1, 1, 0, 0L), l_統計);
        }

        /// <summary>
        /// 1 つのゲノムでリードの重なりが短い所は、裏付けの無い区間になっても、錨を含むリードが前後とも合うので切らない<br/>
        /// そこを、錨の右の見る所に 1 塩基の読み誤りを持つリードがまたいでも切らない
        /// </summary>
        [Fact]
        public void Get_切った配列群_重なりの短い正しい所は切らない()
        {
            var l_G = Get_乱数配列(600, p_種: 20_261_201);
            List<string> l_リード = [.. Enumerable.Range(0, 54).Select(i => l_G.Substring(5 * i, C_リード長)), .. Enumerable.Range(60, 49).Select(i => l_G.Substring(5 * i, C_リード長))];
            var l_誤りのリード = l_G.Substring(290, C_リード長).ToCharArray();
            l_誤りのリード[320 - 290] = l_誤りのリード[320 - 290] == 'A' ? 'C' : 'A';
            l_リード.Add(new string(l_誤りのリード));
            var l_区間群 = ReadSupportChecker.Get_検査結果([(C_項目_SEQ1, l_G)], l_リード, C_r長)!.Value.A_区間;
            Assert.Equal([new 支持のない区間(C_項目_SEQ1, 296, 330)], l_区間群);
            var l_片群 = UnsupportedRepeatJunctionCutter.Get_切った配列群([(C_項目_SEQ1, l_G)], () => l_リード, C_r長, C_リード長, out var l_統計);
            Assert.Equal([(C_項目_SEQ1, l_G, C_項目_SEQ1, 0)], l_片群);
            Assert.Equal(new 反復の継ぎ目を切った統計(1, 0, 0, 0, 0L), l_統計);
        }

        /// <summary>
        /// 別の前後関係のリードが閾値ちょうど (3 本) なら切り、2 本なら切らない
        /// </summary>
        /// <param name="p_本数">別の前後関係のリードの本数</param>
        /// <param name="p_Is切る">切るか</param>
        [Theory]
        [InlineData(3, true)]
        [InlineData(2, false)]
        public void Get_切った配列群_別の前後関係のリードが閾値ちょうどなら切る(int p_本数, bool p_Is切る)
        {
            var (l_A1, l_S, _, _, l_B2) = Get_2種();
            var l_リード = Get_覆うリード(l_A1 + l_S, 1).Concat(Get_覆うリード(l_S + l_B2, 1)).ToList();
            l_リード.AddRange(Enumerable.Range(0, p_本数).Select(i => Get_乱数配列(15, p_種: 20_261_210 + i) + l_S + Get_乱数配列(20, p_種: 20_261_220 + i)));
            var l_片群 = UnsupportedRepeatJunctionCutter.Get_切った配列群([(C_項目_SEQ1, l_A1 + l_S + l_B2)], () => l_リード, C_r長, C_リード長, out var l_統計);
            Assert.Equal(p_Is切る ? 2 : 1, l_片群.Count);
            Assert.Equal(p_Is切る ? 1 : 0, l_統計.A_切った所の数);
        }

        /// <summary>
        /// 別の前後関係のリードは、リードの向きによらず同じ数だけ数える
        /// </summary>
        [Fact]
        public void Get_外れのリード数の最大_逆相補のリードも同じ数だけ数える()
        {
            var (l_A1, l_S, _, _, l_B2) = Get_2種();
            var l_配列 = l_A1 + l_S + l_B2;
            var l_外れ = Enumerable.Range(0, 4).Select(i => Get_乱数配列(15, p_種: 20_261_230 + i) + l_S + Get_乱数配列(20, p_種: 20_261_240 + i)).ToList();
            List<支持のない区間> l_区間群 = [new(C_項目_SEQ1, 296, 330)];
            var l_順 = UnsupportedRepeatJunctionCutter.Get_外れのリード数の最大([(C_項目_SEQ1, l_配列)], l_区間群, l_外れ);
            var l_逆 = UnsupportedRepeatJunctionCutter.Get_外れのリード数の最大([(C_項目_SEQ1, l_配列)], l_区間群, l_外れ.Select(Get_逆相補));
            Assert.Equal([4], l_順);
            Assert.Equal(l_順, l_逆);
        }

        /// <summary>
        /// 錨の左右どちらにも見る長さ (12 塩基) が届かないリードは数えない
        /// </summary>
        [Fact]
        public void Get_外れのリード数の最大_見る長さに届かないリードは数えない()
        {
            var (l_A1, l_S, _, _, l_B2) = Get_2種();
            var l_配列 = l_A1 + l_S + l_B2;
            var l_短い = Enumerable.Range(0, 5).Select(i => l_S + Get_乱数配列(5, p_種: 20_261_250 + i)).ToList();
            List<支持のない区間> l_区間群 = [new(C_項目_SEQ1, 296, 330)];
            Assert.Equal([0], UnsupportedRepeatJunctionCutter.Get_外れのリード数の最大([(C_項目_SEQ1, l_配列)], l_区間群, l_短い));
        }

        /// <summary>
        /// 切った配列は環状の目印を外し、リード長より短い片は落とす
        /// </summary>
        [Fact]
        public void Get_切った配列群_環状の目印を外し短い片を落とす()
        {
            var (l_A1, l_S, l_A2, l_B1, l_B2) = Get_2種(500, 200);
            var l_リード = Get_覆うリード(l_A1 + l_S + l_A2, 1).Concat(Get_覆うリード(l_B1 + l_S + l_B2, 1)).ToList();
            var l_片群 = UnsupportedRepeatJunctionCutter.Get_切った配列群([(C_項目_SEQ1_circular, l_A1 + l_S + l_B2)], () => l_リード, C_r長, 300, out var l_統計);
            Assert.Equal([(C_項目_SEQ1_1, l_A1 + l_S, C_項目_SEQ1_circular, 0)], l_片群);
            Assert.Equal(new 反復の継ぎ目を切った統計(1, 1, 1, 1, 225L), l_統計);
        }

        /// <summary>
        /// リードどおりの配列は 1 文字も変えない
        /// </summary>
        [Fact]
        public void Get_切った配列群_裏付けの無い区間が無ければ変えない()
        {
            var l_G = Get_乱数配列(600, p_種: 20_261_270);
            var l_リード = Get_覆うリード(l_G, 5).ToList();
            var l_片群 = UnsupportedRepeatJunctionCutter.Get_切った配列群([(C_項目_SEQ1, l_G)], () => l_リード, C_r長, C_リード長, out var l_統計);
            Assert.Equal([(C_項目_SEQ1, l_G, C_項目_SEQ1, 0)], l_片群);
            Assert.Equal(new 反復の継ぎ目を切った統計(0, 0, 0, 0, 0L), l_統計);
        }

        /// <summary>
        /// 片の範囲は、どちらの片にも裏付けの無い r-mer が残らない最大の範囲
        /// </summary>
        [Fact]
        public void Get_片の範囲群_裏付けの無いrmerが残らない最大の範囲()
        {
            // r-mer の始まりが 295〜299 の区間 (1 始まりで 296〜330) と、始まりが 500〜559 の区間 (501〜590)
            List<支持のない区間> l_区間群 = [new(C_項目_SEQ1, 501, 590), new(C_項目_SEQ1, 296, 330)];
            Assert.Equal([(0, 325), (300, 530), (560, 800)], UnsupportedRepeatJunctionCutter.Get_片の範囲群(800, l_区間群, C_r長));
        }

        /// <summary>
        /// 長さ不明のギャップの番号を、片の中の番号に直す
        /// </summary>
        [Fact]
        public void Get_片の長さ不明の番号_片の中の番号に直す()
        {
            const string l_配列 = "AAAANNNNCCCCNNNNGGGGNNNNTTTT";
            HashSet<int> l_元 = [0, 2];
            Assert.Equal([0], UnsupportedRepeatJunctionCutter.Get_片の長さ不明の番号(l_配列, l_元, 0, 10));
            Assert.Equal([1], UnsupportedRepeatJunctionCutter.Get_片の長さ不明の番号(l_配列, l_元, 10, l_配列.Length - 10));
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 25 塩基の S を共有する 2 つの種 (A = A1+S+A2、B = B1+S+B2、ほかは 300 塩基) を作る<br/>
        /// 共有が S より長くならないように、A1 と B1 の最後の塩基、A2 と B2 の最初の塩基を違える
        /// </summary>
        /// <returns>(A1, S, A2, B1, B2)</returns>
        private static (string A_A1, string A_S, string A_A2, string A_B1, string A_B2) Get_2種()
        {
            return Get_2種(300, 300);
        }

        /// <summary>
        /// 25 塩基の S を共有する 2 つの種 (A = A1+S+A2、B = B1+S+B2) を作る<br/>
        /// 共有が S より長くならないように、A1 と B1 の最後の塩基、A2 と B2 の最初の塩基を違える
        /// </summary>
        /// <param name="p_A1長">A1 の長さ</param>
        /// <param name="p_B2長">B2 の長さ</param>
        /// <returns>(A1, S, A2, B1, B2)</returns>
        private static (string A_A1, string A_S, string A_A2, string A_B1, string A_B2) Get_2種(int p_A1長, int p_B2長)
        {
            var l_A1 = Get_乱数配列(p_A1長 - 1, p_種: 20_261_281) + C_項目_A;
            var l_B1 = Get_乱数配列(299, p_種: 20_261_284) + C_項目_C;
            var l_A2 = C_項目_G + Get_乱数配列(299, p_種: 20_261_283);
            var l_B2 = C_項目_T + Get_乱数配列(p_B2長 - 1, p_種: 20_261_285);
            return (l_A1, Get_乱数配列(C_共有長, p_種: 20_261_282), l_A2, l_B1, l_B2);
        }

        /// <summary>
        /// 配列を、誤りの無いリード長のリードで p_歩み 塩基ずつ覆う
        /// </summary>
        /// <param name="p_配列">配列</param>
        /// <param name="p_歩み">リードの始まりの間隔</param>
        /// <returns>リードの列</returns>
        private static IEnumerable<string> Get_覆うリード(string p_配列, int p_歩み)
        {
            for (var i = 0; i + C_リード長 <= p_配列.Length; i += p_歩み)
            {
                yield return p_配列.Substring(i, C_リード長);
            }
        }

        /// <summary>
        /// 種を決めた乱数から塩基配列を作る
        /// </summary>
        /// <param name="p_長さ">作る長さ</param>
        /// <param name="p_種">乱数の種</param>
        /// <returns>塩基配列</returns>
        private static string Get_乱数配列(int p_長さ, int p_種)
        {
            var l_乱数 = new Random(p_種);
            return string.Concat(Enumerable.Range(0, p_長さ).Select(_ => Consts.塩基文字[l_乱数.Next(4)]));
        }

        /// <summary>
        /// 逆相補を返す
        /// </summary>
        /// <param name="p_配列">配列</param>
        /// <returns>逆相補</returns>
        private static string Get_逆相補(string p_配列)
        {
            return string.Concat(p_配列.Reverse().Select(x => x switch { 'A' => 'T', 'C' => 'G', 'G' => 'C', _ => 'A' }));
        }

        #endregion
    }
}
