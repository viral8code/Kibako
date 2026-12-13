using System.Runtime.CompilerServices;
using Kibako.Commons;
using Kibako.Core;

namespace Kibako.Cores.UnitigBuilding
{
    /// <summary>
    /// k-mer から、それが載る unitig (符号付き ID、負は逆鎖) と開始位置を引く索引<br/>
    /// k-mer そのものは持たず、正準の向きの 1 か所 (unitig ID と位置) と指紋だけを開番地法の表に置き、引くときは unitig の配列と照合して指紋の衝突を弾く<br/>
    /// 1 件 12 バイト。正逆の両鎖を 1 件で持ち、逆の向きで引かれたら位置を裏返して返す<br/>
    /// 引いた結果は、正逆の両鎖を 1 件ずつ辞書へ登録していた作り (同じ符号付き ID なら先の位置を残し、違う ID が来たら曖昧にする) と一致する
    /// </summary>
    internal sealed class UnitigKmer索引
    {
        #region 定数

        /// <summary>
        /// 表の埋まり具合の上限 (線形探査なので、埋まりすぎると無い k-mer を引くときの探査が長くなる)
        /// </summary>
        private const double C_埋まり率の上限 = 0.65;

        /// <summary>
        /// 位置の欄で曖昧を表す印
        /// </summary>
        private const int C_曖昧の印 = int.MinValue;

        /// <summary>
        /// 位置の欄から印を除くマスク
        /// </summary>
        private const int C_位置のマスク = int.MaxValue;

        #endregion

        #region 内部型

        /// <summary>
        /// 表の 1 枠 (unitig ID が 0 なら空き)
        /// </summary>
        private struct 枠
        {
            /// <summary>
            /// 指紋
            /// </summary>
            public uint A_指紋;

            /// <summary>
            /// 正準の向きで載る unitig の符号付き ID
            /// </summary>
            public int A_ID;

            /// <summary>
            /// その向きの配列での開始位置 (最上位ビットが曖昧の印)
            /// </summary>
            public int A_位置;
        }

        #endregion

        #region 内部変数

        /// <summary>
        /// 開番地法の表
        /// </summary>
        private 枠[] _表;

        /// <summary>
        /// 正逆両鎖の unitig 配列を、頂点番号の順に 1 塩基 2 bit で上位側から詰めてつなげたもの (照合に使う、末尾に 1 語の余白)
        /// </summary>
        private readonly ulong[] _詰めた配列;

        /// <summary>
        /// 頂点番号ごとの、詰めた配列での開始塩基位置 (頂点数 + 1 個、最後は全体の塩基数)
        /// </summary>
        private readonly long[] _頂点の開始;

        /// <summary>
        /// k-mer 長
        /// </summary>
        private readonly int _k長;

        /// <summary>
        /// 1 つの k-mer の語数
        /// </summary>
        private readonly int _語数;

        /// <summary>
        /// 曖昧のときに返す unitig ID
        /// </summary>
        private readonly int _曖昧の番兵;

        #endregion

        #region プロパティ

        /// <summary>
        /// 登録した正準 k-mer の種類数
        /// </summary>
        public long A_件数 { get; }

        /// <summary>
        /// 表の枠数
        /// </summary>
        public long A_枠数 => this._表.LongLength;

        /// <summary>
        /// 正逆の両鎖を 1 件ずつ登録したときに数えた、曖昧になった登録の数 (以前の作りのログと同じ数)
        /// </summary>
        public int A_曖昧登録数 { get; }

        /// <summary>
        /// k-mer 長未満で登録しなかった unitig の数
        /// </summary>
        public int A_短すぎるunitig数 { get; }

        #endregion

        #region コンストラクタ

        /// <summary>
        /// unitig の配列から索引を作る
        /// </summary>
        /// <param name="p_unitig配列">正逆両鎖の unitig 配列 (頂点番号 2n が unitig n の順鎖、2n+1 が逆鎖、0 と 1 は空)</param>
        /// <param name="p_k長">k-mer 長</param>
        /// <param name="p_曖昧の番兵">曖昧な k-mer を引いたときに返す unitig ID</param>
        public UnitigKmer索引(List<string> p_unitig配列, int p_k長, int p_曖昧の番兵)
        {
            this._k長 = p_k長;
            this._語数 = (p_k長 + 31) >> 5;
            this._曖昧の番兵 = p_曖昧の番兵;
            long l_位置の総数 = 0;
            var l_短すぎる数 = 0;
            for (var l_頂点 = 2; l_頂点 < p_unitig配列.Count; l_頂点 += 2)
            {
                var l_長さ = p_unitig配列[l_頂点].Length;
                if (l_長さ < p_k長)
                {
                    l_短すぎる数++;
                    continue;
                }

                l_位置の総数 += l_長さ - p_k長 + 1;
            }

            this.A_短すぎるunitig数 = l_短すぎる数;
            (this._詰めた配列, this._頂点の開始) = Get_詰めた配列(p_unitig配列);
            var l_枠数 = Math.Max(16L, (long)Math.Ceiling(l_位置の総数 / C_埋まり率の上限) + 1);
            if (l_枠数 > Array.MaxLength)
            {
                throw new InvalidOperationException($"k-mer 索引の枠数 {l_枠数} が配列の上限を超える");
            }

            this._表 = new 枠[l_枠数];
            var l_窓 = new 両鎖転がし(p_k長);
            long l_件数 = 0;
            var l_曖昧数 = 0;
            for (var l_頂点 = 2; l_頂点 < p_unitig配列.Count; l_頂点 += 2)
            {
                var l_配列 = p_unitig配列[l_頂点];
                if (l_配列.Length < p_k長)
                {
                    continue;
                }

                var l_ID = l_頂点 >> 1;
                l_窓.V_初期化();
                for (var i = 0; i < l_配列.Length; i++)
                {
                    if (!l_窓.Is成功_追加(l_配列[i]))
                    {
                        continue;
                    }

                    var l_開始位置 = i - p_k長 + 1;
                    var l_比較 = Get_比較(l_窓.A_順鎖, l_窓.A_逆鎖);
                    var l_正準 = l_比較 <= 0 ? l_窓.A_順鎖 : l_窓.A_逆鎖;
                    var l_登録ID = l_比較 <= 0 ? l_ID : -l_ID;
                    var l_登録位置 = l_比較 <= 0 ? l_開始位置 : l_配列.Length - p_k長 - l_開始位置;
                    var l_ハッシュ = Get_ハッシュ(l_正準);
                    var l_指紋 = Get_指紋(l_ハッシュ);
                    var l_番地 = this.Get_番地(l_ハッシュ);
                    while (true)
                    {
                        ref var l_枠 = ref this._表[l_番地];
                        if (l_枠.A_ID == 0)
                        {
                            l_枠.A_指紋 = l_指紋;
                            l_枠.A_ID = l_登録ID;
                            l_枠.A_位置 = l_比較 == 0 ? l_登録位置 | C_曖昧の印 : l_登録位置;
                            l_件数++;
                            if (l_比較 == 0)
                            {
                                // 自分自身と逆相補が同じ k-mer は、両鎖を登録した時点で違う ID が重なり曖昧になる (1 件)
                                l_曖昧数++;
                            }

                            break;
                        }

                        if (l_枠.A_指紋 == l_指紋 && this.Is一致(l_正準, l_枠.A_ID, l_枠.A_位置 & C_位置のマスク))
                        {
                            if (l_枠.A_位置 >= 0 && l_枠.A_ID != l_登録ID)
                            {
                                // 両鎖それぞれの登録が曖昧になるので 2 件
                                l_枠.A_位置 |= C_曖昧の印;
                                l_曖昧数 += 2;
                            }

                            break;
                        }

                        l_番地 = l_番地 + 1 == this._表.LongLength ? 0 : l_番地 + 1;
                    }
                }
            }

            this.A_件数 = l_件数;
            this.A_曖昧登録数 = l_曖昧数;
        }

        #endregion

        #region 公開メソッド

        /// <summary>
        /// 塩基 ID (1=A,2=C,3=G,4=T) の列で表した k-mer を引く
        /// </summary>
        /// <param name="p_塩基ID列">k 塩基の塩基 ID 列</param>
        /// <param name="p_値">載る unitig の符号付き ID と開始位置 (曖昧なら ID が番兵、位置は 0)</param>
        /// <returns>索引にあれば true</returns>
        public bool TryGetValue(ReadOnlySpan<byte> p_塩基ID列, out (int A_unitigID, int A_開始位置) p_値)
        {
            var l_窓 = new 両鎖転がし(this._k長);
            foreach (var l_塩基ID in p_塩基ID列)
            {
                _ = l_窓.Is成功_追加_ID(l_塩基ID);
            }

            return this.TryGetValue(l_窓, out p_値);
        }

        /// <summary>
        /// 転がしている窓の k-mer を引く
        /// </summary>
        /// <param name="p_窓">k 塩基そろった窓</param>
        /// <param name="p_値">載る unitig の符号付き ID と開始位置 (曖昧なら ID が番兵、位置は 0)</param>
        /// <returns>索引にあれば true</returns>
        public bool TryGetValue(両鎖転がし p_窓, out (int A_unitigID, int A_開始位置) p_値)
        {
            p_値 = default;
            if (this._表.Length == 0)
            {
                return false;
            }

            var l_比較 = Get_比較(p_窓.A_順鎖, p_窓.A_逆鎖);
            var l_正準 = l_比較 <= 0 ? p_窓.A_順鎖 : p_窓.A_逆鎖;
            var l_ハッシュ = Get_ハッシュ(l_正準);
            var l_指紋 = Get_指紋(l_ハッシュ);
            var l_番地 = this.Get_番地(l_ハッシュ);
            while (true)
            {
                var l_枠 = this._表[l_番地];
                if (l_枠.A_ID == 0)
                {
                    return false;
                }

                if (l_枠.A_指紋 == l_指紋 && this.Is一致(l_正準, l_枠.A_ID, l_枠.A_位置 & C_位置のマスク))
                {
                    if (l_枠.A_位置 < 0)
                    {
                        p_値 = (this._曖昧の番兵, 0);
                    }
                    else if (l_比較 <= 0)
                    {
                        p_値 = (l_枠.A_ID, l_枠.A_位置);
                    }
                    else
                    {
                        var l_頂点 = ContigMaker.Get_頂点番号(l_枠.A_ID);
                        p_値 = (-l_枠.A_ID, (int)(this._頂点の開始[l_頂点 + 1] - this._頂点の開始[l_頂点]) - this._k長 - l_枠.A_位置);
                    }

                    return true;
                }

                l_番地 = l_番地 + 1 == this._表.LongLength ? 0 : l_番地 + 1;
            }
        }

        /// <summary>
        /// 表を放す (以後はどの k-mer も引けない)
        /// </summary>
        public void V_解放()
        {
            this._表 = [];
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 語の列を辞書式順序で比べる
        /// </summary>
        /// <param name="p_左"></param>
        /// <param name="p_右"></param>
        /// <returns>左が小さければ負、大きければ正、等しければ 0</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static int Get_比較(ReadOnlySpan<ulong> p_左, ReadOnlySpan<ulong> p_右)
        {
            for (var i = 0; i < p_左.Length; i++)
            {
                if (p_左[i] != p_右[i])
                {
                    return p_左[i] < p_右[i] ? -1 : 1;
                }
            }

            return 0;
        }

        /// <summary>
        /// 語の列のハッシュ値
        /// </summary>
        /// <param name="p_語">正準の向きの語</param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong Get_ハッシュ(ReadOnlySpan<ulong> p_語)
        {
            var l_ハッシュ = 0x9E37_79B9_7F4A_7C15UL;
            foreach (var l_語 in p_語)
            {
                l_ハッシュ = Get_かき混ぜ(l_ハッシュ ^ l_語);
            }

            return l_ハッシュ;
        }

        /// <summary>
        /// 64 bit を全ビットに行き渡らせて混ぜる (splitmix64 の仕上げと同じ式)
        /// </summary>
        /// <param name="p_値"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong Get_かき混ぜ(ulong p_値)
        {
            p_値 = (p_値 ^ (p_値 >> 30)) * 0xBF58_476D_1CE4_E5B9UL;
            p_値 = (p_値 ^ (p_値 >> 27)) * 0x94D0_49BB_1331_11EBUL;
            return p_値 ^ (p_値 >> 31);
        }

        /// <summary>
        /// 番地とは別に混ぜ直した 32 bit の指紋
        /// </summary>
        /// <param name="p_ハッシュ"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static uint Get_指紋(ulong p_ハッシュ)
        {
            return (uint)Get_かき混ぜ(p_ハッシュ ^ 0xD6E8_FEB8_6659_FD93UL);
        }

        /// <summary>
        /// ハッシュ値を枠の番地へ写す (割り算を使わず、上位ビットで枠数に比例させる)
        /// </summary>
        /// <param name="p_ハッシュ"></param>
        /// <returns></returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private long Get_番地(ulong p_ハッシュ)
        {
            return (long)Math.BigMul(p_ハッシュ, (ulong)this._表.LongLength, out _);
        }

        /// <summary>
        /// 正準の向きの語が、unitig の配列の指定位置の k-mer と一致するか
        /// </summary>
        /// <param name="p_語">正準の向きの語</param>
        /// <param name="p_ID">unitig の符号付き ID</param>
        /// <param name="p_位置">その向きの配列での開始位置</param>
        /// <returns></returns>
        private bool Is一致(ReadOnlySpan<ulong> p_語, int p_ID, int p_位置)
        {
            var l_塩基位置 = this._頂点の開始[ContigMaker.Get_頂点番号(p_ID)] + p_位置;
            var l_末尾 = p_語.Length - 1;
            for (var j = 0; j <= l_末尾; j++)
            {
                var l_番号 = l_塩基位置 >> 5;
                var l_シフト量 = (int)(l_塩基位置 & 31) << 1;
                var l_語 = l_シフト量 == 0 ? this._詰めた配列[l_番号] : (this._詰めた配列[l_番号] << l_シフト量) | (this._詰めた配列[l_番号 + 1] >> (64 - l_シフト量));
                if (j == l_末尾)
                {
                    l_語 &= ~0UL << ((31 ^ ((this._k長 - 1) & 31)) << 1);
                }

                if (l_語 != p_語[j])
                {
                    return false;
                }

                l_塩基位置 += 32;
            }

            return true;
        }

        /// <summary>
        /// 正逆両鎖の unitig 配列を 1 塩基 2 bit で詰めてつなげる (A・C・G・T 以外は A と同じ値になるが、そこを跨ぐ k-mer は登録しないので照合には現れない)
        /// </summary>
        /// <param name="p_unitig配列">頂点番号の順の配列</param>
        /// <returns>詰めた配列と、頂点番号ごとの開始塩基位置</returns>
        private static (ulong[] A_詰めた配列, long[] A_頂点の開始) Get_詰めた配列(List<string> p_unitig配列)
        {
            var l_頂点の開始 = new long[p_unitig配列.Count + 1];
            for (var v = 0; v < p_unitig配列.Count; v++)
            {
                l_頂点の開始[v + 1] = l_頂点の開始[v] + p_unitig配列[v].Length;
            }

            var l_詰めた配列 = new ulong[(l_頂点の開始[^1] >> 5) + 2];
            for (var v = 0; v < p_unitig配列.Count; v++)
            {
                var l_塩基位置 = l_頂点の開始[v];
                foreach (var l_塩基 in p_unitig配列[v])
                {
                    var l_ID = Util.Get_塩基ID(l_塩基);
                    var l_値 = l_ID is >= Consts.塩基ID.A and <= Consts.塩基ID.T ? (ulong)(l_ID - 1) : 0UL;
                    l_詰めた配列[l_塩基位置 >> 5] |= l_値 << ((31 ^ (int)(l_塩基位置 & 31)) << 1);
                    l_塩基位置++;
                }
            }

            return (l_詰めた配列, l_頂点の開始);
        }

        #endregion

        #region 入れ子の型

        /// <summary>
        /// 配列を 1 塩基ずつ送り、順鎖と逆鎖の k-mer を、塩基を先頭から 2 bit ずつ上位側へ詰めた語で持ち続ける (A・C・G・T 以外で途切れる)
        /// </summary>
        internal sealed class 両鎖転がし
        {
            #region 内部変数

            /// <summary>
            /// k-mer 長
            /// </summary>
            private readonly int _長さ;

            /// <summary>
            /// 順鎖の末尾の塩基を置く位置のシフト量
            /// </summary>
            private readonly int _末尾のシフト量;

            /// <summary>
            /// 最後の語のうち、塩基が入る上位ビットのマスク
            /// </summary>
            private readonly ulong _末尾語のマスク;

            /// <summary>
            /// 順鎖の語
            /// </summary>
            private readonly ulong[] _順鎖;

            /// <summary>
            /// 逆鎖の語
            /// </summary>
            private readonly ulong[] _逆鎖;

            /// <summary>
            /// 途切れてから続けて送った塩基の数
            /// </summary>
            private int _有効数;

            #endregion

            #region プロパティ

            /// <summary>
            /// 順鎖の語
            /// </summary>
            public ReadOnlySpan<ulong> A_順鎖 => this._順鎖;

            /// <summary>
            /// 逆鎖の語
            /// </summary>
            public ReadOnlySpan<ulong> A_逆鎖 => this._逆鎖;

            #endregion

            #region コンストラクタ

            /// <summary>
            /// 空の窓を作る
            /// </summary>
            /// <param name="p_長さ">k-mer 長</param>
            public 両鎖転がし(int p_長さ)
            {
                ArgumentOutOfRangeException.ThrowIfLessThan(p_長さ, 1);
                this._長さ = p_長さ;
                var l_語数 = (p_長さ + 31) >> 5;
                this._順鎖 = new ulong[l_語数];
                this._逆鎖 = new ulong[l_語数];
                this._末尾のシフト量 = (31 ^ ((p_長さ - 1) & 31)) << 1;
                this._末尾語のマスク = ~0UL << this._末尾のシフト量;
            }

            #endregion

            #region 公開メソッド

            /// <summary>
            /// 窓を空にする
            /// </summary>
            public void V_初期化()
            {
                Array.Clear(this._順鎖);
                Array.Clear(this._逆鎖);
                this._有効数 = 0;
            }

            /// <summary>
            /// 1 塩基送る
            /// </summary>
            /// <param name="p_塩基">塩基の文字</param>
            /// <returns>k 塩基そろったら true</returns>
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool Is成功_追加(char p_塩基)
            {
                return this.Is成功_追加_ID(Util.Get_塩基ID(p_塩基));
            }

            /// <summary>
            /// 塩基 ID (1=A,2=C,3=G,4=T) で 1 塩基送る
            /// </summary>
            /// <param name="p_塩基ID">塩基 ID</param>
            /// <returns>k 塩基そろったら true</returns>
            public bool Is成功_追加_ID(byte p_塩基ID)
            {
                if (p_塩基ID is < Consts.塩基ID.A or > Consts.塩基ID.T)
                {
                    this.V_初期化();
                    return false;
                }

                var l_値 = (ulong)(p_塩基ID - 1);
                var l_末尾 = this._順鎖.Length - 1;
                for (var j = 0; j < l_末尾; j++)
                {
                    this._順鎖[j] = (this._順鎖[j] << 2) | (this._順鎖[j + 1] >> 62);
                }

                this._順鎖[l_末尾] = (this._順鎖[l_末尾] << 2) | (l_値 << this._末尾のシフト量);
                for (var j = l_末尾; j > 0; j--)
                {
                    this._逆鎖[j] = (this._逆鎖[j] >> 2) | (this._逆鎖[j - 1] << 62);
                }

                this._逆鎖[0] = (this._逆鎖[0] >> 2) | ((l_値 ^ 3UL) << 62);
                this._逆鎖[l_末尾] &= this._末尾語のマスク;
                this._有効数 = Math.Min(this._長さ, this._有効数 + 1);
                return this._有効数 >= this._長さ;
            }

            #endregion
        }

        #endregion
    }
}
