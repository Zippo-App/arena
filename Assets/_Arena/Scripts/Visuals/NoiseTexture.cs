using Arena.Data;
using UnityEngine;

namespace Arena.Visuals
{
    /// <summary>Gives <see cref="NoiseField"/> to all the shaders of the arena.</summary>
    public static class NoiseTexture
    {
        private static readonly int Id = Shader.PropertyToID("_ArenaNoise");

        /// <summary>In the editor it also runs without Play, or scenes and materials would have no marks.</summary>
#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
        public static void Publish()
        {
            if (Shader.GetGlobalTexture(Id) != null) return;
            // Numbers and not colors, so without the sRGB conversion.
            var texture = new Texture2D(NoiseField.Cells, NoiseField.Cells, TextureFormat.RGBA32, false, true)
            {
                name = "Arena Noise",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.LoadRawTextureData(NoiseField.Create());
            texture.Apply(false);
            Shader.SetGlobalTexture(Id, texture);
        }
    }
}
