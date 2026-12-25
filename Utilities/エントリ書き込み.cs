namespace Kibako.Utilities
{
    /// <summary>
    /// k-mer と出現回数を 1 件ずつファイルへ書く<br/>
    /// 1 件は、パック済みの k-mer に、出現回数を 7 ビットずつ下の桁から並べたもの (続きがあれば最上位のビットを立てる) を続けた形。
    /// ほとんどの k-mer は出現回数が 127 以下なので、1 バイトで済む
    /// </summary>
    internal sealed class エントリ書き込み : IDisposable
    {
        #region 定数

        /// <summary>
        /// ためてから書き出す大きさ
        /// </summary>
        private const int C_バッファの大きさ = 1 << 20;

        /// <summary>
        /// 出現回数 (64 ビット) に要る最大のバイト数
        /// </summary>
        private const int C_出現回数の最大の長さ = 10;

        #endregion

        #region 内部変数

        /// <summary>
        /// 書き込み先
        /// </summary>
        private readonly Stream _流れ;

        /// <summary>
        /// 書き出していない件
        /// </summary>
        private readonly byte[] _バッファ;

        /// <summary>
        /// 1 件の長さの最大
        /// </summary>
        private readonly int _最大の長さ;

        /// <summary>
        /// バッファにためた長さ
        /// </summary>
        private int _位置;

        #endregion

        #region コンストラクタ

        /// <summary>
        /// 書き込み先を受け取る
        /// </summary>
        /// <param name="p_流れ">書き込み先 (閉じるのはこのクラス)</param>
        /// <param name="p_パック長">パック済みの k-mer の長さ</param>
        public エントリ書き込み(Stream p_流れ, int p_パック長)
        {
            this._流れ = p_流れ;
            this._最大の長さ = Get_最大の長さ(p_パック長);
            this._バッファ = new byte[Math.Max(C_バッファの大きさ, this._最大の長さ)];
        }

        #endregion

        #region 公開メソッド

        /// <summary>
        /// 1 件の長さの最大
        /// </summary>
        /// <param name="p_パック長">パック済みの k-mer の長さ</param>
        /// <returns>バイト数</returns>
        public static int Get_最大の長さ(int p_パック長)
        {
            return p_パック長 + C_出現回数の最大の長さ;
        }

        /// <summary>
        /// 1 件を書く
        /// </summary>
        /// <param name="p_キー">パック済みの k-mer</param>
        /// <param name="p_出現回数">出現回数</param>
        public void V_書く(ReadOnlySpan<byte> p_キー, ulong p_出現回数)
        {
            if (this._バッファ.Length - this._位置 < this._最大の長さ)
            {
                this.V_書き出す();
            }

            p_キー.CopyTo(this._バッファ.AsSpan(this._位置));
            this._位置 += p_キー.Length;
            var l_残り = p_出現回数;
            while (l_残り >= 0x80UL)
            {
                this._バッファ[this._位置++] = (byte)(l_残り | 0x80UL);
                l_残り >>= 7;
            }

            this._バッファ[this._位置++] = (byte)l_残り;
        }

        /// <summary>
        /// ためた件を書き出して、書き込み先を閉じる
        /// </summary>
        public void Dispose()
        {
            this.V_書き出す();
            this._流れ.Dispose();
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// ためた件を書き出す
        /// </summary>
        private void V_書き出す()
        {
            this._流れ.Write(this._バッファ, 0, this._位置);
            this._位置 = 0;
        }

        #endregion
    }
}
