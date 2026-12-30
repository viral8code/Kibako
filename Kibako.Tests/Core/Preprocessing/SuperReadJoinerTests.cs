using Kibako.Commons;
using Kibako.Cores.Preprocessing;
using Kibako.Core;
using Kibako.Models.Foundation;
using Kibako.Utilities;

namespace Kibako.Tests.Core
{
    /// <summary>
    /// ペアエンドの 2 本を、間の未読区間ごと 1 本の合成リード (SuperRead) へ統合する処理の検証
    /// </summary>
    public class SuperReadJoinerTests : IDisposable
    {
        #region 定数

        /// <summary>
        /// 項目 kibako superread tests
        /// </summary>
        private const string C_項目_kibako_superread_tests = "kibako_superread_tests_";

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
        public SuperReadJoinerTests()
        {
            this._作業ディレクトリ = Path.Combine(Path.GetTempPath(), C_項目_kibako_superread_tests + Guid.NewGuid().ToString(C_GUID書式));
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
        /// ペア間の経路が一意に定まるとき、真のフラグメントを復元することを検証する
        /// </summary>
        [Fact]
        public void Get_合成配列_ペア間の経路が一意なら真のフラグメントを復元する()
        {
            const int l_k長 = 21;
            var l_正解 = V_生成_ランダム配列(200, p_シード: 20_260_907);
            using var l_インデックス = this.V_構築_インデックス(l_k長, l_正解);
            var l_先行リード = l_正解[..80];
            var l_後続リード = Util.V_逆相補(l_正解[120..200]);
            var l_結果 = SuperReadJoiner.Get_合成配列(l_先行リード, l_後続リード, l_インデックス, l_k長);
            Assert.Equal(l_正解, l_結果);
        }

        /// <summary>
        /// 橋渡しする経路が複数ある場合、どれが正しいか決められない
        /// </summary>
        [Fact]
        public void Get_合成配列_橋渡しの経路が複数あるときは推測せずnullを返す()
        {
            const int l_k長 = 21;
            var l_接頭配列 = V_生成_ランダム配列(80, p_シード: 11);
            var l_接尾配列 = V_生成_ランダム配列(80, p_シード: 12);
            var l_主中間配列 = V_生成_ランダム配列(40, p_シード: 13);
            var l_代替中間配列 = V_生成_ランダム配列(40, p_シード: 14);
            using var l_インデックス = this.V_構築_インデックス(l_k長, l_接頭配列 + l_主中間配列 + l_接尾配列, l_接頭配列 + l_代替中間配列 + l_接尾配列);
            var l_先行リード = l_接頭配列;
            var l_後続リード = Util.V_逆相補(l_接尾配列);
            var l_結果 = SuperReadJoiner.Get_合成配列(l_先行リード, l_後続リード, l_インデックス, l_k長);
            Assert.Null(l_結果);
        }

        /// <summary>
        /// ペアを繋ぐ経路が無ければ null を返すことを検証する
        /// </summary>
        [Fact]
        public void Get_合成配列_ペアを繋ぐ経路が無ければnullを返す()
        {
            const int l_k長 = 21;
            var l_左側 = V_生成_ランダム配列(80, p_シード: 21);
            var l_右側 = V_生成_ランダム配列(80, p_シード: 22);
            using var l_インデックス = this.V_構築_インデックス(l_k長, l_左側, l_右側);
            var l_先行リード = l_左側;
            var l_後続リード = Util.V_逆相補(l_右側);
            var l_結果 = SuperReadJoiner.Get_合成配列(l_先行リード, l_後続リード, l_インデックス, l_k長);
            Assert.Null(l_結果);
        }

        /// <summary>
        /// リードが k より短いときは null を返すことを検証する
        /// </summary>
        [Fact]
        public void Get_合成配列_リードがk未満のときはnullを返す()
        {
            const int l_k長 = 21;
            var l_正解 = V_生成_ランダム配列(100, p_シード: 30);
            using var l_インデックス = this.V_構築_インデックス(l_k長, l_正解);
            var l_結果 = SuperReadJoiner.Get_合成配列(l_正解[..10], Util.V_逆相補(l_正解[50..]), l_インデックス, l_k長);
            Assert.Null(l_結果);
        }

        /// <summary>
        /// read1 と RC (read2) がそのまま隣接する (橋渡しの長さが 0 の) ケースも、特別扱いなく正しく 1 本に統合できること
        /// </summary>
        [Fact]
        public void Get_合成配列_ペアが隙間なく接するときも正しく統合する()
        {
            const int l_k長 = 21;
            var l_正解 = V_生成_ランダム配列(160, p_シード: 40);
            using var l_インデックス = this.V_構築_インデックス(l_k長, l_正解);
            var l_先行リード = l_正解[..80];
            var l_後続リード = Util.V_逆相補(l_正解[80..]);
            var l_結果 = SuperReadJoiner.Get_合成配列(l_先行リード, l_後続リード, l_インデックス, l_k長);
            Assert.Equal(l_正解, l_結果);
        }

        /// <summary>
        /// 断片がリード長の 2 倍を下回るライブラリでは read1 と RC (read2) が重なる
        /// </summary>
        [Fact]
        public void Get_合成配列_ペアが重なるときは重なりから真のフラグメントを復元する()
        {
            const int l_k長 = 21;
            var l_正解 = V_生成_ランダム配列(225, p_シード: 20_260_909);
            using var l_インデックス = this.V_構築_インデックス(l_k長, l_正解);
            var l_先行リード = l_正解[..150];
            var l_後続リード = Util.V_逆相補(l_正解[75..225]);
            var l_結果 = SuperReadJoiner.Get_合成配列(l_先行リード, l_後続リード, l_インデックス, l_k長);
            Assert.Equal(l_正解, l_結果);
        }

        /// <summary>
        /// 重なりに許容範囲内の不一致が残っていると、繋いだ配列の継ぎ目にはどのリードにも無い k-mer が生まれる
        /// </summary>
        [Fact]
        public void Get_合成配列_継ぎ目に未観測のkmerができる重なりは棄却する()
        {
            const int l_k長 = 21;
            var l_正解 = V_生成_ランダム配列(225, p_シード: 20_260_910);
            using var l_インデックス = this.V_構築_インデックス(l_k長, l_正解);
            var l_文字 = l_正解[..150].ToCharArray();
            l_文字[145] = l_文字[145] == 'A' ? 'C' : 'A';
            var l_先行リード = new string(l_文字);
            var l_後続リード = Util.V_逆相補(l_正解[75..225]);
            Assert.Null(SuperReadJoiner.Get_合成配列(l_先行リード, l_後続リード, l_インデックス, l_k長));
        }

        /// <summary>
        /// 断片が read1 に収まっている (アダプタ読み抜け) 場合は、繋いでも長さが伸びないので重なりでは統合しない
        /// </summary>
        [Fact]
        public void Get_合成配列_断片がリードより短いときは重なりで統合しない()
        {
            const int l_k長 = 21;
            var l_正解 = V_生成_ランダム配列(120, p_シード: 20_260_911);
            using var l_インデックス = this.V_構築_インデックス(l_k長, l_正解);
            var l_先行リード = l_正解;
            var l_後続リード = Util.V_逆相補(l_正解);
            Assert.Null(SuperReadJoiner.Get_合成配列(l_先行リード, l_後続リード, l_インデックス, l_k長));
        }

        /// <summary>
        /// 重なりが最小長に満たないときは、偶然の一致と区別できないので繋がない
        /// </summary>
        [Fact]
        public void Get_合成配列_重なりが最小長未満のときは統合しない()
        {
            const int l_k長 = 121;
            var l_正解 = V_生成_ランダム配列(280, p_シード: 20_260_912);
            var l_先行リード = l_正解[..150];
            var l_後続リード = Util.V_逆相補(l_正解[140..280]);
            using var l_インデックス = this.V_構築_インデックス(l_k長, l_正解);
            Assert.Null(SuperReadJoiner.Get_合成配列(l_先行リード, l_後続リード, l_インデックス, l_k長));
        }

        /// <summary>
        /// 反復配列の中では、周期のぶんだけずれた位置も同じくらい良く合う
        /// </summary>
        [Fact]
        public void Get_合成配列_複数のオフセットで同程度に合う重なりは統合しない()
        {
            const int l_k長 = 21;
            var l_単位 = V_生成_ランダム配列(30, p_シード: 20_260_918);
            var l_左 = V_生成_ランダム配列(40, p_シード: 20_260_919);
            var l_右 = V_生成_ランダム配列(30, p_シード: 20_260_920);
            var l_正解 = l_左 + string.Concat(Enumerable.Repeat(l_単位, 5)) + l_右;
            using var l_インデックス = this.V_構築_インデックス(l_k長, l_正解);
            var l_先行リード = l_正解[..150];
            var l_後続リード = Util.V_逆相補(l_正解[70..220]);
            var (_, l_重なりで結合したか, l_曖昧で捨てた数) = SuperReadJoiner.Get_合成配列_内訳つき(l_先行リード, l_後続リード, l_インデックス, l_k長, null);
            Assert.False(l_重なりで結合したか);
            Assert.Equal(1, l_曖昧で捨てた数);
        }

        /// <summary>
        /// 最小重なり長ちょうどに近い短い重なりでも統合する
        /// </summary>
        [Fact]
        public void Get_合成配列_短い重なりでも統合する()
        {
            const int l_k長 = 121;
            var l_正解 = V_生成_ランダム配列(260, p_シード: 20_260_921);
            var l_先行リード = l_正解[..150];
            var l_後続リード = Util.V_逆相補(l_正解[110..260]);
            using var l_インデックス = this.V_構築_インデックス(l_k長, l_正解);
            Assert.Equal(l_正解, SuperReadJoiner.Get_合成配列(l_先行リード, l_後続リード, l_インデックス, l_k長));
        }

        /// <summary>
        /// read1 と RC (read2) が k 塩基以上重なっているペアは、反復を回り込んで目標へ届く経路があっても橋渡ししない
        /// </summary>
        [Fact]
        public void Get_合成配列_重なっているペアは反復を回り込む経路で橋渡ししない()
        {
            const int l_k長 = 21;
            var l_正解 = V_生成_ランダム配列(260, p_シード: 20_260_930);
            var l_先行リード = l_正解[..150];
            var l_後続リード = Util.V_逆相補(l_正解[110..260]);
            var l_回り込み = l_先行リード[^l_k長..] + V_生成_ランダム配列(30, p_シード: 20_260_931) + l_正解[110..(110 + l_k長)];
            using var l_インデックス = this.V_構築_インデックス(l_k長, l_正解, l_回り込み);
            Assert.Equal(l_正解, SuperReadJoiner.Get_合成配列(l_先行リード, l_後続リード, l_インデックス, l_k長));
        }

        /// <summary>
        /// 断片長の窓から外れた位置で合う重なりは採らない
        /// </summary>
        [Fact]
        public void Get_合成配列_断片長の窓の外では統合しない()
        {
            const int l_k長 = 21;
            var l_正解 = V_生成_ランダム配列(260, p_シード: 20_260_940);
            var l_先行リード = l_正解[..150];
            var l_後続リード = Util.V_逆相補(l_正解[110..260]);
            using var l_インデックス = this.V_構築_インデックス(l_k長, l_正解);
            Assert.Equal(l_正解, SuperReadJoiner.Get_合成配列_内訳つき(l_先行リード, l_後続リード, l_インデックス, l_k長, null, 240, 280).A_配列);
            Assert.NotEqual(l_正解, SuperReadJoiner.Get_合成配列_内訳つき(l_先行リード, l_後続リード, l_インデックス, l_k長, null, 100, 200).A_配列);
        }

        /// <summary>
        /// 列で返す口は、リストで返す口と同じ合成リードを同じ順に返し、最後まで列挙したあとで同じ内訳を入れる
        /// </summary>
        [Fact]
        public void Get_合成リード列_リストで返すときと同じ中身と内訳()
        {
            const int l_k長 = 21;
            var l_ゲノム = V_生成_ランダム配列(3_000, p_シード: 20_261_215);
            using var l_インデックス = this.V_構築_インデックス(l_k長, l_ゲノム);
            var l_乱数 = new Random(7);
            var l_R1パス = Path.Combine(this._作業ディレクトリ, "r1.fq");
            var l_R2パス = Path.Combine(this._作業ディレクトリ, "r2.fq");
            using (var l_R1 = new StreamWriter(l_R1パス))
            using (var l_R2 = new StreamWriter(l_R2パス))
            {
                for (var i = 0; i < 60; i++)
                {
                    // 断片長 180〜260、リード長 80。橋渡しで繋がるペアと、重なりで繋がるペアが混ざる
                    var l_断片長 = l_乱数.Next(150, 261);
                    var l_開始 = l_乱数.Next(0, l_ゲノム.Length - l_断片長);
                    var l_断片 = l_ゲノム.Substring(l_開始, l_断片長);
                    l_R1.WriteLine($"@p{i}/1\n{l_断片[..80]}\n+\n{new string('I', 80)}");
                    l_R2.WriteLine($"@p{i}/2\n{Util.V_逆相補(l_断片[^80..])}\n+\n{new string('I', 80)}");
                }
            }

            var l_リスト = SuperReadJoiner.Get_合成リード(l_R1パス, l_R2パス, l_インデックス, l_k長, out var l_リストの内訳);
            var l_集計 = new SuperReadJoiner.統計の集計();
            var l_列 = SuperReadJoiner.Get_合成リード列(l_R1パス, l_R2パス, l_インデックス, l_k長, l_集計);
            Assert.Equal(0, l_集計.A_統計.A_総ペア数);
            var l_列の中身 = l_列.ToList();
            Assert.NotEmpty(l_リスト);
            Assert.Equal(l_リスト.Select(x => x.A_配列), l_列の中身.Select(x => x.A_配列));
            Assert.Equal(l_リスト.Select(x => string.Join(',', x.A_カバレッジ)), l_列の中身.Select(x => string.Join(',', x.A_カバレッジ)));
            Assert.Equal(l_リストの内訳, l_集計.A_統計);
            Assert.Equal(60, l_集計.A_統計.A_総ペア数);
        }

        /// <summary>
        /// R1 と R2 の本数が違えば、短いほうに合わせずに例外にする (束の途中で違うときと、束の境目ちょうどで片方が尽きるとき)
        /// </summary>
        /// <param name="p_本数1">R1 の本数</param>
        /// <param name="p_本数2">R2 の本数</param>
        [Theory]
        [InlineData(3, 2)]
        [InlineData(2, 3)]
        [InlineData(SuperReadJoiner.C_バッチサイズ, SuperReadJoiner.C_バッチサイズ + 1)]
        public void Get_合成リード列_本数が違えば例外にする(int p_本数1, int p_本数2)
        {
            const int l_k長 = 21;
            var l_ゲノム = V_生成_ランダム配列(200, p_シード: 5);
            using var l_インデックス = this.V_構築_インデックス(l_k長, l_ゲノム);
            var l_R1パス = Path.Combine(this._作業ディレクトリ, "r1.fq");
            var l_R2パス = Path.Combine(this._作業ディレクトリ, "r2.fq");
            var l_リード = $"@p\n{l_ゲノム[..40]}\n+\n{new string('I', 40)}\n";
            File.WriteAllText(l_R1パス, string.Concat(Enumerable.Repeat(l_リード, p_本数1)));
            File.WriteAllText(l_R2パス, string.Concat(Enumerable.Repeat(l_リード, p_本数2)));
            var l_例外 = Assert.Throws<InvalidDataException>(() => SuperReadJoiner.Get_合成リード列(l_R1パス, l_R2パス, l_インデックス, l_k長, new SuperReadJoiner.統計の集計()).Count());
            Assert.Contains(Math.Min(p_本数1, p_本数2).ToString("N0", System.Globalization.CultureInfo.InvariantCulture), l_例外.Message);
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 種を決めた乱数から塩基配列を作る
        /// </summary>
        /// <param name="p_長さ">作る長さ</param>
        /// <param name="p_シード">乱数の種</param>
        /// <returns>塩基配列</returns>
        private static string V_生成_ランダム配列(int p_長さ, int p_シード)
        {
            var l_乱数 = new Random(p_シード);
            return string.Concat(Enumerable.Range(0, p_長さ).Select(_ => Consts.塩基文字[l_乱数.Next(4)]));
        }

        /// <summary>
        /// 与えた配列から信頼できる k-mer 集合を組み立てる
        /// </summary>
        /// <param name="p_k長">k 長</param>
        /// <param name="p_配列群">元になる配列</param>
        /// <returns>信頼できる k-mer 集合</returns>
        private TrustedKmerIndex V_構築_インデックス(int p_k長, params string[] p_配列群)
        {
            ConfigurationManager.A_実行時引数 = new Parameters
            {
                A_k長 = p_k長,
                A_スレッド数 = 1
            };
            var l_インデックス = new TrustedKmerIndex(this._作業ディレクトリ, ConfigurationManager.A_実行時引数.A_k長);
            foreach (var l_配列 in p_配列群)
            {
                var l_塩基列 = l_配列.Select(Util.Get_塩基ID).ToArray();
                for (var i = 0; i + p_k長 <= l_塩基列.Length; i++)
                {
                    for (var l_回 = 0; l_回 < 3; l_回++)
                    {
                        l_インデックス.V_登録(l_塩基列.AsSpan(i, p_k長));
                    }
                }
            }

            _ = l_インデックス.V_カットオフ(p_カットオフ: 2UL);
            return l_インデックス;
        }

        #endregion
    }
}
