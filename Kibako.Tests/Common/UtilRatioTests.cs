using System.Globalization;
using Kibako.Commons;

namespace Kibako.Tests.Common
{
    /// <summary>
    /// 割合と閾値の比べ方
    /// </summary>
    public class UtilRatioTests
    {
        #region 公開メソッド

        /// <summary>
        /// 閾値のすぐ隣の double は閾値ちょうどとみなす
        /// </summary>
        /// <param name="p_閾値">閾値</param>
        [Theory]
        [InlineData("0.5")]
        [InlineData("0.7")]
        [InlineData("0.8")]
        [InlineData("0.95")]
        [InlineData("1")]
        public void Is割合が閾値以上_計算誤差だけ下回る割合は閾値以上とみなす(string p_閾値)
        {
            var l_閾値 = decimal.Parse(p_閾値, CultureInfo.InvariantCulture);
            var l_割合 = double.Parse(p_閾値, CultureInfo.InvariantCulture);
            Assert.True(Util.Is割合が閾値以上(Math.BitDecrement(l_割合), l_閾値));
            Assert.True(Util.Is割合が閾値以上(l_割合, l_閾値));
            Assert.True(Util.Is割合が閾値以上(Math.BitIncrement(l_割合), l_閾値));
        }

        /// <summary>
        /// 計算誤差より大きく下回る割合は閾値に届かない
        /// </summary>
        /// <param name="p_割合">割合</param>
        [Theory]
        [InlineData(0D)]
        [InlineData(0.75D)]
        [InlineData(0.7999999D)]
        [InlineData(0.7999999999999D)]
        public void Is割合が閾値以上_誤差より大きく下回る割合は閾値未満になる(double p_割合)
        {
            Assert.False(Util.Is割合が閾値以上(p_割合, 0.8M));
        }

        #endregion
    }
}
