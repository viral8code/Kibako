using System.Text.RegularExpressions;
using Kibako.Commons;

namespace Kibako.Tests.Common
{
    /// <summary>
    /// 版の読み取り (Kibako.csproj の Version)
    /// </summary>
    public class VersionInfoTests
    {
        #region 公開メソッド

        /// <summary>
        /// 版は「数.数.数」の形で、ビルドの印 (+ の後ろ) を含まない
        /// </summary>
        [Fact]
        public void V_版は3つの数の形()
        {
            Assert.Matches(new Regex(@"^\d+\.\d+\.\d+$"), VersionInfo.A_バージョン);
        }

        /// <summary>
        /// ヘルプの概要に版が出る
        /// </summary>
        [Fact]
        public void V_概要に版が出る()
        {
            Assert.Contains(VersionInfo.A_バージョン, HelpText.Get_概要());
        }

        #endregion
    }
}
