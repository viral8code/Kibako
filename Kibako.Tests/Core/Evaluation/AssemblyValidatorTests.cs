using Kibako.Commons;
using Kibako.Cores.Evaluation;
using Kibako.Core;
using Kibako.IO;
using Kibako.Models.Foundation;
using Kibako.Utilities;

namespace Kibako.Tests.Core
{
    /// <summary>
    /// 信頼できる k-mer の取りこぼしを数える自己検査の検証
    /// </summary>
    public class AssemblyValidatorTests : IDisposable
    {
        #region 定数

        /// <summary>
        /// 項目 kibako validator tests
        /// </summary>
        private const string C_項目_kibako_validator_tests = "kibako_validator_tests_";

        /// <summary>
        /// GUID 書式
        /// </summary>
        private const string C_GUID書式 = "N";

        /// <summary>
        /// ファイル名 perfect fasta
        /// </summary>
        private const string C_ファイル名_perfect_fasta = "perfect.fasta";

        /// <summary>
        /// ファイル名 truncated fasta
        /// </summary>
        private const string C_ファイル名_truncated_fasta = "truncated.fasta";

        /// <summary>
        /// 項目 truncated assembly should report missing k mers
        /// </summary>
        private const string C_項目_truncated_assembly_should_report_missing_k_mers = "truncated assembly should report missing k-mers";

        /// <summary>
        /// ファイル名 duplicated fasta
        /// </summary>
        private const string C_ファイル名_duplicated_fasta = "duplicated.fasta";

        /// <summary>
        /// ファイル名 revcomp fasta
        /// </summary>
        private const string C_ファイル名_revcomp_fasta = "revcomp.fasta";

        /// <summary>
        /// ファイル名 gap fasta
        /// </summary>
        private const string C_ファイル名_gap_fasta = "gap.fasta";

        /// <summary>
        /// この検証で使う k 長
        /// </summary>
        private const int C_k長 = 21;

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
        public AssemblyValidatorTests()
        {
            this._作業ディレクトリ = Path.Combine(Path.GetTempPath(), C_項目_kibako_validator_tests + Guid.NewGuid().ToString(C_GUID書式));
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
        /// 入力を過不足なく再現したアセンブリは取りこぼしを報告しないことを確かめる
        /// </summary>
        [Fact]
        public void V_入力を過不足なく再現したアセンブリは取りこぼしを報告しない()
        {
            var l_正解 = V_乱数配列(600, p_シード: 101);
            using var l_インデックス = this.V_構築_索引(p_深さ: 20, l_正解);
            var l_パス = this.V_書き出し_Fasta(C_ファイル名_perfect_fasta, l_正解);
            var l_結果 = AssemblyValidator.Get_検査結果(l_パス, l_インデックス, C_k長);
            Assert.Equal(580L, l_結果.A_信頼kmer数);
            Assert.Equal(0L, l_結果.A_取りこぼし数);
        }

        /// <summary>
        /// 配列の後半を欠いたアセンブリは取りこぼした kmer を報告することを確かめる
        /// </summary>
        [Fact]
        public void V_配列の後半を欠いたアセンブリは取りこぼしたkmerを報告する()
        {
            var l_正解 = V_乱数配列(600, p_シード: 102);
            using var l_インデックス = this.V_構築_索引(p_深さ: 20, l_正解);
            var l_パス = this.V_書き出し_Fasta(C_ファイル名_truncated_fasta, l_正解[..300]);
            var l_結果 = AssemblyValidator.Get_検査結果(l_パス, l_インデックス, C_k長);
            Assert.True(l_結果.A_取りこぼし数 > 0L, C_項目_truncated_assembly_should_report_missing_k_mers);
            Assert.Equal(580 - 280, l_結果.A_取りこぼし数);
            Assert.InRange(l_結果.A_取りこぼし率, 45D, 55D);
        }

        /// <summary>
        /// 同じ配列を 2 回出力しても、取りこぼしは増えも減りもしないことを確かめる
        /// </summary>
        [Fact]
        public void V_同じ配列を2回出力しても取りこぼしは0のまま()
        {
            var l_正解 = V_乱数配列(600, p_シード: 103);
            using var l_インデックス = this.V_構築_索引(p_深さ: 20, l_正解);
            var l_パス = this.V_書き出し_Fasta(C_ファイル名_duplicated_fasta, l_正解, l_正解);
            var l_結果 = AssemblyValidator.Get_検査結果(l_パス, l_インデックス, C_k長);
            Assert.Equal(0L, l_結果.A_取りこぼし数);
        }

        /// <summary>
        /// 逆相補で出力されていても同じ配列とみなされること (正規化の確認) を確かめる
        /// </summary>
        [Fact]
        public void V_逆相補で出力しても同じ配列とみなされる()
        {
            var l_正解 = V_乱数配列(600, p_シード: 104);
            using var l_インデックス = this.V_構築_索引(p_深さ: 20, l_正解);
            var l_パス = this.V_書き出し_Fasta(C_ファイル名_revcomp_fasta, Util.V_逆相補(l_正解));
            var l_結果 = AssemblyValidator.Get_検査結果(l_パス, l_インデックス, C_k長);
            Assert.Equal(0L, l_結果.A_取りこぼし数);
        }

        /// <summary>
        /// N をまたぐ k-mer はアセンブリに現れたとみなさないことを確かめる
        /// </summary>
        [Fact]
        public void V_Nをまたぐkmerは取りこぼしとして数える()
        {
            var l_正解 = V_乱数配列(600, p_シード: 105);
            using var l_インデックス = this.V_構築_索引(p_深さ: 20, l_正解);
            var l_パス = this.V_書き出し_Fasta(C_ファイル名_gap_fasta, l_正解[..300] + "N" + l_正解[301..]);
            var l_結果 = AssemblyValidator.Get_検査結果(l_パス, l_インデックス, C_k長);
            Assert.Equal(C_k長, l_結果.A_取りこぼし数);
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 種を決めた乱数から塩基配列を作る
        /// </summary>
        /// <param name="p_長さ">作る長さ</param>
        /// <param name="p_シード">乱数の種</param>
        /// <returns>塩基配列</returns>
        private static string V_乱数配列(int p_長さ, int p_シード)
        {
            var l_乱数生成器 = new Random(p_シード);
            return string.Concat(Enumerable.Range(0, p_長さ).Select(_ => Consts.塩基文字[l_乱数生成器.Next(4)]));
        }

        /// <summary>
        /// 与えた配列から信頼できる k-mer 集合を組み立てる
        /// </summary>
        /// <param name="p_深さ">登録する深さ</param>
        /// <param name="p_配列群">元になる配列</param>
        /// <returns>信頼できる k-mer 集合</returns>
        private TrustedKmerIndex V_構築_索引(int p_深さ, params string[] p_配列群)
        {
            ConfigurationManager.A_実行時引数 = new Parameters
            {
                A_k長 = C_k長,
                A_スレッド数 = 1
            };
            var l_インデックス = new TrustedKmerIndex(this._作業ディレクトリ, ConfigurationManager.A_実行時引数.A_k長);
            foreach (var l_配列 in p_配列群)
            {
                var l_バイト列 = l_配列.Select(Util.Get_塩基ID).ToArray();
                for (var i = 0; i + C_k長 <= l_バイト列.Length; i++)
                {
                    for (var l_反復回数 = 0; l_反復回数 < p_深さ; l_反復回数++)
                    {
                        l_インデックス.V_登録(l_バイト列.AsSpan(i, C_k長));
                    }
                }
            }

            _ = l_インデックス.V_カットオフ(p_カットオフ: 2UL);
            return l_インデックス;
        }

        /// <summary>
        /// 配列を FASTA として書き出す
        /// </summary>
        /// <param name="p_ファイル名">ファイル名</param>
        /// <param name="p_配列群">書き出す配列</param>
        /// <returns>書き出したパス</returns>
        private string V_書き出し_Fasta(string p_ファイル名, params string[] p_配列群)
        {
            var l_パス = Path.Combine(this._作業ディレクトリ, p_ファイル名);
            using var l_書き込み = new FastaWriter(l_パス);
            var l_ID = 1;
            foreach (var l_配列 in p_配列群)
            {
                l_書き込み.V_書き込み($"NODE{l_ID++}", l_配列);
            }

            return l_パス;
        }

        #endregion
    }
}
