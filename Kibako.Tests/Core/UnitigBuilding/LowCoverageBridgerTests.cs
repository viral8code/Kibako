using Kibako.Commons;
using Kibako.Cores.UnitigBuilding;
using Kibako.Models.Foundation;
using Kibako.Utilities;

namespace Kibako.Tests.Core
{
    /// <summary>
    /// カットオフ未満で控えた k-mer による行き止まりの架橋の検証
    /// </summary>
    public class LowCoverageBridgerTests : IDisposable
    {
        #region 定数

        /// <summary>
        /// 項目 kibako bridger tests
        /// </summary>
        private const string C_項目_kibako_bridger_tests = "kibako_bridger_tests_";

        /// <summary>
        /// GUID 書式
        /// </summary>
        private const string C_GUID書式 = "N";

        /// <summary>
        /// 塩基配列 CGTCGA
        /// </summary>
        private const string C_塩基配列_CGTCGA = "CGTCGA";

        /// <summary>
        /// 項目 G
        /// </summary>
        private const string C_項目_G = "G";

        /// <summary>
        /// 塩基配列 TGTTTGCA
        /// </summary>
        private const string C_塩基配列_TGTTTGCA = "TGTTTGCA";

        /// <summary>
        /// k 長
        /// </summary>
        private const int C_k長 = 8;

        /// <summary>
        /// k=8 で内部に重複する k-mer を持たない配列
        /// </summary>
        private const string C_主配列 = "GCTAAAGACAATTACATAACATACGGATCCTTAGGCAATTGACCTGAAT";

        /// <summary>
        /// カバレッジが落ち込む k-mer の開始位置の範囲 (両端を含む)
        /// </summary>
        private const int C_谷の先頭 = 14;

        /// <summary>
        /// カバレッジが落ち込む k-mer の開始位置の範囲の終端 (含む)
        /// </summary>
        private const int C_谷の末尾 = 22;

        /// <summary>
        /// 主経路の深さ
        /// </summary>
        private const int C_主経路の深さ = 20;

        /// <summary>
        /// 谷の深さ
        /// </summary>
        private const int C_谷の深さ = 4;

        /// <summary>
        /// カットオフ
        /// </summary>
        private const ulong C_カットオフ = 10UL;

        #endregion

        #region 内部変数

        /// <summary>
        /// 一時ディレクトリのパス
        /// </summary>
        private readonly string _作業ディレクトリ;

        #endregion

        #region コンストラクタ

        /// <summary>
        /// 検証用の状態を初期化する
        /// </summary>
        public LowCoverageBridgerTests()
        {
            this._作業ディレクトリ = Path.Combine(Path.GetTempPath(), C_項目_kibako_bridger_tests + Guid.NewGuid().ToString(C_GUID書式));
            _ = Directory.CreateDirectory(this._作業ディレクトリ);
            ConfigurationManager.A_実行時引数 = new Parameters
            {
                A_k長 = C_k長,
                A_スレッド数 = 1
            };
        }

        #endregion

        #region 公開メソッド

        /// <summary>
        /// 一時ディレクトリを片付ける
        /// </summary>
        public void Dispose()
        {
            if (Directory.Exists(this._作業ディレクトリ))
            {
                Directory.Delete(this._作業ディレクトリ, recursive: true);
            }
        }

        /// <summary>
        /// カットオフを割る谷で途切れた実配列は、控えの k-mer で繋ぎ直される
        /// </summary>
        [Fact]
        public void V_カバレッジの谷で途切れた配列は架橋される()
        {
            using var l_索引 = new TrustedKmerIndex(this._作業ディレクトリ, ConfigurationManager.A_実行時引数.A_k長);
            V_登録_谷つき(l_索引, C_主配列);
            l_索引.V_適用_カットオフ(C_カットオフ, LowCoverageBridger.C_控えの最小出現回数);
            Assert.False(l_索引.Haskmer(Get_kmer(C_主配列, C_谷の先頭)));
            var l_追加数 = LowCoverageBridger.Get_架橋kmer数(l_索引, C_k長, null);
            Assert.Equal(C_谷の末尾 - C_谷の先頭 + 1, l_追加数);
            for (var i = 0; i + C_k長 <= C_主配列.Length; i++)
            {
                Assert.True(l_索引.Haskmer(Get_kmer(C_主配列, i)), $"位置 {i} の k-mer が集合に無い");
            }

            Assert.True(l_索引.A_控えkmer数 > 0);
            l_索引.V_解放_控え();
            Assert.Equal(0, l_索引.A_控えkmer数);
        }

        /// <summary>
        /// 行き止まりの先が控えの k-mer だけで終わり、信頼できる k-mer に合流しない枝は足さない
        /// </summary>
        [Fact]
        public void V_合流しない低カバレッジの続きは足さない()
        {
            using var l_索引 = new TrustedKmerIndex(this._作業ディレクトリ, ConfigurationManager.A_実行時引数.A_k長);
            V_登録_全kmer(l_索引, C_主配列, C_主経路の深さ);
            V_登録_全kmer(l_索引, C_主配列[^(C_k長 - 1)..] + C_塩基配列_CGTCGA, C_谷の深さ);
            l_索引.V_適用_カットオフ(C_カットオフ, LowCoverageBridger.C_控えの最小出現回数);
            var l_追加数 = LowCoverageBridger.Get_架橋kmer数(l_索引, C_k長, null);
            Assert.Equal(0, l_追加数);
        }

        /// <summary>
        /// 同じくらいの出現回数の続きが 2 つあり、どちら向きからも一本道に決まらない谷は繋がない
        /// </summary>
        [Fact]
        public void V_続きが一本に決まらない谷は架橋しない()
        {
            using var l_索引 = new TrustedKmerIndex(this._作業ディレクトリ, ConfigurationManager.A_実行時引数.A_k長);
            V_登録_谷つき(l_索引, C_主配列);
            var l_対立配列 = C_主配列[..21] + C_項目_G + C_主配列[22..];
            for (var i = C_谷の先頭; i <= 21; i++)
            {
                V_登録(l_索引, Get_kmer(l_対立配列, i), C_谷の深さ);
            }

            l_索引.V_適用_カットオフ(C_カットオフ, LowCoverageBridger.C_控えの最小出現回数);
            var l_追加数 = LowCoverageBridger.Get_架橋kmer数(l_索引, C_k長, null);
            Assert.Equal(0, l_追加数);
        }

        /// <summary>
        /// 合流先の信頼できる k-mer に既に別の入口があるときは、谷の k-mer が 3 本以上なら合流させ、2 本なら足さない
        /// </summary>
        /// <param name="p_最も浅い深さ">谷の途中の 1 個の出現回数</param>
        /// <param name="p_期待数">足されるはずの k-mer の数</param>
        [Theory]
        [InlineData(3, 9)]
        [InlineData(2, 0)]
        public void V_合流先に別の入口があれば3本以上の道だけ足す(int p_最も浅い深さ, int p_期待数)
        {
            using var l_索引 = new TrustedKmerIndex(this._作業ディレクトリ, ConfigurationManager.A_実行時引数.A_k長);
            for (var i = 0; i + C_k長 <= C_主配列.Length; i++)
            {
                V_登録(l_索引, Get_kmer(C_主配列, i), i is < C_谷の先頭 or > C_谷の末尾 ? C_主経路の深さ : i == C_谷の末尾 ? p_最も浅い深さ : C_谷の深さ);
            }

            var l_合流先 = C_主配列.Substring(C_谷の末尾 + 1, C_k長);
            var l_枝 = C_塩基配列_TGTTTGCA + C_項目_G + l_合流先[..^1];
            Assert.NotEqual(C_主配列[C_谷の末尾], l_枝[^C_k長]);
            V_登録_全kmer(l_索引, l_枝, C_主経路の深さ);
            l_索引.V_適用_カットオフ(C_カットオフ, LowCoverageBridger.C_控えの最小出現回数);
            Assert.Equal(p_期待数, LowCoverageBridger.Get_架橋kmer数(l_索引, C_k長, null));
        }

        /// <summary>
        /// 延長下限を渡すと、合流しない行き止まりの続きを、出現回数が下限以上のあいだ足す
        /// </summary>
        /// <param name="p_延長下限">伸ばす k-mer の出現回数の下限</param>
        /// <param name="p_期待数">足されるはずの k-mer の数</param>
        [Theory]
        [InlineData(3UL, 6)]
        [InlineData(5UL, 0)]
        public void V_合流しない続きは延長下限以上なら足す(ulong p_延長下限, int p_期待数)
        {
            using var l_索引 = new TrustedKmerIndex(this._作業ディレクトリ, ConfigurationManager.A_実行時引数.A_k長);
            V_登録_全kmer(l_索引, C_主配列, C_主経路の深さ);
            V_登録_全kmer(l_索引, C_主配列[^(C_k長 - 1)..] + C_塩基配列_CGTCGA, C_谷の深さ);
            l_索引.V_適用_カットオフ(C_カットオフ, LowCoverageBridger.C_控えの最小出現回数);
            Assert.Equal(p_期待数, LowCoverageBridger.Get_架橋kmer数(l_索引, C_k長, null, p_延長下限));
            Assert.Equal(p_期待数 > 0, l_索引.Haskmer(Get_kmer(C_主配列[^(C_k長 - 1)..] + C_塩基配列_CGTCGA, C_塩基配列_CGTCGA.Length - 1)));
        }

        /// <summary>
        /// 続きの途中で出現回数が延長下限を割ったら、その手前まで足す
        /// </summary>
        [Fact]
        public void V_延長は出現回数が下限を割る手前で止まる()
        {
            using var l_索引 = new TrustedKmerIndex(this._作業ディレクトリ, ConfigurationManager.A_実行時引数.A_k長);
            V_登録_全kmer(l_索引, C_主配列, C_主経路の深さ);
            var l_続き = C_主配列[^(C_k長 - 1)..] + C_塩基配列_CGTCGA;
            for (var i = 0; i + C_k長 <= l_続き.Length; i++)
            {
                V_登録(l_索引, Get_kmer(l_続き, i), i < 4 ? C_谷の深さ : 2);
            }

            l_索引.V_適用_カットオフ(C_カットオフ, LowCoverageBridger.C_控えの最小出現回数);
            Assert.Equal(4, LowCoverageBridger.Get_架橋kmer数(l_索引, C_k長, null, 3UL));
            Assert.True(l_索引.Haskmer(Get_kmer(l_続き, 3)));
            Assert.False(l_索引.Haskmer(Get_kmer(l_続き, 4)));
        }

        /// <summary>
        /// 続きが、別の入口のある信頼できる k-mer に入るなら、途中で止めずに合流させる
        /// </summary>
        [Fact]
        public void V_続きがほかの配列の途中に入るなら合流させる()
        {
            using var l_索引 = new TrustedKmerIndex(this._作業ディレクトリ, ConfigurationManager.A_実行時引数.A_k長);
            V_登録_全kmer(l_索引, C_主配列, C_主経路の深さ);
            V_登録_全kmer(l_索引, C_主配列[^(C_k長 - 1)..] + C_塩基配列_CGTCGA + C_主配列.Substring(C_谷の先頭, C_k長), C_谷の深さ);
            l_索引.V_適用_カットオフ(C_カットオフ, LowCoverageBridger.C_控えの最小出現回数);
            Assert.Equal(12, LowCoverageBridger.Get_架橋kmer数(l_索引, C_k長, null, 3UL));
        }

        /// <summary>
        /// 分岐してすぐの行き止まり (読み誤りの枝) は、続きがあっても延長しない
        /// </summary>
        [Fact]
        public void V_短い枝の行き止まりは延長しない()
        {
            using var l_索引 = new TrustedKmerIndex(this._作業ディレクトリ, ConfigurationManager.A_実行時引数.A_k長);
            V_登録_全kmer(l_索引, C_主配列, C_主経路の深さ);
            var l_枝 = C_主配列.Substring(10, C_k長 - 1) + C_項目_G + C_塩基配列_CGTCGA;
            V_登録_全kmer(l_索引, l_枝[..(C_k長 + 2)], C_主経路の深さ);
            V_登録_全kmer(l_索引, l_枝[3..], C_谷の深さ);
            l_索引.V_適用_カットオフ(C_カットオフ, LowCoverageBridger.C_控えの最小出現回数);
            Assert.Equal(0, LowCoverageBridger.Get_架橋kmer数(l_索引, C_k長, null, 3UL));
        }

        /// <summary>
        /// 谷の両側から伸ばした道が途中で重なっても、どちら向きからも一本道に決まらないなら、k-mer を 1 つあけて繋がない
        /// </summary>
        [Fact]
        public void V_両側から伸ばした道どうしは繋がない()
        {
            using var l_索引 = new TrustedKmerIndex(this._作業ディレクトリ, ConfigurationManager.A_実行時引数.A_k長);
            V_登録_谷つき(l_索引, C_主配列);
            V_登録(l_索引, Get_kmer(C_主配列[..27] + C_項目_G, 20), C_谷の深さ);
            V_登録(l_索引, Get_kmer(C_項目_G + C_主配列[17..], 0), C_谷の深さ);
            l_索引.V_適用_カットオフ(C_カットオフ, LowCoverageBridger.C_控えの最小出現回数);
            Assert.Equal(C_谷の末尾 - C_谷の先頭, LowCoverageBridger.Get_架橋kmer数(l_索引, C_k長, null, 3UL));
            _ = Assert.Single(Enumerable.Range(C_谷の先頭, C_谷の末尾 - C_谷の先頭 + 1), x => !l_索引.Haskmer(Get_kmer(C_主配列, x)));
        }

        /// <summary>
        /// 谷を 2 つの断片が読んでいれば、断片を数えても今までどおり架橋される
        /// </summary>
        [Fact]
        public void V_谷を2つの断片が読めば架橋される()
        {
            using var l_索引 = new TrustedKmerIndex(this._作業ディレクトリ, ConfigurationManager.A_実行時引数.A_k長);
            V_登録_谷つき(l_索引, C_主配列);
            l_索引.V_適用_カットオフ(C_カットオフ, LowCoverageBridger.C_控えの最小出現回数);
            (string, string)[] l_断片群 = [(C_主配列.Substring(10, 25), string.Empty), (C_主配列.Substring(8, 28), Get_逆相補(C_主配列.Substring(30, 15)))];
            var l_追加数 = LowCoverageBridger.Get_架橋kmer数(l_索引, C_k長, null, 0UL, () => l_断片群, 2);
            Assert.Equal(C_谷の末尾 - C_谷の先頭 + 1, l_追加数);
        }

        /// <summary>
        /// 谷を 1 つの断片の R1 と R2 が重なって読むだけなら (リード単位では 2 回)、架橋も合流もしない。下限 1 なら今までどおり架橋する
        /// </summary>
        [Fact]
        public void V_谷を1つの断片のR1とR2だけが読むなら架橋しない()
        {
            (string, string)[] l_断片群 = [(C_主配列.Substring(10, 25), Get_逆相補(C_主配列.Substring(10, 25)))];
            using (var l_索引 = new TrustedKmerIndex(this._作業ディレクトリ, ConfigurationManager.A_実行時引数.A_k長))
            {
                V_登録_谷つき(l_索引, C_主配列);
                l_索引.V_適用_カットオフ(C_カットオフ, LowCoverageBridger.C_控えの最小出現回数);
                Assert.Equal(0, LowCoverageBridger.Get_架橋kmer数(l_索引, C_k長, null, 0UL, () => l_断片群, 2));
                Assert.False(l_索引.Haskmer(Get_kmer(C_主配列, C_谷の先頭)));
            }

            using (var l_索引 = new TrustedKmerIndex(this._作業ディレクトリ, ConfigurationManager.A_実行時引数.A_k長))
            {
                V_登録_谷つき(l_索引, C_主配列);
                l_索引.V_適用_カットオフ(C_カットオフ, LowCoverageBridger.C_控えの最小出現回数);
                Assert.Equal(C_谷の末尾 - C_谷の先頭 + 1, LowCoverageBridger.Get_架橋kmer数(l_索引, C_k長, null, 0UL, () => l_断片群, 1));
            }
        }

        /// <summary>
        /// 谷の k-mer の多くが 1 つの断片にしか無くても、ずれて重なる 2 つの断片がどの継ぎ目もまたいでいれば架橋する
        /// </summary>
        [Fact]
        public void V_ずれて重なる2つの断片が谷を覆えば架橋される()
        {
            using var l_索引 = new TrustedKmerIndex(this._作業ディレクトリ, ConfigurationManager.A_実行時引数.A_k長);
            V_登録_谷つき(l_索引, C_主配列);
            l_索引.V_適用_カットオフ(C_カットオフ, LowCoverageBridger.C_控えの最小出現回数);
            var l_前 = C_主配列.Substring(10, 18);
            var l_後 = C_主配列.Substring(20, 20);
            (string, string)[] l_断片群 = [(l_前, Get_逆相補(l_前)), (l_後, Get_逆相補(l_後))];
            Assert.Equal(C_谷の末尾 - C_谷の先頭 + 1, LowCoverageBridger.Get_架橋kmer数(l_索引, C_k長, null, 0UL, () => l_断片群, 2));
        }

        /// <summary>
        /// 継ぎ目の判定: k - 1 個続く道の k-mer (道が短ければ全部) の窓ごとに、含む断片を合わせて下限以上か (k=8 で窓は 7)
        /// </summary>
        /// <param name="p_番号列">道の k-mer の順の、ただ 1 つの断片の番号 (負の値は 2 つ以上の断片にある k-mer)</param>
        /// <param name="p_期待">裏付けがあるか</param>
        [Theory]
        [InlineData(new long[] { 1, 1, 1, 1, 1, 2, 2, 2, 2, 2 }, true)]
        [InlineData(new long[] { 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 }, false)]
        [InlineData(new long[] { 1, 1, 1, 1, 1, 1, 1, 1, 2, 2 }, false)]
        [InlineData(new long[] { 1, 1, 1, 1, 1, 1, 1, -1, 2, 2 }, false)]
        [InlineData(new long[] { 1, 1, 1, -1, 1, 1, 1, 1, 1, 1 }, true)]
        [InlineData(new long[] { 1, 1, 1 }, false)]
        [InlineData(new long[] { 1, 1, 2 }, true)]
        [InlineData(new long[] { }, true)]
        public void V_継ぎ目ごとに断片を合わせて数える(long[] p_番号列, bool p_期待)
        {
            List<(int, long[])> l_記録 = [.. p_番号列.Select(x => x < 0 ? (2, new long[] { 100, 101 }) : (1, new[] { x }))];
            Assert.Equal(p_期待, LowCoverageBridger.Is断片で裏付けた経路(l_記録, C_k長, 2));
            Assert.True(LowCoverageBridger.Is断片で裏付けた経路(l_記録, C_k長, 1));
        }

        /// <summary>
        /// ほかの配列の途中に入る合流の道も、1 つの断片だけが読むなら足さない
        /// </summary>
        /// <param name="p_Is別の断片">合流の道を 2 つ目の断片も読むか</param>
        /// <param name="p_期待数"></param>
        [Theory]
        [InlineData(false, 0)]
        [InlineData(true, 12)]
        public void V_合流の道も断片が足りなければ足さない(bool p_Is別の断片, int p_期待数)
        {
            using var l_索引 = new TrustedKmerIndex(this._作業ディレクトリ, ConfigurationManager.A_実行時引数.A_k長);
            V_登録_全kmer(l_索引, C_主配列, C_主経路の深さ);
            var l_枝 = C_主配列[^(C_k長 - 1)..] + C_塩基配列_CGTCGA + C_主配列.Substring(C_谷の先頭, C_k長);
            V_登録_全kmer(l_索引, l_枝, C_谷の深さ);
            l_索引.V_適用_カットオフ(C_カットオフ, LowCoverageBridger.C_控えの最小出現回数);
            List<(string, string)> l_断片群 = [(l_枝, Get_逆相補(l_枝))];
            if (p_Is別の断片)
            {
                l_断片群.Add((string.Empty, Get_逆相補(l_枝)));
            }

            Assert.Equal(p_期待数, LowCoverageBridger.Get_架橋kmer数(l_索引, C_k長, null, 3UL, () => l_断片群, 2));
        }

        /// <summary>
        /// 断片数は、1 本のリードに 2 回出ても、R1 と R2 の両方に出ても 1 と数え、別の断片なら足す。逆向きに読んだ断片も数える。数えていない k-mer は 0
        /// </summary>
        /// <param name="p_k長">128 以下はパック値、超えると長い k-mer の経路</param>
        [Theory]
        [InlineData(C_k長)]
        [InlineData(131)]
        public void V_断片数は1つの断片の中で重ねて数えない(int p_k長)
        {
            var l_配列 = string.Concat(Enumerable.Repeat(C_主配列, 4))[..(p_k長 + 20)];
            var l_kmer = Get_kmer(l_配列, 3, p_k長);
            var l_逆向き = Util.V_逆相補(Get_kmer(l_配列, 5, p_k長)).ToArray();
            var l_無い = Get_kmer(C_塩基配列_TGTTTGCA + l_配列, 0, p_k長);
            (string, string)[] l_断片群 =
            [
                (l_配列, Get_逆相補(l_配列)),
                (l_配列[..(p_k長 + 4)] + l_配列[..(p_k長 + 4)], string.Empty),
                (string.Empty, Get_逆相補(l_配列[2..(p_k長 + 6)])),
                (l_配列[10..], string.Empty),
            ];
            var l_断片数 = LowCoverageBridger.Get_断片数([l_kmer, l_逆向き, l_無い], p_k長, l_断片群, 2);
            Assert.Equal(3, l_断片数(l_kmer));
            Assert.Equal(2, l_断片数(l_逆向き));
            Assert.Equal(0, l_断片数(l_無い));
            Assert.Equal(0, l_断片数(Get_kmer(l_配列, 15, p_k長)));
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 配列の逆相補を文字列で返す
        /// </summary>
        /// <param name="p_配列"></param>
        /// <returns></returns>
        private static string Get_逆相補(string p_配列)
        {
            return new string([.. p_配列.Reverse().Select(Util.Get_相補塩基)]);
        }

        /// <summary>
        /// 配列の位置から指定の長さの k-mer を塩基 ID 列で取り出す
        /// </summary>
        /// <param name="p_配列"></param>
        /// <param name="p_位置"></param>
        /// <param name="p_長さ"></param>
        /// <returns></returns>
        private static byte[] Get_kmer(string p_配列, int p_位置, int p_長さ)
        {
            return [.. p_配列.Substring(p_位置, p_長さ).Select(Util.Get_塩基ID)];
        }

        /// <summary>
        /// 谷の範囲だけ浅く、それ以外を主経路の深さで全 k-mer を登録する
        /// </summary>
        /// <param name="p_索引"></param>
        /// <param name="p_配列"></param>
        private static void V_登録_谷つき(TrustedKmerIndex p_索引, string p_配列)
        {
            for (var i = 0; i + C_k長 <= p_配列.Length; i++)
            {
                V_登録(p_索引, Get_kmer(p_配列, i), i is >= C_谷の先頭 and <= C_谷の末尾 ? C_谷の深さ : C_主経路の深さ);
            }
        }

        /// <summary>
        /// 配列の全 k-mer を同じ深さで登録する
        /// </summary>
        /// <param name="p_索引"></param>
        /// <param name="p_配列"></param>
        /// <param name="p_深さ"></param>
        private static void V_登録_全kmer(TrustedKmerIndex p_索引, string p_配列, int p_深さ)
        {
            for (var i = 0; i + C_k長 <= p_配列.Length; i++)
            {
                V_登録(p_索引, Get_kmer(p_配列, i), p_深さ);
            }
        }

        /// <summary>
        /// k-mer を指定回数だけ登録する
        /// </summary>
        /// <param name="p_索引"></param>
        /// <param name="p_kmer"></param>
        /// <param name="p_回数"></param>
        private static void V_登録(TrustedKmerIndex p_索引, byte[] p_kmer, int p_回数)
        {
            for (var i = 0; i < p_回数; i++)
            {
                p_索引.V_登録(p_kmer);
            }
        }

        /// <summary>
        /// 配列の位置から k-mer を塩基 ID 列で取り出す
        /// </summary>
        /// <param name="p_配列"></param>
        /// <param name="p_位置"></param>
        /// <returns></returns>
        private static byte[] Get_kmer(string p_配列, int p_位置)
        {
            return[..p_配列.Substring(p_位置, C_k長).Select(Util.Get_塩基ID)];
        }

        #endregion
    }
}
