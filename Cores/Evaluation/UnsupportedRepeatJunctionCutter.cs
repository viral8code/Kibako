using System.Globalization;
using Kibako.Commons;
using Kibako.Models.Evaluation;
using Kibako.Models.Foundation;

namespace Kibako.Cores.Evaluation
{
    /// <summary>
    /// 最終配列のうち、継ぎ目をまたぐ r-mer がリードに無く (リードの裏付けが無く)、しかも継ぎ目の配列がリードの中で別の前後関係にも出てくる (反復の) 所で配列を切る<br/>
    /// 薄い所で、反復の (k-1)-mer の重なりだけを頼りに別の写しや別の種へ渡った継ぎ目を外す
    /// </summary>
    internal static class UnsupportedRepeatJunctionCutter
    {
        #region 定数

        /// <summary>
        /// 継ぎ目のまわりでリードを集める錨の長さ
        /// </summary>
        internal const int C_錨長 = 20;

        /// <summary>
        /// 錨の左右それぞれで、リードと配列を比べる長さ
        /// </summary>
        internal const int C_見る長さ = 12;

        /// <summary>
        /// 錨の左右どちらかで、この数以上の塩基が違うリードを、別の前後関係のリードとみる
        /// </summary>
        internal const int C_外れとみる違いの数 = 3;

        /// <summary>
        /// 錨の位置ごとの別の前後関係のリードの数の最大が、この数以上なら切る
        /// </summary>
        internal const int C_切る外れのリード数 = 3;

        /// <summary>
        /// 1 バッチあたりのリード数
        /// </summary>
        private const int C_照合バッチサイズ = 20_000;

        /// <summary>
        /// 片の名前の区切り
        /// </summary>
        private const string C_項目_片の区切り = "_";

        /// <summary>
        /// 環状の目印 (名前の末尾)
        /// </summary>
        private const string C_項目_環状の目印 = "_" + Consts.環状の目印;

        /// <summary>
        /// ギャップの文字 (AGP で N の連続を数えるのと同じ)
        /// </summary>
        private const char C_ギャップ文字 = 'N';

        /// <summary>
        /// 錨の 2 bit 値の有効ビット
        /// </summary>
        private const ulong C_錨のマスク = (1UL << (2 * C_錨長)) - 1UL;

        #endregion

        #region 公開メソッド

        /// <summary>
        /// 配列群を、裏付けの無い反復の継ぎ目で切る<br/>
        /// 切る区間の r-mer の始まりが p0〜p1 (0 始まり) なら、左の片を [0, p0+r-1)、右の片を [p1+1, 終わり) にする (どちらの片にも裏付けの無い r-mer が残らない最大の片)
        /// </summary>
        /// <param name="p_配列群">配列の ID と配列</param>
        /// <param name="p_リード列">リードの列を返す処理 (2 回呼ぶ)</param>
        /// <param name="p_r長">裏付けを問う r-mer の長さ</param>
        /// <param name="p_最短の片長">これより短い片は落とす</param>
        /// <param name="p_統計">切った結果の統計</param>
        /// <returns>(片の ID, 片の配列, 元の配列の ID, 元の配列の上での片の始まり (0 始まり))</returns>
        public static List<(string A_ID, string A_配列, string A_元のID, int A_元の始まり)> Get_切った配列群(IReadOnlyList<(string A_ID, string A_配列)> p_配列群, Func<IEnumerable<string>> p_リード列, int p_r長, int p_最短の片長, out 反復の継ぎ目を切った統計 p_統計)
        {
            var l_区間群 = ReadSupportChecker.Get_検査結果(p_配列群, p_リード列(), p_r長)?.A_区間 ?? [];
            int[] l_外れ = l_区間群.Count == 0 ? [] : Get_外れのリード数の最大(p_配列群, l_区間群, p_リード列());
            Dictionary<string, List<支持のない区間>> l_切る所 = new(StringComparer.Ordinal);
            for (var i = 0; i < l_区間群.Count; i++)
            {
                if (l_外れ[i] < C_切る外れのリード数)
                {
                    continue;
                }

                var l_区間 = l_区間群[i];
                if (!l_切る所.TryGetValue(l_区間.A_配列ID, out var l_一覧))
                {
                    l_一覧 = [];
                    l_切る所[l_区間.A_配列ID] = l_一覧;
                }

                l_一覧.Add(l_区間);
                Logger.V_出力(メッセージID.裏付けの無い反復の継ぎ目で切った所, l_区間.A_配列ID, l_区間.A_開始, l_区間.A_終了, l_外れ[i]);
            }

            List<(string A_ID, string A_配列, string A_元のID, int A_元の始まり)> l_結果 = [];
            var l_落とした片の数 = 0;
            var l_落とした長さ = 0L;
            foreach (var (l_ID, l_配列) in p_配列群)
            {
                if (!l_切る所.TryGetValue(l_ID, out var l_一覧))
                {
                    l_結果.Add((l_ID, l_配列, l_ID, 0));
                    continue;
                }

                var l_名前 = l_ID.Split(' ', 2)[0].Replace(C_項目_環状の目印, string.Empty, StringComparison.OrdinalIgnoreCase);
                var l_番号 = 1;
                foreach (var (l_始まり, l_終わり) in Get_片の範囲群(l_配列.Length, l_一覧, p_r長))
                {
                    if (l_終わり - l_始まり < p_最短の片長)
                    {
                        l_落とした片の数++;
                        l_落とした長さ += Math.Max(0, l_終わり - l_始まり);
                        continue;
                    }

                    l_結果.Add((l_名前 + C_項目_片の区切り + l_番号.ToString(CultureInfo.InvariantCulture), l_配列[l_始まり..l_終わり], l_ID, l_始まり));
                    l_番号++;
                }
            }

            p_統計 = new 反復の継ぎ目を切った統計(l_区間群.Count, l_切る所.Sum(x => x.Value.Count), l_切る所.Count, l_落とした片の数, l_落とした長さ);
            return l_結果;
        }

        /// <summary>
        /// 配列を切る区間群で切ったときの片の範囲 (始まり, 終わり、0 始まりで終わりを含まない)
        /// </summary>
        /// <param name="p_長さ">配列の長さ</param>
        /// <param name="p_区間群">切る区間 (1 始まり、区間は裏付けの無い r-mer の覆う範囲)</param>
        /// <param name="p_r長">r-mer の長さ</param>
        /// <returns>片の範囲 (長さ 0 以下の片は含まない)</returns>
        internal static List<(int A_始まり, int A_終わり)> Get_片の範囲群(int p_長さ, IReadOnlyList<支持のない区間> p_区間群, int p_r長)
        {
            List<(int A_始まり, int A_終わり)> l_範囲群 = [];
            var l_始まり = 0;
            foreach (var l_区間 in p_区間群.OrderBy(x => x.A_開始))
            {
                var l_最初 = l_区間.A_開始 - 1;
                var l_最後 = l_区間.A_終了 - p_r長;
                var l_左の終わり = l_最初 + p_r長 - 1;
                if (l_左の終わり > l_始まり)
                {
                    l_範囲群.Add((l_始まり, l_左の終わり));
                }

                l_始まり = l_最後 + 1;
            }

            if (p_長さ > l_始まり)
            {
                l_範囲群.Add((l_始まり, p_長さ));
            }

            return l_範囲群;
        }

        /// <summary>
        /// 元の配列の長さ不明のギャップの番号 (N の連続の 0 始まりの番号、AGP の数え方と同じ) を、片の中の番号に直す<br/>
        /// 片の境目は N の連続の途中に来ない (切る所の r-mer は N を含まない) ものとする
        /// </summary>
        /// <param name="p_元の配列">元の配列</param>
        /// <param name="p_元の番号群">元の配列の長さ不明のギャップの番号</param>
        /// <param name="p_始まり">片の始まり (0 始まり)</param>
        /// <param name="p_長さ">片の長さ</param>
        /// <returns>片の中の長さ不明のギャップの番号</returns>
        public static HashSet<int> Get_片の長さ不明の番号(string p_元の配列, IReadOnlySet<int> p_元の番号群, int p_始まり, int p_長さ)
        {
            HashSet<int> l_番号群 = [];
            var l_元の番号 = -1;
            var l_片の番号 = -1;
            for (var i = 0; i < p_元の配列.Length && i < p_始まり + p_長さ; i++)
            {
                if (p_元の配列[i] != C_ギャップ文字 || (i > 0 && p_元の配列[i - 1] == C_ギャップ文字))
                {
                    continue;
                }

                l_元の番号++;
                if (i < p_始まり)
                {
                    continue;
                }

                l_片の番号++;
                if (p_元の番号群.Contains(l_元の番号))
                {
                    _ = l_番号群.Add(l_片の番号);
                }
            }

            return l_番号群;
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 区間ごとに、錨の位置ごとの別の前後関係のリードの数を数え、その最大を返す
        /// </summary>
        /// <param name="p_配列群">配列の ID と配列</param>
        /// <param name="p_区間群">裏付けの無い区間</param>
        /// <param name="p_リード列">リードの列</param>
        /// <returns>区間ごとの、別の前後関係のリードの数の最大</returns>
        internal static int[] Get_外れのリード数の最大(IReadOnlyList<(string A_ID, string A_配列)> p_配列群, IReadOnlyList<支持のない区間> p_区間群, IEnumerable<string> p_リード列)
        {
            Dictionary<string, string> l_配列 = new(StringComparer.Ordinal);
            foreach (var (l_ID, l_塩基列) in p_配列群)
            {
                l_配列[l_ID] = l_塩基列;
            }

            List<(int A_区間, string A_配列, int A_位置)> l_錨群 = [];
            Dictionary<ulong, List<(int A_錨, bool A_Is逆)>> l_表 = [];
            for (var i = 0; i < p_区間群.Count; i++)
            {
                var l_区間 = p_区間群[i];
                if (!l_配列.TryGetValue(l_区間.A_配列ID, out var l_塩基列))
                {
                    continue;
                }

                var l_範囲の終わり = Math.Min(l_塩基列.Length, l_区間.A_終了 + 1);
                for (var p = Math.Max(0, l_区間.A_開始 - 2); p + C_錨長 <= l_範囲の終わり; p++)
                {
                    if (!Is成功_2bit値(l_塩基列.AsSpan(p, C_錨長), out var l_順, out var l_逆))
                    {
                        continue;
                    }

                    var l_錨 = l_錨群.Count;
                    l_錨群.Add((i, l_塩基列, p));
                    V_追加(l_表, l_順, (l_錨, false));
                    V_追加(l_表, l_逆, (l_錨, true));
                }
            }

            var l_外れ数 = new int[l_錨群.Count];
            if (l_錨群.Count > 0)
            {
                var l_スレッド数 = Math.Max(1, ConfigurationManager.A_実行時引数.A_スレッド数);
                var l_バッチ = new string[C_照合バッチサイズ];
                var l_件数 = 0;
                foreach (var l_リード in p_リード列)
                {
                    l_バッチ[l_件数++] = l_リード;
                    if (l_件数 == C_照合バッチサイズ)
                    {
                        V_数える_外れ(l_表, l_錨群, l_外れ数, l_バッチ, l_件数, l_スレッド数);
                        l_件数 = 0;
                    }
                }

                if (l_件数 > 0)
                {
                    V_数える_外れ(l_表, l_錨群, l_外れ数, l_バッチ, l_件数, l_スレッド数);
                }
            }

            var l_最大 = new int[p_区間群.Count];
            for (var a = 0; a < l_錨群.Count; a++)
            {
                var l_区間 = l_錨群[a].A_区間;
                l_最大[l_区間] = Math.Max(l_最大[l_区間], l_外れ数[a]);
            }

            return l_最大;
        }

        /// <summary>
        /// バッチに溜めたリードを並列に錨と照らし、別の前後関係のリードを錨ごとに数える
        /// </summary>
        /// <param name="p_表">錨の 2 bit 値から (錨の番号, 逆相補か) への表</param>
        /// <param name="p_錨群">錨の (区間, 配列, 位置)</param>
        /// <param name="p_外れ数">錨ごとの別の前後関係のリードの数</param>
        /// <param name="p_バッチ">リードを溜めた配列</param>
        /// <param name="p_件数">溜まっている件数</param>
        /// <param name="p_スレッド数">並列度</param>
        private static void V_数える_外れ(Dictionary<ulong, List<(int A_錨, bool A_Is逆)>> p_表, List<(int A_区間, string A_配列, int A_位置)> p_錨群, int[] p_外れ数, string[] p_バッチ, int p_件数, int p_スレッド数)
        {
            _ = Parallel.For(0, p_件数, new ParallelOptions { MaxDegreeOfParallelism = p_スレッド数 }, i =>
            {
                var l_リード = p_バッチ[i];
                List<int>? l_数えた錨 = null;
                var l_値 = 0UL;
                var l_連続 = 0;
                for (var p = 0; p < l_リード.Length; p++)
                {
                    var l_塩基 = Get_2bit値(l_リード[p]);
                    if (l_塩基 < 0)
                    {
                        l_連続 = 0;
                        continue;
                    }

                    l_値 = ((l_値 << 2) | (uint)l_塩基) & C_錨のマスク;
                    if (++l_連続 < C_錨長 || !p_表.TryGetValue(l_値, out var l_当たり))
                    {
                        continue;
                    }

                    var l_始まり = p - C_錨長 + 1;
                    foreach (var (l_錨, l_Is逆) in l_当たり)
                    {
                        l_数えた錨 ??= [];
                        if (l_数えた錨.Contains(l_錨))
                        {
                            continue;
                        }

                        l_数えた錨.Add(l_錨);
                        var (_, l_配列, l_位置) = p_錨群[l_錨];
                        if (Is別の前後関係(l_リード, l_始まり, l_Is逆, l_配列, l_位置))
                        {
                            _ = Interlocked.Increment(ref p_外れ数[l_錨]);
                        }
                    }
                }
            });
        }

        /// <summary>
        /// 錨を含むリードを錨の位置で配列に重ね、錨の左右どちらかで違う塩基が多いかを判定する<br/>
        /// 左右それぞれ、リードと配列の両方に見る長さの塩基があるときだけ比べる
        /// </summary>
        /// <param name="p_リード">リード</param>
        /// <param name="p_リードの始まり">リードの上で、錨 (逆相補で当たったときは錨の逆相補) が始まる位置</param>
        /// <param name="p_Is逆">リードに錨の逆相補が当たったか</param>
        /// <param name="p_配列">錨のある配列</param>
        /// <param name="p_位置">配列の上の錨の位置</param>
        /// <returns>左右どちらかで、外れとみる数以上の塩基が違えば true</returns>
        internal static bool Is別の前後関係(string p_リード, int p_リードの始まり, bool p_Is逆, string p_配列, int p_位置)
        {
            var l_リードの前 = p_Is逆 ? p_リード.Length - p_リードの始まり - C_錨長 : p_リードの始まり;
            var l_リードの後 = p_リード.Length - l_リードの前 - C_錨長;
            if (l_リードの前 >= C_見る長さ && p_位置 >= C_見る長さ && Get_違う数(p_リード, p_リードの始まり, p_Is逆, p_配列, p_位置, -C_見る長さ) >= C_外れとみる違いの数)
            {
                return true;
            }

            return l_リードの後 >= C_見る長さ && p_位置 + C_錨長 + C_見る長さ <= p_配列.Length && Get_違う数(p_リード, p_リードの始まり, p_Is逆, p_配列, p_位置, C_錨長) >= C_外れとみる違いの数;
        }

        /// <summary>
        /// 錨の位置から p_ずれ だけ離れた所から見る長さの塩基を、配列の向きでリードと配列で比べ、違う数を返す
        /// </summary>
        /// <param name="p_リード">リード</param>
        /// <param name="p_リードの始まり">リードの上の当たった位置</param>
        /// <param name="p_Is逆">リードに錨の逆相補が当たったか</param>
        /// <param name="p_配列">配列</param>
        /// <param name="p_位置">配列の上の錨の位置</param>
        /// <param name="p_ずれ">錨の始まりから見る所の始まりまでのずれ (左なら -見る長さ、右なら錨長)</param>
        /// <returns>違う塩基の数</returns>
        private static int Get_違う数(string p_リード, int p_リードの始まり, bool p_Is逆, string p_配列, int p_位置, int p_ずれ)
        {
            var l_違う数 = 0;
            for (var j = 0; j < C_見る長さ; j++)
            {
                var l_配列の位置 = p_位置 + p_ずれ + j;
                char l_リードの塩基;
                if (p_Is逆)
                {
                    // 配列の向きのリード (リードの逆相補) の x 番目は、リードの (長さ - 1 - x) 番目の相補
                    var l_配列の向きでの位置 = p_リード.Length - p_リードの始まり - C_錨長 + p_ずれ + j;
                    l_リードの塩基 = Get_相補(p_リード[p_リード.Length - 1 - l_配列の向きでの位置]);
                }
                else
                {
                    l_リードの塩基 = char.ToUpperInvariant(p_リード[p_リードの始まり + p_ずれ + j]);
                }

                if (l_リードの塩基 != char.ToUpperInvariant(p_配列[l_配列の位置]))
                {
                    l_違う数++;
                }
            }

            return l_違う数;
        }

        /// <summary>
        /// 表へ値を足す
        /// </summary>
        /// <param name="p_表">表</param>
        /// <param name="p_キー">2 bit 値</param>
        /// <param name="p_値">錨の番号と向き</param>
        private static void V_追加(Dictionary<ulong, List<(int A_錨, bool A_Is逆)>> p_表, ulong p_キー, (int A_錨, bool A_Is逆) p_値)
        {
            if (!p_表.TryGetValue(p_キー, out var l_一覧))
            {
                l_一覧 = [];
                p_表[p_キー] = l_一覧;
            }

            l_一覧.Add(p_値);
        }

        /// <summary>
        /// 錨の長さの配列の 2 bit 値 (順鎖と逆相補) を求める
        /// </summary>
        /// <param name="p_配列">錨の長さの配列</param>
        /// <param name="p_順">順鎖の値</param>
        /// <param name="p_逆">逆相補の値</param>
        /// <returns>A・C・G・T だけなら true</returns>
        private static bool Is成功_2bit値(ReadOnlySpan<char> p_配列, out ulong p_順, out ulong p_逆)
        {
            p_順 = 0UL;
            p_逆 = 0UL;
            for (var i = 0; i < p_配列.Length; i++)
            {
                var l_塩基 = Get_2bit値(p_配列[i]);
                if (l_塩基 < 0)
                {
                    return false;
                }

                p_順 = (p_順 << 2) | (uint)l_塩基;
                p_逆 |= (ulong)(3 - l_塩基) << (2 * i);
            }

            return true;
        }

        /// <summary>
        /// 塩基の 2 bit 値 (A=0、C=1、G=2、T=3)
        /// </summary>
        /// <param name="p_塩基">塩基</param>
        /// <returns>2 bit 値、A・C・G・T のほかは -1</returns>
        private static int Get_2bit値(char p_塩基)
        {
            return p_塩基 switch
            {
                'A' or 'a' => 0,
                'C' or 'c' => 1,
                'G' or 'g' => 2,
                'T' or 't' => 3,
                _ => -1,
            };
        }

        /// <summary>
        /// 塩基の相補 (大文字)
        /// </summary>
        /// <param name="p_塩基">塩基</param>
        /// <returns>相補の塩基、A・C・G・T のほかは N</returns>
        private static char Get_相補(char p_塩基)
        {
            return p_塩基 switch
            {
                'A' or 'a' => 'T',
                'C' or 'c' => 'G',
                'G' or 'g' => 'C',
                'T' or 't' => 'A',
                _ => 'N',
            };
        }

        #endregion
    }
}
