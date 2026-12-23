namespace Kibako.Commons
{
    /// <summary>
    /// 定数定義クラス
    /// </summary>
    internal static class Consts
    {
        #region 定数

        /// <summary>
        /// 保守的モードのペア結合閾値
        /// </summary>
        public const decimal 保守的モードのペア結合閾値 = 0.9M;

        /// <summary>
        /// 保守的モードのペア支持数閾値
        /// </summary>
        public const ulong 保守的モードのペア支持数閾値 = 15UL;

        /// <summary>
        /// 積極的モードのペア結合閾値
        /// </summary>
        public const decimal 積極的モードのペア結合閾値 = 0.65M;

        /// <summary>
        /// 積極的モードのペア支持数閾値
        /// </summary>
        public const ulong 積極的モードのペア支持数閾値 = 5UL;

        /// <summary>
        /// 自動選択する k 長の上限
        /// </summary>
        public const int 自動k長の上限 = 63;

        /// <summary>
        /// マルチ k で試す k の個数
        /// </summary>
        public const int マルチkで試す個数 = 6;

        /// <summary>
        /// 試す価値があるとみなす k-mer カバレッジの下限
        /// </summary>
        public const double マルチkの最小kmerカバレッジ = 10D;

        /// <summary>
        /// k-mer カウント時にメモリ上へ保持するカウントの総量の既定値の下限 (バイト)
        /// </summary>
        public const long メモリ予算の下限 = 768L * 1_024L * 1_024L;

        /// <summary>
        /// k-mer カウント時にメモリ上へ保持するカウントの総量の既定値の上限 (バイト)
        /// </summary>
        public const long メモリ予算の上限 = 4L * 1_024L * 1_024L * 1_024L;

        /// <summary>
        /// k-mer カウント時のメモリ予算の既定値を、使えるメモリの何分の 1 にするか
        /// </summary>
        public const long メモリ予算の分母 = 8L;

        /// <summary>
        /// GC のヒープの上限を物理メモリ (コンテナでは制限) の百分率で表す設定の名前
        /// </summary>
        public const string GCヒープ上限の割合の設定名 = "GCHeapHardLimitPercent";

        /// <summary>
        /// GC のヒープの上限をバイト数で表す設定の名前 (-maxmem で実行中に設定し直す)
        /// </summary>
        public const string GCヒープ上限の設定名 = "GCHeapHardLimit";

        /// <summary>
        /// 百分率を割合に直すときの分母
        /// </summary>
        public const long 百分率の分母 = 100L;

        /// <summary>
        /// Phred オフセットの既定値
        /// </summary>
        public const int Phredオフセットの既定値 = 33;

        /// <summary>
        /// クオリティカットオフの既定値
        /// </summary>
        public const int クオリティカットオフの既定値 = 1;

        /// <summary>
        /// 3' 末端の品質トリムの閾値の既定値
        /// </summary>
        public const int 品質トリム閾値の既定値 = 0;

        /// <summary>
        /// リードを辿って端を繋ぐ処理で、1 つの端から進める回数の上限の既定値<br/>
        /// 既定では処理しない (0)。無作為 2 割の D6300 で、1,000 歩にしても誤結合は 151→138 件、genome fraction は +0.17% にとどまり、
        /// 種をまたぐ誤結合は 16→19 件に増え、時間は 27→39 分に延びたため
        /// </summary>
        public const int リード辿り歩数上限の既定値 = 0;

        /// <summary>
        /// リードの k-mer の道で N の列を埋める処理で、1 つの N の列でリードの索引を照らす項目の数の上限の既定値<br/>
        /// 全量の D6300 (881 万ペア) で、埋め終わる N の列は多くて約 1,400 万件 (多くは 300 万件未満)。止まった N の列 (逆向きの繰り返しの脇) は照らす量にほぼ比例して時間が延び (毎秒 400 万〜700 万件)、1 億件でも埋まらなかったので、埋め終わる所の約 7 倍に置く
        /// </summary>
        public const long リードの道で照らす量の上限の既定値 = 100_000_000L;

        /// <summary>
        /// 控えの k-mer で行き止まりを架橋・合流させるとき、道の k-mer それぞれに要る断片 (重なった R1 と R2 は 1 つ) の数の既定値<br/>
        /// 重なった R1 と R2 はライブラリのキメラ断片 1 つの継ぎ目も「2 回」と数えるので、リード単位の 2 回では種をまたぐ継ぎ目が控えに残って架橋される。
        /// D6300 の 1 割で、Bridge が足す k-mer の 93% は 2 つ以上の断片に支えられていた
        /// </summary>
        public const int Bridgeに要る断片数の既定値 = 2;

        /// <summary>
        /// 1 つの k の unitig 数の上限の既定値 (0 は上限なし。メタゲノムでは種の数だけ unitig が増えるので既定では掛けない)
        /// </summary>
        public const int unitig数上限の既定値 = 0;

        /// <summary>
        /// 一時ディレクトリの既定値
        /// </summary>
        public const string 一時ディレクトリの既定値 = "temp";

        /// <summary>
        /// 許容 Phred オフセット
        /// </summary>
        public static readonly int[] 許容Phredオフセット = [33, 64,];

        /// <summary>
        /// ペア結合閾値の既定値
        /// </summary>
        public const decimal ペア結合閾値の既定値 = 0.8M;

        /// <summary>
        /// ペア支持数閾値の既定値
        /// </summary>
        public const ulong ペア支持数閾値の既定値 = 10UL;

        /// <summary>
        /// 短い反復解決の拒否権で、経路の接合点が「実際にリードに読まれている」と認めるのに必要な、接合点を跨ぐ r-mer の最小本数
        /// </summary>
        public const int r_mer接合点支持の閾値の既定値 = 4;

        /// <summary>
        /// scaffold ファイル名
        /// </summary>
        public const string Scaffoldファイル名 = "scaffolds.fasta";

        /// <summary>
        /// GFA ファイル名
        /// </summary>
        public const string GFAファイル名 = "assembly.gfa";

        /// <summary>
        /// ロングリードで決めた橋の TSV ファイル名
        /// </summary>
        public const string ロングリードの橋ファイル名 = "longread_bridges.tsv";

        /// <summary>
        /// ペアでは繋がるが重なりを確かめられなかった scaffold の繋ぎ目の印 (最終出力で長さ不明のギャップにする)
        /// </summary>
        public const char 未確認の繋ぎ目 = 'n';

        /// <summary>
        /// 環状に閉じた複製単位であることを示す、配列 ID 中の目印
        /// </summary>
        public const string 環状の目印 = "circular";

        /// <summary>
        /// 他の k から補った配列の ID の接頭辞 (後ろに由来の k と連番が付く)
        /// </summary>
        public const string 補完配列の接頭辞 = "rescued_k";

        /// <summary>
        /// 曖昧でない塩基の文字
        /// </summary>
        public const string 塩基文字 = "ACGT";

        /// <summary>
        /// 環状に閉じた経路を「複製単位が 1 周組み上がった」とみなす最小の長さ
        /// </summary>
        public const int 環状として数える最小長 = 1_000;

        /// <summary>
        /// レポートファイル名
        /// </summary>
        public const string レポートファイル名 = "assembly.report.json";

        /// <summary>
        /// 曖昧箇所ファイル名
        /// </summary>
        public const string 曖昧箇所ファイル名 = "assembly.ambiguous.tsv";

        /// <summary>
        /// 継ぎ目ごとの誤り確率のファイル名
        /// </summary>
        public const string 継ぎ目ファイル名 = "assembly.junctions.tsv";

        /// <summary>
        /// 実行ファイルと同じ場所にあれば使う、継ぎ目の誤り確率モデルのファイル名
        /// </summary>
        public const string 継ぎ目モデルのファイル名 = "JunctionRiskModel.tsv";

        /// <summary>
        /// 誤りの確率の高い継ぎ目で切った安全版のファイル名
        /// </summary>
        public const string 安全版ファイル名 = "assembly.safe.fasta";

        /// <summary>
        /// 実行中に出した内容を全量残すファイル
        /// </summary>
        public const string ログファイル名 = "Kibako.log";

        /// <summary>
        /// 進捗ログ間隔
        /// </summary>
        public const ulong 進捗ログ間隔 = 100_000UL;

        /// <summary>
        /// 無効な塩基
        /// </summary>
        public const byte 無効な塩基 = 5;

        /// <summary>
        /// 1 個の 64 bit へ格納する塩基数
        /// </summary>
        public const int ワードあたりの塩基数 = 32;

        /// <summary>
        /// ギャップ充填 (GapFiller・LocalAssembler 共通) で、推定ギャップ長に対して許容する誤差 (塩基)
        /// </summary>
        public const int ギャップ充填の長さの余裕幅 = 30;

        /// <summary>
        /// ギャップ充填 (GapFiller・LocalAssembler 共通) の対象とするギャップ長の上限
        /// </summary>
        public const int ギャップ充填のギャップ長上限 = 500;

        #endregion

        #region 内部クラス

        /// <summary>
        /// コマンドライン引数のキー
        /// </summary>
        public static class 引数キー
        {
            #region 定数

            /// <summary>
            /// リード 1 のパス
            /// </summary>
            public const string リード1のパス = "-1";

            /// <summary>
            /// リード 2 のパス
            /// </summary>
            public const string リード2のパス = "-2";

            /// <summary>
            /// シングルエンドリードのパス
            /// </summary>
            public const string シングルのパス = "-s";

            /// <summary>
            /// ロングリードのパス
            /// </summary>
            public const string ロングリードのパス = "-long";

            /// <summary>
            /// k 長
            /// </summary>
            public const string k長 = "-k";

            /// <summary>
            /// エラー訂正の k 長
            /// </summary>
            public const string エラー訂正k長 = "-eck";

            /// <summary>
            /// kmer カットオフ
            /// </summary>
            public const string kmerカットオフ = "-kc";

            /// <summary>
            /// Phred オフセット
            /// </summary>
            public const string Phredオフセット = "-p";

            /// <summary>
            /// クオリティカットオフ
            /// </summary>
            public const string クオリティカットオフ = "-q";

            /// <summary>
            /// 3' 末端の品質トリムの閾値
            /// </summary>
            public const string 品質トリム閾値 = "-qt";

            /// <summary>
            /// インサートサイズ
            /// </summary>
            public const string インサートサイズ = "-i";

            /// <summary>
            /// 曖昧塩基を許容
            /// </summary>
            public const string 曖昧塩基を許容 = "-ab";

            /// <summary>
            /// ヘルプ
            /// </summary>
            public const string ヘルプ = "-h";

            /// <summary>
            /// 一時ディレクトリ
            /// </summary>
            public const string 一時ディレクトリ = "-t";

            /// <summary>
            /// 一時ディレクトリ削除
            /// </summary>
            public const string 一時ディレクトリ削除 = "-rt";

            /// <summary>
            /// 言語
            /// </summary>
            public const string 言語 = "-lang";

            /// <summary>
            /// バージョン
            /// </summary>
            public const string バージョン = "-v";

            /// <summary>
            /// スレッド数
            /// </summary>
            public const string スレッド数 = "-th";

            /// <summary>
            /// ペア結合閾値
            /// </summary>
            public const string ペア結合閾値 = "-pu";

            /// <summary>
            /// ペア支持数閾値
            /// </summary>
            public const string ペア支持数閾値 = "-pc";

            /// <summary>
            /// エラー訂正を行わない
            /// </summary>
            public const string エラー訂正なし = "-nec";

            /// <summary>
            /// 前処理を行わない
            /// </summary>
            public const string 前処理なし = "-npp";

            /// <summary>
            /// メモリ予算
            /// </summary>
            public const string メモリ予算 = "-mem";

            /// <summary>
            /// メモリの上限 (GC のヒープ全体)
            /// </summary>
            public const string メモリ上限 = "-maxmem";

            /// <summary>
            /// マルチ k を行わない
            /// </summary>
            public const string マルチkなし = "-nmk";

            /// <summary>
            /// 引き継ぎなし
            /// </summary>
            public const string 引き継ぎなし = "-nc";

            /// <summary>
            /// 合成リードを作らない
            /// </summary>
            public const string SuperReadなし = "-nsr";

            /// <summary>
            /// 反復の r-mer 検証を行わない
            /// </summary>
            public const string 反復r_mer検証なし = "-nrv";

            /// <summary>
            /// 局所アセンブリを行わない
            /// </summary>
            public const string 局所アセンブリなし = "-nla";

            /// <summary>
            /// リードを辿って端を繋ぐ処理 (read-walk-join) で、1 つの端から進める回数の上限 (0 で処理しない)
            /// </summary>
            public const string リード辿り歩数上限 = "-rws";

            /// <summary>
            /// リードの k-mer の道で N の列を埋める処理 (read-graph-gap-fill) で、1 つの N の列でリードの索引を照らす項目の数の上限 (0 で処理しない)
            /// </summary>
            public const string リードの道で照らす量の上限 = "-rgq";

            /// <summary>
            /// 控えの k-mer で行き止まりを架橋・合流させるとき、道の k-mer それぞれに要る断片の数 (1 で断片を数えない)
            /// </summary>
            public const string Bridgeに要る断片数 = "-bmf";

            /// <summary>
            /// 1 つの k の unitig 数の上限 (0 で上限なし)
            /// </summary>
            public const string unitig数上限 = "-umax";

            /// <summary>
            /// 積極性モード
            /// </summary>
            public const string 積極性モード = "-mode";

            /// <summary>
            /// GFA を出力しない
            /// </summary>
            public const string GFA出力なし = "-ngfa";

            /// <summary>
            /// ポリッシュを行わない
            /// </summary>
            public const string ポリッシュなし = "-npo";

            /// <summary>
            /// 環状閉鎖検証を行わない
            /// </summary>
            public const string 環状閉鎖検証なし = "-ncc";

            /// <summary>
            /// 継ぎ目の誤り確率モデルのファイル
            /// </summary>
            public const string 継ぎ目モデル = "-jm";

            /// <summary>
            /// 低頻度 k-mer を救済しない
            /// </summary>
            public const string 救済kmerなし = "-nmy";

            /// <summary>
            /// 足切りを試料全体の 1 つの値で行う (局所の深さで決めない、以前の動き)
            /// </summary>
            public const string 全体の足切り = "-gkc";

            /// <summary>
            /// コピー数基準
            /// </summary>
            public const string コピー数基準 = "-cnb";

            /// <summary>
            /// 低カバレッジ端トリミングなし
            /// </summary>
            public const string 低カバレッジ端トリミングなし = "-nt";

            /// <summary>
            /// 再開
            /// </summary>
            public const string 再開 = "-rs";

            /// <summary>
            /// 中間データをメモリに置く
            /// </summary>
            public const string オンメモリ = "-inmem";

            /// <summary>
            /// 前処理とエラー訂正だけ済ませて終える
            /// </summary>
            public const string 準備のみ = "-prep";

            /// <summary>
            /// ログ水準
            /// </summary>
            public const string ログ水準 = "-log";

            #endregion
        }

        /// <summary>
        /// -lang が束ねる値
        /// </summary>
        public static class 言語名
        {
            #region 定数

            /// <summary>
            /// 英語
            /// </summary>
            public const string 英語 = "en";

            /// <summary>
            /// 日本語
            /// </summary>
            public const string 日本語 = "ja";

            /// <summary>
            /// 中国語
            /// </summary>
            public const string 中国語 = "zh";

            #endregion
        }

        /// <summary>
        /// -log に指定できる水準名
        /// </summary>
        public static class ログ水準名
        {
            #region 定数

            /// <summary>
            /// 最小
            /// </summary>
            public const string 最小 = "quiet";

            /// <summary>
            /// 標準
            /// </summary>
            public const string 標準 = "normal";

            /// <summary>
            /// 詳細
            /// </summary>
            public const string 詳細 = "verbose";

            #endregion
        }

        /// <summary>
        /// 文言の先頭に付ける目印
        /// </summary>
        public static class ログ目印
        {
            #region 定数

            /// <summary>
            /// 内部の判断過程
            /// </summary>
            public const string 詳細 = "[Debug]";

            /// <summary>
            /// 完全長の判定
            /// </summary>
            public const string 完全性 = "[Complete]";

            /// <summary>
            /// レポートの出力先
            /// </summary>
            public const string レポート = "[Report]";

            #endregion
        }

        /// <summary>
        /// -mode に指定できるモード名
        /// </summary>
        public static class 積極性モード名
        {
            #region 定数

            /// <summary>
            /// 保守的
            /// </summary>
            public const string 保守的 = "conservative";

            /// <summary>
            /// 標準
            /// </summary>
            public const string 標準 = "normal";

            /// <summary>
            /// 積極的
            /// </summary>
            public const string 積極的 = "bold";

            #endregion
        }

        /// <summary>
        /// -cnb に指定できる基準
        /// </summary>
        public static class コピー数基準の出所
        {
            #region 定数

            /// <summary>
            /// k-mer スペクトル混合モデル
            /// </summary>
            public const string スペクトラム = "spectrum";

            /// <summary>
            /// unitig カバレッジの長さ加重中央値
            /// </summary>
            public const string 重みづけ = "weighted";

            #endregion
        }

        /// <summary>
        /// IUPAC の塩基文字
        /// </summary>
        public static class 塩基コード
        {
            #region 定数

            /// <summary>
            /// アデニン
            /// </summary>
            public const char A = 'A';

            /// <summary>
            /// シトシン
            /// </summary>
            public const char C = 'C';

            /// <summary>
            /// グアニン
            /// </summary>
            public const char G = 'G';

            /// <summary>
            /// チミン
            /// </summary>
            public const char T = 'T';

            /// <summary>
            /// ウラシル
            /// </summary>
            public const char U = 'U';

            /// <summary>
            /// A または G
            /// </summary>
            public const char R = 'R';

            /// <summary>
            /// C または T
            /// </summary>
            public const char Y = 'Y';

            /// <summary>
            /// C または G
            /// </summary>
            public const char S = 'S';

            /// <summary>
            /// A または T
            /// </summary>
            public const char W = 'W';

            /// <summary>
            /// G または T
            /// </summary>
            public const char K = 'K';

            /// <summary>
            /// A または C
            /// </summary>
            public const char M = 'M';

            /// <summary>
            /// C、G または T
            /// </summary>
            public const char B = 'B';

            /// <summary>
            /// A、G または T
            /// </summary>
            public const char D = 'D';

            /// <summary>
            /// A、C または T
            /// </summary>
            public const char H = 'H';

            /// <summary>
            /// A、C または G
            /// </summary>
            public const char V = 'V';

            /// <summary>
            /// A、C、G または T
            /// </summary>
            public const char N = 'N';

            #endregion
        }

        /// <summary>
        /// 塩基の内部表現
        /// </summary>
        public static class 塩基ID
        {
            #region 定数

            /// <summary>
            /// アデニン
            /// </summary>
            public const byte A = 1;

            /// <summary>
            /// シトシン
            /// </summary>
            public const byte C = 2;

            /// <summary>
            /// グアニン
            /// </summary>
            public const byte G = 3;

            /// <summary>
            /// チミン
            /// </summary>
            public const byte T = 4;

            #endregion
        }

        #endregion
    }
}
