using System.Diagnostics;
using System.Runtime;
using System.Runtime.InteropServices;
using Kibako.Commons;
using Kibako.Cores.Evaluation;
using Kibako.Models.Reporting;

namespace Kibako.Utilities
{
    /// <summary>
    /// 工程の経過時間とプロセス全体の資源使用量を記録する
    /// </summary>
    internal sealed class StageTimer : IDisposable
    {
        #region 定数

        /// <summary>
        /// Linux のプロセス入出力情報のパス
        /// </summary>
        private const string C_Linux入出力情報パス = "/proc/self/io";

        /// <summary>
        /// Linux の読み込み文字数のキー
        /// </summary>
        private const string C_読込文字数キー = "rchar";

        /// <summary>
        /// Linux の書き込み文字数のキー
        /// </summary>
        private const string C_書込文字数キー = "wchar";

        /// <summary>
        /// Linux のプロセス状態のパス
        /// </summary>
        private const string C_Linux状態パス = "/proc/self/status";

        /// <summary>
        /// Linux の匿名メモリの常駐量のキー (kB)
        /// </summary>
        private const string C_匿名常駐量キー = "RssAnon";

        /// <summary>
        /// Windows のシステムライブラリ名
        /// </summary>
        private const string C_Windowsシステムライブラリ = "kernel32.dll";

        /// <summary>
        /// 段の終わりに詰める GC をかけ、生きているヒープを記録させる環境変数 (値が 1 のとき)
        /// </summary>
        private const string C_生存ヒープ計測の環境変数 = "KIBAKO_PERF_LIVE";

        /// <summary>
        /// 動いている段の working set の山を見る間隔 (ミリ秒)
        /// </summary>
        private const int C_見張りの間隔ミリ秒 = 500;

        #endregion

        #region 静的変数

        /// <summary>
        /// 段の終わりに生きているヒープを測るか (測るときは詰める GC をかけるので遅くなる)
        /// </summary>
        private static readonly bool _Is生存ヒープ計測 = Environment.GetEnvironmentVariable(C_生存ヒープ計測の環境変数) == "1";

        /// <summary>
        /// 動いている段 (入れ子なら外の段も内の段も入る)
        /// </summary>
        private static readonly List<StageTimer> _動いている段 = [];

        /// <summary>
        /// 動いている段の一覧と見張りの錠
        /// </summary>
        private static readonly Lock _見張りの錠 = new();

        /// <summary>
        /// working set を一定の間隔で読む見張り (最初の段で作り、プロセスの終わりまで動かす)
        /// </summary>
        private static Timer? _見張り;

        #endregion

        #region 内部変数

        /// <summary>
        /// 工程名
        /// </summary>
        private readonly string _工程;

        /// <summary>
        /// 経過時間
        /// </summary>
        private readonly Stopwatch _時計 = Stopwatch.StartNew();

        /// <summary>
        /// 計測するプロセス
        /// </summary>
        private readonly Process _プロセス = Process.GetCurrentProcess();

        /// <summary>
        /// 開始時の CPU 時間
        /// </summary>
        private readonly TimeSpan _CPU;

        /// <summary>
        /// 開始時の累積確保量
        /// </summary>
        private readonly long _確保量 = GC.GetTotalAllocatedBytes(false);

        /// <summary>
        /// 開始時の世代 2 回収回数
        /// </summary>
        private readonly int _回収数 = GC.CollectionCount(2);

        /// <summary>
        /// 開始時のプロセス全体の読み書き量
        /// </summary>
        private readonly (ulong A_読込, ulong A_書込)? _入出力 = Get_入出力量();

        /// <summary>
        /// 開始時のプロセスの working set の山 (この段のあいだに山が更新されたかを見る)
        /// </summary>
        private readonly long _開始時のプロセスの山;

        /// <summary>
        /// この段のあいだの working set の山 (バイト、見張りが上げる)
        /// </summary>
        private long _段の山;

        #endregion

        #region コンストラクタ

        /// <summary>
        /// 工程の計測を始める
        /// </summary>
        /// <param name="p_工程">配列や入力パスを含まない工程名</param>
        public StageTimer(string p_工程)
        {
            this._工程 = p_工程;
            this._CPU = this._プロセス.TotalProcessorTime;
            this._開始時のプロセスの山 = this._プロセス.PeakWorkingSet64;
            this._段の山 = Environment.WorkingSet;
            var l_Is最初の段 = false;
            lock (_見張りの錠)
            {
                _動いている段.Add(this);
                if (_見張り is null)
                {
                    _見張り = new Timer(_ => V_見張る(), null, C_見張りの間隔ミリ秒, C_見張りの間隔ミリ秒);
                    l_Is最初の段 = true;
                }
            }

            if (l_Is最初の段)
            {
                // GC の設定 (csproj の RuntimeHostConfigurationOption と環境変数) が効いているかを、山と並べて読めるようにする
                Logger.V_出力_そのまま(Get_GC設定の行());
            }

            Logger.V_出力_そのまま($"[Perf] {p_工程}: start");
        }

        #endregion

        #region プロパティ

        /// <summary>
        /// この段のあいだの working set の山 (バイト)。終わったあとは、段の途中で更新されたプロセスの山も含む
        /// </summary>
        internal long A_段の山 => Interlocked.Read(ref this._段の山);

        #endregion

        #region 公開メソッド

        /// <summary>
        /// 計測区間の終了時点の資源使用量を記録する
        /// </summary>
        public void Dispose()
        {
            V_見張る();
            lock (_見張りの錠)
            {
                _ = _動いている段.Remove(this);
            }

            this._プロセス.Refresh();
            // 見張りの間隔より短い山も、プロセスの山が段の途中で更新されていれば拾える
            if (this._プロセス.PeakWorkingSet64 > this._開始時のプロセスの山 && this._プロセス.PeakWorkingSet64 > Interlocked.Read(ref this._段の山))
            {
                _ = Interlocked.Exchange(ref this._段の山, this._プロセス.PeakWorkingSet64);
            }

            var l_段の山MB = this.A_段の山 / 1048576D;
            var l_生存ヒープ = string.Empty;
            if (_Is生存ヒープ計測)
            {
                // 生きている量だけを残すため、大きなオブジェクトのヒープも含めて詰める
                GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, true, true);
                l_生存ヒープ = FormattableString.Invariant($", live_heap_mb={GC.GetTotalMemory(false) / 1048576D:F1}");
            }

            var l_経過秒 = this._時計.Elapsed.TotalSeconds;
            var l_CPU秒 = (this._プロセス.TotalProcessorTime - this._CPU).TotalSeconds;
            var l_確保MB = (GC.GetTotalAllocatedBytes(false) - this._確保量) / 1048576D;
            var l_ワーキングセットMB = this._プロセス.WorkingSet64 / 1048576D;
            var l_ピークワーキングセットMB = this._プロセス.PeakWorkingSet64 / 1048576D;
            var l_世代2回収回数 = GC.CollectionCount(2) - this._回収数;
            var l_入出力 = this._入出力 is { } l_開始 && Get_入出力量() is { } l_終了 ? FormattableString.Invariant($", io_read_mb={(l_終了.A_読込 - l_開始.A_読込) / 1048576D:F1}, io_write_mb={(l_終了.A_書込 - l_開始.A_書込) / 1048576D:F1}") : string.Empty;
            var l_GC情報 = GC.GetGCMemoryInfo();
            var l_GC = FormattableString.Invariant($", gc_heap_mb={GC.GetTotalMemory(false) / 1048576D:F1}, gc_last_heap_mb={l_GC情報.HeapSizeBytes / 1048576D:F1}, gc_last_fragmented_mb={l_GC情報.FragmentedBytes / 1048576D:F1}, gc_last_committed_mb={l_GC情報.TotalCommittedBytes / 1048576D:F1}");
            var l_匿名常駐量 = OperatingSystem.IsLinux() && Get_匿名常駐量KB_Linux() is { } l_KB ? FormattableString.Invariant($", rss_anon_mb={l_KB / 1024D:F1}") : string.Empty;
            Logger.V_出力_そのまま(FormattableString.Invariant($"[Perf] {this._工程}: elapsed_s={l_経過秒:F3}, cpu_s={l_CPU秒:F3}, allocated_mb={l_確保MB:F1}, working_set_mb={l_ワーキングセットMB:F1}, peak_working_set_mb={l_ピークワーキングセットMB:F1}, stage_peak_ws_mb={l_段の山MB:F1}, gen2_gc={l_世代2回収回数}{l_入出力}{l_GC}{l_生存ヒープ}{l_匿名常駐量}"));
            PhaseTimingRecorder.V_記録(new フェーズ計測(this._工程, l_経過秒, l_CPU秒, l_確保MB, l_ワーキングセットMB, l_ピークワーキングセットMB, l_世代2回収回数));
            this._プロセス.Dispose();
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 今の working set を読み、動いている段すべての山を上げる (見張りが一定の間隔で呼ぶ。テストからも呼べる)
        /// </summary>
        internal static void V_見張る()
        {
            var l_今 = Environment.WorkingSet;
            lock (_見張りの錠)
            {
                foreach (var l_段 in _動いている段)
                {
                    if (l_今 > Interlocked.Read(ref l_段._段の山))
                    {
                        _ = Interlocked.Exchange(ref l_段._段の山, l_今);
                    }
                }
            }
        }

        /// <summary>
        /// GC の設定 (サーバー GC か、GC が読んだ設定の名前と値) を 1 行にする
        /// </summary>
        /// <returns>`[Perf] gc-config:` で始まる行</returns>
        private static string Get_GC設定の行()
        {
            var l_設定 = GC.GetConfigurationVariables().OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => FormattableString.Invariant($"{x.Key}={x.Value}"));
            return $"[Perf] gc-config: server_gc={GCSettings.IsServerGC}, {string.Join(", ", l_設定)}";
        }

        /// <summary>
        /// プロセスがこれまでに読み書きした量
        /// </summary>
        /// <returns>取れなければ null</returns>
        private static (ulong A_読込, ulong A_書込)? Get_入出力量()
        {
            if (OperatingSystem.IsWindows())
            {
                using var l_プロセス = Process.GetCurrentProcess();
                return GetProcessIoCounters(l_プロセス.Handle, out var l_計数) ? (l_計数.A_読込量, l_計数.A_書込量) : null;
            }

            return OperatingSystem.IsLinux() ? Get_入出力量_Linux() : null;
        }

        /// <summary>
        /// /proc/self/status から匿名メモリの常駐量 (kB) を取る
        /// </summary>
        /// <returns>取れなければ null</returns>
        private static ulong? Get_匿名常駐量KB_Linux()
        {
            try
            {
                foreach (var l_行 in File.ReadLines(C_Linux状態パス))
                {
                    var l_区切り = l_行.IndexOf(':');
                    if (l_区切り < 0 || l_行[..l_区切り] != C_匿名常駐量キー)
                    {
                        continue;
                    }

                    var l_値 = l_行.AsSpan(l_区切り + 1).Trim();
                    var l_空白 = l_値.IndexOf(' ');
                    return ulong.TryParse(l_空白 < 0 ? l_値 : l_値[..l_空白], out var l_KB) ? l_KB : null;
                }

                return null;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>
        /// /proc/self/io から読み書きした量を取る
        /// </summary>
        /// <returns>取れなければ null</returns>
        private static (ulong A_読込, ulong A_書込)? Get_入出力量_Linux()
        {
            try
            {
                ulong? l_読込 = null;
                ulong? l_書込 = null;
                foreach (var l_行 in File.ReadLines(C_Linux入出力情報パス))
                {
                    var l_区切り = l_行.IndexOf(':');
                    if (l_区切り < 0 || !ulong.TryParse(l_行.AsSpan(l_区切り + 1).Trim(), out var l_値))
                    {
                        continue;
                    }

                    switch (l_行[..l_区切り])
                    {
                        case C_読込文字数キー:
                            l_読込 = l_値;
                            break;
                        case C_書込文字数キー:
                            l_書込 = l_値;
                            break;
                    }
                }

                return l_読込 is { } l_r && l_書込 is { } l_w ? (l_r, l_w) : null;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>
        /// プロセスの読み書き量を取る
        /// </summary>
        /// <param name="p_プロセス"></param>
        /// <param name="p_計数"></param>
        /// <returns></returns>
        [DllImport(C_Windowsシステムライブラリ)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetProcessIoCounters(IntPtr p_プロセス, out 入出力計数 p_計数);

        #endregion
    }
}
