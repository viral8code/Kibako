using Kibako.Commons;
using Kibako.Core;
using Kibako.Cores.Evidence;
using Kibako.Models.Foundation;
using Kibako.Models.UnitigBuilding;

namespace Kibako.Tests.Core
{
    /// <summary>
    /// ContigMaker.FindDominantUnitig が返す LastMatchEndOffset が、「read 内での位置」ではなく「unitig 内での正しい位置」を指すことを直接検証する
    /// </summary>
    public class ContigMakerFindDominantUnitigTests : IDisposable
    {
        #region 定数

        /// <summary>
        /// 項目 kibako contigmaker tests
        /// </summary>
        private const string C_項目_kibako_contigmaker_tests = "kibako_contigmaker_tests_";

        /// <summary>
        /// GUID 書式
        /// </summary>
        private const string C_GUID書式 = "N";

        /// <summary>
        /// ファイル名 unitigs fasta
        /// </summary>
        private const string C_ファイル名_unitigs_fasta = "unitigs.fasta";

        /// <summary>
        /// 検証に使う唯一の unitig
        /// </summary>
        private const string C_unitig配列 = "TTTCCTCATGCAATTCAAAACCATGTCCGTAATGTAGGCGAAATAGTAAACCATTTTACGGAGGATACCAAATTCCTCCTTATTCAGGACCTAACCTGAG";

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
        public ContigMakerFindDominantUnitigTests()
        {
            this._作業ディレクトリ = Path.Combine(Path.GetTempPath(), C_項目_kibako_contigmaker_tests + Guid.NewGuid().ToString(C_GUID書式));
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
        /// 順鎖一致では read の長さではなく unitig 内での終端位置が返る
        /// </summary>
        [Fact]
        public void V_代表unitig_順鎖一致はunitig内座標の終端位置を返す()
        {
            var l_contig構築 = this.Get_contig構築_単一unitig(p_k長: 8);
            var l_read = C_unitig配列.Substring(40, 30);
            var l_ヒット = l_contig構築.Get_代表Unitig(l_read);
            Assert.Equal(1, l_ヒット.A_unitigID);
            Assert.Equal(70, l_ヒット.A_最終一致終端位置);
            Assert.Equal(C_unitig配列.Length, l_ヒット.A_unitig長);
        }

        /// <summary>
        /// 逆相補一致では unitig を逆向きに見た座標系での終端位置が返る
        /// </summary>
        [Fact]
        public void V_代表unitig_逆相補一致は逆向きunitig座標の終端位置を返す()
        {
            var l_contig構築 = this.Get_contig構築_単一unitig(p_k長: 8);
            var l_read = Util.V_逆相補(C_unitig配列.Substring(40, 30));
            var l_ヒット = l_contig構築.Get_代表Unitig(l_read);
            Assert.Equal(-1, l_ヒット.A_unitigID);
            Assert.Equal(60, l_ヒット.A_最終一致終端位置);
        }

        /// <summary>
        /// unitig の末尾ちょうどで一致すると終端位置が unitig の全長になる
        /// </summary>
        [Fact]
        public void V_代表unitig_unitig末尾での一致は終端位置がunitig全長になる()
        {
            var l_contig構築 = this.Get_contig構築_単一unitig(p_k長: 8);
            var l_read = C_unitig配列[^20..];
            var l_ヒット = l_contig構築.Get_代表Unitig(l_read);
            Assert.Equal(1, l_ヒット.A_unitigID);
            Assert.Equal(C_unitig配列.Length, l_ヒット.A_最終一致終端位置);
            Assert.Equal(0, l_ヒット.A_末尾までの残り長);
        }

        /// <summary>
        /// k-mer の辞書を放したあとは、unitig 1 本の中の 30 塩基のリードでもどの unitig にも当たらない (放す前は unitig 1 に当たる)
        /// </summary>
        [Fact]
        public void V_解放_kmer辞書_放したあとはどのunitigにも当たらない()
        {
            var l_contig構築 = this.Get_contig構築_単一unitig(p_k長: 8);
            var l_read = C_unitig配列.Substring(40, 30);
            Assert.Equal(1, l_contig構築.Get_代表Unitig(l_read).A_unitigID);

            l_contig構築.V_解放_kmer辞書();

            Assert.Equal(代表Unitigヒット.C_ヒットなし, l_contig構築.Get_代表Unitig(l_read));
        }

        /// <summary>
        /// 反復をほどいて足した写しも、長さを配列の一覧から取り、元の unitig と同じ条件で比べる: 長さがどれも 2,000 の分岐元 (頂点 2) から、元の unitig (頂点 4) と、一覧の末尾に足した写し (頂点 6) へ辺が出る。<br/>
        /// 見込まれる本数はどちらも同じなので、支持の多いほうが首位になり、比の合計に占める割合は支持の割合と一致する。分岐元の側が写し (頂点 6) でも、比は 0 にならない
        /// </summary>
        /// <param name="p_分岐元">分岐元の頂点</param>
        /// <param name="p_行き先1">1 つ目の行き先</param>
        /// <param name="p_行き先2">2 つ目の行き先</param>
        /// <param name="p_支持1">1 つ目の行き先の支持の本数</param>
        /// <param name="p_支持2">2 つ目の行き先の支持の本数</param>
        /// <param name="p_期待">首位になる行き先</param>
        /// <param name="p_期待の割合">首位の比が合計に占める割合</param>
        [Theory]
        [InlineData(2, 4, 6, 5UL, 15UL, 6, 0.75D)]
        [InlineData(2, 4, 6, 15UL, 5UL, 4, 0.75D)]
        [InlineData(6, 2, 4, 2UL, 8UL, 4, 0.8D)]
        public void Get_首位の行き先_写しも元のunitigと同じ条件で比べる(int p_分岐元, int p_行き先1, int p_行き先2, ulong p_支持1, ulong p_支持2, int p_期待, double p_期待の割合)
        {
            var l_配列 = new string('A', 2_000);
            string[] l_unitig配列 = [string.Empty, string.Empty, l_配列, l_配列, l_配列, l_配列, l_配列, l_配列];
            var l_較正器 = 証拠較正器.Get_較正器([.. Enumerable.Range(0, 200).Select(x => 250 + (x % 100))], p_リード長: 100, [2_000L, 2_000L]);
            Assert.True(l_較正器.A_Is使用可能);
            Dictionary<(int, int), ulong> l_支持 = new()
            {
                [(p_分岐元, p_行き先1)] = p_支持1,
                [(p_分岐元, p_行き先2)] = p_支持2
            };

            var l_首位 = ContigMaker.Get_首位の行き先(p_分岐元, [p_行き先1, p_行き先2], l_支持, l_較正器, l_unitig配列);

            Assert.Equal(p_期待, l_首位.A_行き先);
            Assert.Equal(Math.Max(p_支持1, p_支持2), l_首位.A_生本数);
            Assert.Equal(p_期待の割合, l_首位.A_正規化 / l_首位.A_正規化合計, 9);
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// unitig 1 本だけを持つ contig 構築を組み立てる
        /// </summary>
        /// <param name="p_k長">k 長</param>
        /// <returns>組み立てた contig 構築</returns>
        private ContigMaker Get_contig構築_単一unitig(int p_k長)
        {
            ConfigurationManager.A_実行時引数 = new Parameters
            {
                A_k長 = p_k長,
                A_スレッド数 = 1
            };
            var l_unitigパス = Path.Combine(this._作業ディレクトリ, C_ファイル名_unitigs_fasta);
            File.WriteAllText(l_unitigパス, $">1\n{C_unitig配列}\n");
            return new ContigMaker(l_unitigパス);
        }

        #endregion
    }
}
