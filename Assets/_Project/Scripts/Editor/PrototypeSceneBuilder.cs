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
        private const string ClassesDir = "Assets/_Project/Data/Classes";
        private const string MonstersDir = "Assets/_Project/Data/Monsters";
        private const string ItemsDir = "Assets/_Project/Data/Items";
        private const string LootDir = "Assets/_Project/Data/Loot";
        private const string RaidDir = "Assets/_Project/Data/Raid";
        private const string MaterialsDir = "Assets/_Project/Art/Environment";

        // Town (safe zone) north of the first hunting ground.
        private static readonly Vector3 TownCenter = new Vector3(0f, 0f, 52f);
        private const float TownRadius = 12f;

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
                items[i] = LoadOrCreate($"{ItemsDir}/{item.Id}.asset", () => item);
            }
            var mossLoot = LoadOrCreate($"{LootDir}/loot_moss_blob.asset", () => DefaultContent.CreateMossLoot(items));
            var thornLoot = LoadOrCreate($"{LootDir}/loot_thornshell.asset", () => DefaultContent.CreateThornshellLoot(items));
            var golemLoot = LoadOrCreate($"{LootDir}/loot_crystal_golem.asset", () => DefaultContent.CreateGolemLoot(items));
            var monsterData = LoadOrCreate($"{MonstersDir}/MossBlob.asset", () => DefaultContent.CreateMossBlob(items));
            var outerMonsterData = LoadOrCreate($"{MonstersDir}/Thornshell.asset", () => DefaultContent.CreateThornshell(items));
            AssignLoot(monsterData, mossLoot);
            AssignLoot(outerMonsterData, thornLoot);
            var farMonsterData = LoadOrCreate($"{MonstersDir}/CrystalGolem.asset", () => DefaultContent.CreateCrystalGolem(items));
            AssignLoot(farMonsterData, golemLoot);

            var raidBoss = LoadOrCreate($"{RaidDir}/Morgen.asset", DefaultContent.CreateMorgen);
            var raidAdd = LoadOrCreate($"{RaidDir}/Riftling.asset", DefaultContent.CreateRiftling);
            var defaultSet = DefaultContent.CreateRaidSetItems();
            var raidSet = new ItemData[defaultSet.Length];
            for (int i = 0; i < raidSet.Length; i++)
            {
                var item = defaultSet[i];
                raidSet[i] = LoadOrCreate($"{RaidDir}/Items/{item.Id}.asset", () => item);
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

            // Field
            var env = new GameObject("Environment").transform;
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "Ground";
            ground.transform.SetParent(env, false);
            ground.transform.localScale = new Vector3(10f, 1f, 19f); // 100 × 190 m (town + field + southern zone)
            ground.transform.localPosition = new Vector3(0f, 0f, -15f);
            ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;
            ground.isStatic = true;
            BuildBoundary(env, new Vector3(0f, 0f, -15f), new Vector2(100f, 190f));
            ScatterProps(env, rockMat, shardMat);
            ScatterZoneThree(env, shardMat, boot: null);
            BuildTown(env,
                LoadOrCreateMaterial("TownStone", new Color(0.66f, 0.62f, 0.55f)),
                LoadOrCreateMaterial("TownWall", new Color(0.86f, 0.8f, 0.68f)),
                LoadOrCreateMaterial("TownRoof", new Color(0.62f, 0.3f, 0.24f)),
                LoadOrCreateMaterial("TownWood", new Color(0.42f, 0.3f, 0.2f)),
                LoadOrCreateMaterial("TownLamp", new Color(1f, 0.85f, 0.55f), emission: new Color(0.9f, 0.6f, 0.25f)));

            // Game
            var boot = new GameObject("PrototypeBootstrap").AddComponent<PrototypeBootstrap>();
            boot.Classes = classes;
            boot.Items = items;
            boot.StartingClass = ClassId.BladeDancer;
            boot.RememberLastClass = true;
            boot.UseSaveFile = true;
            boot.MonsterData = monsterData;
            boot.MonsterCount = 8;
            boot.OuterMonsterData = outerMonsterData;
            boot.OuterMonsterCount = 6;
            boot.FarMonsterData = farMonsterData;
            boot.FarMonsterCount = 7;
            boot.FieldCenter = Vector3.zero;
            boot.TownRadius = TownRadius;
            boot.TownCenter = TownCenter;
            boot.TownRoadWidthDeg = 60f;
            boot.PlayerSpawn = TownCenter + new Vector3(0f, 0f, -4f); // just south of the well
            boot.HitFeedbackEnabled = true;
            boot.UseMana = true;
            boot.RequireSkillBooks = true;
            boot.WorldRect = new Rect(-50f, -110f, 100f, 190f); // matches the ground plane above
            boot.RaidBossData = raidBoss;
            boot.RaidAddData = raidAdd;
            boot.RaidSetItems = raidSet;
            boot.RaidArenaMaterial = arenaMat;

            new GameObject("DamageNumbers").AddComponent<DamageNumberSpawner>();
            new GameObject("HUD").AddComponent<PrototypeHud>();

            EnsureFolder(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"[ProjectJ] Prototype scene built: {ScenePath}");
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
            if (existing != null) return existing;

            var def = DefaultContent.CreateClass(id);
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

        /// <summary>Monsters created before Phase 3 have no loot reference; fill it without touching tuned values.</summary>
        private static void AssignLoot(CharacterData monster, LootTableData loot)
        {
            if (monster.LootTable != null && AssetDatabase.Contains(monster.LootTable)) return;
            monster.LootTable = loot;
            EditorUtility.SetDirty(monster);
        }

        /// <summary>Third hunting ground (Lv.12): a ring of tall shards marks it, path left open towards spawn.</summary>
        private static void ScatterZoneThree(Transform parent, Material shardMat, PrototypeBootstrap boot)
        {
            var center = new Vector3(0f, 0f, -58f);
            var rng = new System.Random(99);
            for (int i = 0; i < 18; i++)
            {
                float a = i / 18f * Mathf.PI * 2f;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 90f)) < 25f) continue; // opening facing spawn (north)
                float r = 15f + (float)rng.NextDouble() * 3f;
                float h = 2.5f + (float)rng.NextDouble() * 2.5f;
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "Zone3 Shard";
                go.transform.SetParent(parent, false);
                go.isStatic = true;
                go.transform.localScale = new Vector3(0.7f, h, 0.7f);
                go.transform.localPosition = center + new Vector3(Mathf.Cos(a) * r, h * 0.45f, Mathf.Sin(a) * r);
                go.transform.localRotation = Quaternion.Euler((float)rng.NextDouble() * 20f - 10f, (float)rng.NextDouble() * 360f, 0f);
                go.GetComponent<MeshRenderer>().sharedMaterial = shardMat;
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
        /// 해오름 마을: stone plaza, a well in the middle, houses around the north half, a fence ring with a gate
        /// facing the field (south) and two lamps at the gate. Pure set dressing; the safe zone itself is runtime.
        /// </summary>
        private static void BuildTown(Transform parent, Material stone, Material wall, Material roof, Material wood, Material lamp)
        {
            var town = new GameObject("Town").transform;
            town.SetParent(parent, false);
            town.localPosition = TownCenter;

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

        private static void ScatterProps(Transform parent, Material rockMat, Material shardMat)
        {
            var rng = new System.Random(42);
            float R(float min, float max) => Mathf.Lerp(min, max, (float)rng.NextDouble());

            for (int i = 0; i < 40; i++)
            {
                float angle = R(0f, Mathf.PI * 2f);
                float radius = R(5f, 36f); // keep the spawn clearing open
                var pos = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                bool shard = i % 4 == 0;

                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.transform.SetParent(parent, false);
                go.isStatic = true;
                if (shard)
                {
                    go.name = "Shard";
                    float h = R(1.6f, 3.2f);
                    go.transform.localScale = new Vector3(R(0.35f, 0.6f), h, R(0.35f, 0.6f));
                    go.transform.localPosition = pos + Vector3.up * (h * 0.45f);
                    go.transform.localRotation = Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-12f, 12f));
                    go.GetComponent<MeshRenderer>().sharedMaterial = shardMat;
                }
                else
                {
                    go.name = "Rock";
                    var s = new Vector3(R(0.6f, 1.6f), R(0.4f, 1f), R(0.6f, 1.6f));
                    go.transform.localScale = s;
                    go.transform.localPosition = pos + Vector3.up * (s.y * 0.4f);
                    go.transform.localRotation = Quaternion.Euler(R(-8f, 8f), R(0f, 360f), R(-8f, 8f));
                    go.GetComponent<MeshRenderer>().sharedMaterial = rockMat;
                }
            }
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
