# Kibako

What's in the box? That's Kibako's job.

**Kibako** はメタゲノム向けの de novo アセンブラです。複数の微生物が混ざった試料の Illumina ショートリードを渡すと、参照ゲノムなしで配列を組み立てます。

- 違う場所や違う種の配列を誤って繋がないことを、繋がりの長さより優先します
- 試料全体で 1 つのカットオフを使わず、周りの配列との深さの差から誤りを除くので、量の違う種が混ざっていても組めます
- ノート PC でも使えるように、メモリを抑えています

> [!CAUTION]
> Kibako は開発中の実験的なソフトウェアです。検証は細菌と酵母の模擬群集が中心で、環境や腸内などの実際の試料での精度は確かめていません。オプションや出力は、バージョンによって変わります。
> 結果を解析に使う場合は、ほかのアセンブラの結果や近縁の参照ゲノムと比べて、正しさを確認してください。

## 動作環境

- Windows (x64)：動作を確認しています
- Linux (x64・arm64) / macOS：Releases で実行ファイルを配りますが、動作は確認していません。Linux は glibc 2.34 以上が必要です (Ubuntu 22.04 以降など)

878 万ペアの模擬群集 (2 × 151 bp、FASTQ で約 6.6 GB) を 8 コアのノート PC で `-th 8` を付けて組むと、約 3 時間 20 分、メモリは最大 7.6 GB でした (時間は工程ごとの合計で、ほかの処理と同時に動かしたときの値です)。

このとき出力先には、途中のファイルを含めて約 11 GB が残りました。ディスクの空きに余裕を持たせてください。途中のファイルは `-rt` で自動的に消せます。

## インストール

### 実行ファイルを使う

1. [Releases](https://github.com/viral8code/Kibako/releases/latest) から、OS に合うファイルをダウンロードします (Windows は `win-x64.zip`、Linux は `linux-x64.tar.gz` で終わるもの)
2. 展開します。中身は実行ファイル 1 つで、.NET のインストールは要りません
3. 展開したフォルダで、次のコマンドを実行します。ヘルプが表示されれば準備完了です

Windows (PowerShell):

```powershell
.\Kibako.exe -h
```

Linux / macOS:

```bash
./Kibako -h
```

### ソースからビルドする

[.NET 11 SDK](https://dotnet.microsoft.com/download) が必要です。

```bash
git clone https://github.com/viral8code/Kibako.git
```

```bash
cd Kibako
```

```bash
dotnet publish Kibako.csproj -c Release -p:PublishAot=false -o publish
```

`publish` フォルダに実行ファイルができます。次のコマンドでヘルプが表示されれば準備完了です。

```powershell
.\publish\Kibako.exe -h
```

.NET なしで動く実行ファイルを作るには、`-p:PublishAot=false` の代わりに `-r win-x64` か `-r linux-x64` を付けます。この場合は C++ のツールチェーンも要ります (Windows は Visual Studio の「C++ によるデスクトップ開発」、Ubuntu / Debian は `clang` と `zlib1g-dev`)。

## 使い方

このあとの例は Windows の書き方で、`Kibako.exe` のあるフォルダで実行します。Linux と macOS では `.\Kibako.exe` を `./Kibako` に読み替えてください。

ペアエンド:

```powershell
.\Kibako.exe -1 reads_R1.fastq.gz -2 reads_R2.fastq.gz -t out
```

シングルエンド:

```powershell
.\Kibako.exe -s reads.fastq.gz -t out
```

ペアエンドにシングルエンドを足す:

```powershell
.\Kibako.exe -1 reads_R1.fastq.gz -2 reads_R2.fastq.gz -s single.fastq.gz -t out
```

スレッド数を決める:

```powershell
.\Kibako.exe -1 reads_R1.fastq.gz -2 reads_R2.fastq.gz -th 8 -t out
```

`-t` は出力先です。同じ名前のディレクトリがすでにあると、実行を中止します。途中で止まった実行は、`-rs` を付けると[続きから再開](docs/outputs.md#途中から再実行する)できます。

R1 と R2 のリードの本数が違うときは、エラーで止まります。ファイルが途中で切れていないか、2 つのファイルの組が合っているかを確かめてください。

## 結果の見方

組み上がった配列は `out/assembly.fasta` にあります。短い配列も含まれるので、解析に使うときは 500 bp や 1,000 bp 以上に絞るのがふつうです。終わると、画面の最後に配列の統計が出ます。

```text
[Stats] final assembly (>=500bp、abyss-fac 比較条件): count=1252, total_length=31013916, N50=122721, L50=69, max=729200, min=500, GC%=49.30
```

まず次の点を見てください。

- 合計の長さ (`total_length`): 試料にいる種のゲノムの合計が目安です。深さの足りない種は組めないので、それより短くなるのがふつうです
- N50: 長い順に足していって全体の半分に届いたときの配列の長さです。種ごとの値ではなく、試料全体の値です
- 繋ぎ間違いの見込み: 継ぎ目ごとの誤りの確率が `out/assembly.junctions.tsv` にあります。誤りの方が起きやすい継ぎ目で切った配列は `out/assembly.safe.fasta` にあります。確率は細菌の単離株のデータで合わせたもので、メタゲノムでは合わせ直していないので、参考として見てください

画面には `[Complete]` で始まる完全長かどうかの判定も出ます。これは単離株向けの判定で、メタゲノムでは「未完全」になるのがふつうです。

ほかの出力ファイルは [出力](docs/outputs.md) にあります。

## 精度

模擬群集 ZymoBIOMICS D6300 (細菌 8 種と酵母 2 種) のペアエンド ([ERR2984773](https://www.ebi.ac.uk/ena/browser/view/ERR2984773)、2 × 151 bp) を既定の設定で組み、metaQUAST で 500 bp 以上の配列を参照ゲノムと比べた結果です。

| 種 | ゲノム被覆率 (%) | 誤結合 | NGA50 (bp) |
|---|---:|---:|---:|
| *Bacillus subtilis* | 98.39 | 0 | 132,078 |
| *Enterococcus faecalis* | 99.08 | 0 | 179,712 |
| *Escherichia coli* | 98.20 | 1 | 74,434 |
| *Lactobacillus fermentum* | 93.97 | 0 | 36,081 |
| *Listeria monocytogenes* | 98.93 | 0 | 152,974 |
| *Pseudomonas aeruginosa* | 99.23 | 1 | 250,957 |
| *Salmonella enterica* | 98.29 | 0 | 113,123 |
| *Staphylococcus aureus* | 98.55 | 0 | 104,776 |
| *Saccharomyces cerevisiae* (酵母) | 3.12 | 5 | - |
| *Cryptococcus neoformans* (酵母) | 0.38 | 86 | - |

表のほかに、種をまたぐ誤結合が 1 か所 (*P. aeruginosa* と *S. enterica*) ありました。

- 量の少ない種はほとんど組めません。この試料の酵母 2 種は深さが足りず、500 bp 以上の配列では数 % 以下しか回収できていません
- *C. neoformans* の参照は 7,154 本に分かれていて、誤結合 86 か所のうち 80 か所は、その切れ目をまたぐ所が数えられたものです
- この試料は Kibako の調整にも使ったので、ほかの試料では結果が悪くなることがあります
- 現在のバージョンはほかのメタゲノムアセンブラとまだ比べていません

## 詳しい説明

- [オプション](docs/options.md)：入力の形式、全オプションと既定値
- [出力](docs/outputs.md)：出力ファイルの一覧、途中からの再実行
- [継ぎ目の誤り確率](docs/junctions.md)：確率の求め方と、モデルの差し替え

Kibako は細菌の単離株向けのアセンブラ [Tsumiki](https://github.com/viral8code/Tsumiki) v0.11.0 をもとに作りました。

## ライセンス

[MIT](LICENSE)
