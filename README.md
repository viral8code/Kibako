# Kibako

What's in the box? That's Kibako's job.

Kibako はメタゲノム向けのショートリードアセンブラです。開発を始めたばかりの段階です。

いまのコードは [Tsumiki](https://github.com/viral8code/Tsumiki) v0.11.0 (細菌の単離株向けのショートリードアセンブラ) を土台として移したものです。そこから、ゲノムが 1 つで深さがそろっていることを前提にした処理 (リードの間引き `-cov`、ゲノムサイズの推定、k の間の統合 `-mg` など) を取り除きました。メタゲノム向けの設計はこれから入れていきます。

## ビルド

[.NET 10 SDK](https://dotnet.microsoft.com/download) が必要です。

```bash
dotnet build Kibako.csproj -c Release
```

```bash
dotnet test Kibako.Tests/Kibako.Tests.csproj -c Release
```

## 文書

- [オプション](docs/options.md)
- [出力](docs/outputs.md)
- [継ぎ目の誤り確率](docs/junctions.md)
- [評価用の道具 (キメラ検出の物差しなど)](tools/eval/README.md)

## ライセンス

[MIT](LICENSE)
