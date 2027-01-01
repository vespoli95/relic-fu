using System;
using System.Text;

namespace RelicRumble.Net
{
    // QR version 3-L, byte mode, mask 0. One block fits a 53-byte LAN URL.
    public static class RoomCode
    {
        public static bool[,] Encode(string url)
        {
            var data = Encoding.ASCII.GetBytes(url);
            if (data.Length > 53) throw new ArgumentException(nameof(url));
            var words = new byte[70];
            words[0] = (byte)(0x40 | data.Length >> 4);
            words[1] = (byte)(data.Length << 4);
            for (int i = 0; i < data.Length; i++)
            {
                words[i + 1] |= (byte)(data[i] >> 4);
                words[i + 2] = (byte)(data[i] << 4);
            }
            for (int i = data.Length + 2; i < 55; i++)
                words[i] = (byte)((i - data.Length) % 2 == 0 ? 236 : 17);

            // 15 Reed-Solomon error correction bytes for the printed symbol.
            int Multiply(int a, int b)
            {
                int p = 0;
                for (; b > 0; b >>= 1)
                {
                    if ((b & 1) != 0) p ^= a;
                    a = (a << 1) ^ (a >= 128 ? 0x11d : 0);
                }
                return p;
            }
            var gen = new int[16];
            gen[0] = 1;
            for (int i = 1, root = 1; i <= 15; i++, root = Multiply(root, 2))
                for (int j = i; j > 0; j--) gen[j] ^= Multiply(gen[j - 1], root);
            for (int i = 0; i < 55; i++)
            {
                int factor = words[i] ^ words[55];
                for (int j = 55; j < 70; j++)
                    words[j] = (byte)((j == 69 ? 0 : words[j + 1]) ^ Multiply(gen[j - 54], factor));
            }

            const int size = 29;
            var pixels = new bool[size, size];
            var fixedCell = new bool[size, size];
            void Put(int x, int y, bool dark)
            {
                if (x < 0 || y < 0 || x >= size || y >= size) return;
                pixels[x, y] = dark;
                fixedCell[x, y] = true;
            }
            void Target(int x, int y, int radius)
            {
                for (int i = -radius; i <= radius; i++)
                    for (int j = -radius; j <= radius; j++)
                    {
                        int r = Math.Max(Math.Abs(i), Math.Abs(j));
                        Put(x + i, y + j, radius == 4 ? r != 1 && r != 4 : r != 1);
                    }
            }
            for (int i = 0; i < size; i++) { Put(6, i, i % 2 == 0); Put(i, 6, i % 2 == 0); }
            Target(3, 3, 4); Target(25, 3, 4); Target(3, 25, 4); Target(22, 22, 2);
            for (int i = 0; i < 15; i++)
            {
                bool bit = (0x77c4 & (1 << i)) != 0;
                if (i <= 7) Put(8, i < 6 ? i : i + 1, bit);
                else Put(i == 8 ? 7 : 14 - i, 8, bit);
                if (i < 8) Put(28 - i, 8, bit);
                else Put(8, 14 + i, bit);
            }
            Put(8, 21, true);
            int index = 0;
            bool upward = true;
            for (int col = 28; col > 0; col -= 2, upward = !upward)
            {
                if (col == 6) col--;
                for (int row = 0; row < size; row++)
                for (int x = col; x >= col - 1; x--)
                {
                    int y = upward ? 28 - row : row;
                    if (fixedCell[x, y]) continue;
                    bool dark = index < 560 && (words[index / 8] & (128 >> (index % 8))) != 0;
                    pixels[x, y] = dark ^ ((x + y) % 2 == 0);
                    index++;
                }
            }
            return pixels;
        }
    }
}
