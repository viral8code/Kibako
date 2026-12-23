using System.Globalization;
using Kibako.Commons;
using Kibako.Models.Foundation;
using Kibako.Utilities;

namespace Kibako.Cores.UnitigBuilding
{
    /// <summary>
    /// 試料全体の 1 つの足切りの代わりに、unitig の両隣の深さと比べて浅すぎる短い枝を消す<br/>
    /// 足切りを低い絶対の下限 (既定 2) にしたうえで、濃い種の読み誤りでできた短い枝や、1 断片だけが渡す橋を、
    /// つながっている側の深さを基準に除く。薄い種の配列は隣も薄いので残る<br/>
    /// 隣の深さを近くの unitig の深さとの比で見る考え方は MEGAHIT (Li ほか 2015) の「局所の深さとの比で消す」を参考にした (コードは取り込んでいない)
    /// </summary>
    internal static class LocalDepthPruner
    {
        #region 定数

        /// <summary>
        /// 隣の深さにこの比を掛けた値より浅い短い枝を消す
        /// </summary>
        public const double C_局所深さ比 = 0.1D;

        /// <summary>
        /// 1 断片だけが渡す橋とみなす、中の k-mer の出現回数の最大
        /// </summary>
        public const ulong C_1断片とみなす最大出現回数 = 2UL;

        /// <summary>
        /// 1 断片だけが渡す橋を消す、両隣の浅い方の深さに対する比
        /// </summary>
        public const double C_1断片の橋の比 = 0.5D;

        /// <summary>
        /// 隣の深さを測るときに集める長さ (塩基)
        /// </summary>
        private const int C_近傍の長さ = 1_000;

        /// <summary>
        /// 隣の深さを測るときにたどる unitig の数の上限
        /// </summary>
        private const int C_近傍の最大unitig数 = 64;

        /// <summary>
        /// 橋とみなす長さで、k に足してよい k-mer の数
        /// </summary>
        private const int C_橋のk超過分 = 8;

        /// <summary>
        /// 反復の上限
        /// </summary>
        private const int C_最大反復数 = 2;

        /// <summary>
        /// 消した記録のファイル名の頭
        /// </summary>
        private const string C_記録ファイル名の頭 = "local_depth_pruned_k";

        #endregion

        #region 型

        /// <summary>
        /// unitig 1 本の情報
        /// </summary>
        /// <param name="A_塩基列">塩基 ID 列</param>
        /// <param name="A_平均">k-mer の出現回数の平均</param>
        /// <param name="A_最大">k-mer の出現回数の最大</param>
        private sealed record Unitig情報(byte[] A_塩基列, double A_平均, ulong A_最大);

        /// <summary>
        /// 消す判定
        /// </summary>
        /// <param name="A_番号">unitig の番号</param>
        /// <param name="A_種類">tip / bridge / single-fragment</param>
        /// <param name="A_入側深さ">先頭側の隣の深さ (行き止まりなら null)</param>
        /// <param name="A_出側深さ">末尾側の隣の深さ (行き止まりなら null)</param>
        /// <param name="A_合流側kmer群">合流点へ向かう向きの端 k-mer</param>
        private sealed record 除去判定(int A_番号, string A_種類, double? A_入側深さ, double? A_出側深さ, byte[][] A_合流側kmer群);

        /// <summary>
        /// 片側の隣の様子
        /// </summary>
        private enum 側の状態
        {
            /// <summary>行き止まり</summary>
            行き止まり,

            /// <summary>深さを測れた</summary>
            測れた,

            /// <summary>自分に戻る、または隣を引けない (判定しない)</summary>
            不明,
        }

        #endregion

        #region 公開メソッド

        /// <summary>
        /// 隣より浅すぎる短い枝を消す
        /// </summary>
        /// <param name="p_kmerインデックス">下限で足切りした k-mer 集合</param>
        /// <param name="p_k長">k 長</param>
        /// <param name="p_全体の足切り">試料全体の 1 つの値で決めた足切り。平均がこれ以上の枝は消さない (全体の足切りより多く消さないため)</param>
        /// <param name="p_作業ディレクトリ">消した記録を書く場所、null なら書かない</param>
        /// <returns>消した k-mer の数</returns>
        public static long V_除去_局所で浅い枝(TrustedKmerIndex p_kmerインデックス, int p_k長, ulong p_全体の足切り, string? p_作業ディレクトリ)
        {
            var l_最大橋kmer数 = p_k長 + C_橋のk超過分;
            var l_最大tipkmer数 = 2 * p_k長;
            using var l_記録 = p_作業ディレクトリ is null ? null : new StreamWriter(Path.Combine(p_作業ディレクトリ, $"{C_記録ファイル名の頭}{p_k長}.tsv"));
            l_記録?.WriteLine("iteration\tkind\tlength\tkmers\tmean\tmax\tin_side_depth\tout_side_depth");
            var l_消したkmer数 = 0L;
            for (var l_反復 = 1; l_反復 <= C_最大反復数; l_反復++)
            {
                var l_unitig群 = Get_Unitig群(p_kmerインデックス, p_k長);
                var l_端索引 = Get_端索引(l_unitig群, p_k長);
                var l_スレッド数 = Math.Max(1, ConfigurationManager.A_実行時引数.A_スレッド数);
                var l_判定群 = Enumerable.Range(0, l_unitig群.Length).AsParallel().AsOrdered().WithDegreeOfParallelism(l_スレッド数)
                    .Select(i => Get_判定(p_kmerインデックス, l_unitig群, l_端索引, i, p_k長, p_全体の足切り, l_最大橋kmer数, l_最大tipkmer数))
                    .OfType<除去判定>().ToArray();
                var l_見送り = Get_見送る判定(p_kmerインデックス, l_unitig群, l_判定群);
                var l_件数 = new Dictionary<string, int>(StringComparer.Ordinal);
                var l_この回のkmer数 = 0L;
                for (var i = 0; i < l_判定群.Length; i++)
                {
                    if (l_見送り.Contains(i))
                    {
                        continue;
                    }

                    var l_判定 = l_判定群[i];
                    var l_情報 = l_unitig群[l_判定.A_番号];
                    var l_kmer数 = l_情報.A_塩基列.Length - p_k長 + 1;
                    for (var j = 0; j < l_kmer数; j++)
                    {
                        p_kmerインデックス.V_除去(l_情報.A_塩基列.AsSpan(j, p_k長));
                    }

                    l_この回のkmer数 += l_kmer数;
                    l_件数[l_判定.A_種類] = l_件数.GetValueOrDefault(l_判定.A_種類) + 1;
                    l_記録?.WriteLine(FormattableString.Invariant($"{l_反復}\t{l_判定.A_種類}\t{l_情報.A_塩基列.Length}\t{l_kmer数}\t{l_情報.A_平均:F2}\t{l_情報.A_最大}\t{Get_表記(l_判定.A_入側深さ)}\t{Get_表記(l_判定.A_出側深さ)}"));
                }

                l_消したkmer数 += l_この回のkmer数;
                Logger.V_出力_そのまま(FormattableString.Invariant($"[Info] local-depth pruning k={p_k長} iteration {l_反復}: {l_unitig群.Length} unitigs, removed tips {l_件数.GetValueOrDefault("tip")}, bridges {l_件数.GetValueOrDefault("bridge")}, single-fragment bridges {l_件数.GetValueOrDefault("single-fragment")}, kept to save a junction {l_見送り.Count}, k-mers removed {l_この回のkmer数} (global cutoff {p_全体の足切り})"));
                if (l_この回のkmer数 == 0)
                {
                    break;
                }
            }

            return l_消したkmer数;
        }

        /// <summary>
        /// 1 つの断片だけが読む k-mer を消す<br/>
        /// 短い断片では R1 と R2 が重なって同じ所を 2 回読むので、出現回数が 2 でも断片は 1 つのことがある。
        /// ライブラリのキメラ断片の継ぎ目はこの形で足切りを通り、折り返しや種またぎになる。<br/>
        /// 断片の中に m 回 (2 以上) 出る k-mer の出現回数が m 以下なら、出現はすべてその断片の中にある。
        /// k-mer ごとの断片数の表を持たずに、この条件だけで見分ける
        /// </summary>
        /// <param name="p_kmerインデックス">2 回以上で足切りした k-mer 集合</param>
        /// <param name="p_k長">k 長</param>
        /// <param name="p_断片供給">断片を最初から流す関数 (数え上げと同じ品質の下限で塩基を伏せたもの)</param>
        /// <param name="p_最小断片数">k-mer に要る断片の数。1 以下なら何もしない (2 より大きくても、消すのは 1 断片だけの k-mer)</param>
        /// <returns>消した k-mer の数</returns>
        public static long V_除去_1断片だけのkmer(TrustedKmerIndex p_kmerインデックス, int p_k長, Func<IEnumerable<(string A_順リード, string A_逆リード)>> p_断片供給, int p_最小断片数)
        {
            if (p_最小断片数 <= 1)
            {
                return 0L;
            }

            var l_元の数 = p_kmerインデックス.A_信頼kmer数;
            var l_消した数 = p_k長 <= TrustedKmerIndex.C_パック値のk上限
                ? Get_除去数_1断片だけ(p_断片供給(), LowCoverageBridger.V_窓を流す_パック(p_k長), x => x, x => p_kmerインデックス.Get_カバレッジ_正規形(x.A_上位, x.A_下位), x => p_kmerインデックス.Is成功_除去_正規形(x.A_上位, x.A_下位), Comparer<(UInt128 A_上位, UInt128 A_下位)>.Default)
                : Get_除去数_1断片だけ(p_断片供給(), LowCoverageBridger.V_窓を流す_長い(p_k長), x => x.Get_複製(), p_kmerインデックス.Get_カバレッジ_正規形, p_kmerインデックス.Is成功_除去_正規形, Comparer<KmerKey>.Create((x, y) => x.A_パック済みデータ.AsSpan().SequenceCompareTo(y.A_パック済みデータ)));
            Logger.V_出力_そのまま(FormattableString.Invariant($"[Info] single-fragment k-mers k={p_k長}: removed {l_消した数} of {l_元の数} k-mers whose every occurrence is inside one fragment"));
            return l_消した数;
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 断片を並列に流し、出現がすべて 1 つの断片の中にある k-mer を集めて消す
        /// </summary>
        /// <typeparam name="TKey">正規形のキー</typeparam>
        /// <param name="p_断片群"></param>
        /// <param name="p_窓">リードの窓の正規形のキーを順に流す関数</param>
        /// <param name="p_複製">次の窓へ進んでも変わらないキーにする</param>
        /// <param name="p_出現回数">試料全体の出現回数 (集合に無ければ 0)</param>
        /// <param name="p_除去">集合から消し、あったら true を返す</param>
        /// <param name="p_順">消す順 (スレッドの順によらず、消したあとの集合の並びをそろえる)</param>
        /// <returns>消した k-mer の数</returns>
        private static long Get_除去数_1断片だけ<TKey>(IEnumerable<(string A_順リード, string A_逆リード)> p_断片群, Func<string, IEnumerable<TKey>> p_窓, Func<TKey, TKey> p_複製, Func<TKey, ulong> p_出現回数, Func<TKey, bool> p_除去, IComparer<TKey> p_順)
            where TKey : notnull
        {
            var l_スレッド数 = Math.Max(1, ConfigurationManager.A_実行時引数.A_スレッド数);
            var l_回数群 = Enumerable.Range(0, l_スレッド数).Select(_ => new Dictionary<TKey, int>()).ToArray();
            var l_消す群 = Enumerable.Range(0, l_スレッド数).Select(_ => new List<TKey>()).ToArray();
            ReadPipeline.V_実行(l_スレッド数, l_スレッド数 * 256, p_断片群, (l_断片, l_ワーカー番号) =>
            {
                var l_回数 = l_回数群[l_ワーカー番号];
                l_回数.Clear();
                var l_Has重なり = false;
                foreach (var l_リード in new[] { l_断片.A_順リード, l_断片.A_逆リード })
                {
                    foreach (var l_キー in p_窓(l_リード))
                    {
                        if (l_回数.TryGetValue(l_キー, out var l_前の回数))
                        {
                            l_回数[l_キー] = l_前の回数 + 1;
                            l_Has重なり = true;
                        }
                        else
                        {
                            l_回数[p_複製(l_キー)] = 1;
                        }
                    }
                }

                if (!l_Has重なり)
                {
                    return;
                }

                foreach (var (l_キー, l_断片内の回数) in l_回数)
                {
                    if (l_断片内の回数 < 2)
                    {
                        continue;
                    }

                    var l_出現回数 = p_出現回数(l_キー);
                    if (l_出現回数 > 0UL && l_出現回数 <= (ulong)l_断片内の回数)
                    {
                        l_消す群[l_ワーカー番号].Add(l_キー);
                    }
                }
            });
            List<TKey> l_消す = [.. l_消す群.SelectMany(x => x)];
            l_消す.Sort(p_順);
            return l_消す.LongCount(p_除去);
        }

        /// <summary>
        /// いまの unitig を、向きの重複を除いて列挙する
        /// </summary>
        /// <param name="p_kmerインデックス"></param>
        /// <param name="p_k長"></param>
        /// <returns></returns>
        private static Unitig情報[] Get_Unitig群(TrustedKmerIndex p_kmerインデックス, int p_k長)
        {
            var l_walk結果 = UnitigMaker.Get_walk結果(p_kmerインデックス, p_kmerインデックス.Get_開始kmer一覧());
            List<string> l_配列群 = [];
            HashSet<string> l_既出 = [];
            foreach (var l_配列 in l_walk結果)
            {
                if (l_配列.Length < p_k長 || l_既出.Contains(l_配列))
                {
                    continue;
                }

                _ = l_既出.Add(l_配列);
                _ = l_既出.Add(Util.V_逆相補(l_配列));
                l_配列群.Add(l_配列);
            }

            l_既出.Clear();
            return [.. l_配列群.AsParallel().AsOrdered().WithDegreeOfParallelism(Math.Max(1, ConfigurationManager.A_実行時引数.A_スレッド数)).Select(x =>
            {
                var l_塩基列 = Util.V_変換_塩基列(x);
                var l_合計 = 0UL;
                var l_最大 = 0UL;
                var l_件数 = 0;
                for (var i = 0; i + p_k長 <= l_塩基列.Length; i++)
                {
                    var l_出現 = p_kmerインデックス.Get_カバレッジ(l_塩基列.AsSpan(i, p_k長));
                    l_合計 += l_出現;
                    l_最大 = Math.Max(l_最大, l_出現);
                    l_件数++;
                }

                return new Unitig情報(l_塩基列, l_件数 == 0 ? 0D : (double)l_合計 / l_件数, l_最大);
            })];
        }

        /// <summary>
        /// unitig の先頭 k-mer (両向き) から、unitig の番号と向きを引く索引<br/>
        /// 値は 番号 * 2 + (逆向きなら 1)。指紋がぶつかったものは -1 にして引けないことにする
        /// </summary>
        /// <param name="p_unitig群"></param>
        /// <param name="p_k長"></param>
        /// <returns></returns>
        private static Dictionary<ulong, int> Get_端索引(Unitig情報[] p_unitig群, int p_k長)
        {
            var l_索引 = new Dictionary<ulong, int>(p_unitig群.Length * 2);
            for (var i = 0; i < p_unitig群.Length; i++)
            {
                var l_塩基列 = p_unitig群[i].A_塩基列;
                V_登録(l_索引, Get_指紋(l_塩基列.AsSpan(0, p_k長)), i * 2);
                V_登録(l_索引, Get_指紋_逆相補(l_塩基列.AsSpan(l_塩基列.Length - p_k長, p_k長)), (i * 2) + 1);
            }

            return l_索引;
        }

        /// <summary>
        /// 索引に登録する。すでに別の値があれば引けないことにする
        /// </summary>
        /// <param name="p_索引"></param>
        /// <param name="p_指紋"></param>
        /// <param name="p_値"></param>
        private static void V_登録(Dictionary<ulong, int> p_索引, ulong p_指紋, int p_値)
        {
            if (p_索引.TryGetValue(p_指紋, out var l_既存))
            {
                if (l_既存 != p_値)
                {
                    p_索引[p_指紋] = -1;
                }

                return;
            }

            p_索引[p_指紋] = p_値;
        }

        /// <summary>
        /// 1 本の unitig を消すか判定する
        /// </summary>
        /// <returns>消すなら判定、消さないなら null</returns>
        private static 除去判定? Get_判定(TrustedKmerIndex p_kmerインデックス, Unitig情報[] p_unitig群, Dictionary<ulong, int> p_端索引, int p_番号, int p_k長, ulong p_全体の足切り, int p_最大橋kmer数, int p_最大tipkmer数)
        {
            var l_情報 = p_unitig群[p_番号];
            var l_kmer数 = l_情報.A_塩基列.Length - p_k長 + 1;
            if (l_情報.A_平均 >= p_全体の足切り || l_kmer数 > p_最大tipkmer数)
            {
                return null;
            }

            var l_末尾 = l_情報.A_塩基列.AsSpan(l_情報.A_塩基列.Length - p_k長, p_k長).ToArray();
            var l_先頭の逆相補 = Get_逆相補(l_情報.A_塩基列.AsSpan(0, p_k長));
            var (l_出の状態, l_出深さ) = Get_側の深さ(p_kmerインデックス, p_unitig群, p_端索引, p_番号, l_末尾, p_k長);
            var (l_入の状態, l_入深さ) = Get_側の深さ(p_kmerインデックス, p_unitig群, p_端索引, p_番号, l_先頭の逆相補, p_k長);
            if (l_出の状態 == 側の状態.不明 || l_入の状態 == 側の状態.不明)
            {
                return null;
            }

            var l_Is入あり = l_入の状態 == 側の状態.測れた;
            var l_Is出あり = l_出の状態 == 側の状態.測れた;
            byte[][] l_合流側 = [.. new[] { l_Is入あり ? l_先頭の逆相補 : null, l_Is出あり ? l_末尾 : null }.OfType<byte[]>()];
            if (l_Is入あり && l_Is出あり)
            {
                if (l_kmer数 > p_最大橋kmer数)
                {
                    return null;
                }

                var l_浅い方 = Math.Min(l_入深さ, l_出深さ);
                if (l_情報.A_平均 < C_局所深さ比 * l_浅い方)
                {
                    return new 除去判定(p_番号, "bridge", l_入深さ, l_出深さ, l_合流側);
                }

                return l_情報.A_最大 <= C_1断片とみなす最大出現回数 && l_情報.A_平均 < C_1断片の橋の比 * l_浅い方 ? new 除去判定(p_番号, "single-fragment", l_入深さ, l_出深さ, l_合流側) : null;
            }

            if (l_Is入あり || l_Is出あり)
            {
                var l_側の深さ = l_Is入あり ? l_入深さ : l_出深さ;
                return l_情報.A_平均 < C_局所深さ比 * l_側の深さ ? new 除去判定(p_番号, "tip", l_Is入あり ? l_入深さ : null, l_Is出あり ? l_出深さ : null, l_合流側) : null;
            }

            return null;
        }

        /// <summary>
        /// unitig の片側の端から先へ進み、近くの unitig の長さ加重の平均深さを測る
        /// </summary>
        /// <param name="p_kmerインデックス"></param>
        /// <param name="p_unitig群"></param>
        /// <param name="p_端索引"></param>
        /// <param name="p_番号">測る unitig</param>
        /// <param name="p_端kmer">測る側へ向かう向きにした端の k-mer</param>
        /// <param name="p_k長"></param>
        /// <returns></returns>
        private static (側の状態 A_状態, double A_深さ) Get_側の深さ(TrustedKmerIndex p_kmerインデックス, Unitig情報[] p_unitig群, Dictionary<ulong, int> p_端索引, int p_番号, byte[] p_端kmer, int p_k長)
        {
            var l_最初の隣 = Get_次の向き付きunitig群(p_kmerインデックス, p_端索引, p_端kmer);
            if (l_最初の隣 is null)
            {
                return (側の状態.不明, 0D);
            }

            if (l_最初の隣.Count == 0)
            {
                return (側の状態.行き止まり, 0D);
            }

            if (l_最初の隣.Any(x => x >> 1 == p_番号))
            {
                return (側の状態.不明, 0D);
            }

            var l_合計 = 0D;
            var l_長さ = 0L;
            HashSet<int> l_訪問済み = [p_番号];
            var l_待ち = new Queue<int>(l_最初の隣);
            while (l_待ち.Count > 0 && l_長さ < C_近傍の長さ && l_訪問済み.Count <= C_近傍の最大unitig数)
            {
                var l_向き付き = l_待ち.Dequeue();
                var l_番号 = l_向き付き >> 1;
                if (!l_訪問済み.Add(l_番号))
                {
                    continue;
                }

                var l_情報 = p_unitig群[l_番号];
                var l_kmer数 = l_情報.A_塩基列.Length - p_k長 + 1;
                l_合計 += l_情報.A_平均 * l_kmer数;
                l_長さ += l_情報.A_塩基列.Length;
                var l_出口 = (l_向き付き & 1) == 0 ? l_情報.A_塩基列.AsSpan(l_情報.A_塩基列.Length - p_k長, p_k長).ToArray() : Get_逆相補(l_情報.A_塩基列.AsSpan(0, p_k長));
                foreach (var l_次 in Get_次の向き付きunitig群(p_kmerインデックス, p_端索引, l_出口) ?? [])
                {
                    l_待ち.Enqueue(l_次);
                }
            }

            var l_kmer長 = l_訪問済み.Where(x => x != p_番号).Sum(x => (long)(p_unitig群[x].A_塩基列.Length - p_k長 + 1));
            return l_kmer長 <= 0 ? (側の状態.不明, 0D) : (側の状態.測れた, l_合計 / l_kmer長);
        }

        /// <summary>
        /// 端の k-mer の次に続く k-mer が先頭になる unitig を、向き付きで返す
        /// </summary>
        /// <param name="p_kmerインデックス"></param>
        /// <param name="p_端索引"></param>
        /// <param name="p_端kmer">進む向きにした端の k-mer</param>
        /// <returns>向き付き unitig 番号の一覧、引けない次がひとつでもあれば null</returns>
        private static List<int>? Get_次の向き付きunitig群(TrustedKmerIndex p_kmerインデックス, Dictionary<ulong, int> p_端索引, byte[] p_端kmer)
        {
            var l_候補 = new byte[p_端kmer.Length];
            p_端kmer.AsSpan(1).CopyTo(l_候補);
            List<int> l_結果 = [];
            for (var l_塩基 = Consts.塩基ID.A; l_塩基 <= Consts.塩基ID.T; l_塩基++)
            {
                l_候補[^1] = l_塩基;
                if (!p_kmerインデックス.Haskmer(l_候補))
                {
                    continue;
                }

                if (!p_端索引.TryGetValue(Get_指紋(l_候補), out var l_値) || l_値 < 0)
                {
                    return null;
                }

                l_結果.Add(l_値);
            }

            return l_結果;
        }

        /// <summary>
        /// 合流点の枝をすべて消してしまう判定を 1 つ見送る (いちばん深いもの)
        /// </summary>
        /// <param name="p_kmerインデックス"></param>
        /// <param name="p_unitig群"></param>
        /// <param name="p_判定群"></param>
        /// <returns>見送る判定の番号</returns>
        private static HashSet<int> Get_見送る判定(TrustedKmerIndex p_kmerインデックス, Unitig情報[] p_unitig群, 除去判定[] p_判定群)
        {
            HashSet<int> l_消すunitig = [.. p_判定群.Select(x => x.A_番号)];
            Dictionary<string, List<int>> l_合流点別 = new(StringComparer.Ordinal);
            for (var i = 0; i < p_判定群.Length; i++)
            {
                foreach (var l_端 in p_判定群[i].A_合流側kmer群)
                {
                    var l_合流点 = Convert.ToHexString(l_端.AsSpan(1));
                    if (!l_合流点別.TryGetValue(l_合流点, out var l_番号群))
                    {
                        l_番号群 = [];
                        l_合流点別[l_合流点] = l_番号群;
                    }

                    l_番号群.Add(i);
                }
            }

            // 合流点に入る枝の端 k-mer が、どれも消す unitig の端なら、その合流点の枝はすべて消える
            HashSet<string> l_消す端 = new(StringComparer.Ordinal);
            foreach (var l_判定 in p_判定群)
            {
                foreach (var l_端 in l_判定.A_合流側kmer群)
                {
                    _ = l_消す端.Add(Convert.ToHexString(l_端));
                }
            }

            HashSet<int> l_見送り = [];
            foreach (var (l_合流点, l_番号群) in l_合流点別)
            {
                var l_枝 = Convert.FromHexString(l_合流点);
                var l_兄弟 = new byte[l_枝.Length + 1];
                l_枝.CopyTo(l_兄弟, 1);
                var l_Is全枝消失 = true;
                for (var l_塩基 = Consts.塩基ID.A; l_塩基 <= Consts.塩基ID.T && l_Is全枝消失; l_塩基++)
                {
                    l_兄弟[0] = l_塩基;
                    l_Is全枝消失 = !p_kmerインデックス.Haskmer(l_兄弟) || l_消す端.Contains(Convert.ToHexString(l_兄弟));
                }

                if (l_Is全枝消失 && !l_番号群.Any(l_見送り.Contains))
                {
                    _ = l_見送り.Add(l_番号群.OrderByDescending(x => p_unitig群[p_判定群[x].A_番号].A_平均).ThenByDescending(x => p_unitig群[p_判定群[x].A_番号].A_塩基列.Length).First());
                }
            }

            return l_見送り;
        }

        /// <summary>
        /// 塩基 ID 列の指紋 (64 bit)
        /// </summary>
        /// <param name="p_kmer"></param>
        /// <returns></returns>
        private static ulong Get_指紋(ReadOnlySpan<byte> p_kmer)
        {
            var l_値 = 0x9E3779B97F4A7C15UL;
            foreach (var l_塩基 in p_kmer)
            {
                l_値 = Get_混ぜる(l_値 ^ l_塩基);
            }

            return l_値;
        }

        /// <summary>
        /// 塩基 ID 列の逆相補の指紋
        /// </summary>
        /// <param name="p_kmer"></param>
        /// <returns></returns>
        private static ulong Get_指紋_逆相補(ReadOnlySpan<byte> p_kmer)
        {
            var l_値 = 0x9E3779B97F4A7C15UL;
            for (var i = p_kmer.Length - 1; i >= 0; i--)
            {
                l_値 = Get_混ぜる(l_値 ^ (ulong)(5 - p_kmer[i]));
            }

            return l_値;
        }

        /// <summary>
        /// splitmix64 の混ぜ方
        /// </summary>
        /// <param name="p_値"></param>
        /// <returns></returns>
        private static ulong Get_混ぜる(ulong p_値)
        {
            var l_値 = p_値 + 0x9E3779B97F4A7C15UL;
            l_値 = (l_値 ^ (l_値 >> 30)) * 0xBF58476D1CE4E5B9UL;
            l_値 = (l_値 ^ (l_値 >> 27)) * 0x94D049BB133111EBUL;
            return l_値 ^ (l_値 >> 31);
        }

        /// <summary>
        /// k-mer の逆相補
        /// </summary>
        /// <param name="p_kmer"></param>
        /// <returns></returns>
        private static byte[] Get_逆相補(ReadOnlySpan<byte> p_kmer)
        {
            var l_結果 = new byte[p_kmer.Length];
            for (var i = 0; i < p_kmer.Length; i++)
            {
                l_結果[i] = (byte)(5 - p_kmer[p_kmer.Length - 1 - i]);
            }

            return l_結果;
        }

        /// <summary>
        /// 記録の深さの表記
        /// </summary>
        /// <param name="p_深さ"></param>
        /// <returns></returns>
        private static string Get_表記(double? p_深さ)
        {
            return p_深さ is { } l_深さ ? l_深さ.ToString("F2", CultureInfo.InvariantCulture) : "-";
        }

        #endregion
    }
}
