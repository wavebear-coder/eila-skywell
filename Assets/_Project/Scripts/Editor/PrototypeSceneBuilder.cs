using System.IO;
using ProjectJ.Gameplay;
using ProjectJ.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ProjectJ.EditorTools
{
    /// <summary>
    /// Generates the prototype scene and its data assets from code, so the scene is reproducible and reviewable
    /// in git. Data assets are only created when missing — edits made in the Inspector are kept.
    /// Menu: ProjectJ ▸ Build Prototype Scene.
    /// </summary>
    public static class PrototypeSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Prototype.unity";
        public const string TitleScenePath = "Assets/_Project/Scenes/Title.unity";
        /// <summary>Build order: the title (로그인 · 서버 · 캐릭터) starts the app, then the game scene.</summary>
        public static readonly string[] BuildScenes = { TitleScenePath, ScenePath };
        private const string ClassesDir = "Assets/_Project/Data/Classes";
        private const string MonstersDir = "Assets/_Project/Data/Monsters";
        private const string ItemsDir = "Assets/_Project/Data/Items";
        private const string LootDir = "Assets/_Project/Data/Loot";
        private const string RaidDir = "Assets/_Project/Data/Raid";
        private const string MaterialsDir = "Assets/_Project/Art/Environment";

        // Towns (safe zones) come from HuntingGrounds.Towns; all share this radius.
        private const float TownRadius = HuntingGrounds.TownRadius;

        [MenuItem("ProjectJ/Build Prototype Scene", priority = 1)]
        public static void BuildFromMenu()
        {
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("프로토타입 씬 다시 만들기",
                    $"{ScenePath} 를 새로 생성합니다. 씬에서 직접 수정한 내용은 사라집니다. (데이터 에셋은 유지)", "생성", "취소"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
        }

        /// <summary>Batch-mode entry: Unity -batchmode -executeMethod ProjectJ.EditorTools.PrototypeSceneBuilder.Build -quit</summary>
        public static void Build()
        {
            var classes = new ClassData[DefaultContent.AllClasses.Length];
            for (int i = 0; i < classes.Length; i++) classes[i] = LoadOrCreateClass(DefaultContent.AllClasses[i]);
            var defaultItems = DefaultContent.CreateItems();
            var items = new ItemData[defaultItems.Length];
            for (int i = 0; i < items.Length; i++)
            {
                var item = defaultItems[i];
                items[i] = Sync($"{ItemsDir}/{item.Id}.asset", item);
            }
            // Item and loot data are owned by DefaultContent: existing assets are overwritten (GUIDs kept).
            var defaultLoots = DefaultContent.CreateRegionLoots(items);
            var regionLoots = new LootTableData[defaultLoots.Length];
            for (int r = 0; r < regionLoots.Length; r++) regionLoots[r] = Sync($"{LootDir}/{defaultLoots[r].name}.asset", defaultLoots[r]);
            // Field species are code-owned too (GDD §6 level curve): synced, with the region loot assets.
            var defaultSpecies = DefaultContent.CreateFieldSpecies(items);
            var species = new CharacterData[defaultSpecies.Length];
            for (int i = 0; i < species.Length; i++)
            {
                var d = defaultSpecies[i];
                d.LootTable = regionLoots[HuntingGrounds.RegionOf(d.Level)];
                species[i] = Sync($"{MonstersDir}/{d.name}.asset", d);
            }

            var raidBoss = Sync($"{RaidDir}/Morgen.asset", DefaultContent.CreateMorgen());
            var raidAdd = Sync($"{RaidDir}/Riftling.asset", DefaultContent.CreateRiftling());
            var defaultSet = DefaultContent.CreateRaidSetItems();
            var raidSet = new ItemData[defaultSet.Length];
            for (int i = 0; i < raidSet.Length; i++)
            {
                var item = defaultSet[i];
                raidSet[i] = Sync($"{RaidDir}/Items/{item.Id}.asset", item);
            }
            var arenaMat = LoadOrCreateMaterial("RaidArena", new Color(0.28f, 0.24f, 0.33f));

            var groundMat = LoadOrCreateMaterial("Ground", new Color(0.46f, 0.55f, 0.36f));
            var rockMat = LoadOrCreateMaterial("Rock", new Color(0.52f, 0.5f, 0.48f));
            var shardMat = LoadOrCreateMaterial("ShardCrystal", new Color(0.45f, 0.75f, 0.95f), emission: new Color(0.1f, 0.3f, 0.5f));

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Lighting
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.75f, 0.8f, 0.9f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.58f, 0.55f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.28f, 0.25f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(55f, -30f, 0f);

            // Camera
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.74f, 0.86f);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 120f;
            camGo.AddComponent<AudioListener>();
            var qv = camGo.AddComponent<QuarterViewCamera>();
            camGo.transform.SetPositionAndRotation(new Vector3(-8f, 13f, -8f), Quaternion.Euler(qv.Pitch, qv.Yaw, 0f));

            // Field: one continent of four zones (GDD §6), ground sized to the layout.
            var env = new GameObject("Environment").transform;
            var world = HuntingGrounds.WorldRect;
            var worldCenter = new Vector3(world.center.x, 0f, world.center.y);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(env, false);
            ground.transform.localScale = new Vector3(world.width / 10f, 1f, world.height / 10f);
            ground.transform.localPosition = worldCenter;
            ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;
            ground.isStatic = true;
            BuildBoundary(env, worldCenter, world.size);
            BuildHuntingGrounds(env, rockMat, shardMat);
            BuildRoads(env, LoadOrCreateMaterial("Road", new Color(0.62f, 0.56f, 0.42f)));
            var townMats = new[]
            {
                LoadOrCreateMaterial("TownStone", new Color(0.66f, 0.62f, 0.55f)),
                LoadOrCreateMaterial("TownWall", new Color(0.86f, 0.8f, 0.68f)),
                LoadOrCreateMaterial("TownRoof", new Color(0.62f, 0.3f, 0.24f)),
                LoadOrCreateMaterial("TownWood", new Color(0.42f, 0.3f, 0.2f)),
                LoadOrCreateMaterial("TownLamp", new Color(1f, 0.85f, 0.55f), emission: new Color(0.9f, 0.6f, 0.25f)),
            };
            foreach (var site in HuntingGrounds.Towns)
                BuildTown(env, site.Name, site.Position, HuntingGrounds.GateDirection(site.Position), townMats[0], townMats[1], townMats[2], townMats[3], townMats[4]);

            // Game
            var boot = new GameObject("PrototypeBootstrap").AddComponent<PrototypeBootstrap>();
            boot.Classes = classes;
            boot.Items = items;
            boot.StartingClass = ClassId.BladeDancer;
            boot.RememberLastClass = true;
            boot.UseSaveFile = true;
            boot.SpawnFieldPlayers = true;
            boot.MonsterData = species[0];
            boot.MonsterCount = 0; // the old rings are replaced by the level spots
            boot.OuterMonsterCount = 0;
            boot.FarMonsterCount = 0;
            boot.FieldSpecies = species;
            boot.MonstersPerSpot = 4;
            boot.FieldCenter = Vector3.zero;
            var startTown = HuntingGrounds.Towns[0];
            boot.UseWorldTowns = true;
            boot.TownRadius = TownRadius;
            boot.TownCenter = startTown.Position;
            boot.TownName = startTown.Name;
            boot.PlayerSpawn = startTown.Position + HuntingGrounds.GateDirection(startTown.Position) * 4f; // between the well and the gate
            boot.HitFeedbackEnabled = true;
            boot.UseMana = true;
            boot.RequireSkillBooks = true;
            boot.SkillGlobalCooldown = 0.4f;
            boot.WorldRect = world; // matches the ground plane above
            boot.RaidBossData = raidBoss;
            boot.RaidAddData = raidAdd;
            boot.RaidSetItems = raidSet;
            boot.RaidArenaMaterial = arenaMat;

            new GameObject("DamageNumbers").AddComponent<DamageNumberSpawner>();
            new GameObject("HUD").AddComponent<PrototypeHud>();

            EnsureFolder(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            ApplyBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log($"[ProjectJ] Prototype scene built: {ScenePath}");
        }

        [MenuItem("ProjectJ/Build Title Scene", priority = 2)]
        public static void BuildTitleFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            BuildTitle();
        }

        /// <summary>Title scene: camera + <see cref="TitleScreen"/> (code-built UI). Batch: -executeMethod ProjectJ.EditorTools.PrototypeSceneBuilder.BuildTitle</summary>
        public static void BuildTitle()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.09f, 0.08f, 0.15f);
            new GameObject("Title").AddComponent<TitleScreen>();
            EnsureFolder(Path.GetDirectoryName(TitleScenePath));
            EditorSceneManager.SaveScene(scene, TitleScenePath);
            ApplyBuildScenes();
            AssetDatabase.SaveAssets();
            Debug.Log($"[ProjectJ] Title scene built: {TitleScenePath}");
        }

        public static void ApplyBuildScenes()
        {
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>();
            foreach (var path in BuildScenes)
                if (File.Exists(path)) list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        /// <summary>Syncs only the class + skill assets with <see cref="DefaultContent"/> (no scene rebuild).</summary>
        [MenuItem("ProjectJ/Sync Class Skill Assets", priority = 5)]
        public static void SyncClassAssets()
        {
            foreach (var id in DefaultContent.AllClasses) LoadOrCreateClass(id);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        /// <summary>
        /// Classes/{Id}/{Id}.asset (ClassData) + {Id}_Body.asset (CharacterData) + Skills/{skillId}.asset.
        /// Each piece is reused if it already exists.
        /// </summary>
        private static ClassData LoadOrCreateClass(ClassId id)
        {
            string dir = $"{ClassesDir}/{id}";
            string classPath = $"{dir}/{id}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<ClassData>(classPath);
            var def = DefaultContent.CreateClass(id);
            if (existing != null)
            {
                // Skills are code-owned: sync every skill asset (GUIDs kept) and the slot list; body/stat tuning stays.
                var synced = new SkillData[def.Skills.Length];
                for (int i = 0; i < def.Skills.Length; i++) synced[i] = Sync($"{dir}/Skills/{def.Skills[i].Id}.asset", def.Skills[i]);
                existing.Skills = synced;
                // Growth is code-owned too (GDD §5 automatic growth): Lv.1 body stats and per-level values.
                existing.AttackPerLevel = def.AttackPerLevel;
                existing.DefensePerLevel = def.DefensePerLevel;
                existing.HealthPerLevel = def.HealthPerLevel;
                existing.BaseMana = def.BaseMana;
                existing.ManaPerLevel = def.ManaPerLevel;
                existing.AccuracyPerLevel = def.AccuracyPerLevel;
                existing.EvasionPerLevel = def.EvasionPerLevel;
                existing.BaseHealPower = def.BaseHealPower;
                existing.HealPowerPerLevel = def.HealPowerPerLevel;
                if (existing.Body != null && def.Body != null)
                {
                    existing.Body.Stats = def.Body.Stats;
                    EditorUtility.SetDirty(existing.Body);
                }
                EditorUtility.SetDirty(existing);
                return existing;
            }

            var body = def.Body;
            body.name = $"{id}_Body";
            def.Body = LoadOrCreate($"{dir}/{id}_Body.asset", () => body);
            for (int i = 0; i < def.Skills.Length; i++)
            {
                var skill = def.Skills[i];
                def.Skills[i] = LoadOrCreate($"{dir}/Skills/{skill.Id}.asset", () => skill);
            }
            return LoadOrCreate(classPath, () => def);
        }

        /// <summary>
        /// GDD §6 사냥터: a tinted ground band per region, a faint disc under each level spot, and rocks / shards
        /// scattered between the spots (never inside one). Region 3 gets mostly crystal shards.
        /// </summary>
        private static void BuildHuntingGrounds(Transform parent, Material rockMat, Material shardMat)
        {
            var root = new GameObject("HuntingGrounds").transform;
            root.SetParent(parent, false);
            for (int r = 0; r < HuntingGrounds.Regions.Length; r++)
            {
                var region = HuntingGrounds.Regions[r];
                HuntingGrounds.RegionBounds(r, out float north, out float south);
                HuntingGrounds.RegionSides(r, out float west, out float east);
                var band = GameObject.CreatePrimitive(PrimitiveType.Cube);
                band.name = $"Region {region.Name}";
                band.transform.SetParent(root, false);
                band.transform.localPosition = new Vector3((west + east) * 0.5f, 0.004f, (north + south) * 0.5f);
                band.transform.localScale = new Vector3(east - west, 0.002f, north - south);
                Object.DestroyImmediate(band.GetComponent<Collider>());
                band.GetComponent<MeshRenderer>().sharedMaterial =
                    LoadOrCreateMaterial($"Region{r + 1}", Color.Lerp(new Color(0.46f, 0.55f, 0.36f), region.Color, 0.22f));
                band.isStatic = true;
            }

            var spotMats = new Material[HuntingGrounds.Regions.Length];
            for (int r = 0; r < spotMats.Length; r++)
                spotMats[r] = LoadOrCreateMaterial($"Region{r + 1}Spot",
                    Color.Lerp(new Color(0.42f, 0.5f, 0.33f), HuntingGrounds.Regions[r].Color, 0.4f));
            foreach (var spot in HuntingGrounds.Spots)
            {
                var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                disc.name = $"Spot Lv.{spot.Level}";
                disc.transform.SetParent(root, false);
                disc.transform.localPosition = spot.Position + new Vector3(0f, 0.006f, 0f);
                disc.transform.localScale = new Vector3(HuntingGrounds.SpotRadius * 2f, 0.002f, HuntingGrounds.SpotRadius * 2f);
                Object.DestroyImmediate(disc.GetComponent<Collider>());
                disc.GetComponent<MeshRenderer>().sharedMaterial = spotMats[spot.Region];
                disc.isStatic = true;
            }

            // Rocks / shards between the spots (never inside one, on a road or in a town). Crystal, frost and abyss
            // regions get mostly shards.
            var world = HuntingGrounds.WorldRect;
            var rng = new System.Random(42);
            float R(float min, float max) => Mathf.Lerp(min, max, (float)rng.NextDouble());
            int placed = 0;
            for (int attempt = 0; attempt < 6000 && placed < 900; attempt++)
            {
                var pos = new Vector3(R(world.xMin + 4f, world.xMax - 4f), 0f, R(world.yMin + 4f, world.yMax - 4f));
                bool blocked = false;
                foreach (var spot in HuntingGrounds.Spots)
                    if (CombatantRegistry.FlatDistance(pos, spot.Position) < HuntingGrounds.SpotRadius + 1.5f) { blocked = true; break; }
                foreach (var town in HuntingGrounds.Towns)
                    if (CombatantRegistry.FlatDistance(pos, town.Position) < HuntingGrounds.TownRadius + 5f) { blocked = true; break; }
                if (blocked || HuntingGrounds.OnLane(pos, 3f)) continue; // roads and town paths stay clear
                placed++;
                int region = HuntingGrounds.RegionAt(pos);
                bool crystalRegion = region == 2 || region == 5 || region == 8;
                bool shard = crystalRegion ? placed % 3 != 0 : placed % 5 == 0;
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.SetParent(root, false);
                go.isStatic = true;
                if (shard)
                {
                    go.name = "Shard";
                    float h = R(1.6f, 3.6f);
                    go.transform.localScale = new Vector3(R(0.35f, 0.7f), h, R(0.35f, 0.7f));
                    go.transform.localPosition = pos + Vector3.up * (h * 0.45f);
                    go.transform.localRotation = Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-12f, 12f));
                    go.GetComponent<MeshRenderer>().sharedMaterial = shardMat;
                }
                else
                {
                    go.name = "Rock";
                    var sz = new Vector3(R(0.6f, 1.6f), R(0.4f, 1f), R(0.6f, 1.6f));
                    go.transform.localScale = sz;
                    go.transform.localPosition = pos + Vector3.up * (sz.y * 0.4f);
                    go.transform.localRotation = Quaternion.Euler(R(-8f, 8f), R(0f, 360f), R(-8f, 8f));
                    go.GetComponent<MeshRenderer>().sharedMaterial = rockMat;
                }
            }
        }

        /// <summary>
        /// Dirt roads along the travel lanes (pure decoration, no colliders): each zone's north–south lane, the north and
        /// south highways joining the zones, and the short path from every town gate to its lane.
        /// </summary>
        private static void BuildRoads(Transform parent, Material road)
        {
            var root = new GameObject("Roads").transform;
            root.SetParent(parent, false);
            void Strip(string name, Vector3 a, Vector3 b, float width)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = name;
                go.transform.SetParent(root, false);
                Vector3 mid = (a + b) * 0.5f;
                float length = Vector3.Distance(a, b) + width;
                bool alongX = Mathf.Abs(b.x - a.x) > Mathf.Abs(b.z - a.z);
                go.transform.localPosition = new Vector3(mid.x, 0.008f, mid.z);
                go.transform.localScale = alongX ? new Vector3(length, 0.002f, width) : new Vector3(width, 0.002f, length);
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.GetComponent<MeshRenderer>().sharedMaterial = road;
                go.isStatic = true;
            }
            float north = HuntingGrounds.NorthHighwayZ, south = HuntingGrounds.SouthHighwayZ;
            float west = HuntingGrounds.LaneXOf(0), east = HuntingGrounds.LaneXOf(HuntingGrounds.Zones.Length - 1);
            Strip("North Highway", new Vector3(west, 0f, north), new Vector3(east, 0f, north), 4f);
            Strip("South Highway", new Vector3(west, 0f, south), new Vector3(east, 0f, south), 4f);
            for (int z = 0; z < HuntingGrounds.Zones.Length; z++)
            {
                float x = HuntingGrounds.LaneXOf(z);
                Strip($"Zone {z + 1} Lane", new Vector3(x, 0f, north), new Vector3(x, 0f, south), 3f);
            }
            foreach (var town in HuntingGrounds.Towns)
            {
                var gate = HuntingGrounds.GateOf(town.Position, HuntingGrounds.TownRadius);
                Strip($"Path {town.Name}", gate, new Vector3(HuntingGrounds.LaneXOf(town.Zone), 0f, gate.z), 3f);
            }
        }

        /// <summary>Invisible walls around the ground so nobody walks off the edge of the world.</summary>
        private static void BuildBoundary(Transform parent, Vector3 center, Vector2 size)
        {
            const float height = 4f, thickness = 2f;
            var root = new GameObject("WorldBounds").transform;
            root.SetParent(parent, false);
            void Wall(string name, Vector3 pos, Vector3 scale)
            {
                var go = new GameObject(name);
                go.transform.SetParent(root, false);
                go.transform.localPosition = pos;
                go.isStatic = true;
                go.AddComponent<BoxCollider>().size = scale;
            }
            float hx = size.x * 0.5f, hz = size.y * 0.5f;
            Wall("North", center + new Vector3(0f, height * 0.5f, hz + thickness * 0.5f), new Vector3(size.x + thickness * 2f, height, thickness));
            Wall("South", center + new Vector3(0f, height * 0.5f, -hz - thickness * 0.5f), new Vector3(size.x + thickness * 2f, height, thickness));
            Wall("East", center + new Vector3(hx + thickness * 0.5f, height * 0.5f, 0f), new Vector3(thickness, height, size.y));
            Wall("West", center + new Vector3(-hx - thickness * 0.5f, height * 0.5f, 0f), new Vector3(thickness, height, size.y));
        }

        /// <summary>
        /// A town: stone plaza, a well in the middle, houses around the half away from the gate, a fence ring with a gate
        /// facing the zone lane (<paramref name="gate"/>) and two lamps at the gate. Built as if the gate were south, then
        /// turned. Pure set dressing; the safe zone itself is runtime.
        /// </summary>
        private static void BuildTown(Transform parent, string name, Vector3 center, Vector3 gate, Material stone, Material wall, Material roof,
            Material wood, Material lamp)
        {
            var town = new GameObject($"Town {name}").transform;
            town.SetParent(parent, false);
            town.localPosition = center;
            town.localRotation = Quaternion.LookRotation(-gate); // local south (−z) → gate

            GameObject Part(PrimitiveType type, string name, Vector3 local, Vector3 scale, Material mat, Vector3 euler = default,
                bool collider = true)
            {
                var go = GameObject.CreatePrimitive(type);
                go.name = name;
                go.transform.SetParent(town, false);
                go.transform.localPosition = local;
                go.transform.localRotation = Quaternion.Euler(euler);
                go.transform.localScale = scale;
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
                go.isStatic = true;
                if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
                return go;
            }

            // Top at y=0.015, under the runtime safe-zone decals (0.035) to avoid z-fighting.
            Part(PrimitiveType.Cylinder, "Plaza", new Vector3(0f, 0.005f, 0f), new Vector3(TownRadius * 2f, 0.01f, TownRadius * 2f), stone,
                collider: false);

            // Well
            Part(PrimitiveType.Cylinder, "Well", new Vector3(0f, 0.4f, 0f), new Vector3(1.8f, 0.4f, 1.8f), stone);
            Part(PrimitiveType.Cube, "WellPostL", new Vector3(-0.8f, 1.2f, 0f), new Vector3(0.15f, 1.6f, 0.15f), wood, collider: false);
            Part(PrimitiveType.Cube, "WellPostR", new Vector3(0.8f, 1.2f, 0f), new Vector3(0.15f, 1.6f, 0.15f), wood, collider: false);
            Part(PrimitiveType.Cube, "WellRoof", new Vector3(0f, 2.05f, 0f), new Vector3(2.1f, 0.7f, 0.7f), roof, new Vector3(45f, 0f, 0f), false);

            // Houses on the north half (angles measured from +x, 90° = north), doors facing the well.
            float[] angles = { 20f, 55f, 90f, 125f, 160f };
            for (int i = 0; i < angles.Length; i++)
            {
                float a = angles[i] * Mathf.Deg2Rad;
                var pos = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 8.2f;
                float yaw = Mathf.Atan2(-pos.x, -pos.z) * Mathf.Rad2Deg;
                var house = new GameObject($"House {i + 1}").transform;
                house.SetParent(town, false);
                house.localPosition = pos;
                house.localRotation = Quaternion.Euler(0f, yaw, 0f);
                float w = i == 2 ? 4f : 3.2f, h = i == 2 ? 2.8f : 2.2f;
                var body = Part(PrimitiveType.Cube, "Walls", Vector3.zero, new Vector3(w, h, 3f), wall);
                body.transform.SetParent(house, false);
                body.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
                var top = Part(PrimitiveType.Cube, "Roof", Vector3.zero, new Vector3(w + 0.4f, 2.25f, 2.25f), roof, collider: false);
                top.transform.SetParent(house, false);
                top.transform.localPosition = new Vector3(0f, h, 0f);
                top.transform.localRotation = Quaternion.Euler(45f, 0f, 0f);
                var door = Part(PrimitiveType.Cube, "Door", Vector3.zero, new Vector3(0.8f, 1.4f, 0.1f), wood, collider: false);
                door.transform.SetParent(house, false);
                door.transform.localPosition = new Vector3(0f, 0.7f, 1.52f);
                door.transform.localRotation = Quaternion.identity;
            }

            // Fence ring with a gate towards the field (south, 270°).
            for (int deg = 0; deg < 360; deg += 12)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(deg, 270f)) < 22f) continue;
                float a = deg * Mathf.Deg2Rad;
                Part(PrimitiveType.Cube, "FencePost", new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (TownRadius + 0.3f) + Vector3.up * 0.5f,
                    new Vector3(0.22f, 1f, 0.22f), wood);
            }

            // Gate lamps
            foreach (float side in new[] { -1f, 1f })
            {
                var basePos = new Vector3(side * 4.6f, 0f, -TownRadius - 0.3f);
                Part(PrimitiveType.Cube, "LampPost", basePos + Vector3.up * 1.2f, new Vector3(0.2f, 2.4f, 0.2f), wood);
                Part(PrimitiveType.Sphere, "Lamp", basePos + Vector3.up * 2.55f, Vector3.one * 0.45f, lamp, collider: false);
            }
        }

        /// <summary>Creates the asset, or overwrites an existing one with <paramref name="fresh"/> (same GUID, so references hold).</summary>
        private static T Sync<T>(string path, T fresh) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing == null)
            {
                EnsureFolder(Path.GetDirectoryName(path));
                AssetDatabase.CreateAsset(fresh, path);
                return fresh;
            }
            string assetName = existing.name;
            EditorUtility.CopySerialized(fresh, existing);
            existing.name = assetName;
            EditorUtility.SetDirty(existing);
            Object.DestroyImmediate(fresh);
            return existing;
        }

        private static T LoadOrCreate<T>(string path, System.Func<T> create) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            EnsureFolder(Path.GetDirectoryName(path));
            var asset = create();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static Material LoadOrCreateMaterial(string name, Color color, Color? emission = null)
        {
            string path = $"{MaterialsDir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat = new Material(shader) { name = name };
            mat.SetColor(mat.HasProperty("_BaseColor") ? "_BaseColor" : "_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            EnsureFolder(MaterialsDir);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
