using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;

using System;
using System.IO;
using System.Threading.Tasks;

namespace CommonModel.Utility
{
    /// <summary>
    /// 图片格式转换扩展方法
    /// </summary>
    public static class ImageExtensions
    {
        /// <summary>
        /// 将webp格式转换为原格式（根据元数据判断）
        /// </summary>
        /// <param name="webpFilePath">webp文件路径</param>
        /// <param name="outputDir">输出目录，如果为空则输出到同目录</param>
        /// <returns>转换后的文件路径</returns>
        public static async Task<string> ConvertWebpAsync(this string webpFilePath, string ? outputDir = null)
        {
            if (string.IsNullOrEmpty(webpFilePath) || !File.Exists(webpFilePath))
                throw new FileNotFoundException("webp文件不存在", webpFilePath);

            var ext = Path.GetExtension(webpFilePath);
            if (!ext.Equals(".webp", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("文件不是webp格式", nameof(webpFilePath));

            // 使用Identify获取图片信息
            var imageInfo = Image.Identify(webpFilePath);
            var metadata = imageInfo.Metadata;

            // 获取原格式
            var originalFormat = metadata.DecodedImageFormat;

            // 使用ImageSharp读取webp
            using var image = await Image.LoadAsync(webpFilePath);

            // 通过帧数判断是否为动画
            bool isAnimated = image.Frames.Count > 1;

            // 确定输出格式和扩展名
            string outputExt = DetermineOutputExtension(originalFormat, isAnimated);
            var fileName = $"{Guid.NewGuid()}{outputExt}";
            var outputPath = string.IsNullOrEmpty(outputDir)
                ? Path.Combine(Path.GetDirectoryName(webpFilePath)!, fileName)
                : Path.Combine(outputDir, fileName);

            // 保存为对应格式
            await SaveImageAsync(image, outputPath, outputExt);

            return outputPath;
        }

        /// <summary>
        /// 从Stream转换webp格式
        /// </summary>
        /// <param name="stream">webp数据流</param>
        /// <param name="outputDir">输出目录</param>
        /// <returns>转换后的文件路径</returns>
        public static async Task<string> ConvertWebpFromStreamAsync(this Stream stream, string outputDir)
        {
            if (stream == null || stream.Length == 0)
                throw new ArgumentException("数据流为空", nameof(stream));

            if (string.IsNullOrEmpty(outputDir))
                throw new ArgumentException("输出目录不能为空", nameof(outputDir));

            // 使用Identify获取图片信息
            var imageInfo = Image.Identify(stream);
            var metadata = imageInfo.Metadata;

            // 获取原格式
            var originalFormat = metadata.DecodedImageFormat;

            // 重置流位置
            stream.Position = 0;

            // 使用ImageSharp读取webp
            using var image = await Image.LoadAsync(stream);

            // 通过帧数判断是否为动画
            bool isAnimated = image.Frames.Count > 1;

            // 确定输出格式和扩展名
            string outputExt = DetermineOutputExtension(originalFormat, isAnimated);
            var fileName = $"{Guid.NewGuid()}{outputExt}";
            var outputPath = Path.Combine(outputDir, fileName);

            // 保存为对应格式
            await SaveImageAsync(image, outputPath, outputExt);

            return outputPath;
        }

        /// <summary>
        /// 从byte数组转换webp格式
        /// </summary>
        /// <param name="data">webp数据</param>
        /// <param name="outputDir">输出目录</param>
        /// <returns>转换后的文件路径</returns>
        public static async Task<string> ConvertWebpFromBytesAsync(this byte[] data, string outputDir)
        {
            if (data == null || data.Length == 0)
                throw new ArgumentException("数据为空", nameof(data));

            using var stream = new MemoryStream(data);
            return await stream.ConvertWebpFromStreamAsync(outputDir);
        }

        /// <summary>
        /// 确定输出扩展名
        /// </summary>
        private static string DetermineOutputExtension(IImageFormat originalFormat, bool isAnimated)
        {
            if (isAnimated)
                return ".gif";

            if (originalFormat != null)
            {
                return originalFormat.Name.ToLowerInvariant() switch
                {
                    "png" => ".png",
                    "jpeg" or "jpg" => ".jpg",
                    "gif" => ".gif",
                    "bmp" => ".bmp",
                    "tiff" => ".tiff",
                    _ => ".png"
                };
            }

            return ".png";
        }

        /// <summary>
        /// 保存图片为指定格式
        /// </summary>
        private static async Task SaveImageAsync(Image image, string outputPath, string outputExt)
        {
            switch (outputExt)
            {
                case ".jpg":
                    await image.SaveAsJpegAsync(outputPath);
                    break;
                case ".gif":
                    await image.SaveAsGifAsync(outputPath);
                    break;
                case ".bmp":
                    await image.SaveAsBmpAsync(outputPath);
                    break;
                case ".tiff":
                    await image.SaveAsTiffAsync(outputPath);
                    break;
                default:
                    await image.SaveAsPngAsync(outputPath);
                    break;
            }
        }

        /// <summary>
        /// 获取图片信息
        /// </summary>
        public static ImageInfo GetImageInfo(this string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                throw new FileNotFoundException("图片文件不存在", filePath);

            return Image.Identify(filePath);
        }

        /// <summary>
        /// 获取图片格式名称
        /// </summary>
        public static string GetImageFormatName(this string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return string.Empty;

            var imageInfo = Image.Identify(filePath);
            return imageInfo.Metadata.DecodedImageFormat?.Name ?? string.Empty;
        }

        /// <summary>
        /// 检查是否为动画图片
        /// </summary>
        public static bool IsAnimated(this string filePath)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
                return false;

            using var image = Image.Load(filePath);
            return image.Frames.Count > 1;
        }

        /// <summary>
        /// 检查文件是否为webp格式
        /// </summary>
        public static bool IsWebp(this string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
                return false;

            var ext = Path.GetExtension(filePath);
            return ext.Equals(".webp", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 检查文件是否为支持的图片格式
        /// </summary>
        public static bool IsSupportedImage(this string filePath)
        {
            if (string.IsNullOrEmpty(filePath))
                return false;

            var ext = Path.GetExtension(filePath).ToLowerInvariant();
            return ext is ".jpg" or ".jpeg" or ".png" or ".gif" or ".bmp" or ".webp";
        }

        /// <summary>
        /// 转换图片为JPG格式，按比例缩放并压缩
        /// </summary>
        /// <param name="inputPath">输入图片路径</param>
        /// <param name="outputPath">输出保存路径</param>
        /// <param name="width">目标宽度</param>
        /// <param name="height">目标高度</param>
        /// <param name="quality">压缩率1-100</param>
        public static async Task ConvertToJpgAsync(this string inputPath, string outputPath, int width, int height, int quality)
        {
            if (string.IsNullOrEmpty(inputPath) || !File.Exists(inputPath))
                throw new FileNotFoundException("输入文件不存在", inputPath);

            if (string.IsNullOrEmpty(outputPath))
                throw new ArgumentException("输出路径不能为空", nameof(outputPath));

            if (width <= 0 || height <= 0)
                throw new ArgumentException("宽高必须大于0");

            if (quality < 1 || quality > 100)
                throw new ArgumentException("压缩率必须在1-100之间", nameof(quality));

            // 使用ImageSharp读取图片
            using var image = await Image.LoadAsync(inputPath);

            // 按比例缩放
            image.Mutate(x => x.Resize(width, height));

            // 保存为JPG格式，设置压缩率
            var encoder = new SixLabors.ImageSharp.Formats.Jpeg.JpegEncoder
            {
                Quality = quality
            };

            await image.SaveAsync(outputPath, encoder);
        }
    }
}
