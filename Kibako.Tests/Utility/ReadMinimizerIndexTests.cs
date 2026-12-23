using Kibako.Commons;
using Kibako.Utilities;

namespace Kibako.Tests.Utility
{
    /// <summary>
    /// minimizer 索引の「出てくるか」が、リードとその逆相補を愚直に探した結果と一致することの検証
    /// </summary>
    public class ReadMinimizerIndexTests
    {
        #region 定数

        /// <summary>
        /// 表区切り
        /// </summary>
        private const string C_表区切り = "|";

        #endregion

        #region 公開メソッド

        /// <summary>
        /// 愚直な照合と一致する
        /// </summary>
        /// <param name="p_種"></param>
        /// <param name="p_誤り率"></param>
        [Theory]
        [InlineData(1, 0.02D)]
        [InlineData(2, 0.0D)]
        [InlineData(3, 0.05D)]
        public void V_愚直な照合と一致する(int p_種, double p_誤り率)
        {
            var l_乱数 = new Random(p_種);
            var l_反復 = new string([..Enumerable.Range(0, 60).Select(_ => Consts.塩基文字[l_乱数.Next(4)])]);
            var l_ゲノム = string.Concat(Enumerable.Range(0, 20).Select(i => i % 7 == 3 ? l_反復 : new string([..Enumerable.Range(0, 100).Select(_ => Consts.塩基文字[l_乱数.Next(4)])])));
            var l_リード群 = new List<string>();
            for (var i = 0; i < 400; i++)
            {
                var l_長さ = l_乱数.Next(20, 151);
                var l_開始 = l_乱数.Next(0, l_ゲノム.Length - l_長さ);
                var l_文字 = l_ゲノム.Substring(l_開始, l_長さ).ToCharArray();
                for (var j = 0; j < l_文字.Length; j++)
                {
                    if (l_乱数.NextDouble() < p_誤り率)
                    {
                        l_文字[j] = l_乱数.Next(10) == 0 ? 'N' : Consts.塩基文字[l_乱数.Next(4)];
                    }
                }

                var l_リード = new string(l_文字);
                l_リード群.Add(l_乱数.Next(2) == 0 ? l_リード : Get_逆相補(l_リード));
            }

            var l_索引 = ReadMinimizerIndex.V_構築(() => l_リード群);
            var l_全文 = string.Join(C_表区切り, l_リード群.SelectMany(static x => new[] { x, Get_逆相補(x) }));
            var l_調べる = new List<string>();
            for (var i = 0; i < 3_000; i++)
            {
                var l_長さ = l_乱数.Next(ReadMinimizerIndex.C_最短の問い合わせ長, 90);
                var l_元 = i % 3 == 0 ? l_ゲノム : l_リード群[l_乱数.Next(l_リード群.Count)];
                if (l_元.Length < l_長さ)
                {
                    continue;
                }

                var l_配列 = l_元.Substring(l_乱数.Next(0, l_元.Length - l_長さ + 1), l_長さ);
                if (!l_配列.Contains('N'))
                {
                    l_調べる.Add(i % 2 == 0 ? l_配列 : Get_逆相補(l_配列));
                }
            }

            foreach (var l_配列 in l_調べる)
            {
                Assert.True(l_全文.Contains(l_配列, StringComparison.Ordinal) == l_索引.Has出現(l_配列), l_配列);
            }
        }

        /// <summary>
        /// 窓の種数 17 の索引 (直接作ったものと、既定の索引から窓違いで作ったもの) も、愚直な照合と一致する (31〜89 塩基の問い合わせ)
        /// </summary>
        /// <param name="p_種"></param>
        /// <param name="p_誤り率"></param>
        [Theory]
        [InlineData(1, 0.02D)]
        [InlineData(2, 0.0D)]
        [InlineData(3, 0.05D)]
        public void V_窓17の索引も愚直な照合と一致する(int p_種, double p_誤り率)
        {
            var (l_リード群, l_調べる, l_全文) = Get_照合データ(p_種, p_誤り率, ReadMinimizerIndex.C_短い問い合わせの最短長);
            var l_窓17 = ReadMinimizerIndex.V_構築(() => l_リード群, 17);
            var l_既定から = ReadMinimizerIndex.V_構築(() => l_リード群).Get_窓違い(17);
            foreach (var l_配列 in l_調べる)
            {
                var l_期待 = l_全文.Contains(l_配列, StringComparison.Ordinal);
                Assert.True(l_期待 == l_窓17.Has出現(l_配列), l_配列);
                Assert.True(l_期待 == l_既定から.Has出現(l_配列), l_配列);
            }
        }

        /// <summary>
        /// 窓違いで作った窓 17 の索引と、窓 17 で直接作った索引は、同じ問い合わせに同じ出現数を返す
        /// </summary>
        [Fact]
        public void Get_窓違い17は窓17で直接作った索引と出現数が一致する()
        {
            var (l_リード群, l_調べる, _) = Get_照合データ(1, 0.02D, ReadMinimizerIndex.C_短い問い合わせの最短長);
            var l_窓17 = ReadMinimizerIndex.V_構築(() => l_リード群, 17);
            var l_既定から = ReadMinimizerIndex.V_構築(() => l_リード群).Get_窓違い(17);
            foreach (var l_配列 in l_調べる)
            {
                Assert.Equal(l_窓17.Get_出現数(l_配列, 100), l_既定から.Get_出現数(l_配列, 100));
            }
        }

        /// <summary>
        /// 別の窓の索引から窓違いで作った索引と、リードから直接作った索引は、出現数・全窓の判定・前後の塩基で同じ答えを返す<br/>
        /// (詰めたリードと区間は窓に依らないので、窓 17 から窓 27 を作っても、窓 27 から窓 17 を作っても同じ)
        /// </summary>
        /// <param name="p_元の窓">先に作る索引の窓の種数</param>
        /// <param name="p_作る窓">窓違いで作る索引の窓の種数</param>
        [Theory]
        [InlineData(17, 27)]
        [InlineData(27, 17)]
        public void Get_窓違いはリードから直接作った索引と答えが一致する(int p_元の窓, int p_作る窓)
        {
            var (l_リード群, l_調べる, _) = Get_照合データ(5, 0.02D, ReadMinimizerIndex.C_最短の問い合わせ長);
            var l_直接 = ReadMinimizerIndex.V_構築(() => l_リード群, p_作る窓);
            var l_窓違い = ReadMinimizerIndex.V_構築(() => l_リード群, p_元の窓).Get_窓違い(p_作る窓);
            Assert.Equal(l_直接.A_使用量, l_窓違い.A_使用量);
            Assert.Equal(l_直接.A_塩基数, l_窓違い.A_塩基数);
            Assert.Equal(p_作る窓, l_窓違い.A_窓の種数);
            foreach (var l_配列 in l_調べる)
            {
                Assert.Equal(l_直接.Get_出現数(l_配列, 100), l_窓違い.Get_出現数(l_配列, 100));
                Assert.Equal(l_直接.Get_前後群(l_配列, 30, 20), l_窓違い.Get_前後群(l_配列, 30, 20));
            }

            var l_連結 = string.Concat(l_調べる.Take(40));
            var l_窓長 = l_直接.A_最短の問い合わせ長;
            var l_直接の結果 = new bool[l_連結.Length - l_窓長 + 1];
            var l_窓違いの結果 = new bool[l_連結.Length - l_窓長 + 1];
            l_直接.V_判定_出現_全窓(l_連結.AsSpan(), l_窓長, l_直接の結果.AsSpan());
            l_窓違い.V_判定_出現_全窓(l_連結.AsSpan(), l_窓長, l_窓違いの結果.AsSpan());
            Assert.Equal(l_直接の結果, l_窓違いの結果);
            Assert.Contains(true, l_直接の結果);
        }

        /// <summary>
        /// 窓 17 の索引は、最短の問い合わせ長 (31) に満たない 30 塩基の配列を拒む
        /// </summary>
        [Fact]
        public void V_窓17の索引は31塩基未満の配列を拒む()
        {
            var l_乱数 = new Random(4);
            var l_リード = new string([..Enumerable.Range(0, 100).Select(_ => Consts.塩基文字[l_乱数.Next(4)])]);
            var l_索引 = ReadMinimizerIndex.V_構築(() => [l_リード], 17);
            _ = Assert.Throws<ArgumentException>(() => l_索引.Get_出現数(l_リード.AsSpan(0, 30), 1));
        }

        /// <summary>
        /// 既定の窓の索引は、最短の問い合わせ長 (41) に満たない 31〜40 塩基の配列を、今までどおり拒む
        /// </summary>
        /// <param name="p_長さ">問い合わせの長さ</param>
        [Theory]
        [InlineData(31)]
        [InlineData(35)]
        [InlineData(40)]
        public void V_既定の窓の索引は41塩基未満の配列を拒む(int p_長さ)
        {
            var l_乱数 = new Random(6);
            var l_リード = new string([..Enumerable.Range(0, 100).Select(_ => Consts.塩基文字[l_乱数.Next(4)])]);
            var l_索引 = ReadMinimizerIndex.V_構築(() => [l_リード]);
            _ = Assert.Throws<ArgumentException>(() => l_索引.Get_出現数(l_リード.AsSpan(0, p_長さ), 1));
        }

        /// <summary>
        /// 錨の直前と直後を、リードが逆相補で入っていても錨の向きで返す
        /// </summary>
        [Fact]
        public void Get_前後群_錨の向きで前後を返す()
        {
            var l_乱数 = new Random(5);
            var l_ゲノム = new string([..Enumerable.Range(0, 300).Select(_ => Consts.塩基文字[l_乱数.Next(4)])]);
            var l_索引 = ReadMinimizerIndex.V_構築(() => [l_ゲノム.Substring(50, 150), Get_逆相補(l_ゲノム.Substring(80, 150))]);
            var l_錨 = l_ゲノム.Substring(120, ReadMinimizerIndex.C_最短の問い合わせ長);
            var l_錨の終わり = 120 + ReadMinimizerIndex.C_最短の問い合わせ長;
            var l_前後群 = l_索引.Get_前後群(l_錨, 200, 10).OrderBy(x => x.A_前.Length).ToList();
            Assert.Equal([(l_ゲノム[80..120], l_ゲノム[l_錨の終わり..230]), (l_ゲノム[50..120], l_ゲノム[l_錨の終わり..200])], l_前後群);
        }

        /// <summary>
        /// 多くのリードに出てくる配列も、同じ場所を二重に数えずに上限まで数える
        /// </summary>
        /// <param name="p_上限">数え上げの上限</param>
        /// <param name="p_期待">期待する出現数</param>
        [Theory]
        [InlineData(100_000, 20_000)]
        [InlineData(5_000, 5_000)]
        public void Get_出現数_多く出てくる配列も上限まで重ねずに数える(int p_上限, int p_期待)
        {
            var l_乱数 = new Random(9);
            var l_単位 = new string([..Enumerable.Range(0, 60).Select(_ => Consts.塩基文字[l_乱数.Next(4)])]);
            var l_索引 = ReadMinimizerIndex.V_構築(() => Enumerable.Repeat(l_単位, 20_000));
            Assert.Equal(p_期待, l_索引.Get_出現数(l_単位.AsSpan(5, ReadMinimizerIndex.C_最短の問い合わせ長), p_上限));
        }

        /// <summary>
        /// 全窓の判定は、窓ごとに「窓に N が無ければ Has 出現、あれば false」と一致する (窓 27 と窓 17 の索引、窓長 31〜60 のうち索引の最短以上)
        /// </summary>
        /// <param name="p_窓の種数">索引の窓の種数</param>
        [Theory]
        [InlineData(27)]
        [InlineData(17)]
        public void V_判定_出現_全窓は窓ごとのHas出現と一致する(int p_窓の種数)
        {
            var (l_リード群, l_調べる, _) = Get_照合データ(7, 0.02D, ReadMinimizerIndex.C_短い問い合わせの最短長);
            var l_索引 = ReadMinimizerIndex.V_構築(() => l_リード群, p_窓の種数);
            var l_乱数 = new Random(11);
            for (var k = 0; k < 60; k++)
            {
                var l_長さ = l_乱数.Next(50, 401);
                var l_連結 = string.Concat(Enumerable.Range(0, 20).Select(_ => l_調べる[l_乱数.Next(l_調べる.Count)]));
                var l_文字 = l_連結.Substring(0, l_長さ).ToCharArray();
                for (var j = 0; j < l_文字.Length; j++)
                {
                    if (l_乱数.Next(40) == 0)
                    {
                        l_文字[j] = 'N';
                    }
                }

                var l_配列 = new string(l_文字);
                for (var l_窓 = Math.Max(31, l_索引.A_最短の問い合わせ長); l_窓 <= 60 && l_窓 <= l_配列.Length; l_窓++)
                {
                    var l_結果 = new bool[l_配列.Length - l_窓 + 1];
                    l_索引.V_判定_出現_全窓(l_配列.AsSpan(), l_窓, l_結果.AsSpan());
                    for (var i = 0; i < l_結果.Length; i++)
                    {
                        var l_窓の配列 = l_配列.AsSpan(i, l_窓);
                        var l_期待 = !l_窓の配列.Contains('N') && l_索引.Has出現(l_窓の配列);
                        Assert.True(l_期待 == l_結果[i], $"窓 {l_窓} の開始 {i}");
                    }
                }
            }
        }

        /// <summary>
        /// 最初の窓の種の束が C_窓を替える束の大きさ を超える問い合わせ (G が 45 続いたあとに 20 塩基) も、Get_出現数・Has出現 がリードを総当たりで数えた数と一致する<br/>
        /// リードは、末尾に G が 60〜110 続く 300 本 (G の 15-mer の束が 4,096 項目を超える) と、問い合わせを 0〜5 本ずつ両方の向きで含む 160 本
        /// </summary>
        [Fact]
        public void Get_出現数_最初の窓の束が大きくても総当たりの数と一致する()
        {
            var (l_リード群, l_問い合わせ群) = Get_G_の連なりのデータ(21);
            var l_索引 = ReadMinimizerIndex.V_構築(() => l_リード群);

            foreach (var l_配列 in l_問い合わせ群)
            {
                var l_数 = Get_総当たりの数(l_リード群, l_配列);
                Assert.True(Math.Min(l_数, 1_000) == l_索引.Get_出現数(l_配列, 1_000), l_配列);
                Assert.True((l_数 > 0) == l_索引.Has出現(l_配列), l_配列);
            }

            Assert.Contains(l_問い合わせ群, x => Get_総当たりの数(l_リード群, x) > 0);
            Assert.Contains(l_問い合わせ群, x => Get_総当たりの数(l_リード群, x) == 0);
        }

        /// <summary>
        /// 最初の窓の種の束が大きい窓を含む配列でも、全窓の判定がリードを総当たりで探した結果と一致する (問い合わせ 6 つをつないだ配列、窓長 41・52・70)
        /// </summary>
        [Fact]
        public void V_判定_出現_全窓_最初の窓の束が大きくても総当たりと一致する()
        {
            var (l_リード群, l_問い合わせ群) = Get_G_の連なりのデータ(22);
            var l_索引 = ReadMinimizerIndex.V_構築(() => l_リード群);
            var l_配列 = string.Concat(l_問い合わせ群.Take(6));
            foreach (var l_窓 in new[] { 41, 52, 70 })
            {
                var l_結果 = new bool[l_配列.Length - l_窓 + 1];
                l_索引.V_判定_出現_全窓(l_配列.AsSpan(), l_窓, l_結果.AsSpan());
                for (var i = 0; i < l_結果.Length; i++)
                {
                    Assert.True((Get_総当たりの数(l_リード群, l_配列.Substring(i, l_窓)) > 0) == l_結果[i], $"窓 {l_窓} の開始 {i}");
                }
            }
        }

        /// <summary>
        /// 全窓の判定は、窓長が索引の最短の問い合わせ長に満たない場合と、結果の長さが合わない場合に ArgumentException を投げる
        /// </summary>
        [Fact]
        public void V_判定_出現_全窓は窓の短さと結果の長さの違いを拒む()
        {
            var l_乱数 = new Random(12);
            var l_配列 = new string([..Enumerable.Range(0, 100).Select(_ => Consts.塩基文字[l_乱数.Next(4)])]);
            var l_索引 = ReadMinimizerIndex.V_構築(() => [l_配列], 17);
            Assert.Throws<ArgumentException>(() => l_索引.V_判定_出現_全窓(l_配列.AsSpan(), 30, new bool[71]));
            Assert.Throws<ArgumentException>(() => l_索引.V_判定_出現_全窓(l_配列.AsSpan(), 41, new bool[10]));
        }

        /// <summary>
        /// 種と位置の並びは、前の手順 (位置の順に並べ、種の上位 10 ビットで順を崩さずに振り分け、振り分け先ごとに並べる) で並べた並びと要素ごとに一致する<br/>
        /// 区間は 4,096 個 (1 束) より多くし、短いゲノムから重なるリードを取って、同じ種が別の束から同じ振り分け先へ入るようにする。
        /// 窓違いで作った索引も同じ並びになる
        /// </summary>
        /// <param name="p_窓の種数">minimizer を選ぶ窓の種数</param>
        [Theory]
        [InlineData(17)]
        [InlineData(27)]
        public void 種と位置の並びは前の振り分けの手順で並べた並びと一致する(int p_窓の種数)
        {
            var l_乱数 = new Random(31);
            var l_ゲノム = new string([.. Enumerable.Range(0, 3_000).Select(_ => Consts.塩基文字[l_乱数.Next(4)])]);
            List<string> l_リード群 = [];
            for (var i = 0; i < 6_000; i++)
            {
                var l_長さ = l_乱数.Next(60, 151);
                var l_リード = l_ゲノム.Substring(l_乱数.Next(l_ゲノム.Length - l_長さ), l_長さ).ToCharArray();
                if (i % 7 == 0)
                {
                    l_リード[l_乱数.Next(l_リード.Length)] = 'N';
                }

                l_リード群.Add(new string(l_リード));
            }

            for (var i = 0; i < 3_000; i++)
            {
                l_リード群.Add(new string([.. Enumerable.Range(0, l_乱数.Next(45, 151)).Select(_ => Consts.塩基文字[l_乱数.Next(4)])]));
            }

            var l_索引 = ReadMinimizerIndex.V_構築(() => l_リード群, p_窓の種数);
            Assert.True(l_索引.A_区間数 > 4_096 * 2);
            var (l_種, l_位置) = l_索引.Get_種と位置の写し();

            // 前の手順: 位置の順 (束の順・束の中で集めた順と同じ) に並べ、順を崩さずに振り分けて、振り分け先ごとに並べる
            var l_位置の順 = Enumerable.Range(0, l_種.Length).OrderBy(i => l_位置[i]).ToArray();
            Assert.Equal(l_位置の順.Length, l_位置の順.Select(i => l_位置[i]).Distinct().Count());
            var l_期待の種 = new uint[l_種.Length];
            var l_期待の位置 = new long[l_種.Length];
            var l_先頭 = new int[(1 << 10) + 1];
            foreach (var l_値 in l_種)
            {
                l_先頭[(l_値 >> 20) + 1]++;
            }

            for (var i = 0; i < 1 << 10; i++)
            {
                l_先頭[i + 1] += l_先頭[i];
            }

            var l_書く = (int[])l_先頭.Clone();
            foreach (var i in l_位置の順)
            {
                var l_先 = l_書く[l_種[i] >> 20]++;
                l_期待の種[l_先] = l_種[i];
                l_期待の位置[l_先] = l_位置[i];
            }

            for (var b = 0; b < 1 << 10; b++)
            {
                l_期待の種.AsSpan(l_先頭[b], l_先頭[b + 1] - l_先頭[b]).Sort(l_期待の位置.AsSpan(l_先頭[b], l_先頭[b + 1] - l_先頭[b]));
            }

            Assert.Equal(l_期待の種, l_種);
            Assert.Equal(l_期待の位置, l_位置);
            Assert.True(l_種.Zip(l_種.Skip(1)).All(x => x.First <= x.Second));

            // 同じ種が何度も出てくる (短いゲノムから取ったリードは、区間 4,096 個ずつの束をまたいで同じ種を持つ)
            Assert.True(l_種.Length > l_種.Distinct().Count());

            var l_別の窓 = p_窓の種数 == 17 ? 27 : 17;
            var (l_窓違いの種, l_窓違いの位置) = ReadMinimizerIndex.V_構築(() => l_リード群, l_別の窓).Get_窓違い(p_窓の種数).Get_種と位置の写し();
            Assert.Equal(l_種, l_窓違いの種);
            Assert.Equal(l_位置, l_窓違いの位置);
        }

        /// <summary>
        /// リードを詰め終えたら、minimizer を集める前に、渡した処理を 1 回呼ぶ
        /// </summary>
        [Fact]
        public void V_構築_詰め終えたら渡した処理を1回呼ぶ()
        {
            var l_乱数 = new Random(13);
            List<string> l_リード群 = [.. Enumerable.Range(0, 50).Select(_ => new string([.. Enumerable.Range(0, 100).Select(_ => Consts.塩基文字[l_乱数.Next(4)])]))];
            var l_回数 = 0;
            var l_索引 = ReadMinimizerIndex.V_構築(() => l_リード群, 17, () => l_回数++);
            Assert.Equal(1, l_回数);
            var (l_種, l_位置) = ReadMinimizerIndex.V_構築(() => l_リード群, 17).Get_種と位置の写し();
            Assert.Equal(l_種, l_索引.Get_種と位置の写し().A_種);
            Assert.Equal(l_位置, l_索引.Get_種と位置の写し().A_位置);
        }

        /// <summary>
        /// 大きさの見込みを渡しても、ちょうど・小さすぎる・大きすぎるのどれでも、見込みなしで作った索引と同じになる<br/>
        /// リードは詰める束 (8,192 本) より多くし、束の途中で広げる経路も通す
        /// </summary>
        /// <param name="p_割合">正しい大きさに対する見込みの割合</param>
        [Theory]
        [InlineData(1.0D)]
        [InlineData(0.0001D)]
        [InlineData(0.6D)]
        [InlineData(1.7D)]
        public void V_構築_大きさの見込みが違っても同じ索引になる(double p_割合)
        {
            var l_乱数 = new Random(29);
            List<string> l_リード群 = [.. Enumerable.Range(0, 20_000).Select(i => new string([.. Enumerable.Range(0, 40 + (i % 50)).Select(_ => l_乱数.Next(300) == 0 ? 'N' : Consts.塩基文字[l_乱数.Next(4)])]))];
            var l_基準 = ReadMinimizerIndex.V_構築(() => l_リード群, 17);
            var l_索引 = ReadMinimizerIndex.V_構築(() => l_リード群, 17, null, ((long)(l_基準.A_塩基数 * p_割合), (int)(l_基準.A_区間数 * p_割合)));
            Assert.Equal(l_基準.A_塩基数, l_索引.A_塩基数);
            Assert.Equal(l_基準.A_区間数, l_索引.A_区間数);
            Assert.Equal(l_基準.A_使用量, l_索引.A_使用量);
            foreach (var (l_正, l_今) in new[] { (l_基準, l_索引), (l_基準.Get_窓違い(27), l_索引.Get_窓違い(27)) })
            {
                var (l_正の種, l_正の位置) = l_正.Get_種と位置の写し();
                var (l_今の種, l_今の位置) = l_今.Get_種と位置の写し();
                Assert.Equal(l_正の種, l_今の種);
                Assert.Equal(l_正の位置, l_今の位置);
            }

            foreach (var l_リード in l_リード群.Where(static x => !x.Contains('N')).Take(500))
            {
                Assert.Equal(l_基準.Get_前後群(l_リード.AsSpan(4, 31), 10, 5), l_索引.Get_前後群(l_リード.AsSpan(4, 31), 10, 5));
            }
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 逆相補
        /// </summary>
        /// <param name="p_配列"></param>
        /// <returns></returns>
        private static string Get_逆相補(string p_配列)
        {
            return new string([..p_配列.Reverse().Select(static x => x switch
            {
                'A' => 'T',
                'C' => 'G',
                'G' => 'C',
                'T' => 'A',
                _ => 'N'
            })]);
        }

        /// <summary>
        /// G の連なりのリードと、G が 45 続いたあとに 20 塩基が続く問い合わせを作る<br/>
        /// リードは、乱数の 30〜60 塩基のあとに G が 60〜110 続く 300 本 (半分は逆相補) と、乱数の 20 塩基 + 問い合わせ + 乱数の 30 塩基を、問い合わせごとに 0〜5 本 (向きは交互)。<br/>
        /// 問い合わせは 32 個 (半分は逆相補の向きで問い合わせる)
        /// </summary>
        /// <param name="p_種">乱数の種</param>
        /// <returns>(リード群, 問い合わせ群)</returns>
        private static (List<string> A_リード群, List<string> A_問い合わせ群) Get_G_の連なりのデータ(int p_種)
        {
            var l_乱数 = new Random(p_種);
            string Get_乱数の配列(int p_長さ) => new([.. Enumerable.Range(0, p_長さ).Select(_ => Consts.塩基文字[l_乱数.Next(4)])]);
            var l_リード群 = new List<string>();
            for (var i = 0; i < 300; i++)
            {
                var l_リード = Get_乱数の配列(l_乱数.Next(30, 61)) + new string(Consts.塩基コード.G, l_乱数.Next(60, 111));
                l_リード群.Add(i % 2 == 0 ? l_リード : Get_逆相補(l_リード));
            }

            var l_問い合わせ群 = new List<string>();
            for (var i = 0; i < 32; i++)
            {
                var l_配列 = new string(Consts.塩基コード.G, 45) + Get_乱数の配列(20);
                for (var n = 0; n < i % 6; n++)
                {
                    var l_リード = Get_乱数の配列(20) + l_配列 + Get_乱数の配列(30);
                    l_リード群.Add(n % 2 == 0 ? l_リード : Get_逆相補(l_リード));
                }

                l_問い合わせ群.Add(i % 2 == 0 ? l_配列 : Get_逆相補(l_配列));
            }

            return (l_リード群, l_問い合わせ群);
        }

        /// <summary>
        /// リードの中に、配列か逆相補が出てくる場所の数を総当たりで数える (重なりも別に数える)
        /// </summary>
        /// <param name="p_リード群">リード群</param>
        /// <param name="p_配列">配列</param>
        /// <returns>出てくる場所の数</returns>
        private static int Get_総当たりの数(List<string> p_リード群, string p_配列)
        {
            var l_逆 = Get_逆相補(p_配列);
            var l_数 = 0;
            foreach (var l_リード in p_リード群)
            {
                for (var i = 0; i + p_配列.Length <= l_リード.Length; i++)
                {
                    l_数 += (l_リード.AsSpan(i, p_配列.Length).SequenceEqual(p_配列) ? 1 : 0) + (l_リード.AsSpan(i, p_配列.Length).SequenceEqual(l_逆) ? 1 : 0);
                }
            }

            return l_数;
        }

        /// <summary>
        /// 愚直な照合と比べるための、リード群・問い合わせ群・全文を作る
        /// </summary>
        /// <param name="p_種">乱数の種</param>
        /// <param name="p_誤り率">リードに入れる誤りの率</param>
        /// <param name="p_最短">問い合わせの最短長</param>
        /// <returns>(リード群, 問い合わせ群, リードとその逆相補をつないだ全文)</returns>
        private static (List<string> A_リード群, List<string> A_調べる, string A_全文) Get_照合データ(int p_種, double p_誤り率, int p_最短)
        {
            var l_乱数 = new Random(p_種);
            var l_反復 = new string([..Enumerable.Range(0, 60).Select(_ => Consts.塩基文字[l_乱数.Next(4)])]);
            var l_ゲノム = string.Concat(Enumerable.Range(0, 20).Select(i => i % 7 == 3 ? l_反復 : new string([..Enumerable.Range(0, 100).Select(_ => Consts.塩基文字[l_乱数.Next(4)])])));
            var l_リード群 = new List<string>();
            for (var i = 0; i < 400; i++)
            {
                var l_長さ = l_乱数.Next(20, 151);
                var l_開始 = l_乱数.Next(0, l_ゲノム.Length - l_長さ);
                var l_文字 = l_ゲノム.Substring(l_開始, l_長さ).ToCharArray();
                for (var j = 0; j < l_文字.Length; j++)
                {
                    if (l_乱数.NextDouble() < p_誤り率)
                    {
                        l_文字[j] = l_乱数.Next(10) == 0 ? 'N' : Consts.塩基文字[l_乱数.Next(4)];
                    }
                }

                var l_リード = new string(l_文字);
                l_リード群.Add(l_乱数.Next(2) == 0 ? l_リード : Get_逆相補(l_リード));
            }

            var l_全文 = string.Join(C_表区切り, l_リード群.SelectMany(static x => new[] { x, Get_逆相補(x) }));
            var l_調べる = new List<string>();
            for (var i = 0; i < 3_000; i++)
            {
                var l_長さ = l_乱数.Next(p_最短, 90);
                var l_元 = i % 3 == 0 ? l_ゲノム : l_リード群[l_乱数.Next(l_リード群.Count)];
                if (l_元.Length < l_長さ)
                {
                    continue;
                }

                var l_配列 = l_元.Substring(l_乱数.Next(0, l_元.Length - l_長さ + 1), l_長さ);
                if (!l_配列.Contains('N'))
                {
                    l_調べる.Add(i % 2 == 0 ? l_配列 : Get_逆相補(l_配列));
                }
            }

            return (l_リード群, l_調べる, l_全文);
        }

        #endregion
    }
}
