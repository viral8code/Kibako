using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Kibako.Models.Foundation;
using Kibako.Utilities;

namespace Kibako.Cores.Pipeline
{
    /// <summary>
    /// 工程の入力と出力の一致をハッシュで確認する
    /// </summary>
    internal static class StageCheckpoint
    {
        #region 定数

        /// <summary>
        /// 工程記録の拡張子
        /// </summary>
        private const string C_記録の拡張子 = ".sha256";

        /// <summary>
        /// 書き込み途中の工程記録の拡張子
        /// </summary>
        private const string C_一時記録の拡張子 = ".sha256.tmp";

        /// <summary>
        /// 工程記録の項目区切り
        /// </summary>
        private const string C_項目区切り = "\n";

        /// <summary>
        /// 工程記録に添えるカットオフの行の見出し
        /// </summary>
        private const string C_カットオフの見出し = "kmer_cutoff=";

        #endregion

        #region 公開メソッド

        /// <summary>
        /// 設定と入力内容から工程の識別値を作る
        /// </summary>
        /// <param name="p_引数">工程開始時の設定</param>
        /// <returns>工程の識別値</returns>
        public static string Get_入力署名(Parameters p_引数)
        {
            var l_設定 = p_引数.Get_複製();
            l_設定.A_Is再開 = false;
            l_設定.A_Is準備のみ = false;
            var l_入力の識別 = string.Join(C_項目区切り, l_設定.A_ライブラリ群.Select(x => Get_保存済み記録(x.A_順リード) ?? (Get_ハッシュ(x.A_順リード) + C_項目区切り + Get_ハッシュ(x.A_逆リード))));
            var l_本文 = typeof(StageCheckpoint).Assembly.ManifestModule.ModuleVersionId + C_項目区切り + l_設定 + C_項目区切り + l_入力の識別;
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(l_本文)));
        }

        /// <summary>
        /// その出力を作った工程の記録を返す
        /// </summary>
        /// <param name="p_出力">工程の主出力</param>
        /// <returns>記録の中身、無ければ null</returns>
        public static string? Get_保存済み記録(string? p_出力)
        {
            return !string.IsNullOrWhiteSpace(p_出力) && File.Exists(p_出力 + C_記録の拡張子) ? File.ReadAllText(p_出力 + C_記録の拡張子) : null;
        }

        /// <summary>
        /// ファイルの内容を識別する
        /// </summary>
        /// <param name="p_パス">入力パス、空なら入力なし</param>
        /// <returns>SHA-256 値または空文字列</returns>
        public static string Get_ハッシュ(string? p_パス)
        {
            if (string.IsNullOrWhiteSpace(p_パス))
            {
                return string.Empty;
            }

            using var l_入力 = 中間データ置き場.Get_読込ストリーム(p_パス);
            return Convert.ToHexString(SHA256.HashData(l_入力));
        }

        /// <summary>
        /// 完了記録が現在の入力と出力に一致するか調べる
        /// </summary>
        /// <param name="p_署名">入力署名</param>
        /// <param name="p_出力">工程の主出力</param>
        /// <param name="p_対出力">対になる出力</param>
        /// <returns>完全に一致すれば true</returns>
        public static bool Is再利用可能(string p_署名, string p_出力, string? p_対出力)
        {
            if (Get_保存済み記録(p_出力) is not { } l_記録 || !File.Exists(p_出力) || (p_対出力 is not null && !File.Exists(p_対出力)))
            {
                return false;
            }

            var l_照合部 = p_署名 + C_項目区切り + Get_ハッシュ(p_出力) + C_項目区切り + Get_ハッシュ(p_対出力);
            return l_記録 == l_照合部 || l_記録.StartsWith(l_照合部 + C_項目区切り + C_カットオフの見出し, StringComparison.Ordinal);
        }

        /// <summary>
        /// 工程の記録に添えた k-mer カットオフを返す
        /// </summary>
        /// <param name="p_出力">工程の主出力</param>
        /// <returns>その工程を終えた時点のカットオフ、記録に無ければ null</returns>
        public static ulong? Get_保存済みカットオフ(string p_出力)
        {
            var l_行 = Get_保存済み記録(p_出力)?.Split(C_項目区切り).FirstOrDefault(x => x.StartsWith(C_カットオフの見出し, StringComparison.Ordinal));
            return l_行 is not null && ulong.TryParse(l_行.AsSpan(C_カットオフの見出し.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var l_カットオフ) && l_カットオフ > 0UL ? l_カットオフ : null;
        }

        /// <summary>
        /// 出力が完成した工程の検証情報を最後に保存する
        /// </summary>
        /// <param name="p_署名">入力署名</param>
        /// <param name="p_出力">工程の主出力</param>
        /// <param name="p_対出力">対になる出力</param>
        /// <param name="p_カットオフ">再開時に戻す k-mer カットオフ、工程が決めないなら null</param>
        public static void V_保存(string p_署名, string p_出力, string? p_対出力, ulong? p_カットオフ = null)
        {
            var l_一時パス = p_出力 + C_一時記録の拡張子;
            var l_カットオフの行 = p_カットオフ is { } l_カットオフ ? C_項目区切り + C_カットオフの見出し + l_カットオフ.ToString(CultureInfo.InvariantCulture) : string.Empty;
            File.WriteAllText(l_一時パス, p_署名 + C_項目区切り + Get_ハッシュ(p_出力) + C_項目区切り + Get_ハッシュ(p_対出力) + l_カットオフの行);
            File.Move(l_一時パス, p_出力 + C_記録の拡張子, overwrite: true);
        }

        #endregion
    }
}
