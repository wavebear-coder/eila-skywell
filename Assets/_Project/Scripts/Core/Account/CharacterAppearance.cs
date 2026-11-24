using System;
using ProjectJ.Core.Combat;

namespace ProjectJ.Core.Account
{
    /// <summary>
    /// 캐릭터 외형 (chosen at creation): 체형 · 헤어 스타일/색 · 얼굴/눈 색 · 피부톤 · 키. Indices into the option lists
    /// below; the game layer draws them (placeholder art now, real sprites later with the same indices).
    /// </summary>
    [Serializable]
    public sealed class CharacterAppearance
    {
        public const float MinHeight = 0.9f, MaxHeight = 1.1f;

        /// <summary>0 = 남, 1 = 여.</summary>
        public int Body;
        public int HairStyle;
        public int HairColor;
        public int Face;
        public int EyeColor;
        public int SkinTone;
        /// <summary>Sprite scale (0.9 – 1.1).</summary>
        public float Height = 1f;

        public static readonly string[] BodyNames = { "남", "여" };
        public static readonly string[] HairStyleNames = { "짧은 머리", "단발", "긴 머리", "묶은 머리", "삐죽 머리", "민머리" };
        public static readonly string[] FaceNames = { "둥근 얼굴", "갸름한 얼굴", "각진 얼굴", "날렵한 얼굴", "온화한 얼굴" };
        public static readonly string[] HairColorNames = { "흑발", "갈색", "밤색", "금발", "은발", "적발", "청발", "보라" };
        public static readonly uint[] HairColors = { 0x2B2320, 0x5A3A22, 0x8E5A30, 0xE8C870, 0xD9D9E2, 0xB23A3A, 0x3A5DB2, 0x7A4FB0 };
        public static readonly string[] EyeColorNames = { "갈색", "파랑", "초록", "호박", "적안", "보라" };
        public static readonly uint[] EyeColors = { 0x4A3020, 0x2E5A9A, 0x3E8A4E, 0xC08A2A, 0xB03040, 0x7A5AB0 };
        public static readonly string[] SkinToneNames = { "밝은 피부", "하얀 피부", "보통 피부", "구릿빛", "갈색 피부", "짙은 피부" };
        public static readonly uint[] SkinTones = { 0xFFE3CC, 0xF6CBA5, 0xE3AE85, 0xC68A5E, 0x9A6440, 0x6B4429 };

        public static int Count(AppearancePart part)
        {
            switch (part)
            {
                case AppearancePart.Body: return BodyNames.Length;
                case AppearancePart.HairStyle: return HairStyleNames.Length;
                case AppearancePart.HairColor: return HairColors.Length;
                case AppearancePart.Face: return FaceNames.Length;
                case AppearancePart.EyeColor: return EyeColors.Length;
                case AppearancePart.SkinTone: return SkinTones.Length;
                default: return 1;
            }
        }

        public int Get(AppearancePart part)
        {
            switch (part)
            {
                case AppearancePart.Body: return Body;
                case AppearancePart.HairStyle: return HairStyle;
                case AppearancePart.HairColor: return HairColor;
                case AppearancePart.Face: return Face;
                case AppearancePart.EyeColor: return EyeColor;
                case AppearancePart.SkinTone: return SkinTone;
                default: return 0;
            }
        }

        public void Set(AppearancePart part, int value)
        {
            int n = Count(part);
            value = ((value % n) + n) % n; // wraps both ways (◀ ▶ buttons)
            switch (part)
            {
                case AppearancePart.Body: Body = value; break;
                case AppearancePart.HairStyle: HairStyle = value; break;
                case AppearancePart.HairColor: HairColor = value; break;
                case AppearancePart.Face: Face = value; break;
                case AppearancePart.EyeColor: EyeColor = value; break;
                case AppearancePart.SkinTone: SkinTone = value; break;
            }
        }

        public void Step(AppearancePart part, int delta) => Set(part, Get(part) + delta);

        public static string OptionName(AppearancePart part, int index)
        {
            switch (part)
            {
                case AppearancePart.Body: return BodyNames[index];
                case AppearancePart.HairStyle: return HairStyleNames[index];
                case AppearancePart.HairColor: return HairColorNames[index];
                case AppearancePart.Face: return FaceNames[index];
                case AppearancePart.EyeColor: return EyeColorNames[index];
                case AppearancePart.SkinTone: return SkinToneNames[index];
                default: return "";
            }
        }

        public static string PartName(AppearancePart part)
        {
            switch (part)
            {
                case AppearancePart.Body: return "체형";
                case AppearancePart.HairStyle: return "헤어";
                case AppearancePart.HairColor: return "머리색";
                case AppearancePart.Face: return "얼굴";
                case AppearancePart.EyeColor: return "눈 색";
                case AppearancePart.SkinTone: return "피부톤";
                default: return "";
            }
        }

        /// <summary>Displayed height in cm (남 175 / 여 165 at ×1.0).</summary>
        public int HeightCm => (int)Math.Round((Body == 1 ? 165 : 175) * Height);

        /// <summary>Clamps every index and the height into range (old or hand-edited saves).</summary>
        public CharacterAppearance Sanitize()
        {
            foreach (AppearancePart part in Enum.GetValues(typeof(AppearancePart)))
            {
                int v = Get(part), n = Count(part);
                if (v < 0 || v >= n) Set(part, Math.Max(0, Math.Min(n - 1, v)));
            }
            if (float.IsNaN(Height) || Height <= 0f) Height = 1f;
            Height = Math.Max(MinHeight, Math.Min(MaxHeight, Height));
            return this;
        }

        public CharacterAppearance Clone() => (CharacterAppearance)MemberwiseClone();

        /// <summary>Random look (keeps the body type when <paramref name="keepBody"/>).</summary>
        public void Randomize(IRandomSource random, bool keepBody = true)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            foreach (AppearancePart part in Enum.GetValues(typeof(AppearancePart)))
            {
                if (keepBody && part == AppearancePart.Body) continue;
                Set(part, Math.Min(Count(part) - 1, (int)(random.NextFloat() * Count(part))));
            }
            Height = (float)Math.Round(MinHeight + random.NextFloat() * (MaxHeight - MinHeight), 2);
        }

        /// <summary>Starting look of a new character: 남 짧은 머리, 여 긴 머리.</summary>
        public static CharacterAppearance Default(int body) => new CharacterAppearance
        {
            Body = body == 1 ? 1 : 0,
            HairStyle = body == 1 ? 2 : 0,
            HairColor = 1,
            Face = body == 1 ? 1 : 0,
            EyeColor = 0,
            SkinTone = 1,
            Height = 1f,
        };
    }

    public enum AppearancePart
    {
        Body,
        HairStyle,
        HairColor,
        Face,
        EyeColor,
        SkinTone,
    }
}
