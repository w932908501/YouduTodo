using System;
using System.Threading.Tasks;
using Windows.Media.Ocr;
using Windows.Storage;
using Windows.Graphics.Imaging;

class Reader {
    static T Read<T>(Windows.Foundation.IAsyncOperation<T> op) {
        while(op.Status == Windows.Foundation.AsyncStatus.Started) System.Threading.Thread.Sleep(15);
        return op.GetResults();
    }
    public static string Extract(string path) {
        var engine = OcrEngine.TryCreateFromUserProfileLanguages();
        if(engine == null) throw new Exception("请在 Windows 语言设置中安装文字识别组件。");
        var file = Read(StorageFile.GetFileFromPathAsync(path));
        using(var stream = Read(file.OpenAsync(FileAccessMode.Read))) {
            var decoder = Read(BitmapDecoder.CreateAsync(stream));
            using(var bitmap = Read(decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore))){
                var result = Read(engine.RecognizeAsync(bitmap));
                var text=string.Join(Environment.NewLine,System.Linq.Enumerable.Select(result.Lines,l=>l.Text));
                text=System.Text.RegularExpressions.Regex.Replace(text,@"(?<=[\u3400-\u9fff]) +(?=[\u3400-\u9fff])","");
                // Some Windows language packs separate individual digits in clock times.
                return System.Text.RegularExpressions.Regex.Replace(text,
                    @"(?<!\d)([01] ?[0-9]|2 ?[0-3]|[0-9]) *[:：] *([0-5] ?[0-9])(?!\d)",
                    m=>m.Groups[1].Value.Replace(" ","")+":"+m.Groups[2].Value.Replace(" ",""));
            }
        }
    }
}
