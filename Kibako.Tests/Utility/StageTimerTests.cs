using Kibako.Utilities;

namespace Kibako.Tests.Utility
{
    /// <summary>
    /// 段の山のテストを、他のテストと並べて走らせないための集まり<br/>
    /// working set はプロセス全体の値なので、並んだテストが確保や回収をすると、段の中で確保した分が見えなくなる
    /// </summary>
    [CollectionDefinition(C_名前, DisableParallelization = true)]
    public class 段の山の集まり
    {
        #region 定数

        /// <summary>
        /// 集まりの名前
        /// </summary>
        public const string C_名前 = "段の山";

        #endregion
    }

    /// <summary>
    /// 段ごとの working set の山の記録を検証する
    /// </summary>
    [Collection(段の山の集まり.C_名前)]
    public class StageTimerTests
    {
        #region 定数

        /// <summary>
        /// 段の中で確保する配列の大きさ (バイト)
        /// </summary>
        private const int C_確保する大きさ = 256 * 1024 * 1024;

        /// <summary>
        /// 山が上がったとみなす下限 (確保した分の 4 分の 3)
        /// </summary>
        private const long C_上がった下限 = C_確保する大きさ / 4L * 3L;

        /// <summary>
        /// ページの大きさ (確保した配列をページごとに書いて常駐させる)
        /// </summary>
        private const int C_ページ = 4096;

        #endregion

        #region 公開メソッド

        /// <summary>
        /// 段の中で確保して書いた配列の分だけ、その段の山が段の始めより上がる
        /// </summary>
        [Fact]
        public void A_段の山_段の中で確保した分だけ上がる()
        {
            // 前のテストのごみが残っていると、段の中の確保で GC が走ってその分の working set が減り、確保した分が見えなくなる。先に片付ける
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, true, true);
            var l_始め = Environment.WorkingSet;
            var l_段 = new StageTimer("test-stage");
            V_確保して見張る();
            l_段.Dispose();
            Assert.True(l_段.A_段の山 - l_始め >= C_上がった下限, $"stage peak {l_段.A_段の山}, start {l_始め}");
        }

        /// <summary>
        /// 入れ子の段では、外の段の山が内の段の山以上になる
        /// </summary>
        [Fact]
        public void A_段の山_外の段は内の段以上()
        {
            var l_外 = new StageTimer("test-outer");
            var l_内 = new StageTimer("test-inner");
            V_確保して見張る();
            l_内.Dispose();
            l_外.Dispose();
            Assert.True(l_外.A_段の山 >= l_内.A_段の山, $"outer {l_外.A_段の山}, inner {l_内.A_段の山}");
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 大きな配列を確保してページごとに書き、生きているうちに見張りに working set を読ませる
        /// </summary>
        private static void V_確保して見張る()
        {
            var l_配列 = new byte[C_確保する大きさ];
            for (var i = 0; i < l_配列.Length; i += C_ページ)
            {
                l_配列[i] = 1;
            }

            StageTimer.V_見張る();
            GC.KeepAlive(l_配列);
        }

        #endregion
    }
}
