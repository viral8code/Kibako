using Kibako.Commons;
using Kibako.Cores.Preprocessing;
using Kibako.Core;
using Kibako.Models.Foundation;
using Kibako.Utilities;

namespace Kibako.Tests.Core
{
    /// <summary>
    /// パック経路 (k &lt;= 64) と逐次経路が、同じリードに対して同じ訂正を返すことの確認
    /// </summary>
    public class ErrorCorrectorPackedPathTests : IDisposable
    {
        #region 定数

        /// <summary>
        /// 項目 kibako ec packed
        /// </summary>
        private const string C_項目_kibako_ec_packed = "kibako_ec_packed_";

        /// <summary>
        /// GUID 書式
        /// </summary>
        private const string C_GUID書式 = "N";

        #endregion

        #region 内部変数

        /// <summary>
        /// 一時ディレクトリ
        /// </summary>
        private readonly string _一時ディレクトリ;

        #endregion

        #region コンストラクタ

        /// <summary>
        /// 検証用の状態を初期化する
        /// </summary>
        public ErrorCorrectorPackedPathTests()
        {
            this._一時ディレクトリ = Path.Combine(Path.GetTempPath(), C_項目_kibako_ec_packed + Guid.NewGuid().ToString(C_GUID書式));
            _ = Directory.CreateDirectory(this._一時ディレクトリ);
        }

        #endregion

        #region 公開メソッド

        /// <summary>
        /// 一時ディレクトリを片付ける
        /// </summary>
        public void Dispose()
        {
            if (Directory.Exists(this._一時ディレクトリ))
            {
                Directory.Delete(this._一時ディレクトリ, recursive: true);
            }

            GC.SuppressFinalize(this);
        }

        /// <summary>
        /// さまざまな k 長でパック経路と逐次経路の訂正結果が一致することを検証する
        /// </summary>
        /// <param name="p_k長"></param>
        [Theory]
        [InlineData(21)]
        [InlineData(32)]
        [InlineData(33)]
        [InlineData(63)]
        public void V_パック経路は逐次経路と同じ訂正を返す(int p_k長)
        {
            var l_乱数 = new Random(p_k長);
            const string l_塩基 = Consts.塩基文字;
            var l_真の配列 = string.Concat(Enumerable.Range(0, 4_000).Select(_ => l_塩基[l_乱数.Next(4)]));
            using var l_インデックス = this.Get_インデックス(l_真の配列, p_k長);
            var l_並びの表 = 短い並びの表.Get_表(l_インデックス, p_スレッド数: 2);
            Assert.NotNull(l_並びの表);
            for (var l_回 = 0; l_回 < 200; l_回++)
            {
                var l_開始 = l_乱数.Next(l_真の配列.Length - 150);
                var l_リード = l_真の配列.Substring(l_開始, 150).ToCharArray();
                for (var l_誤り = 0; l_誤り < l_乱数.Next(4); l_誤り++)
                {
                    l_リード[l_乱数.Next(l_リード.Length)] = l_塩基[l_乱数.Next(4)];
                }

                if (l_回 % 10 == 0)
                {
                    l_リード[l_乱数.Next(l_リード.Length)] = 'N';
                }

                var l_塩基列 = Get_塩基列(new string(l_リード));
                var l_パック = ErrorCorrector.Get_訂正結果(l_塩基列, l_インデックス, p_k長);
                var l_逐次 = ErrorCorrector.Get_訂正結果_逐次([..l_塩基列], l_インデックス, p_k長, p_最大反復数: 10);
                Assert.Equal(l_逐次.A_訂正数, l_パック.A_訂正数);
                Assert.Equal(l_逐次.A_塩基列, l_パック.A_塩基列);
                var l_表あり = ErrorCorrector.Get_訂正結果(l_塩基列, l_インデックス, p_k長, p_並びの表: l_並びの表);
                Assert.Equal(l_逐次.A_訂正数, l_表あり.A_訂正数);
                Assert.Equal(l_逐次.A_塩基列, l_表あり.A_塩基列);
            }
        }

        /// <summary>
        /// 末尾に誤りが密集したリード (何度も置き換えが続き、控えた改善数を使い回す) でも、パック経路と逐次経路の訂正結果が一致することを検証する
        /// </summary>
        /// <param name="p_k長"></param>
        [Theory]
        [InlineData(21)]
        [InlineData(31)]
        [InlineData(63)]
        public void V_誤りが密集したリードでもパック経路は逐次経路と同じ訂正を返す(int p_k長)
        {
            var l_乱数 = new Random(100 + p_k長);
            const string l_塩基 = Consts.塩基文字;
            var l_固有 = string.Concat(Enumerable.Range(0, 3_000).Select(_ => l_塩基[l_乱数.Next(4)]));
            var l_写し = l_固有.Substring(1_000, 400).ToCharArray();
            for (var i = 0; i < 12; i++)
            {
                l_写し[l_乱数.Next(l_写し.Length)] = l_塩基[l_乱数.Next(4)];
            }

            var l_真の配列 = l_固有 + new string(l_写し) + string.Concat(Enumerable.Range(0, 600).Select(_ => l_塩基[l_乱数.Next(4)]));
            using var l_インデックス = this.Get_インデックス(l_真の配列, p_k長);
            var l_並びの表 = 短い並びの表.Get_表(l_インデックス, p_スレッド数: 2);
            Assert.NotNull(l_並びの表);
            for (var l_回 = 0; l_回 < 60; l_回++)
            {
                var l_開始 = l_乱数.Next(l_真の配列.Length - 250);
                var l_リード = l_真の配列.Substring(l_開始, 250).ToCharArray();
                var l_誤り数 = 3 + l_乱数.Next(23);
                for (var l_誤り = 0; l_誤り < l_誤り数; l_誤り++)
                {
                    var l_位置 = l_乱数.Next(2) == 0 ? l_リード.Length - 1 - l_乱数.Next(80) : l_乱数.Next(l_リード.Length);
                    l_リード[l_位置] = l_塩基[l_乱数.Next(4)];
                }

                var l_塩基列 = Get_塩基列(new string(l_リード));
                var l_パック = ErrorCorrector.Get_訂正結果(l_塩基列, l_インデックス, p_k長);
                var l_逐次 = ErrorCorrector.Get_訂正結果_逐次([..l_塩基列], l_インデックス, p_k長, p_最大反復数: 10);
                Assert.Equal(l_逐次.A_訂正数, l_パック.A_訂正数);
                Assert.Equal(l_逐次.A_塩基列, l_パック.A_塩基列);
                var l_表あり = ErrorCorrector.Get_訂正結果(l_塩基列, l_インデックス, p_k長, p_並びの表: l_並びの表);
                Assert.Equal(l_逐次.A_訂正数, l_表あり.A_訂正数);
                Assert.Equal(l_逐次.A_塩基列, l_表あり.A_塩基列);
            }
        }

        /// <summary>
        /// 信頼できる配列と関係の無いリード・逆鎖のリード・別々の所をつないだリード・k ちょうどの長さのリードでも、短い並びの表の有無で訂正が変わらないことを検証する
        /// </summary>
        /// <param name="p_k長"></param>
        [Theory]
        [InlineData(14)]
        [InlineData(15)]
        [InlineData(31)]
        [InlineData(63)]
        [InlineData(64)]
        public void V_短い並びの表を使っても訂正は変わらない(int p_k長)
        {
            var l_乱数 = new Random(200 + p_k長);
            var l_真の配列 = Get_乱数列(l_乱数, 3_000);
            using var l_インデックス = this.Get_インデックス(l_真の配列, p_k長);
            var l_並びの表 = 短い並びの表.Get_表(l_インデックス, p_スレッド数: 2);
            Assert.NotNull(l_並びの表);
            var l_直したリード数 = 0;
            for (var l_回 = 0; l_回 < 160; l_回++)
            {
                var l_長さ = l_回 % 8 == 0 ? p_k長 : 151;
                var l_リード = (l_回 % 4) switch
                {
                    0 => Get_切り出し(l_乱数, l_真の配列, l_長さ),
                    1 => Get_逆相補(Get_切り出し(l_乱数, l_真の配列, l_長さ)),
                    2 => Get_切り出し(l_乱数, l_真の配列, 80) + Get_切り出し(l_乱数, l_真の配列, l_長さ - 80),
                    _ => Get_乱数列(l_乱数, l_長さ)
                };
                var l_文字群 = l_リード.ToCharArray();
                for (var l_誤り = l_乱数.Next(6); l_誤り > 0; l_誤り--)
                {
                    l_文字群[l_乱数.Next(l_文字群.Length)] = l_誤り == 5 ? 'N' : Consts.塩基文字[l_乱数.Next(4)];
                }

                var l_塩基列 = Get_塩基列(new string(l_文字群));
                var l_逐次 = ErrorCorrector.Get_訂正結果_逐次([..l_塩基列], l_インデックス, p_k長, p_最大反復数: 10);
                var l_表あり = ErrorCorrector.Get_訂正結果(l_塩基列, l_インデックス, p_k長, p_並びの表: l_並びの表);
                Assert.Equal(l_逐次.A_訂正数, l_表あり.A_訂正数);
                Assert.Equal(l_逐次.A_塩基列, l_表あり.A_塩基列);
                l_直したリード数 += l_逐次.A_訂正数 > 0 ? 1 : 0;
            }

            Assert.InRange(l_直したリード数, 20, 159);
        }

        /// <summary>
        /// 1 か所だけ誤った 151 塩基のリードが、短い並びの表を使っても元の塩基へ戻ることを、誤りの位置を端から端まで動かして検証する
        /// </summary>
        [Fact]
        public void V_短い並びの表を使ってもどの位置の誤りも直る()
        {
            var l_乱数 = new Random(7);
            var l_真の配列 = Get_乱数列(l_乱数, 1_000);
            using var l_インデックス = this.Get_インデックス(l_真の配列, 63);
            var l_並びの表 = 短い並びの表.Get_表(l_インデックス, p_スレッド数: 1);
            var l_正しい塩基列 = Get_塩基列(l_真の配列.Substring(300, 151));
            for (var l_位置 = 0; l_位置 < l_正しい塩基列.Length; l_位置++)
            {
                byte[] l_塩基列 = [..l_正しい塩基列];
                l_塩基列[l_位置] = l_塩基列[l_位置] == Consts.塩基ID.T ? Consts.塩基ID.A : (byte)(l_塩基列[l_位置] + 1);
                var l_結果 = ErrorCorrector.Get_訂正結果(l_塩基列, l_インデックス, 63, p_並びの表: l_並びの表);
                Assert.Equal(1, l_結果.A_訂正数);
                Assert.Equal(l_正しい塩基列, l_結果.A_塩基列);
            }
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// でたらめな塩基の並びを作る
        /// </summary>
        /// <param name="p_乱数">乱数</param>
        /// <param name="p_長さ">長さ</param>
        /// <returns>並び</returns>
        private static string Get_乱数列(Random p_乱数, int p_長さ)
        {
            return string.Concat(Enumerable.Range(0, p_長さ).Select(_ => Consts.塩基文字[p_乱数.Next(4)]));
        }

        /// <summary>
        /// 配列のどこかを切り出す
        /// </summary>
        /// <param name="p_乱数">乱数</param>
        /// <param name="p_配列">元の配列</param>
        /// <param name="p_長さ">長さ</param>
        /// <returns>切り出した並び</returns>
        private static string Get_切り出し(Random p_乱数, string p_配列, int p_長さ)
        {
            return p_配列.Substring(p_乱数.Next(p_配列.Length - p_長さ + 1), p_長さ);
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
        /// 配列を塩基 ID 列へ変換する
        /// </summary>
        /// <param name="p_配列">元の配列</param>
        /// <returns>塩基 ID 列</returns>
        private static byte[] Get_塩基列(string p_配列)
        {
            return[..p_配列.Select(Util.Get_塩基ID)];
        }

        /// <summary>
        /// 与えた配列から信頼できる k-mer 集合を組み立てる
        /// </summary>
        /// <param name="p_真の配列">元になる配列</param>
        /// <param name="p_k長">k 長</param>
        /// <returns>信頼できる k-mer 集合</returns>
        private TrustedKmerIndex Get_インデックス(string p_真の配列, int p_k長)
        {
            ConfigurationManager.A_実行時引数 = new Parameters
            {
                A_k長 = p_k長,
                A_スレッド数 = 1
            };
            var l_インデックス = new TrustedKmerIndex(this._一時ディレクトリ, ConfigurationManager.A_実行時引数.A_k長);
            var l_塩基列 = Get_塩基列(p_真の配列);
            for (var i = 0; i + p_k長 <= l_塩基列.Length; i++)
            {
                for (var l_回 = 0; l_回 < 3; l_回++)
                {
                    l_インデックス.V_登録(l_塩基列.AsSpan(i, p_k長));
                }
            }

            _ = l_インデックス.V_カットオフ(p_カットオフ: 2UL);
            return l_インデックス;
        }

        #endregion
    }
}
