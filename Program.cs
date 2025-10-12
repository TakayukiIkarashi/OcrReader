using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage;
using Windows.Storage.Streams;

namespace OcrReader
{
    class Program
    {
        static async Task<int> Main(string[] args)
        {
            try
            {
                // パラメータチェック
                if (args.Length < 1)
                {
                    Console.Error.WriteLine("使用方法: OcrReader.exe <画像ファイルパス> [出力JSONファイルパス]");
                    Console.Error.WriteLine("例1: OcrReader.exe input.png");
                    Console.Error.WriteLine("例2: OcrReader.exe input.png output.json");
                    Console.Error.WriteLine();
                    Console.Error.WriteLine("出力パスを省略した場合、画像と同じフォルダに同名のJSONファイルが作成されます。");
                    return 1;
                }

                string imagePath = args[0];

                // 画像ファイルの存在チェック
                if (!File.Exists(imagePath))
                {
                    Console.Error.WriteLine($"エラー: 画像ファイルが見つかりません: {imagePath}");
                    return 1;
                }

                // 出力パスの決定
                string outputPath;
                if (args.Length >= 2)
                {
                    outputPath = args[1];
                }
                else
                {
                    // デフォルト: 画像と同じフォルダ、同じ名前で拡張子を.jsonに変更
                    outputPath = GetUniqueOutputPath(imagePath);
                }

                Console.WriteLine($"画像を読み込んでいます: {imagePath}");

                // OCR実行
                var result = await PerformOcrAsync(imagePath);

                // JSON出力
                string json = SerializeToJson(result);
                await File.WriteAllTextAsync(outputPath, json, Encoding.UTF8);

                Console.WriteLine($"OCR結果を出力しました: {outputPath}");
                Console.WriteLine($"検出されたテキスト行数: {result.Lines?.Count ?? 0}");

                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"エラーが発生しました: {ex.Message}");
                Console.Error.WriteLine(ex.StackTrace);
                return 1;
            }
        }

        static string GetUniqueOutputPath(string imagePath)
        {
            // 画像ファイルのディレクトリとファイル名（拡張子なし）を取得
            string directory = Path.GetDirectoryName(imagePath) ?? string.Empty;
            string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(imagePath);

            // デフォルトの出力パス
            string outputPath = Path.Combine(directory, fileNameWithoutExtension + ".json");

            // ファイルが存在しない場合はそのまま返す
            if (!File.Exists(outputPath))
            {
                return outputPath;
            }

            // ファイルが存在する場合は (1), (2), ... を追加
            int counter = 1;
            while (true)
            {
                outputPath = Path.Combine(directory, $"{fileNameWithoutExtension} ({counter}).json");
                if (!File.Exists(outputPath))
                {
                    return outputPath;
                }
                counter++;
            }
        }

        static async Task<OcrResult> PerformOcrAsync(string imagePath)
        {
            // 画像ファイルを読み込む
            StorageFile file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(imagePath));

            using (IRandomAccessStream stream = await file.OpenAsync(FileAccessMode.Read))
            {
                // ビットマップデコーダーを作成
                BitmapDecoder decoder = await BitmapDecoder.CreateAsync(stream);

                // ソフトウェアビットマップを取得
                SoftwareBitmap bitmap = await decoder.GetSoftwareBitmapAsync();

                // OCRエンジンを取得（日本語優先、なければ英語）
                OcrEngine ocrEngine;
                var japaneseLanguage = new Windows.Globalization.Language("ja");

                if (OcrEngine.IsLanguageSupported(japaneseLanguage))
                {
                    ocrEngine = OcrEngine.TryCreateFromLanguage(japaneseLanguage);
                    Console.WriteLine("OCRエンジン: 日本語");
                }
                else
                {
                    ocrEngine = OcrEngine.TryCreateFromUserProfileLanguages();
                    Console.WriteLine($"OCRエンジン: {ocrEngine?.RecognizerLanguage?.DisplayName ?? "デフォルト"}");
                }

                if (ocrEngine == null)
                {
                    throw new Exception("OCRエンジンの初期化に失敗しました");
                }

                // OCR実行
                var result = await ocrEngine.RecognizeAsync(bitmap);

                return result;
            }
        }

        static string SerializeToJson(OcrResult ocrResult)
        {
            var resultData = new
            {
                Text = ocrResult.Text,
                TextAngle = ocrResult.TextAngle,
                Lines = ocrResult.Lines?.Select(line => new
                {
                    Text = line.Text,
                    Words = line.Words?.Select(word => new
                    {
                        Text = word.Text,
                        BoundingRect = new
                        {
                            X = word.BoundingRect.X,
                            Y = word.BoundingRect.Y,
                            Width = word.BoundingRect.Width,
                            Height = word.BoundingRect.Height
                        },
                        // 文字の位置情報（左上隅）
                        Left = word.BoundingRect.X,
                        Top = word.BoundingRect.Y,
                        Right = word.BoundingRect.X + word.BoundingRect.Width,
                        Bottom = word.BoundingRect.Y + word.BoundingRect.Height
                    }).ToList()
                }).ToList()
            };

            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };

            return JsonSerializer.Serialize(resultData, options);
        }
    }
}
