using System.Buffers.Binary;

namespace KhoBackend.Helpers
{
    public readonly record struct ImageDimensionCheckResult(
        bool IsValid,
        int Width,
        int Height,
        string? ErrorMessage);

    /// <summary>
    /// Kiểm tra Magic Bytes và đọc trực tiếp Width x Height từ binary header của PNG/JPEG/WEBP
    /// nhằm chặn tuyệt đối ảnh giả mạo và Image Decompression Bombs (> 8000x8000 hoặc > 25MP).
    /// </summary>
    public static class ImageHeaderInspector
    {
        public const int MaxDimensionPixels = 8000;
        public const long MaxTotalPixels = 25_000_000L;

        public static ImageDimensionCheckResult Inspect(ReadOnlySpan<byte> data, string extension)
        {
            var ext = extension.ToLowerInvariant();
            return ext switch
            {
                ".png" => InspectPng(data),
                ".jpg" or ".jpeg" => InspectJpeg(data),
                ".webp" => InspectWebp(data),
                _ => new ImageDimensionCheckResult(false, 0, 0, "Định dạng ảnh không được hỗ trợ.")
            };
        }

        private static ImageDimensionCheckResult InspectPng(ReadOnlySpan<byte> data)
        {
            if (data.Length < 24 ||
                data[0] != 0x89 || data[1] != 0x50 || data[2] != 0x4E || data[3] != 0x47 ||
                data[4] != 0x0D || data[5] != 0x0A || data[6] != 0x1A || data[7] != 0x0A)
            {
                return new ImageDimensionCheckResult(false, 0, 0, "Nội dung tệp không khớp với định dạng ảnh PNG hợp lệ.");
            }

            // Chunk IHDR luôn nằm ngay sau 8-byte PNG signature + 4-byte chunk length (tại offset 12..15)
            if (data[12] != (byte)'I' || data[13] != (byte)'H' || data[14] != (byte)'D' || data[15] != (byte)'R')
            {
                return new ImageDimensionCheckResult(false, 0, 0, "Cấu trúc tiêu đề IHDR của ảnh PNG bị hỏng.");
            }

            uint width = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(16, 4));
            uint height = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(20, 4));
            return ValidateDimensions(width, height);
        }

        private static ImageDimensionCheckResult InspectJpeg(ReadOnlySpan<byte> data)
        {
            if (data.Length < 4 || data[0] != 0xFF || data[1] != 0xD8 || data[2] != 0xFF)
            {
                return new ImageDimensionCheckResult(false, 0, 0, "Nội dung tệp không khớp với định dạng ảnh JPEG hợp lệ.");
            }

            int pos = 2;
            while (pos + 3 < data.Length)
            {
                while (pos < data.Length && data[pos] != 0xFF) pos++;
                while (pos < data.Length && data[pos] == 0xFF) pos++;
                if (pos >= data.Length) break;

                byte marker = data[pos++];

                // Standalone markers without length
                if (marker == 0xD8 || marker == 0xD9 || marker == 0x01 || (marker >= 0xD0 && marker <= 0xD7))
                {
                    if (marker == 0xD9) break;
                    continue;
                }

                if (marker == 0xDA) // Start of Scan: image dimensions should precede SOS
                {
                    break;
                }

                if (pos + 2 > data.Length) break;
                ushort segmentLen = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(pos, 2));
                if (segmentLen < 2 || pos + segmentLen > data.Length)
                {
                    return new ImageDimensionCheckResult(false, 0, 0, "Cấu trúc phân đoạn ảnh JPEG bị hỏng.");
                }

                // Start Of Frame markers (SOF0..SOF3, SOF5..SOF7, SOF9..SOF11, SOF13..SOF15)
                if (IsSofMarker(marker))
                {
                    if (pos + 7 > data.Length)
                    {
                        return new ImageDimensionCheckResult(false, 0, 0, "Khung SOF ảnh JPEG bị cắt cụt.");
                    }
                    int height = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(pos + 3, 2));
                    int width = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(pos + 5, 2));
                    return ValidateDimensions((uint)width, (uint)height);
                }

                pos += segmentLen;
            }

            return new ImageDimensionCheckResult(false, 0, 0, "Không đọc được kích thước khung hình ảnh JPEG hợp lệ.");
        }

        private static bool IsSofMarker(byte marker) =>
            (marker >= 0xC0 && marker <= 0xC3) ||
            (marker >= 0xC5 && marker <= 0xC7) ||
            (marker >= 0xC9 && marker <= 0xCB) ||
            (marker >= 0xCD && marker <= 0xCF);

        private static ImageDimensionCheckResult InspectWebp(ReadOnlySpan<byte> data)
        {
            if (data.Length < 30 ||
                data[0] != (byte)'R' || data[1] != (byte)'I' || data[2] != (byte)'F' || data[3] != (byte)'F' ||
                data[8] != (byte)'W' || data[9] != (byte)'E' || data[10] != (byte)'B' || data[11] != (byte)'P')
            {
                return new ImageDimensionCheckResult(false, 0, 0, "Nội dung tệp không khớp với định dạng ảnh WEBP hợp lệ.");
            }

            // VP8X extended WEBP
            if (data[12] == (byte)'V' && data[13] == (byte)'P' && data[14] == (byte)'8' && data[15] == (byte)'X')
            {
                if (data.Length < 30)
                    return new ImageDimensionCheckResult(false, 0, 0, "Header VP8X của WEBP bị hỏng.");

                uint width = 1u + (uint)(data[24] | (data[25] << 8) | (data[26] << 16));
                uint height = 1u + (uint)(data[27] | (data[28] << 8) | (data[29] << 16));
                return ValidateDimensions(width, height);
            }

            // VP8L lossless WEBP
            if (data[12] == (byte)'V' && data[13] == (byte)'P' && data[14] == (byte)'8' && data[15] == (byte)'L')
            {
                if (data.Length < 25 || data[20] != 0x2F)
                    return new ImageDimensionCheckResult(false, 0, 0, "Header VP8L của WEBP bị hỏng.");

                uint packed = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(21, 4));
                uint width = (packed & 0x3FFF) + 1;
                uint height = ((packed >> 14) & 0x3FFF) + 1;
                return ValidateDimensions(width, height);
            }

            // VP8  lossy WEBP
            if (data[12] == (byte)'V' && data[13] == (byte)'P' && data[14] == (byte)'8' && data[15] == (byte)' ')
            {
                if (data.Length < 30 || data[23] != 0x9D || data[24] != 0x01 || data[25] != 0x2A)
                    return new ImageDimensionCheckResult(false, 0, 0, "Header VP8 của WEBP bị hỏng.");

                uint width = (uint)(BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(26, 2)) & 0x3FFF);
                uint height = (uint)(BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(28, 2)) & 0x3FFF);
                return ValidateDimensions(width, height);
            }

            return new ImageDimensionCheckResult(false, 0, 0, "Cấu trúc khung hình ảnh WEBP không hợp lệ.");
        }

        private static ImageDimensionCheckResult ValidateDimensions(uint width, uint height)
        {
            if (width == 0 || height == 0)
            {
                return new ImageDimensionCheckResult(false, (int)width, (int)height, "Kích thước ảnh phải lớn hơn 0x0.");
            }

            if (width > MaxDimensionPixels || height > MaxDimensionPixels)
            {
                return new ImageDimensionCheckResult(
                    false,
                    (int)Math.Min(width, int.MaxValue),
                    (int)Math.Min(height, int.MaxValue),
                    $"Kích thước ảnh ({width}x{height} px) vượt quá ngưỡng an toàn {MaxDimensionPixels}x{MaxDimensionPixels} px (chống Image Bomb).");
            }

            ulong totalPixels = (ulong)width * height;
            if (totalPixels > MaxTotalPixels)
            {
                return new ImageDimensionCheckResult(
                    false,
                    (int)width,
                    (int)height,
                    $"Tổng số điểm ảnh ({width}x{height} = {totalPixels:N0} px) vượt quá giới hạn 25 Megapixels.");
            }

            return new ImageDimensionCheckResult(true, (int)width, (int)height, null);
        }
    }
}
