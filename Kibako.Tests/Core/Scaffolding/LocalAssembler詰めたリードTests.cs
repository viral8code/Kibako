using Kibako.Cores.Scaffolding;

namespace Kibako.Tests.Core
{
    /// <summary>
    /// 局所アセンブリへ集めたリードを 4 ビットに詰めて持つ形が、元の文字列とペアの ID をそのまま戻すことの検証
    /// </summary>
    public class LocalAssembler詰めたリードTests
    {
        #region 公開メソッド

        /// <summary>
        /// A・C・G・T・N だけのリードは、長さの偶奇によらず元の文字列に戻る
        /// </summary>
        /// <param name="p_配列">リードの配列</param>
        [Theory]
        [InlineData("")]
        [InlineData("A")]
        [InlineData("AC")]
        [InlineData("ACGTN")]
        [InlineData("NNNNACGTTGCA")]
        [InlineData("TTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTT")]
        public void Get_配列_詰められる文字は元に戻る(string p_配列)
        {
            var l_詰めた = new LocalAssembler.詰めたリード(p_配列, "pair1");
            Assert.Equal(p_配列, l_詰めた.Get_配列());
            Assert.Equal("pair1", l_詰めた.A_ペアID);
        }

        /// <summary>
        /// A・C・G・T・N 以外の文字 (小文字や曖昧な塩基) を含むリードは、文字列のまま持って元に戻る
        /// </summary>
        /// <param name="p_配列">リードの配列</param>
        [Theory]
        [InlineData("acgt")]
        [InlineData("ACGRT")]
        [InlineData("ACG-T")]
        public void Get_配列_詰められない文字を含むリードもそのまま戻る(string p_配列)
        {
            var l_詰めた = new LocalAssembler.詰めたリード(p_配列, string.Empty);
            Assert.Equal(p_配列, l_詰めた.Get_配列());
            Assert.Equal(string.Empty, l_詰めた.A_ペアID);
        }

        /// <summary>
        /// 乱数で作った長いリードも、文字ごとに同じに戻る
        /// </summary>
        [Fact]
        public void Get_配列_乱数のリードも元に戻る()
        {
            var l_乱数 = new Random(20_261_215);
            for (var n = 0; n < 200; n++)
            {
                var l_配列 = new string([.. Enumerable.Range(0, l_乱数.Next(1, 302)).Select(_ => "ACGTN"[l_乱数.Next(5)])]);
                Assert.Equal(l_配列, new LocalAssembler.詰めたリード(l_配列, string.Empty).Get_配列());
            }
        }

        #endregion
    }
}
