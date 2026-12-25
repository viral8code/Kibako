using System.Buffers.Binary;

namespace Kibako.Utilities
{
    /// <summary>
    /// k-mer と出現回数の並んだファイル (<see cref="エントリ書き込み"/> が書いたもの) を、確保をせずに 1 件ずつ読む
    /// </summary>
    internal sealed class エントリ読み込み : IDisposable
    {
        #region 定数

        /// <summary>
        /// 1 回に読み込む大きさ (併合では何本も同時に開くので、1 本を小さめにする)
        /// </summary>
        private const int C_バッファの大きさ = 256 << 10;

        #endregion

        #region 内部変数

        /// <summary>
        /// 読み込み元
        /// </summary>
        private readonly Stream _流れ;

        /// <summary>
        /// パック済みの k-mer の長さ
        /// </summary>
        private readonly int _パック長;

        /// <summary>
        /// 読み込んだ件の置き場
        /// </summary>
        private readonly byte[] _バッファ;

        /// <summary>
        /// バッファ内の有効な長さ
        /// </summary>
        private int _有効長;

        /// <summary>
        /// 今の件の位置
        /// </summary>
        private int _位置;

        /// <summary>
        /// 今の件の長さ
        /// </summary>
        private int _今の長さ;

        /// <summary>
        /// 読み込み元を最後まで読んだか
        /// </summary>
        private bool _Is末尾;

        #endregion

        #region プロパティ

        /// <summary>
        /// 今の件があるか
        /// </summary>
        public bool Has項目 { get; private set; }

        /// <summary>
        /// 今の件の k-mer
        /// </summary>
        public ReadOnlySpan<byte> A_キー => this._バッファ.AsSpan(this._位置, this._パック長);

        /// <summary>
        /// 今の件の k-mer の先頭 8 バイトを、大小がバイト列の順と合う整数にしたもの (短ければ 0 を補う)
        /// </summary>
        public ulong A_キーの先頭 { get; private set; }

        /// <summary>
        /// 今の件の出現回数
        /// </summary>
        public ulong A_出現回数 { get; private set; }

        #endregion

        #region コンストラクタ

        /// <summary>
        /// 読み込み元を開いて最初の件を読む
        /// </summary>
        /// <param name="p_流れ">読み込み元</param>
        /// <param name="p_パック長">パック済みの k-mer の長さ</param>
        public エントリ読み込み(Stream p_流れ, int p_パック長)
        {
            this._流れ = p_流れ;
            this._パック長 = p_パック長;
            this._バッファ = new byte[Math.Max(C_バッファの大きさ, 2 * エントリ書き込み.Get_最大の長さ(p_パック長))];
            this.V_読む();
        }

        #endregion

        #region 公開メソッド

        /// <summary>
        /// 次の件へ進む
        /// </summary>
        public void V_進む()
        {
            this._位置 += this._今の長さ;
            this.V_読む();
        }

        /// <summary>
        /// 読み込み元を閉じる
        /// </summary>
        public void Dispose()
        {
            this._流れ.Dispose();
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 今の位置の件を読み取る
        /// </summary>
        /// <exception cref="InvalidDataException">件の途中でファイルが終わっている</exception>
        private void V_読む()
        {
            if (!this._Is末尾 && this._有効長 - this._位置 < エントリ書き込み.Get_最大の長さ(this._パック長))
            {
                this.V_補充();
            }

            if (this._位置 == this._有効長)
            {
                this._今の長さ = 0;
                this.Has項目 = false;
                return;
            }

            var l_残り = this._バッファ.AsSpan(this._位置, this._有効長 - this._位置);
            var l_出現回数 = 0UL;
            var l_桁 = 0;
            for (var i = this._パック長; i < l_残り.Length && l_桁 < 64; i++, l_桁 += 7)
            {
                l_出現回数 |= (ulong)(l_残り[i] & 0x7F) << l_桁;
                if (l_残り[i] < 0x80)
                {
                    this._今の長さ = i + 1;
                    this.A_出現回数 = l_出現回数;
                    this.A_キーの先頭 = this.Get_先頭(l_残り);
                    this.Has項目 = true;
                    return;
                }
            }

            throw new InvalidDataException($"k-mer count file ends in the middle of an entry ({l_残り.Length} byte(s) left)");
        }

        /// <summary>
        /// k-mer の先頭 8 バイトを整数にする
        /// </summary>
        /// <param name="p_件">今の件から始まるバイト列</param>
        /// <returns></returns>
        private ulong Get_先頭(ReadOnlySpan<byte> p_件)
        {
            if (this._パック長 >= sizeof(ulong))
            {
                return BinaryPrimitives.ReadUInt64BigEndian(p_件);
            }

            var l_値 = 0UL;
            for (var i = 0; i < sizeof(ulong); i++)
            {
                l_値 = (l_値 << 8) | (i < this._パック長 ? p_件[i] : 0UL);
            }

            return l_値;
        }

        /// <summary>
        /// 読み残しを先頭へ寄せ、空いた分を読み込む
        /// </summary>
        private void V_補充()
        {
            var l_残り = this._有効長 - this._位置;
            if (l_残り > 0)
            {
                Array.Copy(this._バッファ, this._位置, this._バッファ, 0, l_残り);
            }

            var l_空き = this._バッファ.Length - l_残り;
            var l_読んだ = this._流れ.ReadAtLeast(this._バッファ.AsSpan(l_残り), l_空き, throwOnEndOfStream: false);
            this._Is末尾 = l_読んだ < l_空き;
            this._位置 = 0;
            this._有効長 = l_残り + l_読んだ;
        }

        #endregion
    }
}
