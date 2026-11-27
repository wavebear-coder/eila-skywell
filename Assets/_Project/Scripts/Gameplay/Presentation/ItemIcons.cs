using System;
using System.Collections.Generic;
using ProjectJ.Core.Items;
using UnityEngine;

namespace ProjectJ.Gameplay
{
    /// <summary>
    /// Runtime-drawn 64×64 item icons (placeholder art, no imported assets): a potion bottle per consumable
    /// family, one silhouette per equipment type, and a skill book. Every shape gets a dark outline so it
    /// reads on any grade-coloured cell. Cached per key.
    /// </summary>
    public static class ItemIcons
    {
        private const int Size = 64;
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        private static readonly Color Outline = new Color(0.08f, 0.08f, 0.1f, 1f);
        private static readonly Color Steel = new Color(0.86f, 0.89f, 0.94f);
        private static readonly Color SteelDark = new Color(0.58f, 0.62f, 0.7f);
        private static readonly Color Gold = new Color(1f, 0.8f, 0.32f);
        private static readonly Color Leather = new Color(0.6f, 0.4f, 0.22f);
        private static readonly Color LeatherDark = new Color(0.4f, 0.26f, 0.14f);
        private static readonly Color Gem = new Color(0.45f, 0.9f, 1f);
        private static readonly Color Glass = new Color(0.85f, 0.92f, 1f, 0.55f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Cache.Clear();

        /// <summary>Liquid colour of a consumable family (also used for HUD buttons and badges).</summary>
        public static Color LiquidColor(ConsumableKind kind)
        {
            switch (kind)
            {
                case ConsumableKind.HealHp: return new Color(0.95f, 0.25f, 0.3f);
                case ConsumableKind.HealMp: return new Color(0.3f, 0.5f, 1f);
                case ConsumableKind.Strength: return new Color(1f, 0.55f, 0.15f);
                case ConsumableKind.Accuracy: return new Color(1f, 0.92f, 0.3f);
                case ConsumableKind.Evasion: return new Color(0.4f, 0.95f, 0.5f);
                case ConsumableKind.Defense: return new Color(0.7f, 0.6f, 1f);
                default: return Color.white;
            }
        }

        public static Sprite Consumable(ConsumableDef def) => def == null ? null : Potion(def.Kind);

        public static Sprite Potion(ConsumableKind kind) => Get($"pot:{kind}", () =>
        {
            var liquid = LiquidColor(kind);
            var liquidDark = Color.Lerp(liquid, Color.black, 0.3f);
            // Buff potions are conical flasks, HP/MP round bottles — tells the families apart at a glance.
            bool round = kind == ConsumableKind.HealHp || kind == ConsumableKind.HealMp;
            Func<Vector2, bool> body = round ? (Func<Vector2, bool>)(p => Circle(p, 32f, 22f, 18f)) : Flask;
            return new[]
            {
                new Part(p => Circle(p, 24f, 27f, 3.2f), new Color(1f, 1f, 1f)),          // shine
                new Part(p => Box(p, 32f, 57f, 5f, 4f), Leather),                         // cork
                new Part(p => Box(p, 32f, 51f, 8f, 2.5f), Glass),                        // lip
                new Part(p => Box(p, 32f, 44f, 5.5f, 6f), Glass),                        // neck
                new Part(p => body(p) && p.y < 12f, liquidDark),
                new Part(p => body(p) && p.y < 27f, liquid),
                new Part(body, Glass),
            };
        });

        public static Sprite Equipment(ItemSlotType type) => Get($"eq:{type}", () =>
        {
            switch (type)
            {
                case ItemSlotType.Weapon:
                    return new[]
                    {
                        new Part(p => Circle(p, 10f, 10f, 4.5f), Gold),
                        new Part(p => Segment(p, 11f, 11f, 21f, 21f, 3.2f), Leather),
                        new Part(p => Segment(p, 13f, 31f, 31f, 13f, 3.2f), Gold),
                        new Part(p => Segment(p, 25f, 25f, 52f, 52f, 1.6f), SteelDark),
                        new Part(p => Segment(p, 22f, 22f, 54f, 54f, 4.2f), Steel),
                    };
                case ItemSlotType.Offhand:
                    return new[]
                    {
                        new Part(p => Circle(p, 32f, 33f, 6f), Gold),
                        new Part(p => Shield(p, 0.6f), SteelDark),
                        new Part(p => Shield(p, 1f), Steel),
                    };
                case ItemSlotType.Helmet:
                    return new[]
                    {
                        new Part(p => Box(p, 32f, 50f, 3f, 5f), Gold),
                        new Part(p => Box(p, 32f, 24f, 24f, 3.5f), SteelDark),
                        new Part(p => Box(p, 32f, 32f, 2.5f, 9f), SteelDark),
                        new Part(p => Circle(p, 32f, 24f, 21f) && p.y >= 24f, Steel),
                        new Part(p => Box(p, 32f, 15f, 15f, 6f), Steel),
                    };
                case ItemSlotType.Armor:
                    return new[]
                    {
                        new Part(p => Box(p, 32f, 22f, 13f, 2f), Gold),
                        new Part(p => Box(p, 32f, 44f, 23f, 6f) && !Circle(p, 32f, 52f, 8f), SteelDark),
                        new Part(p => Box(p, 32f, 28f, 15f, 19f) && !Circle(p, 32f, 52f, 8f), Steel),
                    };
                case ItemSlotType.Gloves:
                    return new[]
                    {
                        new Part(p => Box(p, 29f, 10f, 14f, 4f), LeatherDark),
                        new Part(p => Segment(p, 43f, 24f, 51f, 37f, 4.5f), Leather),
                        new Part(p => Box(p, 29f, 28f, 12f, 14f) || Circle(p, 29f, 42f, 12f), Leather),
                    };
                case ItemSlotType.Boots:
                    return new[]
                    {
                        new Part(p => Box(p, 36f, 8f, 19f, 3f), LeatherDark),
                        new Part(p => Box(p, 26f, 50f, 11f, 3f), LeatherDark),
                        new Part(p => Box(p, 26f, 33f, 10f, 18f) || Box(p, 36f, 16f, 19f, 7f) || Circle(p, 52f, 16f, 7f), Leather),
                    };
                case ItemSlotType.Necklace:
                    return new[]
                    {
                        new Part(p => Circle(p, 32f, 15f, 5f), Gem),
                        new Part(p => Circle(p, 32f, 15f, 9f), Gold),
                        new Part(p => Circle(p, 32f, 37f, 19f) && !Circle(p, 32f, 37f, 15.5f) && p.y > 20f, Gold),
                    };
                case ItemSlotType.Shoulder:
                    return new[]
                    {
                        new Part(p => Circle(p, 20f, 36f, 2.6f) || Circle(p, 44f, 36f, 2.6f), Gold),
                        new Part(p => Box(p, 32f, 26f, 23f, 3f), Gold),
                        new Part(p => Circle(p, 32f, 26f, 15f) && p.y >= 26f && !Circle(p, 32f, 26f, 11f), SteelDark),
                        new Part(p => Circle(p, 32f, 26f, 22f) && p.y >= 26f, Steel),
                        new Part(p => Box(p, 32f, 17f, 14f, 7f), SteelDark),
                    };
                case ItemSlotType.Bracelet:
                    return new[]
                    {
                        new Part(p => Circle(p, 32f, 44f, 5f), Gem),
                        new Part(p => Ellipse(p, 32f, 30f, 21f, 14f) && !Ellipse(p, 32f, 30f, 14f, 8f), Gold),
                    };
                case ItemSlotType.Pants:
                    return new[]
                    {
                        new Part(p => Box(p, 32f, 51f, 16f, 3f), Leather),
                        new Part(p => Box(p, 22f, 26f, 6.5f, 20f) || Box(p, 42f, 26f, 6.5f, 20f) || Box(p, 32f, 44f, 16f, 6f), SteelDark),
                    };
                default: // Ring
                    return new[]
                    {
                        new Part(p => Circle(p, 32f, 50f, 6.5f), Gem),
                        new Part(p => Box(p, 32f, 43f, 7f, 3.5f), Gold),
                        new Part(p => Circle(p, 32f, 25f, 18f) && !Circle(p, 32f, 25f, 12.5f), Gold),
                    };
            }
        });

        /// <summary>Icon for a concrete item: its template's shape key (class weapons), else by slot type.</summary>
        public static Sprite For(ItemInstance item)
        {
            if (item == null) return null;
            var data = ItemCatalog.Find(item.TemplateId);
            return Shape(data != null ? data.IconKey : null) ?? Equipment(item.SlotType);
        }

        /// <summary>Class weapon/offhand shapes by key (see ItemData.IconKey); null for unknown keys.</summary>
        public static Sprite Shape(string key)
        {
            switch (key)
            {
                case "hammer":
                    return Get("shape:hammer", () => new[]
                    {
                        new Part(p => Segment(p, 33f, 55f, 52f, 36f, 3f), SteelDark),
                        new Part(p => Segment(p, 31f, 57f, 55f, 33f, 7.5f), Steel),
                        new Part(p => Segment(p, 12f, 10f, 42f, 44f, 3f), Leather),
                    });
                case "sabre":
                    return Equipment(ItemSlotType.Weapon);
                case "staff":
                    return Get("shape:staff", () => new[]
                    {
                        new Part(p => Circle(p, 46f, 51f, 6f), Gem),
                        new Part(p => Circle(p, 46f, 51f, 9f) && !Circle(p, 46f, 51f, 7f), Gold),
                        new Part(p => Segment(p, 14f, 8f, 42f, 46f, 2.6f), Leather),
                    });
                case "bow":
                    return Get("shape:bow", () => new[]
                    {
                        new Part(p => Segment(p, 22f, 8f, 22f, 56f, 1f), Steel),
                        new Part(p => Circle(p, 18f, 32f, 28f) && !Circle(p, 18f, 32f, 24f) && p.x >= 22f, Leather),
                        new Part(p => Box(p, 44f, 32f, 3f, 5f), LeatherDark),
                    });
                case "scepter":
                    return Get("shape:scepter", () => new[]
                    {
                        new Part(p => Circle(p, 32f, 46f, 4.5f), Gem),
                        new Part(p => Box(p, 32f, 58f, 2f, 3.5f), Gold),
                        new Part(p => Circle(p, 32f, 46f, 9.5f), Steel),
                        new Part(p => Segment(p, 32f, 6f, 32f, 38f, 2.6f), Gold),
                    });
                case "tower_shield":
                    return Get("shape:tower_shield", () => new[]
                    {
                        new Part(p => Box(p, 32f, 32f, 3f, 20f) || Box(p, 32f, 36f, 13f, 3f), Gold),
                        new Part(p => Box(p, 32f, 32f, 12f, 19f), SteelDark),
                        new Part(p => Box(p, 32f, 32f, 17f, 25f), Steel),
                    });
                case "dagger":
                    return Get("shape:dagger", () => new[]
                    {
                        new Part(p => Circle(p, 13f, 13f, 3.6f), Gold),
                        new Part(p => Segment(p, 14f, 14f, 23f, 23f, 2.8f), Leather),
                        new Part(p => Segment(p, 18f, 34f, 34f, 18f, 2.6f), Gold),
                        new Part(p => Segment(p, 25f, 25f, 47f, 47f, 3.4f), Steel),
                    });
                case "star_chart":
                    return Get("shape:star_chart", () => new[]
                    {
                        new Part(p => Circle(p, 24f, 38f, 2.6f) || Circle(p, 40f, 30f, 2.6f) || Circle(p, 30f, 22f, 2.2f), Gem),
                        new Part(p => Segment(p, 24f, 38f, 40f, 30f, 0.7f) || Segment(p, 40f, 30f, 30f, 22f, 0.7f), new Color(0.3f, 0.5f, 0.7f)),
                        new Part(p => Box(p, 32f, 52f, 21f, 3f) || Box(p, 32f, 12f, 21f, 3f), Leather),
                        new Part(p => Box(p, 32f, 32f, 17f, 20f), new Color(0.93f, 0.88f, 0.72f)),
                    });
                case "quiver":
                    return Get("shape:quiver", () => new[]
                    {
                        new Part(p => Circle(p, 45f, 59f, 3f) || Circle(p, 52f, 55f, 3f), new Color(0.95f, 0.4f, 0.35f)),
                        new Part(p => Segment(p, 36f, 44f, 45f, 59f, 1.3f) || Segment(p, 40f, 42f, 52f, 55f, 1.3f), Steel),
                        new Part(p => Segment(p, 33f, 41f, 41f, 47f, 3f), LeatherDark),
                        new Part(p => Segment(p, 20f, 10f, 37f, 43f, 8.5f), Leather),
                    });
                case "flask":
                    return Get("shape:flask", () => new[]
                    {
                        new Part(p => Circle(p, 25f, 28f, 3f), new Color(1f, 1f, 1f)),
                        new Part(p => Box(p, 32f, 57f, 5f, 4f), Gold),
                        new Part(p => Box(p, 32f, 46f, 5f, 7f), Glass),
                        new Part(p => Box(p, 32f, 38f, 9f, 2f), Gold),
                        new Part(p => Circle(p, 32f, 22f, 16f) && p.y < 28f, new Color(0.45f, 0.95f, 0.95f)),
                        new Part(p => Circle(p, 32f, 22f, 16f), Glass),
                    });
                default:
                    return null;
            }
        }

        /// <summary>HUD / menu icons by key (bag, gacha, mission, menu, stat, character, skill, enhance, looks, raid, pet,
        /// settings, powersave, recall, hunt, potion, swap, close, weapon, armor, accessory, worn, honor). Null for unknown keys.</summary>
        public static Sprite Menu(string key)
        {
            var paper = new Color(0.93f, 0.88f, 0.72f);
            var ink = new Color(0.45f, 0.35f, 0.22f);
            var red = new Color(0.95f, 0.4f, 0.35f);
            switch (key)
            {
                case "bag":
                    return Get("menu:bag", () => new[]
                    {
                        new Part(p => Box(p, 32f, 36f, 4f, 4f), Gold),
                        new Part(p => Box(p, 32f, 41f, 19f, 6f), LeatherDark),
                        new Part(p => Box(p, 32f, 24f, 19f, 17f), Leather),
                        new Part(p => Circle(p, 32f, 50f, 10f) && !Circle(p, 32f, 50f, 6f), LeatherDark),
                    });
                case "gacha":
                    return Get("menu:gacha", () => new[]
                    {
                        new Part(p => Math.Abs(p.x - 27f) / 5f + Math.Abs(p.y - 38f) / 7f <= 1f, new Color(1f, 1f, 1f)),
                        new Part(p => Math.Abs(p.x - 32f) / 19f + Math.Abs(p.y - 32f) / 26f <= 1f && p.x < 32f, Gem),
                        new Part(p => Math.Abs(p.x - 32f) / 19f + Math.Abs(p.y - 32f) / 26f <= 1f, new Color(0.3f, 0.7f, 0.95f)),
                    });
                case "mission":
                    return Get("menu:mission", () => new[]
                    {
                        new Part(p => Segment(p, 36f, 24f, 41f, 18f, 2.4f) || Segment(p, 41f, 18f, 52f, 32f, 2.4f), new Color(0.35f, 0.8f, 0.4f)),
                        new Part(p => Box(p, 28f, 42f, 11f, 1.4f) || Box(p, 28f, 34f, 11f, 1.4f) || Box(p, 24f, 26f, 7f, 1.4f), ink),
                        new Part(p => Box(p, 30f, 54f, 19f, 3f) || Box(p, 30f, 10f, 19f, 3f), Leather),
                        new Part(p => Box(p, 30f, 32f, 16f, 21f), paper),
                    });
                case "quest":
                    return Get("menu:quest", () => new[]
                    {
                        new Part(p => Box(p, 32f, 38f, 3.2f, 11f) || Circle(p, 32f, 18f, 3.6f), new Color(0.95f, 0.65f, 0.1f)),
                        new Part(p => Circle(p, 14f, 52f, 5f) || Circle(p, 50f, 12f, 5f), Leather),
                        new Part(p => Box(p, 32f, 32f, 18f, 22f), paper),
                    });
                case "honor": // medal with crossed swords on a red · blue ribbon
                    return Get("menu:honor", () => new[]
                    {
                        new Part(p => Segment(p, 26f, 21f, 29f, 18f, 1.4f) || Segment(p, 38f, 21f, 35f, 18f, 1.4f), Gold),
                        new Part(p => Segment(p, 24f, 16f, 40f, 32f, 1.9f) || Segment(p, 40f, 16f, 24f, 32f, 1.9f), Steel),
                        new Part(p => Circle(p, 32f, 24f, 11f), new Color(0.85f, 0.58f, 0.18f)),
                        new Part(p => Circle(p, 32f, 24f, 15.5f), Gold),
                        new Part(p => Box(p, 32f, 41f, 7f, 2.5f), SteelDark),
                        new Part(p => Segment(p, 22f, 58f, 29f, 40f, 5f), red),
                        new Part(p => Segment(p, 42f, 58f, 35f, 40f, 5f), new Color(0.3f, 0.5f, 0.85f)),
                    });
                case "menu":
                    return Get("menu:menu", () => new[]
                    {
                        new Part(p => Box(p, 32f, 18f, 20f, 3.5f) || Box(p, 32f, 32f, 20f, 3.5f) || Box(p, 32f, 46f, 20f, 3.5f), Steel),
                    });
                case "stat":
                    return Get("menu:stat", () => new[]
                    {
                        new Part(p => Box(p, 18f, 20f, 6f, 10f), Gem),
                        new Part(p => Box(p, 32f, 26f, 6f, 16f), Gold),
                        new Part(p => Box(p, 46f, 32f, 6f, 22f), red),
                        new Part(p => Box(p, 32f, 8f, 22f, 2f), Steel),
                    });
                case "character":
                    return Get("menu:character", () => new[]
                    {
                        new Part(p => Circle(p, 32f, 44f, 10f), new Color(0.95f, 0.8f, 0.65f)),
                        new Part(p => Ellipse(p, 32f, 14f, 19f, 15f) && p.y < 28f, Steel),
                    });
                case "skill":
                    return Get("menu:skill", () => new[]
                    {
                        new Part(p => Circle(p, 32f, 32f, 7f), new Color(1f, 1f, 1f)),
                        new Part(p => Circle(p, 32f, 32f, 12f), Gem),
                        new Part(p => Segment(p, 32f, 6f, 32f, 58f, 2.4f) || Segment(p, 6f, 32f, 58f, 32f, 2.4f)
                                      || Segment(p, 14f, 14f, 50f, 50f, 1.8f) || Segment(p, 14f, 50f, 50f, 14f, 1.8f), new Color(0.6f, 0.85f, 1f)),
                    });
                case "enhance":
                    return Get("menu:enhance", () => new[]
                    {
                        new Part(p => Circle(p, 50f, 18f, 3f) || Circle(p, 56f, 28f, 2.4f) || Circle(p, 44f, 10f, 2.2f), Gold),
                        new Part(p => Segment(p, 31f, 55f, 51f, 35f, 3f), SteelDark),
                        new Part(p => Segment(p, 29f, 57f, 53f, 33f, 7.5f), Steel),
                        new Part(p => Segment(p, 10f, 10f, 40f, 44f, 3f), Leather),
                    });
                case "looks":
                    return Equipment(ItemSlotType.Armor);
                case "raid":
                    return Get("menu:raid", () => new[]
                    {
                        new Part(p => Circle(p, 25f, 36f, 4.5f) || Circle(p, 39f, 36f, 4.5f) || Box(p, 32f, 26f, 2f, 3f), new Color(0.12f, 0.1f, 0.12f)),
                        new Part(p => Circle(p, 32f, 36f, 17f) || Box(p, 32f, 16f, 10f, 7f), new Color(0.9f, 0.88f, 0.82f)),
                    });
                case "pet":
                    return Get("menu:pet", () => new[]
                    {
                        new Part(p => Ellipse(p, 32f, 22f, 13f, 10f) || Circle(p, 17f, 38f, 5.5f) || Circle(p, 27f, 46f, 5.5f)
                                      || Circle(p, 37f, 46f, 5.5f) || Circle(p, 47f, 38f, 5.5f), new Color(1f, 0.7f, 0.45f)),
                    });
                case "settings":
                    return Get("menu:settings", () => new[]
                    {
                        new Part(p => Circle(p, 32f, 32f, 6f), new Color(0.2f, 0.22f, 0.28f)),
                        new Part(p => Circle(p, 32f, 32f, 15f) || Segment(p, 32f, 8f, 32f, 56f, 4f) || Segment(p, 8f, 32f, 56f, 32f, 4f)
                                      || Segment(p, 15f, 15f, 49f, 49f, 4f) || Segment(p, 15f, 49f, 49f, 15f, 4f), Steel),
                    });
                case "powersave":
                    return Get("menu:powersave", () => new[]
                    {
                        new Part(p => Circle(p, 30f, 32f, 18f) && !Circle(p, 40f, 40f, 15f), Gold),
                    });
                case "recall":
                    return Get("menu:recall", () => new[]
                    {
                        new Part(p => Box(p, 32f, 18f, 4f, 7f), LeatherDark),
                        new Part(p => p.y >= 30f && p.y <= 54f && Math.Abs(p.x - 32f) <= (54f - p.y) * 1.05f, red),
                        new Part(p => Box(p, 32f, 20f, 15f, 12f), paper),
                    });
                case "hunt":
                    return Get("menu:hunt", () => new[]
                    {
                        new Part(p => Segment(p, 12f, 12f, 50f, 50f, 3.2f) || Segment(p, 12f, 50f, 50f, 12f, 3.2f), Steel),
                        new Part(p => Segment(p, 10f, 22f, 22f, 10f, 2.6f) || Segment(p, 42f, 10f, 54f, 22f, 2.6f), Gold),
                    });
                case "potion":
                    return Potion(ConsumableKind.HealHp);
                case "swap":
                    return Get("menu:swap", () => new[]
                    {
                        new Part(p => Segment(p, 14f, 40f, 48f, 40f, 3f) || Segment(p, 48f, 40f, 40f, 48f, 3f) || Segment(p, 48f, 40f, 40f, 32f, 3f), Gem),
                        new Part(p => Segment(p, 16f, 24f, 50f, 24f, 3f) || Segment(p, 16f, 24f, 24f, 32f, 3f) || Segment(p, 16f, 24f, 24f, 16f, 3f), Gold),
                    });
                case "close":
                    return Get("menu:close", () => new[]
                    {
                        new Part(p => Segment(p, 16f, 16f, 48f, 48f, 3.5f) || Segment(p, 16f, 48f, 48f, 16f, 3.5f), Steel),
                    });
                case "weapon":
                    return Equipment(ItemSlotType.Weapon);
                case "armor":
                    return Equipment(ItemSlotType.Helmet);
                case "accessory":
                    return Equipment(ItemSlotType.Ring);
                case "worn":
                    return Get("menu:worn", () => new[]
                    {
                        new Part(p => Circle(p, 32f, 46f, 9f), new Color(0.95f, 0.8f, 0.65f)),
                        new Part(p => Box(p, 32f, 20f, 15f, 14f), Gold),
                        new Part(p => Box(p, 32f, 20f, 19f, 16f), SteelDark),
                    });
                case "detect":
                    return Get("menu:detect", () => new[]
                    {
                        new Part(p => Circle(p, 32f, 32f, 4f), red),
                        new Part(p => (Circle(p, 32f, 32f, 18f) && !Circle(p, 32f, 32f, 14.5f)) || (Circle(p, 32f, 32f, 10f) && !Circle(p, 32f, 32f, 7.5f))
                                      || Box(p, 32f, 54f, 1.6f, 6f) || Box(p, 32f, 10f, 1.6f, 6f) || Box(p, 54f, 32f, 6f, 1.6f) || Box(p, 10f, 32f, 6f, 1.6f), Gem),
                    });
                case "gold":
                    return Get("menu:gold", () => new[]
                    {
                        new Part(p => Box(p, 32f, 32f, 3f, 9f), new Color(0.75f, 0.55f, 0.15f)),
                        new Part(p => Circle(p, 32f, 32f, 13f), new Color(1f, 0.88f, 0.45f)),
                        new Part(p => Circle(p, 32f, 32f, 18f), Gold),
                    });
                case "all":
                    return Get("menu:all", () => new[]
                    {
                        new Part(p => Box(p, 20f, 44f, 8f, 8f) || Box(p, 44f, 44f, 8f, 8f) || Box(p, 20f, 20f, 8f, 8f) || Box(p, 44f, 20f, 8f, 8f), Steel),
                    });
                default:
                    return null;
            }
        }

        /// <summary>Greyscale book; tint it with the skill's effect colour via Image.color.</summary>
        public static Sprite SkillBook => Get("book", () => new[]
        {
            new Part(p => Circle(p, 34f, 35f, 6f), new Color(1f, 1f, 1f)),
            new Part(p => Box(p, 34f, 12f, 19f, 3f), new Color(0.95f, 0.93f, 0.85f)),
            new Part(p => Box(p, 15f, 33f, 3f, 21f), new Color(0.5f, 0.5f, 0.5f)),
            new Part(p => Box(p, 34f, 35f, 19f, 20f), new Color(0.8f, 0.8f, 0.8f)),
        });

        // ---------- drawing ----------

        private readonly struct Part
        {
            public readonly Func<Vector2, bool> Inside;
            public readonly Color Color;

            public Part(Func<Vector2, bool> inside, Color color)
            {
                Inside = inside;
                Color = color;
            }
        }

        private static Sprite Get(string key, Func<Part[]> parts)
        {
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            s = Draw(parts());
            Cache[key] = s;
            return s;
        }

        /// <summary>First matching part wins (front to back); a 2 px dark outline wraps the union.</summary>
        private static Sprite Draw(Part[] parts)
        {
            bool Any(Vector2 p)
            {
                foreach (var part in parts) if (part.Inside(p)) return true;
                return false;
            }

            var px = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                Color c = Color.clear;
                foreach (var part in parts)
                {
                    if (!part.Inside(p)) continue;
                    c = part.Color;
                    break;
                }
                if (c.a <= 0f)
                {
                    const float o = 2.2f;
                    if (Any(p + new Vector2(o, 0f)) || Any(p - new Vector2(o, 0f)) || Any(p + new Vector2(0f, o)) || Any(p - new Vector2(0f, o)))
                        c = Outline;
                }
                else if (c.a < 1f)
                {
                    // Translucent glass sits on a dark backing so the bottle reads on bright cells.
                    c = Color.Lerp(new Color(0.15f, 0.18f, 0.25f), new Color(c.r, c.g, c.b), c.a);
                    c.a = 1f;
                }
                px[y * Size + x] = c;
            }

            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            tex.SetPixels(px);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }

        private static bool Circle(Vector2 p, float cx, float cy, float r) => (p - new Vector2(cx, cy)).sqrMagnitude <= r * r;

        private static bool Ellipse(Vector2 p, float cx, float cy, float rx, float ry)
        {
            float dx = (p.x - cx) / rx, dy = (p.y - cy) / ry;
            return dx * dx + dy * dy <= 1f;
        }

        private static bool Box(Vector2 p, float cx, float cy, float hx, float hy) => Mathf.Abs(p.x - cx) <= hx && Mathf.Abs(p.y - cy) <= hy;

        private static bool Segment(Vector2 p, float ax, float ay, float bx, float by, float halfWidth)
        {
            var a = new Vector2(ax, ay);
            var ab = new Vector2(bx, by) - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).sqrMagnitude <= halfWidth * halfWidth;
        }

        /// <summary>Conical flask: narrow at the neck, wide at the base.</summary>
        private static bool Flask(Vector2 p)
        {
            if (p.y < 5f || p.y > 38f) return false;
            float half = Mathf.Lerp(20f, 6f, (p.y - 5f) / 33f);
            return Mathf.Abs(p.x - 32f) <= half;
        }

        /// <summary>Heater shield; <paramref name="scale"/> &lt; 1 gives the inner face.</summary>
        private static bool Shield(Vector2 p, float scale)
        {
            var q = new Vector2(32f, 32f) + (p - new Vector2(32f, 32f)) / scale;
            if (q.y > 54f || q.y < 6f) return false;
            float half = q.y >= 32f ? 20f : Mathf.Lerp(0f, 20f, (q.y - 6f) / 26f);
            return Mathf.Abs(q.x - 32f) <= half;
        }
    }
}
