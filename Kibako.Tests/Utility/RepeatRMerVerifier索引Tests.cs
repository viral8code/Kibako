using Kibako.Commons;
using Kibako.Models.Foundation;
using Kibako.Utilities;

namespace Kibako.Tests.Utility
{
    /// <summary>
    /// リードの索引を使う検証器が、リードを全部流して作る検証器と同じ答えを返すことの検証
    /// </summary>
    [Collection(中間データ置き場の集まり.C_名前)]
    public class RepeatRMerVerifier索引Tests : IDisposable
    {
        #region 定数

        /// <summary>
        /// 項目 kibako rmer index tests
        /// </summary>
        private const string C_項目_kibako_rmer_index_tests = "kibako_rmer_index_tests_";

        /// <summary>
        /// GUID 書式
        /// </summary>
        private const string C_GUID書式 = "N";

        /// <summary>
        /// ファイル名 reads fq
        /// </summary>
        private const string C_ファイル名_reads_fq = "reads.fq";

        /// <summary>
        /// ファイル名 a fq (別のリードと比べるときの 1 つ目)
        /// </summary>
        private const string C_ファイル名_a_fq = "a.fq";

        /// <summary>
        /// ファイル名 b fq (別のリードと比べるときの 2 つ目)
        /// </summary>
        private const string C_ファイル名_b_fq = "b.fq";

        /// <summary>
        /// k 長
        /// </summary>
        private const int C_k長 = 21;

        #endregion

        #region 内部変数

        /// <summary>
        /// 作業ディレクトリ
        /// </summary>
        private readonly string _作業ディレクトリ = Path.Combine(Path.GetTempPath(), C_項目_kibako_rmer_index_tests + Guid.NewGuid().ToString(C_GUID書式));

        /// <summary>
        /// 元の設定
        /// </summary>
        private readonly Parameters _元の設定 = ConfigurationManager.A_実行時引数;

        #endregion

        #region コンストラクタ

        /// <summary>
        /// RepeatRMerVerifier 索引 Tests
        /// </summary>
        public RepeatRMerVerifier索引Tests()
        {
            _ = Directory.CreateDirectory(this._作業ディレクトリ);
            ConfigurationManager.A_実行時引数 = new Parameters
            {
                A_k長 = C_k長,
                A_スレッド数 = 4
            };
        }

        #endregion

        #region 公開メソッド

        /// <summary>
        /// Dispose
        /// </summary>
        public void Dispose()
        {
            RepeatRMerVerifier.A_Is索引使用 = false;
            RepeatRMerVerifier.V_解放_共有索引();
            ConfigurationManager.A_実行時引数 = this._元の設定;
            Directory.Delete(this._作業ディレクトリ, true);
        }

        /// <summary>
        /// 索引を使っても答えが同じ
        /// </summary>
        /// <param name="p_r長"></param>
        [Theory]
        [InlineData(31)]
        [InlineData(35)]
        [InlineData(39)]
        [InlineData(40)]
        [InlineData(41)]
        [InlineData(47)]
        [InlineData(70)]
        public void V_索引を使っても答えが同じ(int p_r長)
        {
            var l_乱数 = new Random(p_r長);
            var l_反復 = new string([..Enumerable.Range(0, 80).Select(_ => Consts.塩基文字[l_乱数.Next(4)])]);
            var l_ゲノム = string.Concat(Enumerable.Range(0, 40).Select(i => i % 9 == 4 ? l_反復 : new string([..Enumerable.Range(0, 120).Select(_ => Consts.塩基文字[l_乱数.Next(4)])])));
            var l_パス = Path.Combine(this._作業ディレクトリ, C_ファイル名_reads_fq);
            using (var l_書き込み = new StreamWriter(l_パス))
            {
                for (var i = 0; i < 3_000; i++)
                {
                    var l_長さ = l_乱数.Next(60, 151);
                    var l_リード = Get_変異(l_乱数, l_ゲノム.Substring(l_乱数.Next(0, l_ゲノム.Length - l_長さ), l_長さ), 0.01D);
                    l_リード = l_乱数.Next(2) == 0 ? l_リード : Get_逆相補(l_リード);
                    l_書き込み.WriteLine($"@r{i}\n{l_リード}\n+\n{new string('I', l_リード.Length)}");
                }
            }

            using var l_信頼 = new TrustedKmerIndex(this._作業ディレクトリ, ConfigurationManager.A_実行時引数.A_k長);
            Cores.Preprocessing.KmerCounting.V_読込_リードファイル(l_パス, l_信頼, 33);
            l_信頼.V_適用_カットオフ(3UL);
            var l_問い合わせ = Enumerable.Range(0, 40).Select(_ =>
            {
                var l_長さ = l_乱数.Next(p_r長 + 10, 400);
                var l_配列 = Get_変異(l_乱数, l_ゲノム.Substring(l_乱数.Next(0, l_ゲノム.Length - l_長さ), l_長さ), 0.005D);
                return l_乱数.Next(2) == 0 ? l_配列 : Get_逆相補(l_配列);
            }).ToList();
            foreach (var (l_絞り込み, l_候補)in new (TrustedKmerIndex? , IEnumerable<string>? )[]
            {
                (null, null),
                (l_信頼, null),
                (null, l_問い合わせ)
            }

            )
            {
                RepeatRMerVerifier.A_Is索引使用 = false;
                var l_旧 = RepeatRMerVerifier.V_構築([l_パス], p_r長, l_絞り込み, l_絞り込み is null ? 0 : C_k長, l_候補);
                RepeatRMerVerifier.A_Is索引使用 = true;
                var l_新 = RepeatRMerVerifier.V_構築([l_パス], p_r長, l_絞り込み, l_絞り込み is null ? 0 : C_k長, l_候補);
                foreach (var l_配列 in l_問い合わせ)
                {
                    List<(int, int)> l_旧の範囲 = [];
                    List<(int, int)> l_新の範囲 = [];
                    l_旧.V_収集_未観測の連続範囲(l_配列, 1, l_旧の範囲);
                    l_新.V_収集_未観測の連続範囲(l_配列, 1, l_新の範囲);
                    Assert.Equal(l_旧の範囲, l_新の範囲);
                    var l_区切り1 = l_配列.Length / 3;
                    var l_区切り2 = 2 * l_配列.Length / 3;
                    Assert.Equal(l_旧.Get_接合点の支持数(l_配列[..(l_区切り1 + C_k長 - 1)], l_配列[l_区切り1..l_区切り2], l_配列[(l_区切り2 - C_k長 + 1)..]), l_新.Get_接合点の支持数(l_配列[..(l_区切り1 + C_k長 - 1)], l_配列[l_区切り1..l_区切り2], l_配列[(l_区切り2 - C_k長 + 1)..]));
                }
            }
        }

        /// <summary>
        /// 共有している索引 (大きい窓と小さい窓) を捨てても、作り直した検証器は同じ答えを返す
        /// </summary>
        /// <param name="p_r長">r-mer の長さ (31 は小さい窓、41 以上は大きい窓の索引で答える)</param>
        [Theory]
        [InlineData(31)]
        [InlineData(39)]
        [InlineData(41)]
        [InlineData(53)]
        public void V_解放_共有索引_作り直しても答えが同じ(int p_r長)
        {
            var l_乱数 = new Random(p_r長);
            var l_反復 = new string([.. Enumerable.Range(0, 80).Select(_ => Consts.塩基文字[l_乱数.Next(4)])]);
            var l_ゲノム = string.Concat(Enumerable.Range(0, 30).Select(i => i % 7 == 3 ? l_反復 : new string([.. Enumerable.Range(0, 120).Select(_ => Consts.塩基文字[l_乱数.Next(4)])])));
            var l_パス = Path.Combine(this._作業ディレクトリ, C_ファイル名_reads_fq);
            using (var l_書き込み = new StreamWriter(l_パス))
            {
                for (var i = 0; i < 1_500; i++)
                {
                    var l_長さ = l_乱数.Next(60, 151);
                    var l_リード = Get_変異(l_乱数, l_ゲノム.Substring(l_乱数.Next(0, l_ゲノム.Length - l_長さ), l_長さ), 0.01D);
                    l_リード = l_乱数.Next(2) == 0 ? l_リード : Get_逆相補(l_リード);
                    l_書き込み.WriteLine($"@r{i}\n{l_リード}\n+\n{new string('I', l_リード.Length)}");
                }
            }

            var l_問い合わせ = Enumerable.Range(0, 30).Select(_ =>
            {
                var l_長さ = l_乱数.Next(p_r長 + 10, 300);
                var l_配列 = Get_変異(l_乱数, l_ゲノム.Substring(l_乱数.Next(0, l_ゲノム.Length - l_長さ), l_長さ), 0.005D);
                return l_乱数.Next(2) == 0 ? l_配列 : Get_逆相補(l_配列);
            }).ToList();
            RepeatRMerVerifier.A_Is索引使用 = true;
            var l_前 = RepeatRMerVerifier.V_構築([l_パス], p_r長);
            var l_前の索引 = RepeatRMerVerifier.Get_リード索引([l_パス]);
            RepeatRMerVerifier.V_解放_共有索引();
            var l_後 = RepeatRMerVerifier.V_構築([l_パス], p_r長);
            var l_後の索引 = RepeatRMerVerifier.Get_リード索引([l_パス]);
            Assert.NotSame(l_前の索引, l_後の索引);
            Assert.Equal(l_前の索引!.A_使用量, l_後の索引!.A_使用量);
            foreach (var l_配列 in l_問い合わせ)
            {
                List<(int, int)> l_前の範囲 = [];
                List<(int, int)> l_後の範囲 = [];
                l_前.V_収集_未観測の連続範囲(l_配列, 1, l_前の範囲);
                l_後.V_収集_未観測の連続範囲(l_配列, 1, l_後の範囲);
                Assert.Equal(l_前の範囲, l_後の範囲);
                var l_区切り1 = l_配列.Length / 3;
                var l_区切り2 = 2 * l_配列.Length / 3;
                Assert.Equal(l_前.Get_接合点の支持数(l_配列[..(l_区切り1 + C_k長 - 1)], l_配列[l_区切り1..l_区切り2], l_配列[(l_区切り2 - C_k長 + 1)..]), l_後.Get_接合点の支持数(l_配列[..(l_区切り1 + C_k長 - 1)], l_配列[l_区切り1..l_区切り2], l_配列[(l_区切り2 - C_k長 + 1)..]));
            }
        }

        /// <summary>
        /// 小さい窓の検証器を先に作る順でも、大きい窓の索引を先に作る順でも、作った検証器は同じ答えを返す<br/>
        /// 小さい窓だけを頼んだ間は大きい窓の索引を作らず、頼まれたときに小さい窓の詰めたリードから作る
        /// </summary>
        /// <param name="p_r長">r-mer の長さ (31・39 は小さい窓、41 以上は大きい窓の索引で答える)</param>
        [Theory]
        [InlineData(31)]
        [InlineData(39)]
        [InlineData(41)]
        [InlineData(53)]
        public void V_構築_窓を作る順が違っても答えが同じ(int p_r長)
        {
            var l_乱数 = new Random(p_r長 + 100);
            var (l_パス, l_ゲノム) = this.Get_リードファイル(C_ファイル名_reads_fq, l_乱数);
            var l_問い合わせ = Get_問い合わせ群(l_乱数, l_ゲノム, p_r長);
            RepeatRMerVerifier.A_Is索引使用 = true;

            RepeatRMerVerifier.V_解放_共有索引();
            _ = RepeatRMerVerifier.V_構築([l_パス], 31);
            Assert.False(RepeatRMerVerifier.A_Is大窓索引あり);
            var l_小窓から = RepeatRMerVerifier.Get_リード索引([l_パス]);
            Assert.True(RepeatRMerVerifier.A_Is大窓索引あり);
            var l_小窓が先 = RepeatRMerVerifier.V_構築([l_パス], p_r長);

            RepeatRMerVerifier.V_解放_共有索引();
            var l_リードから = RepeatRMerVerifier.Get_リード索引([l_パス]);
            var l_大窓が先 = RepeatRMerVerifier.V_構築([l_パス], p_r長);

            Assert.NotSame(l_小窓から, l_リードから);
            Assert.Equal(l_リードから!.A_使用量, l_小窓から!.A_使用量);
            foreach (var l_配列 in l_問い合わせ)
            {
                Assert.Equal(l_リードから.Get_出現数(l_配列.AsSpan(0, ReadMinimizerIndex.C_最短の問い合わせ長), 50), l_小窓から.Get_出現数(l_配列.AsSpan(0, ReadMinimizerIndex.C_最短の問い合わせ長), 50));
                V_比べる_答え(l_小窓が先, l_大窓が先, l_配列);
            }
        }

        /// <summary>
        /// 別のリードで頼んだときは、前のリードの小さい窓の索引から大きい窓を作らず、そのリードから作る
        /// </summary>
        [Fact]
        public void Get_リード索引_別のリードなら前の小さい窓の索引を使わない()
        {
            var l_乱数 = new Random(7);
            var (l_甲, _) = this.Get_リードファイル(C_ファイル名_a_fq, l_乱数);
            var (l_乙, l_乙のゲノム) = this.Get_リードファイル(C_ファイル名_b_fq, l_乱数);
            RepeatRMerVerifier.A_Is索引使用 = true;
            RepeatRMerVerifier.V_解放_共有索引();
            _ = RepeatRMerVerifier.Get_小窓リード索引([l_甲]);
            var l_後から = RepeatRMerVerifier.Get_リード索引([l_乙]);
            RepeatRMerVerifier.V_解放_共有索引();
            var l_初めから = RepeatRMerVerifier.Get_リード索引([l_乙]);
            Assert.Equal(l_初めから!.A_使用量, l_後から!.A_使用量);
            foreach (var l_配列 in Get_問い合わせ群(l_乱数, l_乙のゲノム, ReadMinimizerIndex.C_最短の問い合わせ長))
            {
                Assert.Equal(l_初めから.Get_出現数(l_配列.AsSpan(0, ReadMinimizerIndex.C_最短の問い合わせ長), 50), l_後から.Get_出現数(l_配列.AsSpan(0, ReadMinimizerIndex.C_最短の問い合わせ長), 50));
            }
        }

        /// <summary>
        /// 同じ 30 塩基を通って別の場所へ繋がった継ぎ目では、リードが違う配列へ続いていると判定する
        /// </summary>
        /// <param name="p_Is逆鎖">配列を逆相補で調べるか</param>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void Has食い違う続き_別の場所へ繋がった継ぎ目はtrue(bool p_Is逆鎖)
        {
            var (l_甲, l_同じ, l_乙) = (Get_乱数配列(1, 400), Get_乱数配列(2, 30), Get_乱数配列(3, 400));
            var l_検証器 = this.Get_検証器(l_甲 + l_同じ + Get_乱数配列(4, 400), Get_乱数配列(5, 400) + l_同じ + l_乙);
            var l_配列 = p_Is逆鎖 ? Get_逆相補(l_甲 + l_同じ + l_乙) : l_甲 + l_同じ + l_乙;
            List<(int A_開始, int A_終了)> l_範囲 = [];
            l_検証器.V_収集_未観測の連続範囲(l_配列, 1, l_範囲);
            Assert.True(l_検証器.Has食い違う続き(l_配列, Assert.Single(l_範囲)));
        }

        /// <summary>
        /// リードが途切れているだけの所は、リードが違う配列へ続いているとは判定しない
        /// </summary>
        [Fact]
        public void Has食い違う続き_リードが途切れているだけならfalse()
        {
            var (l_甲, l_乙) = (Get_乱数配列(1, 400), Get_乱数配列(3, 400));
            var l_検証器 = this.Get_検証器(l_甲 + l_乙[..20], l_甲[^10..] + l_乙);
            List<(int A_開始, int A_終了)> l_範囲 = [];
            l_検証器.V_収集_未観測の連続範囲(l_甲 + l_乙, 1, l_範囲);
            Assert.False(l_検証器.Has食い違う続き(l_甲 + l_乙, Assert.Single(l_範囲)));
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 反復を含むゲノムから、誤りを少し入れたリード 1,500 本を作業ディレクトリに書く
        /// </summary>
        /// <param name="p_ファイル名">書くファイルの名前</param>
        /// <param name="p_乱数">乱数</param>
        /// <returns>(書いたパス, 元のゲノム)</returns>
        private (string A_パス, string A_ゲノム) Get_リードファイル(string p_ファイル名, Random p_乱数)
        {
            var l_反復 = new string([.. Enumerable.Range(0, 80).Select(_ => Consts.塩基文字[p_乱数.Next(4)])]);
            var l_ゲノム = string.Concat(Enumerable.Range(0, 30).Select(i => i % 7 == 3 ? l_反復 : new string([.. Enumerable.Range(0, 120).Select(_ => Consts.塩基文字[p_乱数.Next(4)])])));
            var l_パス = Path.Combine(this._作業ディレクトリ, p_ファイル名);
            using (var l_書き込み = new StreamWriter(l_パス))
            {
                for (var i = 0; i < 1_500; i++)
                {
                    var l_長さ = p_乱数.Next(60, 151);
                    var l_リード = Get_変異(p_乱数, l_ゲノム.Substring(p_乱数.Next(0, l_ゲノム.Length - l_長さ), l_長さ), 0.01D);
                    l_リード = p_乱数.Next(2) == 0 ? l_リード : Get_逆相補(l_リード);
                    l_書き込み.WriteLine($"@r{i}\n{l_リード}\n+\n{new string('I', l_リード.Length)}");
                }
            }

            return (l_パス, l_ゲノム);
        }

        /// <summary>
        /// ゲノムから切り出して誤りを少し入れた問い合わせ 30 本 (半分は逆相補)
        /// </summary>
        /// <param name="p_乱数">乱数</param>
        /// <param name="p_ゲノム">元のゲノム</param>
        /// <param name="p_r長">r-mer の長さ (問い合わせはこれより 10 塩基以上長い)</param>
        /// <returns>問い合わせ群</returns>
        private static List<string> Get_問い合わせ群(Random p_乱数, string p_ゲノム, int p_r長)
        {
            return [.. Enumerable.Range(0, 30).Select(_ =>
            {
                var l_長さ = p_乱数.Next(p_r長 + 10, 300);
                var l_配列 = Get_変異(p_乱数, p_ゲノム.Substring(p_乱数.Next(0, p_ゲノム.Length - l_長さ), l_長さ), 0.005D);
                return p_乱数.Next(2) == 0 ? l_配列 : Get_逆相補(l_配列);
            })];
        }

        /// <summary>
        /// 2 つの検証器が、未観測の範囲と接合点の支持数で同じ答えを返すことを確かめる
        /// </summary>
        /// <param name="p_甲">検証器</param>
        /// <param name="p_乙">比べる検証器</param>
        /// <param name="p_配列">問い合わせ</param>
        private static void V_比べる_答え(RepeatRMerVerifier p_甲, RepeatRMerVerifier p_乙, string p_配列)
        {
            List<(int, int)> l_甲の範囲 = [];
            List<(int, int)> l_乙の範囲 = [];
            p_甲.V_収集_未観測の連続範囲(p_配列, 1, l_甲の範囲);
            p_乙.V_収集_未観測の連続範囲(p_配列, 1, l_乙の範囲);
            Assert.Equal(l_甲の範囲, l_乙の範囲);
            var l_区切り1 = p_配列.Length / 3;
            var l_区切り2 = 2 * p_配列.Length / 3;
            Assert.Equal(p_甲.Get_接合点の支持数(p_配列[..(l_区切り1 + C_k長 - 1)], p_配列[l_区切り1..l_区切り2], p_配列[(l_区切り2 - C_k長 + 1)..]), p_乙.Get_接合点の支持数(p_配列[..(l_区切り1 + C_k長 - 1)], p_配列[l_区切り1..l_区切り2], p_配列[(l_区切り2 - C_k長 + 1)..]));
        }

        /// <summary>
        /// それぞれの配列を端から端まで覆うリードから、索引を使う検証器を作る
        /// </summary>
        /// <param name="p_配列群">リードの元になる配列</param>
        /// <returns></returns>
        private RepeatRMerVerifier Get_検証器(params string[] p_配列群)
        {
            var l_パス = Path.Combine(this._作業ディレクトリ, C_ファイル名_reads_fq);
            using (var l_書き込み = new StreamWriter(l_パス))
            {
                foreach (var l_配列 in p_配列群)
                {
                    for (var i = 0; i + 100 <= l_配列.Length; i += 5)
                    {
                        l_書き込み.WriteLine($"@r\n{l_配列.AsSpan(i, 100)}\n+\n{new string('I', 100)}");
                    }
                }
            }

            RepeatRMerVerifier.A_Is索引使用 = true;
            return RepeatRMerVerifier.V_構築([l_パス], 41);
        }

        /// <summary>
        /// 種を決めた乱数の塩基配列
        /// </summary>
        /// <param name="p_種">乱数の種</param>
        /// <param name="p_長さ">長さ</param>
        /// <returns></returns>
        private static string Get_乱数配列(int p_種, int p_長さ)
        {
            var l_乱数 = new Random(p_種);
            return new string([..Enumerable.Range(0, p_長さ).Select(_ => Consts.塩基文字[l_乱数.Next(4)])]);
        }

        /// <summary>
        /// 逆相補
        /// </summary>
        /// <param name="p_配列"></param>
        /// <returns></returns>
        private static string Get_逆相補(string p_配列) => new([..p_配列.Reverse().Select(static x => x switch
        {
            'A' => 'T',
            'C' => 'G',
            'G' => 'C',
            'T' => 'A',
            _ => 'N'
        })]);

        /// <summary>
        /// 変異
        /// </summary>
        /// <param name="p_乱数"></param>
        /// <param name="p_配列"></param>
        /// <param name="p_率"></param>
        /// <returns></returns>
        private static string Get_変異(Random p_乱数, string p_配列, double p_率)
        {
            var l_文字 = p_配列.ToCharArray();
            for (var i = 0; i < l_文字.Length; i++)
            {
                if (p_乱数.NextDouble() < p_率)
                {
                    l_文字[i] = p_乱数.Next(20) == 0 ? 'N' : Consts.塩基文字[p_乱数.Next(4)];
                }
            }

            return new string(l_文字);
        }

        #endregion
    }
}
