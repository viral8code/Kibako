using Kibako.Commons;
using Kibako.Models.Foundation;

namespace Kibako.IO
{
    /// <summary>
    /// FASTQ を 1 リードずつ読み込む
    /// </summary>
    /// <param name="p_パス"></param>
    internal class FastqReader(string p_パス) : SequenceFileReaderBase(p_パス)
    {
        #region 公開メソッド

        /// <summary>
        /// 指定したファイル群のリードを、塩基列だけを取り出して順に流す
        /// </summary>
        /// <param name="p_パス群"></param>
        /// <returns></returns>
        public static IEnumerable<string> Get_生リード列(params string?[] p_パス群)
        {
            foreach (var l_パス in p_パス群)
            {
                if (string.IsNullOrWhiteSpace(l_パス))
                {
                    continue;
                }

                foreach (var l_配列 in 塩基列控え.Get_塩基列(l_パス))
                {
                    yield return l_配列;
                }
            }
        }

        /// <summary>
        /// ペアの 2 ファイルを同時に読み進め、塩基列の組を順に流す
        /// </summary>
        /// <param name="p_順リードのパス"></param>
        /// <param name="p_逆リードのパス"></param>
        /// <returns>(リード 1, リード 2) の組、片方のファイルが先に尽きた残りは相方を空文字にして流す</returns>
        public static IEnumerable<(string A_順リード, string A_逆リード)> Get_ペア塩基列(string p_順リードのパス, string p_逆リードのパス)
        {
            using var l_列1 = 塩基列控え.Get_塩基列(p_順リードのパス).GetEnumerator();
            using var l_列2 = 塩基列控え.Get_塩基列(p_逆リードのパス).GetEnumerator();
            var l_Has1 = l_列1.MoveNext();
            var l_Has2 = l_列2.MoveNext();
            while (l_Has1 || l_Has2)
            {
                yield return (l_Has1 ? l_列1.Current : string.Empty, l_Has2 ? l_列2.Current : string.Empty);
                l_Has1 = l_Has1 && l_列1.MoveNext();
                l_Has2 = l_Has2 && l_列2.MoveNext();
            }
        }

        /// <summary>
        /// ライブラリごとに、ペアの塩基列の組を順に流す
        /// </summary>
        /// <param name="p_ライブラリ群">順リードと逆リードのパス (シングルエンドは逆リードが空)</param>
        /// <returns>(リード 1, リード 2) の組、シングルエンドは相方を空文字にして流す</returns>
        public static IEnumerable<(string A_順リード, string A_逆リード)> Get_全ペア塩基列(IEnumerable<(string A_順リード, string A_逆リード)> p_ライブラリ群)
        {
            return p_ライブラリ群.SelectMany(x => string.IsNullOrWhiteSpace(x.A_逆リード) ? Get_生リード列(x.A_順リード).Select(y => (y, string.Empty)) : Get_ペア塩基列(x.A_順リード, x.A_逆リード));
        }

        /// <summary>
        /// ペアの塩基列の組を、k-mer の数え上げと同じ品質の下限で低品質の塩基を N に伏せて順に流す
        /// </summary>
        /// <param name="p_順リードのパス"></param>
        /// <param name="p_逆リードのパス">シングルエンドは空</param>
        /// <param name="p_品質下限">この文字コードより小さい品質の塩基を伏せる (Phred オフセットを足した値)</param>
        /// <returns>(リード 1, リード 2) の組、相方が無ければ空文字</returns>
        public static IEnumerable<(string A_順リード, string A_逆リード)> Get_ペア塩基列_低品質を伏せる(string p_順リードのパス, string? p_逆リードのパス, int p_品質下限)
        {
            using var l_列1 = new FastqReader(p_順リードのパス);
            using var l_列2 = string.IsNullOrWhiteSpace(p_逆リードのパス) ? null : new FastqReader(p_逆リードのパス);
            while (true)
            {
                var l_リード1 = Get_次の塩基列_低品質を伏せる(l_列1, p_品質下限);
                var l_リード2 = l_列2 is null ? null : Get_次の塩基列_低品質を伏せる(l_列2, p_品質下限);
                if (l_リード1 is null && l_リード2 is null)
                {
                    yield break;
                }

                yield return (l_リード1 ?? string.Empty, l_リード2 ?? string.Empty);
            }
        }

        /// <summary>
        /// ペアの片方が尽きたところで、もう片方にもリードが残っていないことを確かめる
        /// </summary>
        /// <param name="p_読み込み1">リード 1 の読み込み</param>
        /// <param name="p_読み込み2">リード 2 の読み込み</param>
        /// <param name="p_読んだペア数">ここまでに読んだペアの数</param>
        /// <exception cref="InvalidDataException">どちらかにリードが残っている</exception>
        public static void V_確認_ペアの本数(FastqReader p_読み込み1, FastqReader p_読み込み2, long p_読んだペア数)
        {
            if (p_読み込み1.Has空行以外の続き() || p_読み込み2.Has空行以外の続き())
            {
                throw Get_ペアの本数の例外(p_読み込み1, p_読み込み2, p_読んだペア数);
            }
        }

        /// <summary>
        /// リード 1 と 2 の本数が違うことを伝える例外を作る
        /// </summary>
        /// <param name="p_読み込み1">リード 1 の読み込み</param>
        /// <param name="p_読み込み2">リード 2 の読み込み</param>
        /// <param name="p_読んだペア数">片方が尽きるまでに読んだペアの数</param>
        /// <returns>投げる例外</returns>
        public static InvalidDataException Get_ペアの本数の例外(FastqReader p_読み込み1, FastqReader p_読み込み2, long p_読んだペア数)
        {
            return new InvalidDataException(Messages.Get_文言(メッセージID.ペアの本数の不一致, p_読み込み1.A_ファイルパス, p_読み込み2.A_ファイルパス, p_読んだペア数));
        }

        /// <summary>
        /// 次の 1 リードを読み込んで返す
        /// </summary>
        /// <returns>読み込んだリード</returns>
        public リードデータ Get_次のリード()
        {
            try
            {
                var (l_ID, l_配列, l_クオリティ) = this.Get_次のレコード();
                return new リードデータ()
                {
                    A_ID = l_ID,
                    A_塩基候補列 = Util.V_変換_塩基候補列(l_配列),
                    A_生リード = l_配列,
                    A_クオリティ = l_クオリティ,
                };
            }
            catch (Exception l_例外)
            {
                Logger.V_出力_警告(Logger.Get_メソッド名(), l_例外);
                throw;
            }
        }

        /// <summary>
        /// 曖昧塩基を無視する経路向けの軽量版
        /// </summary>
        /// <returns></returns>
        public リードデータ Get_次のリード_軽量()
        {
            try
            {
                var (l_ID, l_配列, l_クオリティ) = this.Get_次のレコード();
                return new リードデータ()
                {
                    A_ID = l_ID,
                    A_塩基列 = Util.V_変換_塩基列(l_配列),
                    A_生リード = l_配列,
                    A_クオリティ = l_クオリティ,
                };
            }
            catch (Exception l_例外)
            {
                Logger.V_出力_警告(Logger.Get_メソッド名(), l_例外);
                throw;
            }
        }

        /// <summary>
        /// ID ・配列・クオリティの 1 レコードを読み込んで返す
        /// </summary>
        /// <returns></returns>
        public (string A_ID, string A_配列, string A_クオリティ) Get_次のレコード()
        {
            var l_ID = this.Get_次の行();
            var l_配列 = this.Get_次の行();
            _ = this.Get_次の行();
            var l_クオリティ = this.Get_次の行();
            this.V_検査(l_ID, l_配列, l_クオリティ);
            return (l_ID, l_配列, l_クオリティ);
        }

        #endregion

        #region 継承メソッド

        /// <summary>
        /// (オーバーライド) 次の 1 行を読み込んで返す
        /// </summary>
        /// <returns></returns>
        protected override string Get_次の行()
        {
            var l_行 = this.Get_次の行_生();
            while (string.IsNullOrWhiteSpace(l_行))
            {
                if (l_行 is null && !this.Has続き())
                {
                    throw new InvalidDataException($"{this.A_ファイルパス}: FASTQ が4行の途中で終わっている。");
                }

                l_行 = this.Get_次の行_生();
            }

            return l_行;
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 次のリードの塩基列を、低品質の塩基を N に伏せて返す
        /// </summary>
        /// <param name="p_読み込み"></param>
        /// <param name="p_品質下限"></param>
        /// <returns>リードが尽きていれば null</returns>
        private static string? Get_次の塩基列_低品質を伏せる(FastqReader p_読み込み, int p_品質下限)
        {
            if (!p_読み込み.Has続き())
            {
                return null;
            }

            var (_, l_配列, l_クオリティ) = p_読み込み.Get_次のレコード();
            char[]? l_伏せた列 = null;
            for (var i = 0; i < l_配列.Length; i++)
            {
                if (l_クオリティ[i] < p_品質下限)
                {
                    (l_伏せた列 ??= l_配列.ToCharArray())[i] = 'N';
                }
            }

            return l_伏せた列 is null ? l_配列 : new string(l_伏せた列);
        }

        /// <summary>
        /// 配列とクオリティの長さを確かめる
        /// </summary>
        /// <param name="p_ID"></param>
        /// <param name="p_配列"></param>
        /// <param name="p_クオリティ"></param>
        private void V_検査(string p_ID, string p_配列, string p_クオリティ)
        {
            if (p_配列.Length != p_クオリティ.Length)
            {
                throw new InvalidDataException($"{this.A_ファイルパス}: リード {p_ID} の塩基列({p_配列.Length}文字)とクオリティ({p_クオリティ.Length}文字)の長さが一致しない。");
            }
        }

        #endregion
    }
}
