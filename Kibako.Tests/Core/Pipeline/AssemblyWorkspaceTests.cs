using Kibako.Cores.Pipeline;

namespace Kibako.Tests.Core
{
    /// <summary>
    /// 作業ディレクトリの中間ファイルの削除 (gzip で置いたリードを含む) の検証
    /// </summary>
    public class AssemblyWorkspaceTests : IDisposable
    {
        #region 定数

        /// <summary>
        /// 項目 kibako assembly workspace tests
        /// </summary>
        private const string C_項目_kibako_assembly_workspace_tests = "kibako_assembly_workspace_tests_";

        /// <summary>
        /// GUID 書式
        /// </summary>
        private const string C_GUID書式 = "N";

        /// <summary>
        /// 圧縮した訂正済みリード 1 側のファイル名
        /// </summary>
        private const string C_ファイル名_corrected_1_fq_gz = "corrected.1.fq.gz";

        /// <summary>
        /// 圧縮した訂正済みリード 2 側のチェックサムのファイル名
        /// </summary>
        private const string C_ファイル名_corrected_2_fq_gz_sha256 = "corrected.2.fq.gz.sha256";

        /// <summary>
        /// 中間ファイルではない FASTA のファイル名 (残るべき)
        /// </summary>
        private const string C_ファイル名_corrected_1_fasta = "corrected.1.fasta";

        #endregion

        #region 内部変数

        /// <summary>
        /// 作業用ディレクトリ
        /// </summary>
        private readonly string _作業ディレクトリ;

        #endregion

        #region コンストラクタ

        /// <summary>
        /// 検証用の作業ディレクトリを用意する
        /// </summary>
        public AssemblyWorkspaceTests()
        {
            this._作業ディレクトリ = Path.Combine(Path.GetTempPath(), C_項目_kibako_assembly_workspace_tests + Guid.NewGuid().ToString(C_GUID書式));
            _ = Directory.CreateDirectory(this._作業ディレクトリ);
        }

        #endregion

        #region 公開メソッド

        /// <summary>
        /// gzip の訂正済みリードとそのチェックサムは削除され、中間ファイルでない FASTA は残る
        /// </summary>
        [Fact]
        public void V_削除_中間ファイル_gzipの訂正済みリードとsha256を消し_fastaは残す()
        {
            File.WriteAllText(Path.Combine(this._作業ディレクトリ, C_ファイル名_corrected_1_fq_gz), "gz");
            File.WriteAllText(Path.Combine(this._作業ディレクトリ, C_ファイル名_corrected_2_fq_gz_sha256), "sha");
            File.WriteAllText(Path.Combine(this._作業ディレクトリ, C_ファイル名_corrected_1_fasta), ">x");

            AssemblyWorkspace.V_削除_中間ファイル(this._作業ディレクトリ);

            var l_残り = Directory.EnumerateFiles(this._作業ディレクトリ).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToList();
            Assert.Equal([C_ファイル名_corrected_1_fasta], l_残り);
        }

        /// <summary>
        /// 作業ディレクトリを片付ける
        /// </summary>
        public void Dispose()
        {
            if (Directory.Exists(this._作業ディレクトリ))
            {
                Directory.Delete(this._作業ディレクトリ, recursive: true);
            }

            GC.SuppressFinalize(this);
        }

        #endregion
    }
}
