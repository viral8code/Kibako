using Kibako.Commons;
using Kibako.IO;
using Kibako.Models.Evaluation;
using Kibako.Models.Foundation;
using Kibako.Utilities;

namespace Kibako.Cores.Evaluation
{
    /// <summary>
    /// 信頼できる k-mer のうち、アセンブリに現れなかったもの (取りこぼし) を数える自己検査
    /// </summary>
    /// <remarks>
    /// かつては「カバレッジから見積もったコピー数を超えて出している k-mer」(出しすぎ) も数えていたが、
    /// メタゲノムでは種ごとの深さが試料の取り方で決まり、1 つの基準値からコピー数を見積もる前提が成り立たないので外した。
    /// </remarks>
    internal static class AssemblyValidator
    {
        #region 公開メソッド

        /// <summary>
        /// FASTA のアセンブリに現れる k-mer を索引から取り除き、残った信頼できる k-mer を取りこぼしとして数える
        /// </summary>
        /// <param name="p_FASTAパス">突き合わせる FASTA のパス</param>
        /// <param name="p_使い捨て索引">この k の信頼できる k-mer 集合。検査の中で中身を取り除くので、検査のためだけに作ったものを渡す</param>
        /// <param name="p_k長">この k の長さ</param>
        /// <returns>自己検査の結果</returns>
        public static 整合性検査結果 Get_検査結果(string p_FASTAパス, TrustedKmerIndex p_使い捨て索引, int p_k長)
        {
            using var l_計測 = new StageTimer($"assembly-validation k={p_k長}");
            long l_信頼kmer数 = p_使い捨て索引.A_信頼kmer数;
            using (var l_読み込み = new FastaReader(p_FASTAパス))
            {
                while (l_読み込み.Has続き())
                {
                    V_取り除く_配列のkmer(l_読み込み.Get_次の配列().A_配列, p_使い捨て索引, p_k長);
                }
            }

            return new 整合性検査結果(l_信頼kmer数, p_使い捨て索引.A_信頼kmer数);
        }

        /// <summary>
        /// 自己検査の結果をログへ出力する
        /// </summary>
        /// <param name="p_ラベル">どの成果物に対する検査かを表す名前</param>
        /// <param name="p_検査結果">自己検査の結果</param>
        public static void V_出力_検査結果(string p_ラベル, 整合性検査結果 p_検査結果)
        {
            Logger.V_出力(メッセージID.検査_取りこぼし, p_ラベル, p_検査結果.A_信頼kmer数, p_検査結果.A_取りこぼし数, p_検査結果.A_取りこぼし率);
        }

        #endregion

        #region 内部メソッド

        /// <summary>
        /// 配列に現れる A/C/G/T だけからなる k-mer を、どちらの向きでも索引から取り除く
        /// </summary>
        /// <param name="p_配列">アセンブリの配列 1 本</param>
        /// <param name="p_索引">取り除く先の索引</param>
        /// <param name="p_k長">k の長さ</param>
        private static void V_取り除く_配列のkmer(string p_配列, TrustedKmerIndex p_索引, int p_k長)
        {
            if (p_配列.Length < p_k長)
            {
                return;
            }

            var l_塩基ID列 = new byte[p_配列.Length];
            var l_連続長 = 0;
            for (var i = 0; i < p_配列.Length; i++)
            {
                var l_塩基ID = Util.Get_塩基ID(p_配列[i]);
                l_塩基ID列[i] = l_塩基ID;
                l_連続長 = l_塩基ID is < Consts.塩基ID.A or > Consts.塩基ID.T ? 0 : l_連続長 + 1;
                if (l_連続長 >= p_k長)
                {
                    p_索引.V_除去(l_塩基ID列.AsSpan(i + 1 - p_k長, p_k長));
                }
            }
        }

        #endregion
    }
}
