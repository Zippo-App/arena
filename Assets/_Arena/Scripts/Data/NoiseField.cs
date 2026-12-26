namespace Arena.Data
{
    /// <summary>
    /// The random values from which the shaders draw stains, scratches, clouds and flames. They are made once
    /// and read from a texture: computing them for every pixel kept the graphics card busy.
    /// </summary>
    public static class NoiseField
    {
        /// <summary>ArenaStyle.hlsl has the same three numbers.</summary>
        public const int Cells = 256;
        public const int LayerX = 37;
        public const int LayerY = 239;

        /// <summary>
        /// Four bytes for each cell: its value, the value of the same cell one layer above, two more values of the cell.
        /// With two layers side by side, one reading of the texture is enough for a noise in three dimensions.
        /// </summary>
        public static byte[] Create()
        {
            var values = new byte[Cells * Cells * 3];
            // A generator of its own, so that the arena looks the same on every machine.
            uint state = 12345;
            for (int index = 0; index < values.Length; index++)
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                values[index] = (byte)(state >> 24);
            }

            var pixels = new byte[Cells * Cells * 4];
            for (int y = 0; y < Cells; y++)
            for (int x = 0; x < Cells; x++)
            {
                int cell = y * Cells + x;
                int above = (y + LayerY) % Cells * Cells + (x + LayerX) % Cells;
                pixels[cell * 4] = values[cell * 3];
                pixels[cell * 4 + 1] = values[above * 3];
                pixels[cell * 4 + 2] = values[cell * 3 + 1];
                pixels[cell * 4 + 3] = values[cell * 3 + 2];
            }
            return pixels;
        }
    }
}
