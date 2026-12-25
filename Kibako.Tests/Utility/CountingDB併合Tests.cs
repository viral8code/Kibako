using Kibako.Commons;
using Kibako.Models.Foundation;
using Kibako.Utilities;

namespace Kibako.Tests.Utility
{
    /// <summary>
    /// 予算を小さくして何度も吐き出させても、併合した結果が素朴に数えた結果と一致することの検証
    /// </summary>
    [Collection(中間データ置き場の集まり.C_名前)]
    public class CountingDB併合Tests : IDisposable
    {
        #region 定数

        /// <summary>
        /// 項目 kibako countingdb merge
        /// </summary>
        private const string C_項目_kibako_countingdb_merge = "kibako_countingdb_merge_";

        /// <summary>
        /// GUID 書式
        /// </summary>
        private const string C_GUID書式 = "N";

        /// <summary>
        /// 項目 1M
        /// </summary>
        private const string C_項目_1M = "1M";

        #endregion

        #region 内部変数

        /// <summary>
        /// 作業ディレクトリ
        /// </summary>
        private readonly string _作業ディレクトリ = Path.Combine(Path.GetTempPath(), C_項目_kibako_countingdb_merge + Guid.NewGuid().ToString(C_GUID書式));

        /// <summary>
        /// 元の設定
        /// </summary>
        private readonly Parameters _元の設定 = ConfigurationManager.A_実行時引数;

        #endregion

        #region コンストラクタ

        /// <summary>
        /// CountingDB 併合 Tests
        /// </summary>
        public CountingDB併合Tests()
        {
            _ = Directory.CreateDirectory(this._作業ディレクトリ);
        }

        #endregion

        #region 公開メソッド

        /// <summary>
        /// Dispose
        /// </summary>
        public void Dispose()
        {
            ConfigurationManager.A_実行時引数 = this._元の設定;
            Directory.Delete(this._作業ディレクトリ, true);
        }

        /// <summary>
        /// 何度吐き出しても素朴な数え上げと一致する
        /// </summary>
        /// <param name="p_k長"></param>
        /// <param name="p_シャード数">予算を分け合う数 (多いほど 1 回にためる件数が減り、吐き出すファイルが増える)</param>
        [Theory]
        [InlineData(21, 1)]
        [InlineData(45, 1)]
        [InlineData(99, 1)]
        [InlineData(21, 16)]
        [InlineData(45, 16)]
        [InlineData(99, 16)]
        public void V_何度吐き出しても素朴な数え上げと一致する(int p_k長, int p_シャード数)
        {
            ConfigurationManager.A_実行時引数 = new Parameters
            {
                A_k長 = p_k長,
                A_スレッド数 = 1,
                A_メモリ予算 = C_項目_1M
            };
            var l_乱数 = new Random(p_k長);
            var l_期待 = new Dictionary<(UInt128, UInt128), ulong>();
            var l_ビット数 = 2 * p_k長;
            using var l_数え = new CountingDB(this._作業ディレクトリ, ConfigurationManager.A_実行時引数.A_k長, p_シャード数);
            for (var i = 0; i < 60_000; i++)
            {
                var l_種 = (ulong)l_乱数.Next(20_000);
                var l_下位 = (UInt128)(l_種 * 0x9E37_79B9_7F4A_7C15UL) | ((UInt128)l_種 << 64);
                var l_上位 = l_ビット数 > 128 ? (UInt128)l_種 : 0;
                if (l_ビット数 < 128)
                {
                    l_下位 &= ((UInt128)1 << l_ビット数) - 1;
                }

                if (l_ビット数 > 128)
                {
                    l_上位 &= ((UInt128)1 << (l_ビット数 - 128)) - 1;
                }

                l_数え.V_登録_値((l_上位, l_下位));
                l_期待[(l_上位, l_下位)] = l_期待.GetValueOrDefault((l_上位, l_下位)) + 1UL;
            }

            if (p_シャード数 > 1)
            {
                Assert.True(Directory.GetFiles(this._作業ディレクトリ).Length > 32, "1 回の併合に収まらない数のファイルができていない");
            }

            var l_パス = l_数え.Get_統合ファイル();
            Assert.Equal([l_パス], Directory.GetFiles(this._作業ディレクトリ));
            var l_パック長 = (p_k長 + 3) / 4;
            var l_バイト列 = new byte[l_パック長];
            var l_件目 = 0;
            using var l_読み込み = new エントリ読み込み(File.OpenRead(l_パス), l_パック長);
            foreach (var (l_値, l_出現回数) in l_期待.OrderBy(static x => x.Key))
            {
                Assert.True(l_読み込み.Has項目, $"{l_件目} 件目が無い");
                CountingDB.V_変換_パック済みバイト列(l_値, p_k長, l_バイト列);
                Assert.True(l_読み込み.A_キー.SequenceEqual(l_バイト列), $"{l_件目} 件目の k-mer が違う");
                Assert.Equal(l_出現回数, l_読み込み.A_出現回数);
                l_読み込み.V_進む();
                l_件目++;
            }

            Assert.False(l_読み込み.Has項目);
        }

        /// <summary>
        /// 書いた件を読み戻すと、出現回数の桁数や、読み込みのバッファの切れ目によらず同じになる
        /// </summary>
        /// <param name="p_パック長"></param>
        [Theory]
        [InlineData(1)]
        [InlineData(6)]
        [InlineData(8)]
        [InlineData(24)]
        public void V_書いた件を読み戻すと同じになる(int p_パック長)
        {
            ulong[] l_回数群 = [1UL, 127UL, 128UL, 16_383UL, 16_384UL, uint.MaxValue, ulong.MaxValue];
            var l_乱数 = new Random(p_パック長);
            var l_期待 = Enumerable.Range(0, 100_000).Select(i =>
            {
                var l_キー = new byte[p_パック長];
                l_乱数.NextBytes(l_キー);
                return (A_キー: l_キー, A_回数: l_回数群[i % l_回数群.Length]);
            }).ToArray();
            var l_パス = Path.Combine(this._作業ディレクトリ, "entries");
            using (var l_書き込み = new エントリ書き込み(File.Create(l_パス), p_パック長))
            {
                foreach (var (l_キー, l_回数) in l_期待)
                {
                    l_書き込み.V_書く(l_キー, l_回数);
                }
            }

            using var l_読み込み = new エントリ読み込み(File.OpenRead(l_パス), p_パック長);
            foreach (var (l_キー, l_回数) in l_期待)
            {
                Assert.True(l_読み込み.Has項目);
                Assert.True(l_読み込み.A_キー.SequenceEqual(l_キー));
                Assert.Equal(l_回数, l_読み込み.A_出現回数);
                l_読み込み.V_進む();
            }

            Assert.False(l_読み込み.Has項目);
        }

        /// <summary>
        /// 件の途中で終わっているファイルは、残りを黙って捨てずに例外にする
        /// </summary>
        [Theory]
        [InlineData(new byte[] { 1, 2, 3 })]
        [InlineData(new byte[] { 1, 2, 3, 4, 0x80 })]
        [InlineData(new byte[] { 1, 2, 3, 4, 5, 1, 2 })]
        public void V_件の途中で終わるファイルは例外にする(byte[] p_中身)
        {
            _ = Assert.Throws<InvalidDataException>(() =>
            {
                using var l_読み込み = new エントリ読み込み(new MemoryStream(p_中身), 4);
                while (l_読み込み.Has項目)
                {
                    l_読み込み.V_進む();
                }
            });
        }

        #endregion
    }
}
