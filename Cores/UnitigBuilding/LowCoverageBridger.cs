using Kibako.Commons;
using Kibako.Models.Foundation;
using Kibako.Utilities;

namespace Kibako.Cores.UnitigBuilding
{
    /// <summary>
    /// カットオフ未満で控えた k-mer を辿って、信頼できる k-mer 集合の行き止まりを繋ぎ直す
    /// </summary>
    internal static class LowCoverageBridger
    {
        #region 定数

        /// <summary>
        /// 控えに残す出現回数の下限
        /// </summary>
        public const ulong C_控えの最小出現回数 = 2UL;

        /// <summary>
        /// ほかの入口のある配列へ合流する道の、出現回数の下限
        /// </summary>
        private const ulong C_合流の最小出現回数 = 3UL;

        /// <summary>
        /// 行き止まりの k-mer の出現回数に対して、続きに要求する出現回数の比
        /// </summary>
        private const double C_行き止まりに対する最小比 = 0.1D;

        /// <summary>
        /// 続きの候補が複数あるとき、最多の候補に要求する次点との比
        /// </summary>
        private const double C_優勢とみなす比 = 3D;

        /// <summary>
        /// 辿ってよい k-mer 数のリード長に対する倍率
        /// </summary>
        private const int C_歩数上限のリード長倍率 = 4;

        /// <summary>
        /// 架橋の道を表すログの項目
        /// </summary>
        private const string C_項目_架橋 = "bridge";

        /// <summary>
        /// 合流の道を表すログの項目
        /// </summary>
        private const string C_項目_合流 = "merge";

        #endregion

        #region 公開メソッド

        /// <summary>
        /// 行き止まりを架橋し、架橋できない行き止まりは既存の配列への合流か控えの k-mer での延長を試して、足した k-mer の数を返す
        /// </summary>
        /// <param name="p_kmerインデックス"></param>
        /// <param name="p_k長"></param>
        /// <param name="p_リード長"></param>
        /// <param name="p_延長下限">架橋できない行き止まりを伸ばす k-mer の出現回数の下限、0 なら伸ばさない</param>
        /// <param name="p_断片供給">断片 (ペアは R1 と R2 の組、シングルエンドは相方を空文字) を最初から流し直す関数、null なら断片数で確かめない</param>
        /// <param name="p_最小断片数">架橋と合流の道の k-mer それぞれに要る断片の数、1 以下なら確かめない</param>
        /// <returns></returns>
        public static int Get_架橋kmer数(TrustedKmerIndex p_kmerインデックス, int p_k長, int? p_リード長, ulong p_延長下限 = 0UL, Func<IEnumerable<(string A_順リード, string A_逆リード)>>? p_断片供給 = null, int p_最小断片数 = 1)
        {
            using var l_計測 = new StageTimer($"low-coverage-bridge k={p_k長}");
            if (p_kmerインデックス.A_控えkmer数 == 0)
            {
                return 0;
            }

            var l_スレッド数 = Math.Max(1, ConfigurationManager.A_実行時引数.A_スレッド数);
            var l_歩数上限 = C_歩数上限のリード長倍率 * Math.Max(p_リード長 ?? 0, p_k長);
            var l_行き止まり = p_kmerインデックス.Get_信頼kmer一覧().AsParallel().AsOrdered().WithDegreeOfParallelism(l_スレッド数).SelectMany(x => Get_行き止まりの向き(p_kmerインデックス, x)).ToList();
            var l_経路群 = l_行き止まり.AsParallel().AsOrdered().WithDegreeOfParallelism(l_スレッド数).Select(x => Get_架橋経路(p_kmerインデックス, x, p_k長, l_歩数上限)).Where(x => x is not null).Select(x => x!).ToList();
            l_経路群 = Get_断片で裏付けた経路群(l_経路群, p_k長, p_断片供給, p_最小断片数, l_スレッド数, C_項目_架橋);
            var l_追加数 = Get_追加数(p_kmerインデックス, l_経路群);
            Logger.V_出力(メッセージID.低カバレッジ架橋結果, l_経路群.Count, l_行き止まり.Count, l_追加数);
            var l_合流群 = l_行き止まり.AsParallel().AsOrdered().WithDegreeOfParallelism(l_スレッド数).Where(x => p_kmerインデックス.Get_出次数(x) == 0 && Is長い一本道の端(p_kmerインデックス, x, p_k長)).Select(x => Get_架橋経路(p_kmerインデックス, x, p_k長, l_歩数上限, true)).Where(x => x is not null).Select(x => x!).ToList();
            l_合流群 = Get_断片で裏付けた経路群(l_合流群, p_k長, p_断片供給, p_最小断片数, l_スレッド数, C_項目_合流);
            var l_合流の追加数 = Get_追加数(p_kmerインデックス, l_合流群);
            Logger.V_出力(メッセージID.行き止まりの合流結果, l_合流群.Count, l_合流の追加数);
            l_追加数 += l_合流の追加数;
            return p_延長下限 == 0UL ? l_追加数 : l_追加数 + Get_延長kmer数(p_kmerインデックス, l_行き止まり, p_k長, l_歩数上限, p_延長下限);
        }

        /// <summary>
        /// 行き止まりから控えの k-mer を辿り、信頼できる k-mer に合流するまでの経路を返す
        /// </summary>
        /// <param name="p_kmerインデックス"></param>
        /// <param name="p_行き止まり">出次数 0 の向きにした k-mer</param>
        /// <param name="p_k長"></param>
        /// <param name="p_歩数上限"></param>
        /// <param name="p_Is途中に入る">ほかの入口のある信頼できる k-mer に入る道も返すか、その代わり入る直前に控えの続きが無く、どの k-mer も下限以上の道に限る</param>
        /// <returns>足すべき k-mer と出現回数、合流できなければ null</returns>
        internal static List<(byte[] A_kmer, ulong A_出現回数)>? Get_架橋経路(TrustedKmerIndex p_kmerインデックス, byte[] p_行き止まり, int p_k長, int p_歩数上限, bool p_Is途中に入る = false)
        {
            var l_最小出現回数 = Math.Max(p_Is途中に入る ? C_合流の最小出現回数 : C_控えの最小出現回数, (ulong)Math.Ceiling(p_kmerインデックス.Get_カバレッジ(p_行き止まり) * C_行き止まりに対する最小比));
            var l_現在 = (byte[])p_行き止まり.Clone();
            var l_候補 = new byte[p_k長];
            List<(byte[] A_kmer, ulong A_出現回数)> l_経路 = [];
            HashSet<UInt128> l_通過済み = [];
            for (var l_歩数 = 0; l_歩数 < p_歩数上限; l_歩数++)
            {
                l_現在.AsSpan(1).CopyTo(l_候補);
                var l_続き = Get_続き(p_kmerインデックス, l_候補);
                if (l_続き.A_信頼数 > 0)
                {
                    l_候補[^1] = l_続き.A_信頼の塩基;
                    return l_続き.A_信頼数 == 1 && (p_Is途中に入る ? l_続き.A_最多 == 0UL : p_kmerインデックス.Get_入次数(l_候補) == 0) ? l_経路 : null;
                }

                if (l_続き.A_最多 < l_最小出現回数 || !Is優勢(l_続き.A_最多, l_続き.A_次点))
                {
                    return null;
                }

                l_候補[^1] = l_続き.A_最多の塩基;
                if (!l_通過済み.Add(KmerPacking.Get_正規化キー(l_候補)))
                {
                    return null;
                }

                l_経路.Add((l_候補.ToArray(), l_続き.A_最多));
                (l_現在, l_候補) = (l_候補, l_現在);
            }

            return null;
        }

        /// <summary>
        /// 行き止まりから控えの k-mer を、続きが一本に決まり、出現回数が下限以上のあいだ辿った経路を返す
        /// </summary>
        /// <param name="p_kmerインデックス"></param>
        /// <param name="p_行き止まり">出次数 0 の向きにした k-mer</param>
        /// <param name="p_k長"></param>
        /// <param name="p_歩数上限"></param>
        /// <param name="p_延長下限">辿る k-mer の出現回数の下限</param>
        /// <returns>足すべき k-mer と出現回数、信頼できる k-mer に出会うか輪になるなら空</returns>
        internal static List<(byte[] A_kmer, ulong A_出現回数)> Get_延長経路(TrustedKmerIndex p_kmerインデックス, byte[] p_行き止まり, int p_k長, int p_歩数上限, ulong p_延長下限)
        {
            var l_最小出現回数 = Math.Max(p_延長下限, (ulong)Math.Ceiling(p_kmerインデックス.Get_カバレッジ(p_行き止まり) * C_行き止まりに対する最小比));
            var l_現在 = (byte[])p_行き止まり.Clone();
            List<(byte[] A_kmer, ulong A_出現回数)> l_経路 = [];
            HashSet<UInt128> l_通過済み = [];
            while (l_経路.Count < p_歩数上限)
            {
                var l_候補 = new byte[p_k長];
                l_現在.AsSpan(1).CopyTo(l_候補);
                var l_続き = Get_続き(p_kmerインデックス, l_候補);
                if (l_続き.A_信頼数 > 0)
                {
                    return [];
                }

                if (l_続き.A_最多 < l_最小出現回数 || !Is優勢(l_続き.A_最多, l_続き.A_次点))
                {
                    break;
                }

                l_候補[^1] = l_続き.A_最多の塩基;
                if (!l_通過済み.Add(KmerPacking.Get_正規化キー(l_候補)))
                {
                    return [];
                }

                l_経路.Add((l_候補, l_続き.A_最多));
                l_現在 = l_候補;
            }

            return l_経路;
        }

        /// <summary>
        /// 各 k-mer を含む断片の数を数える<br/>
        /// 断片はペアの R1 と R2 の組 (シングルエンドは 1 本) で、1 つの断片の中で何回出ても、R1 と R2 の両方に出ても 1 と数える
        /// </summary>
        /// <param name="p_kmer群">数える k-mer (塩基 ID 列、どちらの向きでもよい)</param>
        /// <param name="p_k長"></param>
        /// <param name="p_断片群">断片 (シングルエンドは相方を空文字)</param>
        /// <param name="p_スレッド数"></param>
        /// <returns>正準形のキーごとの断片数を引く関数 (数えていない k-mer は 0)</returns>
        internal static Func<byte[], int> Get_断片数(IEnumerable<byte[]> p_kmer群, int p_k長, IEnumerable<(string A_順リード, string A_逆リード)> p_断片群, int p_スレッド数)
        {
            var l_記録 = Get_断片の記録(p_kmer群, p_k長, p_断片群, p_スレッド数, 1);
            return x => l_記録(x).A_断片数;
        }

        /// <summary>
        /// 各 k-mer を含む断片の数と、最初に見つけた断片の番号 (流した順、0 から) を記録する
        /// </summary>
        /// <param name="p_kmer群">数える k-mer (塩基 ID 列、どちらの向きでもよい)</param>
        /// <param name="p_k長"></param>
        /// <param name="p_断片群">断片 (シングルエンドは相方を空文字)</param>
        /// <param name="p_スレッド数"></param>
        /// <param name="p_番号を残す数">k-mer ごとに残す断片の番号の数</param>
        /// <returns>正準形のキーごとに、断片数と、見つけた順の断片の番号 (断片数と残す数の少ない方の個数) を引く関数</returns>
        internal static Func<byte[], (int A_断片数, long[] A_番号)> Get_断片の記録(IEnumerable<byte[]> p_kmer群, int p_k長, IEnumerable<(string A_順リード, string A_逆リード)> p_断片群, int p_スレッド数, int p_番号を残す数)
        {
            return p_k長 <= TrustedKmerIndex.C_パック値のk上限
                ? Get_断片の記録_キー別(p_kmer群, p_断片群, p_スレッド数, p_番号を残す数, x => TrustedKmerIndex.Get_正規形_値(x), V_窓を流す_パック(p_k長))
                : Get_断片の記録_キー別(p_kmer群, p_断片群, p_スレッド数, p_番号を残す数, x => KmerKey.Get_正規形(x), V_窓を流す_長い(p_k長));
        }

        /// <summary>
        /// 道の継ぎ目のどこも、下限以上の断片がまたいでいるか<br/>
        /// 道の k-mer が n 個あるとき、行き止まり側の信頼 k-mer にも合流先の信頼 k-mer にもまたがれない継ぎ目は、続く k - 1 個の道の k-mer だけがまたぐ。
        /// その k - 1 個 (n が k - 1 より短ければ n 個全部) の窓ごとに、どれかの k-mer を含む断片を合わせて数える。
        /// ライブラリのキメラ断片 1 つの継ぎ目では、継ぎ目をまたぐ k-mer がどれもその断片 1 つにしか無い
        /// </summary>
        /// <param name="p_記録">道の k-mer の順の、断片数と断片の番号 (下限 - 1 個まで)</param>
        /// <param name="p_k長"></param>
        /// <param name="p_最小断片数"></param>
        /// <returns></returns>
        internal static bool Is断片で裏付けた経路(IReadOnlyList<(int A_断片数, long[] A_番号)> p_記録, int p_k長, int p_最小断片数)
        {
            var l_n = p_記録.Count;
            if (l_n == 0 || p_最小断片数 <= 1)
            {
                return true;
            }

            var l_窓 = Math.Min(l_n, p_k長 - 1);
            var l_十分の累積 = new int[l_n + 1];
            for (var i = 0; i < l_n; i++)
            {
                l_十分の累積[i + 1] = l_十分の累積[i] + (p_記録[i].A_断片数 >= p_最小断片数 ? 1 : 0);
            }

            HashSet<long> l_断片 = [];
            for (var l_始 = 0; l_始 + l_窓 <= l_n; l_始++)
            {
                if (l_十分の累積[l_始 + l_窓] > l_十分の累積[l_始])
                {
                    continue;
                }

                l_断片.Clear();
                for (var i = l_始; i < l_始 + l_窓 && l_断片.Count < p_最小断片数; i++)
                {
                    l_断片.UnionWith(p_記録[i].A_番号);
                }

                if (l_断片.Count < p_最小断片数)
                {
                    return false;
                }
            }

            return true;
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 継ぎ目のどこも下限以上の断片がまたいでいる道だけを返す
        /// </summary>
        /// <param name="p_経路群">足そうとする道</param>
        /// <param name="p_k長"></param>
        /// <param name="p_断片供給">断片を最初から流し直す関数、null なら確かめない</param>
        /// <param name="p_最小断片数">1 以下なら確かめない</param>
        /// <param name="p_スレッド数"></param>
        /// <param name="p_種類">ログに出す道の種類</param>
        /// <returns></returns>
        private static List<List<(byte[] A_kmer, ulong A_出現回数)>> Get_断片で裏付けた経路群(List<List<(byte[] A_kmer, ulong A_出現回数)>> p_経路群, int p_k長, Func<IEnumerable<(string A_順リード, string A_逆リード)>>? p_断片供給, int p_最小断片数, int p_スレッド数, string p_種類)
        {
            if (p_最小断片数 <= 1 || p_断片供給 is null || p_経路群.All(x => x.Count == 0))
            {
                return p_経路群;
            }

            using var l_計測 = new StageTimer($"bridge-fragments k={p_k長} {p_種類}");
            var l_記録 = Get_断片の記録(p_経路群.SelectMany(x => x.Select(y => y.A_kmer)), p_k長, p_断片供給(), p_スレッド数, p_最小断片数 - 1);
            var l_残す = p_経路群.Where(x => Is断片で裏付けた経路([.. x.Select(y => l_記録(y.A_kmer))], p_k長, p_最小断片数)).ToList();
            var l_道のkmer数 = p_経路群.Sum(x => x.Count);
            var l_残したkmer数 = l_残す.Sum(x => x.Count);
            var l_全kmer十分 = p_経路群.Count(x => x.All(y => l_記録(y.A_kmer).A_断片数 >= p_最小断片数));
            Logger.V_出力_そのまま(FormattableString.Invariant($"[Bridge] fragment support ({p_種類}, k={p_k長}, min {p_最小断片数} fragments across each junction): kept {l_残す.Count:N0} of {p_経路群.Count:N0} path(s), {l_残したkmer数:N0} of {l_道のkmer数:N0} k-mer(s); {l_全kmer十分:N0} path(s) have every k-mer in {p_最小断片数}+ fragments"));
            return l_残す;
        }

        /// <summary>
        /// 正準形のキーの型ごとに、断片数と断片の番号を記録する
        /// </summary>
        /// <typeparam name="TKey">正準形のキー</typeparam>
        /// <param name="p_kmer群"></param>
        /// <param name="p_断片群"></param>
        /// <param name="p_スレッド数"></param>
        /// <param name="p_番号を残す数"></param>
        /// <param name="p_正規形">塩基 ID 列から正準形のキーを作る</param>
        /// <param name="p_窓">リードの窓の正準形のキーを順に流す関数</param>
        /// <returns></returns>
        private static Func<byte[], (int A_断片数, long[] A_番号)> Get_断片の記録_キー別<TKey>(IEnumerable<byte[]> p_kmer群, IEnumerable<(string A_順リード, string A_逆リード)> p_断片群, int p_スレッド数, int p_番号を残す数, Func<byte[], TKey> p_正規形, Func<string, IEnumerable<TKey>> p_窓)
            where TKey : notnull
        {
            Dictionary<TKey, int> l_番号 = [];
            foreach (var l_kmer in p_kmer群)
            {
                _ = l_番号.TryAdd(p_正規形(l_kmer), l_番号.Count);
            }

            var l_残す数 = Math.Max(0, p_番号を残す数);
            var l_数 = new int[l_番号.Count];
            var l_断片番号 = new long[l_番号.Count * l_残す数];
            if (l_番号.Count > 0)
            {
                ReadPipeline.V_実行(p_スレッド数, p_スレッド数 * 256, p_断片群.Select((x, i) => (A_断片: x, A_番号: (long)i)), (l_項目, _) =>
                {
                    List<int>? l_当たり = null;
                    foreach (var l_リード in new[] { l_項目.A_断片.A_順リード, l_項目.A_断片.A_逆リード })
                    {
                        foreach (var l_キー in p_窓(l_リード))
                        {
                            if (l_番号.TryGetValue(l_キー, out var l_i) && !(l_当たり ??= []).Contains(l_i))
                            {
                                l_当たり.Add(l_i);
                            }
                        }
                    }

                    foreach (var l_i in l_当たり ?? [])
                    {
                        // 1 つの断片は 1 つの k-mer を 1 回しか数えないので、増やした後の値ごとに書く場所が 1 つに決まる
                        var l_何番目 = Interlocked.Increment(ref l_数[l_i]);
                        if (l_何番目 <= l_残す数)
                        {
                            l_断片番号[(l_i * l_残す数) + l_何番目 - 1] = l_項目.A_番号;
                        }
                    }
                });
            }

            return x =>
            {
                if (!l_番号.TryGetValue(p_正規形(x), out var l_i))
                {
                    return (0, []);
                }

                var l_個数 = Math.Min(l_数[l_i], l_残す数);
                return (l_数[l_i], l_断片番号.AsSpan(l_i * l_残す数, l_個数).ToArray());
            };
        }

        /// <summary>
        /// k &lt;= 128 のリードの窓の正準形を、パック値で順に流す関数を作る (曖昧塩基を含む窓は飛ばす)
        /// </summary>
        /// <param name="p_k長"></param>
        /// <returns></returns>
        internal static Func<string, IEnumerable<(UInt128 A_上位, UInt128 A_下位)>> V_窓を流す_パック(int p_k長)
        {
            return x => Get_窓_パック(x, p_k長);
        }

        /// <summary>
        /// k &lt;= 128 のリードの窓の正準形を順に返す
        /// </summary>
        /// <param name="p_リード"></param>
        /// <param name="p_k長"></param>
        /// <returns></returns>
        private static IEnumerable<(UInt128 A_上位, UInt128 A_下位)> Get_窓_パック(string p_リード, int p_k長)
        {
            var l_窓 = new RollingKmer(p_k長);
            foreach (var l_塩基 in p_リード)
            {
                if (l_窓.Is成功_追加(l_塩基, out var l_キー))
                {
                    yield return l_キー;
                }
            }
        }

        /// <summary>
        /// k &gt; 128 のリードの窓の正準形を順に流す関数を作る (返すキーは次の窓へ進むまでしか使えない)
        /// </summary>
        /// <param name="p_k長"></param>
        /// <returns></returns>
        internal static Func<string, IEnumerable<KmerKey>> V_窓を流す_長い(int p_k長)
        {
            return x => Get_窓_長い(x, new WideRollingKmer(p_k長));
        }

        /// <summary>
        /// k &gt; 128 のリードの窓の正準形を順に返す
        /// </summary>
        /// <param name="p_リード"></param>
        /// <param name="p_窓"></param>
        /// <returns></returns>
        private static IEnumerable<KmerKey> Get_窓_長い(string p_リード, WideRollingKmer p_窓)
        {
            foreach (var l_塩基 in p_リード)
            {
                if (p_窓.Is成功_追加(l_塩基, out var l_キー))
                {
                    yield return l_キー;
                }
            }
        }

        /// <summary>
        /// 経路の k-mer を信頼できる集合に足し、足した数を返す
        /// </summary>
        /// <param name="p_kmerインデックス"></param>
        /// <param name="p_経路群"></param>
        /// <returns></returns>
        private static int Get_追加数(TrustedKmerIndex p_kmerインデックス, List<List<(byte[] A_kmer, ulong A_出現回数)>> p_経路群)
        {
            var l_追加数 = 0;
            foreach (var (l_kmer, l_出現回数) in p_経路群.SelectMany(x => x))
            {
                if (p_kmerインデックス.Is成功_追加_信頼kmer(l_kmer, l_出現回数))
                {
                    l_追加数++;
                }
            }

            return l_追加数;
        }

        /// <summary>
        /// 架橋しても残った行き止まりを控えの k-mer で伸ばし、足した k-mer の数を返す<br/>
        /// 伸ばした先がほかの信頼できる k-mer に繋がる所は、その手前で止める<br/>
        /// 行き止まりまでの一本道が k 個に届かない端は、読み誤りの枝と見分けられないので伸ばさない
        /// </summary>
        /// <param name="p_kmerインデックス"></param>
        /// <param name="p_行き止まり群">架橋する前の行き止まり</param>
        /// <param name="p_k長"></param>
        /// <param name="p_歩数上限"></param>
        /// <param name="p_延長下限"></param>
        /// <returns></returns>
        private static int Get_延長kmer数(TrustedKmerIndex p_kmerインデックス, List<byte[]> p_行き止まり群, int p_k長, int p_歩数上限, ulong p_延長下限)
        {
            var l_経路群 = p_行き止まり群.AsParallel().AsOrdered().WithDegreeOfParallelism(Math.Max(1, ConfigurationManager.A_実行時引数.A_スレッド数)).Where(x => p_kmerインデックス.Get_出次数(x) == 0 && Is長い一本道の端(p_kmerインデックス, x, p_k長)).Select(x => Get_延長経路(p_kmerインデックス, x, p_k長, p_歩数上限, p_延長下限)).Where(x => x.Count > 0).ToList();
            var l_追加数 = 0;
            foreach (var l_経路 in l_経路群)
            {
                foreach (var (l_kmer, l_出現回数) in l_経路)
                {
                    if (p_kmerインデックス.Get_出次数(l_kmer) > 0 || p_kmerインデックス.Get_入次数(l_kmer) > 1 || !p_kmerインデックス.Is成功_追加_信頼kmer(l_kmer, l_出現回数))
                    {
                        break;
                    }

                    l_追加数++;
                }
            }

            Logger.V_出力(メッセージID.行き止まりの延長結果, l_経路群.Count, l_追加数);
            return l_追加数;
        }

        /// <summary>
        /// 行き止まりから戻った k 個の k-mer が、分岐も合流も無い一本道か
        /// </summary>
        /// <param name="p_kmerインデックス"></param>
        /// <param name="p_行き止まり">出次数 0 の向きにした k-mer</param>
        /// <param name="p_k長"></param>
        /// <returns></returns>
        private static bool Is長い一本道の端(TrustedKmerIndex p_kmerインデックス, byte[] p_行き止まり, int p_k長)
        {
            var l_現在 = Util.V_逆相補(p_行き止まり).ToArray();
            for (var i = 0; i < p_k長; i++)
            {
                if (p_kmerインデックス.Get_出次数(l_現在) != 1)
                {
                    return false;
                }

                var l_次 = new byte[p_k長];
                l_現在.AsSpan(1).CopyTo(l_次);
                l_次[^1] = Get_続き(p_kmerインデックス, l_次).A_信頼の塩基;
                if (p_kmerインデックス.Get_入次数(l_次) != 1)
                {
                    return false;
                }

                l_現在 = l_次;
            }

            return true;
        }

        /// <summary>
        /// 最後の塩基を変えた 4 つの k-mer のうち、信頼できるものと、控えの中で多いものを調べる
        /// </summary>
        /// <param name="p_kmerインデックス"></param>
        /// <param name="p_候補">最後の塩基を書き換えて調べる k-mer</param>
        /// <returns></returns>
        private static (int A_信頼数, byte A_信頼の塩基, ulong A_最多, ulong A_次点, byte A_最多の塩基) Get_続き(TrustedKmerIndex p_kmerインデックス, byte[] p_候補)
        {
            var l_信頼数 = 0;
            var l_信頼の塩基 = Consts.塩基ID.A;
            var l_最多 = 0UL;
            var l_次点 = 0UL;
            var l_最多の塩基 = Consts.塩基ID.A;
            for (var l_塩基 = Consts.塩基ID.A; l_塩基 <= Consts.塩基ID.T; l_塩基++)
            {
                p_候補[^1] = l_塩基;
                if (p_kmerインデックス.Haskmer(p_候補))
                {
                    l_信頼数++;
                    l_信頼の塩基 = l_塩基;
                    continue;
                }

                var l_出現回数 = p_kmerインデックス.Get_控えカバレッジ(p_候補);
                if (l_出現回数 > l_最多)
                {
                    l_次点 = l_最多;
                    l_最多 = l_出現回数;
                    l_最多の塩基 = l_塩基;
                }
                else if (l_出現回数 > l_次点)
                {
                    l_次点 = l_出現回数;
                }
            }

            return (l_信頼数, l_信頼の塩基, l_最多, l_次点, l_最多の塩基);
        }

        /// <summary>
        /// 最多の続きが、次点を十分に引き離しているか
        /// </summary>
        /// <param name="p_最多"></param>
        /// <param name="p_次点"></param>
        /// <returns></returns>
        private static bool Is優勢(ulong p_最多, ulong p_次点)
        {
            return p_次点 == 0UL || p_最多 >= p_次点 * C_優勢とみなす比;
        }

        /// <summary>
        /// k-mer の両方の向きのうち、出次数 0 のものを返す
        /// </summary>
        /// <param name="p_kmerインデックス"></param>
        /// <param name="p_kmer"></param>
        /// <returns></returns>
        private static IEnumerable<byte[]> Get_行き止まりの向き(TrustedKmerIndex p_kmerインデックス, byte[] p_kmer)
        {
            if (p_kmerインデックス.Get_出次数(p_kmer) == 0)
            {
                yield return p_kmer;
            }

            var l_逆相補 = Util.V_逆相補(p_kmer).ToArray();
            if (p_kmerインデックス.Get_出次数(l_逆相補) == 0)
            {
                yield return l_逆相補;
            }
        }

        #endregion
    }
}
