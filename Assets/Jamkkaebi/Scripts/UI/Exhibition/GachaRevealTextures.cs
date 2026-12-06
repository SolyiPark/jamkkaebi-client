using UnityEngine;

namespace Jamkkaebi.Scripts.UI.Exhibition
{
    /// <summary>
    /// 상자 연출의 빛 그림. 시안에 그림이 없어 실행 중에 한 번 만들고 계속 쓴다. 모두 흰색이라 Image 색으로 물들인다.
    /// </summary>
    public static class GachaRevealTextures
    {
        private static Sprite _glow;
        private static Sprite _rays;
        private static Sprite _sparkle;
        private static Sprite _shard;

        /// <summary>가운데가 밝고 가장자리로 부드럽게 사라지는 둥근 빛.</summary>
        public static Sprite Glow => _glow ? _glow : _glow = Make("Gacha Glow", 128, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            float a = Mathf.Clamp01(1 - r);
            return a * a;
        });

        /// <summary>가운데에서 뻗는 빛살 14줄. 천천히 돌려 쓴다.</summary>
        public static Sprite Rays => _rays ? _rays : _rays = Make("Gacha Rays", 256, (x, y) =>
        {
            float r = Mathf.Sqrt(x * x + y * y);
            if (r >= 1) return 0;
            float angle = Mathf.Atan2(y, x);
            float ray = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle * 7)), 10);
            float fade = Mathf.Pow(1 - r, 1.3f) * Mathf.SmoothStep(0, 1, r / .12f);
            return Mathf.Clamp01(ray * fade * 1.2f);
        });

        /// <summary>네 갈래로 반짝이는 별.</summary>
        public static Sprite Sparkle => _sparkle ? _sparkle : _sparkle = Make("Gacha Sparkle", 64, (x, y) =>
        {
            float ax = Mathf.Abs(x), ay = Mathf.Abs(y);
            float horizontal = Mathf.Pow(Mathf.Clamp01(1 - ax), 4) * Mathf.Exp(-y * y * 90);
            float vertical = Mathf.Pow(Mathf.Clamp01(1 - ay), 4) * Mathf.Exp(-x * x * 90);
            float core = Mathf.Exp(-(x * x + y * y) * 22);
            return Mathf.Clamp01(Mathf.Max(horizontal, vertical) + core);
        });

        /// <summary>마름모 조각. 상자에서 튀는 빛 조각으로 쓴다.</summary>
        public static Sprite Shard => _shard ? _shard : _shard = Make("Gacha Shard", 32, (x, y) =>
        {
            float d = Mathf.Abs(x) * .8f + Mathf.Abs(y);
            return Mathf.Clamp01((1 - d) / .15f);
        });

        // (x, y)는 그림 가운데가 0이고 가장자리가 ±1인 좌표다.
        private static Sprite Make(string name, int size, System.Func<float, float, float> alpha)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = name,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            var pixels = new Color32[size * size];
            for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                float x = (i + .5f) / size * 2 - 1;
                float y = (j + .5f) / size * 2 - 1;
                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha(x, y)) * 255);
                pixels[j * size + i] = new Color32(255, 255, 255, a);
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f), 100);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
