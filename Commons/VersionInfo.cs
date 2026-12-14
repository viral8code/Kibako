using System.Reflection;

namespace Kibako.Commons
{
    /// <summary>
    /// Kibako の版<br/>
    /// 版は Kibako.csproj の Version だけに書き、ここではビルドでアセンブリに書かれた値を読む
    /// </summary>
    internal static class VersionInfo
    {
        #region プロパティ

        /// <summary>
        /// 版 (例: 0.1.0)
        /// </summary>
        public static string A_バージョン { get; } = Get_バージョン();

        #endregion

        #region 内部メソッド

        /// <summary>
        /// アセンブリの InformationalVersion を読む。後ろに付く「+ビルドの印」は除く
        /// </summary>
        /// <returns></returns>
        private static string Get_バージョン()
        {
            var l_アセンブリ = typeof(VersionInfo).Assembly;
            var l_版 = l_アセンブリ.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? l_アセンブリ.GetName().Version?.ToString(3) ?? "0.0.0";
            var l_印の位置 = l_版.IndexOf('+');
            return l_印の位置 < 0 ? l_版 : l_版[..l_印の位置];
        }

        #endregion
    }
}
