using System.Collections.Generic;
using RelicFu.Config;
using UnityEngine;

namespace RelicFu.Classes
{
    public class ClassDefinition
    {
        public ClassId Id;
        public Color PrimaryColor;
        public Color SecondaryColor;
        public Color AccentColor;
        public string LoreBlurb;

        public ClassTuning Tuning => ConfigManager.Current.GetClassTuning(Id);
    }

    public static class ClassCatalog
    {
        private static readonly List<ClassDefinition> _definitions = new List<ClassDefinition>
        {
            new ClassDefinition
            {
                Id = ClassId.Templar,
                PrimaryColor = new Color(0.86f, 0.88f, 0.92f),
                SecondaryColor = new Color(0.24f, 0.31f, 0.44f),
                AccentColor = new Color(1.0f, 0.80f, 0.24f),
                LoreBlurb = "Sworn guardian of the Sun Citadel. Reflects incoming blades with sacred wards."
            },
            new ClassDefinition
            {
                Id = ClassId.Druid,
                PrimaryColor = new Color(0.20f, 0.56f, 0.30f),
                SecondaryColor = new Color(0.36f, 0.25f, 0.16f),
                AccentColor = new Color(0.45f, 0.95f, 0.45f),
                LoreBlurb = "Keeper of the Elder Grove. Controls the battlefield with snapping briar rings."
            },
            new ClassDefinition
            {
                Id = ClassId.Necromancer,
                PrimaryColor = new Color(0.24f, 0.16f, 0.34f),
                SecondaryColor = new Color(0.14f, 0.12f, 0.18f),
                AccentColor = new Color(0.62f, 0.36f, 1.0f),
                LoreBlurb = "Sovereign of the Whispering Crypt. Blinks through stone or warps to a flying scythe."
            },
            new ClassDefinition
            {
                Id = ClassId.Pyromancer,
                PrimaryColor = new Color(0.76f, 0.18f, 0.14f),
                SecondaryColor = new Color(0.22f, 0.14f, 0.14f),
                AccentColor = new Color(1.0f, 0.48f, 0.12f),
                LoreBlurb = "Acolyte of the Ashen Spire. Detonates blazing novas around her flying phoenix glaive."
            },
            new ClassDefinition
            {
                Id = ClassId.Shadowblade,
                PrimaryColor = new Color(0.16f, 0.24f, 0.44f),
                SecondaryColor = new Color(0.10f, 0.12f, 0.20f),
                AccentColor = new Color(0.36f, 0.88f, 1.0f),
                LoreBlurb = "Whisper of the Moonlit Court. Fades into fae mist and strikes with blinding speed."
            }
        };

        public static IReadOnlyList<ClassDefinition> All => _definitions;

        public static ClassDefinition Get(ClassId id)
        {
            for (int i = 0; i < _definitions.Count; i++)
            {
                if (_definitions[i].Id == id) return _definitions[i];
            }
            return _definitions[0];
        }

        public static ClassDefinition GetByIndex(int index)
        {
            int wrapped = ((index % _definitions.Count) + _definitions.Count) % _definitions.Count;
            return _definitions[wrapped];
        }
    }
}
