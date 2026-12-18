using Kibako.Commons;
using Kibako.Cores.UnitigBuilding;
using Kibako.Core;
using Kibako.Models.Foundation;
using Kibako.Utilities;

namespace Kibako.Tests.Core
{
    /// <summary>
    /// パック値を転がす walk と参照実装の一致を検証する
    /// </summary>
    public class UnitigWalkTests : IDisposable
    {
        #region 定数

        /// <summary>
        /// 項目 kibako walk tests
        /// </summary>
        private const string C_項目_kibako_walk_tests = "kibako_walk_tests_";

        /// <summary>
        /// GUID 書式
        /// </summary>
        private const string C_GUID書式 = "N";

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
        public UnitigWalkTests()
        {
            this._作業ディレクトリ = Path.Combine(Path.GetTempPath(), C_項目_kibako_walk_tests + Guid.NewGuid().ToString(C_GUID書式));
            _ = Directory.CreateDirectory(this._作業ディレクトリ);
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
        /// 直鎖配列で高速 walk と参照実装が一致する
        /// </summary>
        /// <param name="p_kmer長"></param>
        [Theory]
        [InlineData(21)]
        [InlineData(31)]
        [InlineData(33)]
        [InlineData(63)]
        public void V_直鎖配列で転がし実装と従来実装が一致する(int p_kmer長)
        {
            this.V_両実装が一致する(p_kmer長, V_生成_乱数配列(3_000, p_乱数種: 801));
        }

        /// <summary>
        /// k=32 と k=33 は内部表現 (ulong と UInt128) の境界
        /// </summary>
        /// <param name="p_kmer長"></param>
        [Theory]
        [InlineData(31)]
        [InlineData(32)]
        [InlineData(33)]
        [InlineData(64)]
        public void V_内部表現の境界で転がし実装と従来実装が一致する(int p_kmer長)
        {
            this.V_両実装が一致する(p_kmer長, V_生成_乱数配列(2_000, p_乱数種: 802));
        }

        /// <summary>
        /// 分岐がある場合、両実装が同じ位置で walk を止めること
        /// </summary>
        [Fact]
        public void V_分岐がある場合に転がし実装と従来実装が一致する()
        {
            var l_共通 = V_生成_乱数配列(1_000, p_乱数種: 811);
            var l_枝1 = V_生成_乱数配列(800, p_乱数種: 812);
            var l_枝2 = V_生成_乱数配列(800, p_乱数種: 813);
            this.V_両実装が一致する(31, l_共通 + l_枝1, l_共通 + l_枝2);
        }

        /// <summary>
        /// 反復配列を含む場合
        /// </summary>
        [Fact]
        public void V_反復配列を含む場合に転がし実装と従来実装が一致する()
        {
            var l_先頭配列 = V_生成_乱数配列(800, p_乱数種: 821);
            var l_反復配列 = V_生成_乱数配列(300, p_乱数種: 822);
            var l_中間配列 = V_生成_乱数配列(800, p_乱数種: 823);
            var l_末尾配列 = V_生成_乱数配列(800, p_乱数種: 824);
            this.V_両実装が一致する(31, l_先頭配列 + l_反復配列 + l_中間配列 + l_反復配列 + l_末尾配列);
        }

        /// <summary>
        /// 環状配列
        /// </summary>
        [Fact]
        public void V_環状配列で転がし実装と従来実装が一致する()
        {
            const int l_k長 = 31;
            var l_環 = V_生成_乱数配列(1_500, p_乱数種: 831);
            var l_配列 = l_環 + l_環[..(l_k長 - 1)];
            using var l_索引 = this.V_構築_索引(l_k長, l_配列);
            Assert.Empty(l_索引.Get_開始kmer一覧());
            var l_開始 = l_配列[..l_k長].Select(Util.Get_塩基ID).ToArray();
            var l_期待 = new UnitigMaker(l_索引).Get_Unitig(l_開始).A_配列;
            var l_実際 = string.Concat(new UnitigWalk(l_索引, l_k長).Get_塩基列(l_開始, []).Select(Util.Get_塩基文字));
            Assert.Equal(l_期待, l_実際);
        }

        /// <summary>
        /// 逆相補側から始めても一致すること (正規形の判定が転がしでも正しいこと)
        /// </summary>
        [Fact]
        public void V_逆相補側から始めても転がし実装と従来実装が一致する()
        {
            var l_配列 = V_生成_乱数配列(2_000, p_乱数種: 841);
            this.V_両実装が一致する(31, l_配列, Util.V_逆相補(l_配列));
        }

        /// <summary>
        /// X と X の逆相補を続けた配列 (ヘアピン) では、回文の真ん中の k-mer (k-1 の接尾が自分の逆相補になる k-mer) で止まり、
        /// 通ってきた k-mer を逆向きにもう一度通らない。止まる所は X の後ろに (k-1)/2 塩基を足した所
        /// </summary>
        /// <param name="p_k長"></param>
        [Theory]
        [InlineData(21)]
        [InlineData(33)]
        [InlineData(65)]
        [InlineData(131)]
        public void V_ヘアピンでは回文の真ん中で止まる(int p_k長)
        {
            var l_X = V_生成_乱数配列(200, p_乱数種: 851);
            var l_配列 = l_X + Util.V_逆相補(l_X);
            using var l_索引 = this.V_構築_索引(p_k長, l_配列);
            var l_開始 = l_X[..p_k長].Select(Util.Get_塩基ID).ToArray();
            var l_期待 = l_配列[..(l_X.Length + ((p_k長 - 1) / 2))];
            Assert.Equal(l_期待, new UnitigMaker(l_索引).Get_Unitig(l_開始).A_配列);
            if (UnitigWalk.Is対応k長(p_k長))
            {
                var l_walk = new UnitigWalk(l_索引, p_k長);
                var l_実際 = p_k長 <= 64 ? l_walk.Get_塩基列(l_開始, []) : l_walk.Get_塩基列_長(l_開始, []);
                Assert.Equal(l_期待, string.Concat(l_実際.Select(Util.Get_塩基文字)));
            }
        }

        /// <summary>
        /// 両側に別の続きがある本物の回文 (U、Y、Y の逆相補、V) でも、どの unitig も同じ k-mer を向きによらず 2 回は含まず、
        /// 索引の k-mer はどれもいずれかの unitig に入る
        /// </summary>
        /// <param name="p_k長"></param>
        [Theory]
        [InlineData(21)]
        [InlineData(65)]
        public void V_本物の回文でもunitigは同じkmerを2回含まず索引を覆う(int p_k長)
        {
            var l_Y = V_生成_乱数配列(40, p_乱数種: 861);
            var l_配列 = V_生成_乱数配列(300, p_乱数種: 862) + l_Y + Util.V_逆相補(l_Y) + V_生成_乱数配列(300, p_乱数種: 863);
            using var l_索引 = this.V_構築_索引(p_k長, l_配列);
            HashSet<string> l_覆う = [];
            foreach (var l_unitig in UnitigMaker.Get_walk結果(l_索引, l_索引.Get_開始kmer一覧()))
            {
                HashSet<string> l_この中 = [];
                for (var i = 0; i + p_k長 <= l_unitig.Length; i++)
                {
                    var l_正規形 = Get_正規形(l_unitig.Substring(i, p_k長));
                    Assert.True(l_この中.Add(l_正規形));
                    _ = l_覆う.Add(l_正規形);
                }
            }

            var l_索引のkmer = l_索引.Get_信頼kmer一覧().Select(x => Get_正規形(string.Concat(x.Select(Util.Get_塩基文字)))).ToHashSet();
            Assert.True(l_索引のkmer.SetEquals(l_覆う));
        }

        /// <summary>
        /// 内部表現の上限を超える k 長では、扱えないと判定される
        /// </summary>
        [Fact]
        public void V_内部表現の上限を超えるk長では扱えないと判定される()
        {
            Assert.True(UnitigWalk.Is対応k長(128));
            Assert.False(UnitigWalk.Is対応k長(129));
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 種を決めた乱数から塩基配列を作る
        /// </summary>
        /// <param name="p_長さ">作る長さ</param>
        /// <param name="p_乱数種">乱数の種</param>
        /// <returns>塩基配列</returns>
        private static string V_生成_乱数配列(int p_長さ, int p_乱数種)
        {
            var l_乱数生成器 = new Random(p_乱数種);
            return string.Concat(Enumerable.Range(0, p_長さ).Select(_ => Consts.塩基文字[l_乱数生成器.Next(4)]));
        }

        /// <summary>
        /// 塩基配列と、その逆相補の小さい方
        /// </summary>
        /// <param name="p_配列"></param>
        /// <returns></returns>
        private static string Get_正規形(string p_配列)
        {
            var l_逆 = Util.V_逆相補(p_配列);
            return string.CompareOrdinal(p_配列, l_逆) <= 0 ? p_配列 : l_逆;
        }

        /// <summary>
        /// 与えた配列から信頼できる k-mer 集合を組み立てる
        /// </summary>
        /// <param name="p_kmer長">k 長</param>
        /// <param name="p_配列群">元になる配列</param>
        /// <returns>信頼できる k-mer 集合</returns>
        private TrustedKmerIndex V_構築_索引(int p_kmer長, params string[] p_配列群)
        {
            ConfigurationManager.A_実行時引数 = new Parameters
            {
                A_k長 = p_kmer長,
                A_スレッド数 = 1
            };
            var l_作業 = Path.Combine(this._作業ディレクトリ, Guid.NewGuid().ToString(C_GUID書式));
            _ = Directory.CreateDirectory(l_作業);
            var l_インデックス = new TrustedKmerIndex(l_作業, ConfigurationManager.A_実行時引数.A_k長);
            foreach (var l_配列 in p_配列群)
            {
                var l_バイト列 = l_配列.Select(Util.Get_塩基ID).ToArray();
                for (var i = 0; i + p_kmer長 <= l_バイト列.Length; i++)
                {
                    for (var l_反復回数 = 0; l_反復回数 < 5; l_反復回数++)
                    {
                        l_インデックス.V_登録(l_バイト列.AsSpan(i, p_kmer長));
                    }
                }
            }

            _ = l_インデックス.V_カットオフ(p_カットオフ: 2UL);
            return l_インデックス;
        }

        /// <summary>
        /// すべての開始点で高速 walk と参照実装が一致すること
        /// </summary>
        /// <param name="p_k長"></param>
        /// <param name="p_配列"></param>
        private void V_両実装が一致する(int p_k長, params string[] p_配列)
        {
            using var l_索引 = this.V_構築_索引(p_k長, p_配列);
            var l_開始kmer = l_索引.Get_開始kmer一覧();
            Assert.NotEmpty(l_開始kmer);
            var l_従来 = new UnitigMaker(l_索引);
            var l_転がし = new UnitigWalk(l_索引, p_k長);
            HashSet<UInt128> l_訪問済み = [];
            foreach (var l_開始 in l_開始kmer)
            {
                var l_期待 = l_従来.Get_Unitig(l_開始).A_配列;
                var l_実際 = string.Concat(l_転がし.Get_塩基列(l_開始, l_訪問済み).Select(Util.Get_塩基文字));
                Assert.Equal(l_期待, l_実際);
            }
        }

        #endregion
    }
}
