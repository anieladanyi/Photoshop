using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace PhotoshopApp
{
    internal static class Program
    {
        private const string OutputDirectory = "output";

        private static void Main()
        {
            Console.WriteLine("Egyszerű Photoshop program");
            Console.Write("Adja meg a feldolgozandó kép elérési útját: ");
            var path = Console.ReadLine()?.Trim('"', '\'', ' ');

            while (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                Console.Write("Hibás elérési út. Próbálja újra: ");
                path = Console.ReadLine()?.Trim('"', '\'', ' ');
            }

            Directory.CreateDirectory(OutputDirectory);
            using var original = ImageLoader.Load(path!);
            var running = true;

            while (running)
            {
                Console.WriteLine();
                Console.WriteLine("Válasszon funkciót:");
                Console.WriteLine(" 1. Negálás");
                Console.WriteLine(" 2. Gamma transzformáció");
                Console.WriteLine(" 3. Logaritmikus transzformáció");
                Console.WriteLine(" 4. Szürkítés");
                Console.WriteLine(" 5. Hisztogram készítés");
                Console.WriteLine(" 6. Hisztogram kiegyenlítés");
                Console.WriteLine(" 7. Átlagoló szűrő (3x3)");
                Console.WriteLine(" 8. Gauss szűrő (5x5)");
                Console.WriteLine(" 9. Sobel éldetektor");
                Console.WriteLine("10. Laplace éldetektor");
                Console.WriteLine("11. Jellemzőpontok detektálása (Harris)");
                Console.WriteLine("12. Kilépés");
                Console.Write("Választás: ");

                var choice = Console.ReadLine();
                Console.WriteLine();
                switch (choice)
                {
                    case "1":
                        RunFilter(original, path!, "negalas", ImageProcessor.Negate);
                        break;
                    case "2":
                        Console.Write("Gamma értéke (pl. 0.5): ");
                        if (double.TryParse(Console.ReadLine(), out var gamma) && gamma > 0)
                        {
                            RunFilter(original, path!, $"gamma_{gamma:0.00}", img => ImageProcessor.GammaTransform(img, gamma));
                        }
                        else
                        {
                            Console.WriteLine("Érvénytelen gamma érték.");
                        }

                        break;
                    case "3":
                        RunFilter(original, path!, "log", ImageProcessor.LogTransform);
                        break;
                    case "4":
                        RunFilter(original, path!, "gray", ImageProcessor.Grayscale);
                        break;
                    case "5":
                        RunHistogram(original, path!);
                        break;
                    case "6":
                        RunFilter(original, path!, "hist_eq", ImageProcessor.HistogramEqualization);
                        break;
                    case "7":
                        RunFilter(original, path!, "box", img => ImageProcessor.BoxBlur(img, 3));
                        break;
                    case "8":
                        RunFilter(original, path!, "gauss", ImageProcessor.GaussianBlur);
                        break;
                    case "9":
                        RunFilter(original, path!, "sobel", ImageProcessor.SobelEdges);
                        break;
                    case "10":
                        RunFilter(original, path!, "laplace", ImageProcessor.LaplaceEdges);
                        break;
                    case "11":
                        RunFilter(original, path!, "features", ImageProcessor.HarrisCorners);
                        break;
                    case "12":
                        running = false;
                        break;
                    default:
                        Console.WriteLine("Ismeretlen opció.");
                        break;
                }
            }

            Console.WriteLine("Kilépés.");
        }

        private static void RunFilter(Bitmap original, string originalPath, string suffix, Func<Bitmap, Bitmap> filter)
        {
            var stopwatch = Stopwatch.StartNew();
            using var result = filter(original);
            stopwatch.Stop();
            var outputPath = ResultWriter.SaveResult(result, originalPath, suffix, OutputDirectory);
            Console.WriteLine($"Mentve: {outputPath}");
            Console.WriteLine($"Futási idő: {stopwatch.ElapsedMilliseconds} ms");
        }

        private static void RunHistogram(Bitmap original, string originalPath)
        {
            var stopwatch = Stopwatch.StartNew();
            var histogram = ImageProcessor.ComputeHistogram(original);
            using var histImage = ResultWriter.RenderHistogram(histogram);
            stopwatch.Stop();
            var outputPath = ResultWriter.SaveResult(histImage, originalPath, "histogram", OutputDirectory);
            Console.WriteLine($"Mentve: {outputPath}");
            Console.WriteLine($"Futási idő: {stopwatch.ElapsedMilliseconds} ms");
        }
    }

    internal static class ImageLoader
    {
        public static Bitmap Load(string path)
        {
            using var src = new Bitmap(path);
            var bitmap = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
            using var graphics = Graphics.FromImage(bitmap);
            graphics.DrawImage(src, new Rectangle(0, 0, bitmap.Width, bitmap.Height));
            return bitmap;
        }
    }

    internal static class ResultWriter
    {
        public static string SaveResult(Bitmap bitmap, string originalPath, string suffix, string outputDir)
        {
            var name = Path.GetFileNameWithoutExtension(originalPath);
            var file = Path.Combine(outputDir, $"{name}_{suffix}_{DateTime.Now:yyyyMMdd_HHmmssfff}.png");
            bitmap.Save(file, ImageFormat.Png);
            return file;
        }

        public static Bitmap RenderHistogram(int[] histogram)
        {
            const int width = 256;
            const int height = 200;
            var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bitmap);
            g.Clear(Color.White);

            var max = histogram.Max();
            if (max == 0)
            {
                return bitmap;
            }

            for (var i = 0; i < histogram.Length; i++)
            {
                var value = histogram[i];
                var scaled = (int)(value / (double)max * (height - 20));
                g.DrawLine(Pens.Black, i, height - 10, i, height - 10 - scaled);
            }

            return bitmap;
        }
    }

    internal static class ImageProcessor
    {
        public static Bitmap Negate(Bitmap source)
        {
            var lut = Enumerable.Range(0, 256)
                .Select(i => (byte)(255 - i))
                .ToArray();
            return ApplyLookup(source, lut);
        }

        public static Bitmap GammaTransform(Bitmap source, double gamma)
        {
            var lut = Enumerable.Range(0, 256)
                .Select(i => (byte)Math.Clamp(Math.Pow(i / 255.0, gamma) * 255.0, 0, 255))
                .ToArray();
            return ApplyLookup(source, lut);
        }

        public static Bitmap LogTransform(Bitmap source)
        {
            var c = 255.0 / Math.Log(256.0);
            var lut = Enumerable.Range(0, 256)
                .Select(i => (byte)Math.Clamp(Math.Log(1 + i) * c, 0, 255))
                .ToArray();
            return ApplyLookup(source, lut);
        }

        public static Bitmap Grayscale(Bitmap source)
        {
            return ProcessBitmap(source, (r, g, b) =>
            {
                var gray = (byte)Math.Clamp(0.299 * r + 0.587 * g + 0.114 * b, 0, 255);
                return (gray, gray, gray);
            });
        }

        public static int[] ComputeHistogram(Bitmap source)
        {
            var histogram = new int[256];
            var (buffer, width, height, stride) = ExtractBuffer(source);

            Parallel.For(0, height, y =>
            {
                var offset = y * stride;
                for (var x = 0; x < width; x++)
                {
                    var index = offset + x * 4;
                    var r = buffer[index + 2];
                    var g = buffer[index + 1];
                    var b = buffer[index];
                    var gray = (byte)Math.Clamp(0.299 * r + 0.587 * g + 0.114 * b, 0, 255);
                    System.Threading.Interlocked.Increment(ref histogram[gray]);
                }
            });

            return histogram;
        }

        public static Bitmap HistogramEqualization(Bitmap source)
        {
            var histogram = new int[256];
            var (buffer, width, height, stride) = ExtractBuffer(source);

            Parallel.For(0, height, y =>
            {
                var offset = y * stride;
                for (var x = 0; x < width; x++)
                {
                    var index = offset + x * 4;
                    var gray = (byte)Math.Clamp(0.299 * buffer[index + 2] + 0.587 * buffer[index + 1] + 0.114 * buffer[index], 0, 255);
                    System.Threading.Interlocked.Increment(ref histogram[gray]);
                }
            });

            var total = width * height;
            var cdf = new int[256];
            var cumulative = 0;
            for (var i = 0; i < histogram.Length; i++)
            {
                cumulative += histogram[i];
                cdf[i] = cumulative;
            }

            var lut = new byte[256];
            var minCdf = cdf.First(value => value != 0);
            var denominator = total - minCdf;
            if (denominator <= 0)
            {
                denominator = 1;
            }
            for (var i = 0; i < 256; i++)
            {
                lut[i] = (byte)Math.Clamp(Math.Round((cdf[i] - minCdf) / (double)denominator * 255.0), 0, 255);
            }

            var result = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            ApplyBufferTransform(buffer, result, width, height, stride, (r, g, b, a) =>
            {
                var gray = (byte)Math.Clamp(0.299 * r + 0.587 * g + 0.114 * b, 0, 255);
                var value = lut[gray];
                return (value, value, value, a);
            });
            return result;
        }

        public static Bitmap BoxBlur(Bitmap source, int kernelSize)
        {
            var kernel = KernelFactory.CreateBoxKernel(kernelSize);
            return ApplyKernel(source, kernel);
        }

        public static Bitmap GaussianBlur(Bitmap source)
        {
            var kernel = KernelFactory.CreateGaussianKernel(5, 1.0);
            return ApplyKernel(source, kernel);
        }

        public static Bitmap SobelEdges(Bitmap source)
        {
            var gray = Grayscale(source);
            var gx = new double[,]
            {
                { -1, 0, 1 },
                { -2, 0, 2 },
                { -1, 0, 1 }
            };
            var gy = new double[,]
            {
                { -1, -2, -1 },
                { 0, 0, 0 },
                { 1, 2, 1 }
            };

            var (buffer, width, height, stride) = ExtractBuffer(gray);
            var result = new Bitmap(width, height, PixelFormat.Format32bppArgb);

            ApplyBufferTransform(buffer, result, width, height, stride, (r, g, b, a, x, y) =>
            {
                var gradX = ConvolutionAt(buffer, x, y, width, height, stride, gx);
                var gradY = ConvolutionAt(buffer, x, y, width, height, stride, gy);
                var magnitude = (byte)Math.Clamp(Math.Sqrt(gradX * gradX + gradY * gradY), 0, 255);
                return (magnitude, magnitude, magnitude, a);
            });

            gray.Dispose();
            return result;
        }

        public static Bitmap LaplaceEdges(Bitmap source)
        {
            var kernel = new double[,]
            {
                { 0, -1, 0 },
                { -1, 4, -1 },
                { 0, -1, 0 }
            };
            var gray = Grayscale(source);
            var result = ApplyKernel(gray, kernel, 1.0, 128.0);
            gray.Dispose();
            return result;
        }

        public static Bitmap HarrisCorners(Bitmap source)
        {
            const double k = 0.04;
            var windowSize = 3;
            var gaussian = KernelFactory.CreateGaussianKernel(windowSize, 1.0);

            var gray = Grayscale(source);
            var (buffer, width, height, stride) = ExtractBuffer(gray);
            var gradientsX = new double[width * height];
            var gradientsY = new double[width * height];

            var sobelX = new double[,]
            {
                { -1, 0, 1 },
                { -2, 0, 2 },
                { -1, 0, 1 }
            };
            var sobelY = new double[,]
            {
                { -1, -2, -1 },
                { 0, 0, 0 },
                { 1, 2, 1 }
            };

            Parallel.For(0, height, y =>
            {
                for (var x = 0; x < width; x++)
                {
                    var gradX = ConvolutionAt(buffer, x, y, width, height, stride, sobelX);
                    var gradY = ConvolutionAt(buffer, x, y, width, height, stride, sobelY);
                    gradientsX[y * width + x] = gradX;
                    gradientsY[y * width + x] = gradY;
                }
            });

            var ix2 = new double[width * height];
            var iy2 = new double[width * height];
            var ixy = new double[width * height];

            Parallel.For(0, width * height, i =>
            {
                var gx = gradientsX[i];
                var gy = gradientsY[i];
                ix2[i] = gx * gx;
                iy2[i] = gy * gy;
                ixy[i] = gx * gy;
            });

            ix2 = ConvolveDouble(ix2, width, height, gaussian);
            iy2 = ConvolveDouble(iy2, width, height, gaussian);
            ixy = ConvolveDouble(ixy, width, height, gaussian);

            var response = new double[width * height];
            var maxResponse = double.MinValue;

            for (var i = 0; i < response.Length; i++)
            {
                var a = ix2[i];
                var b = ixy[i];
                var c = iy2[i];
                var det = a * c - b * b;
                var trace = a + c;
                var r = det - k * trace * trace;
                response[i] = r;
                if (r > maxResponse)
                {
                    maxResponse = r;
                }
            }

            var threshold = maxResponse * 0.1;
            var result = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(result))
            {
                graphics.DrawImage(source, 0, 0);
            }

            var corners = new List<Point>();
            for (var y = 1; y < height - 1; y++)
            {
                for (var x = 1; x < width - 1; x++)
                {
                    var idx = y * width + x;
                    if (response[idx] > threshold)
                    {
                        var isMax = true;
                        for (var ky = -1; ky <= 1 && isMax; ky++)
                        {
                            for (var kx = -1; kx <= 1; kx++)
                            {
                                if (kx == 0 && ky == 0) continue;
                                if (response[(y + ky) * width + (x + kx)] > response[idx])
                                {
                                    isMax = false;
                                    break;
                                }
                            }
                        }

                        if (isMax)
                        {
                            corners.Add(new Point(x, y));
                        }
                    }
                }
            }

            using (var graphics = Graphics.FromImage(result))
            {
                foreach (var point in corners)
                {
                    var rect = new Rectangle(point.X - 2, point.Y - 2, 5, 5);
                    graphics.DrawEllipse(Pens.Red, rect);
                }
            }

            gray.Dispose();
            return result;
        }

        private static Bitmap ApplyLookup(Bitmap source, Func<byte, byte> transform)
        {
            var lut = new byte[256];
            for (var i = 0; i < 256; i++)
            {
                lut[i] = transform((byte)i);
            }

            return ApplyLookup(source, lut);
        }

        private static Bitmap ApplyLookup(Bitmap source, byte[] lut)
        {
            return ProcessBitmap(source, (r, g, b) => (lut[r], lut[g], lut[b]));
        }

        private static Bitmap ProcessBitmap(Bitmap source, Func<byte, byte, byte, (byte r, byte g, byte b)> transform)
        {
            var (buffer, width, height, stride) = ExtractBuffer(source);
            var result = new Bitmap(width, height, PixelFormat.Format32bppArgb);

            ApplyBufferTransform(buffer, result, width, height, stride, (r, g, b, a) =>
            {
                var (nr, ng, nb) = transform(r, g, b);
                return (nr, ng, nb, a);
            });

            return result;
        }

        private static Bitmap ApplyKernel(Bitmap source, double[,] kernel, double factor = 1.0, double bias = 0.0)
        {
            var (buffer, width, height, stride) = ExtractBuffer(source);
            var result = new Bitmap(width, height, PixelFormat.Format32bppArgb);

            ApplyBufferTransform(buffer, result, width, height, stride, (r, g, b, a, x, y) =>
            {
                var (nr, ng, nb) = ApplyKernelAt(buffer, x, y, width, height, stride, kernel, factor, bias);
                return ((byte)nr, (byte)ng, (byte)nb, a);
            });

            return result;
        }

        private static (byte[] buffer, int width, int height, int stride) ExtractBuffer(Bitmap bitmap)
        {
            var rect = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
            var data = bitmap.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var stride = data.Stride;
                var bytes = Math.Abs(stride) * bitmap.Height;
                var buffer = new byte[bytes];
                Marshal.Copy(data.Scan0, buffer, 0, bytes);
                return (buffer, bitmap.Width, bitmap.Height, stride);
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }

        private static void ApplyBufferTransform(
            byte[] sourceBuffer,
            Bitmap target,
            int width,
            int height,
            int stride,
            Func<byte, byte, byte, byte, (byte r, byte g, byte b, byte a)> transform)
        {
            ApplyBufferTransform(sourceBuffer, target, width, height, stride,
                (r, g, b, a, x, y) => transform(r, g, b, a));
        }

        private static void ApplyBufferTransform(
            byte[] sourceBuffer,
            Bitmap target,
            int width,
            int height,
            int stride,
            Func<byte, byte, byte, byte, int, int, (byte r, byte g, byte b, byte a)> transform)
        {
            var rect = new Rectangle(0, 0, width, height);
            var data = target.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                var destBuffer = new byte[Math.Abs(data.Stride) * height];
                Parallel.For(0, height, y =>
                {
                    var sourceOffset = y * stride;
                    var destOffset = y * data.Stride;
                    for (var x = 0; x < width; x++)
                    {
                        var sourceIndex = sourceOffset + x * 4;
                        var destIndex = destOffset + x * 4;
                        var b = sourceBuffer[sourceIndex];
                        var g = sourceBuffer[sourceIndex + 1];
                        var r = sourceBuffer[sourceIndex + 2];
                        var a = sourceBuffer[sourceIndex + 3];
                        var (nr, ng, nb, na) = transform(r, g, b, a, x, y);
                        destBuffer[destIndex] = nb;
                        destBuffer[destIndex + 1] = ng;
                        destBuffer[destIndex + 2] = nr;
                        destBuffer[destIndex + 3] = na;
                    }
                });

                Marshal.Copy(destBuffer, 0, data.Scan0, destBuffer.Length);
            }
            finally
            {
                target.UnlockBits(data);
            }
        }

        private static (double r, double g, double b) ApplyKernelAt(
            byte[] buffer,
            int x,
            int y,
            int width,
            int height,
            int stride,
            double[,] kernel,
            double factor,
            double bias)
        {
            var kernelSize = kernel.GetLength(0);
            var half = kernelSize / 2;
            double red = 0, green = 0, blue = 0;

            for (var ky = -half; ky <= half; ky++)
            {
                var ny = Math.Clamp(y + ky, 0, height - 1);
                var row = ny * stride;

                for (var kx = -half; kx <= half; kx++)
                {
                    var nx = Math.Clamp(x + kx, 0, width - 1);
                    var kernelValue = kernel[ky + half, kx + half];
                    var index = row + nx * 4;
                    blue += buffer[index] * kernelValue;
                    green += buffer[index + 1] * kernelValue;
                    red += buffer[index + 2] * kernelValue;
                }
            }

            red = red * factor + bias;
            green = green * factor + bias;
            blue = blue * factor + bias;

            red = Math.Clamp(red, 0, 255);
            green = Math.Clamp(green, 0, 255);
            blue = Math.Clamp(blue, 0, 255);
            return (red, green, blue);
        }

        private static double ConvolutionAt(byte[] buffer, int x, int y, int width, int height, int stride, double[,] kernel)
        {
            var kernelSize = kernel.GetLength(0);
            var half = kernelSize / 2;
            double sum = 0;

            for (var ky = -half; ky <= half; ky++)
            {
                var ny = Math.Clamp(y + ky, 0, height - 1);
                var row = ny * stride;
                for (var kx = -half; kx <= half; kx++)
                {
                    var nx = Math.Clamp(x + kx, 0, width - 1);
                    var weight = kernel[ky + half, kx + half];
                    var index = row + nx * 4;
                    var gray = buffer[index];
                    sum += gray * weight;
                }
            }

            return sum;
        }

        private static double[] ConvolveDouble(double[] source, int width, int height, double[,] kernel)
        {
            var result = new double[source.Length];
            var kernelSize = kernel.GetLength(0);
            var half = kernelSize / 2;

            Parallel.For(0, height, y =>
            {
                for (var x = 0; x < width; x++)
                {
                    double sum = 0;
                    for (var ky = -half; ky <= half; ky++)
                    {
                        var ny = Math.Clamp(y + ky, 0, height - 1);
                        for (var kx = -half; kx <= half; kx++)
                        {
                            var nx = Math.Clamp(x + kx, 0, width - 1);
                            var weight = kernel[ky + half, kx + half];
                            sum += source[ny * width + nx] * weight;
                        }
                    }

                    result[y * width + x] = sum;
                }
            });

            return result;
        }
    }

    internal static class KernelFactory
    {
        public static double[,] CreateBoxKernel(int size)
        {
            var kernel = new double[size, size];
            var value = 1.0 / (size * size);
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    kernel[y, x] = value;
                }
            }

            return kernel;
        }

        public static double[,] CreateGaussianKernel(int size, double sigma)
        {
            var kernel = new double[size, size];
            var mean = size / 2;
            var sum = 0.0;

            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var exponent = -((Math.Pow(x - mean, 2) + Math.Pow(y - mean, 2)) / (2 * sigma * sigma));
                    kernel[y, x] = Math.Exp(exponent);
                    sum += kernel[y, x];
                }
            }

            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    kernel[y, x] /= sum;
                }
            }

            return kernel;
        }
    }
}
