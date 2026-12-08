using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Text;
using NUnit.Framework;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ProjectJ.Tests.PlayMode
{
    /// <summary>
    /// 맵 측정 (에디터): the real Prototype scene's loading time, frame time (update + camera render) at the same places and
    /// monster counts. Run with graphics (no -nographics); MAP_PERF_OUT = result file.
    /// </summary>
    [Explicit("map load / frame measurement")]
    public class MapPerfMeasureTests
    {
        private const int Loads = 4, WarmUpFrames = 120, SampleFrames = 600;
        private bool _autoBefore;

        [SetUp]
        public void SetUp()
        {
            _autoBefore = GameSettings.AutoCombat;
            GameSettings.AutoCombat = false;
        }

        [TearDown]
        public void TearDown() => GameSettings.AutoCombat = _autoBefore;

        [UnityTest, Timeout(600000)]
        public IEnumerator LoadAndFrameTimes()
        {
            var report = new StringBuilder();
            void NoSave(Scene scene, LoadSceneMode mode)
            {
                foreach (var root in scene.GetRootGameObjects())
                    if (root.TryGetComponent<PrototypeBootstrap>(out var b)) b.UseSaveFile = false; // before Start
            }
            SceneManager.sceneLoaded += NoSave;
            var watch = new Stopwatch();
            for (int i = 0; i < Loads; i++)
            {
                watch.Restart(); // load1 = cold; later ones reload over the previous game scene
                yield return SceneManager.LoadSceneAsync("Prototype", LoadSceneMode.Single);
                yield return null; // Start (spawns) + first frame
                watch.Stop();
                report.AppendLine($"load{i + 1}_ms={watch.Elapsed.TotalMilliseconds:0}");
            }
            SceneManager.sceneLoaded -= NoSave;

            var boot = PrototypeBootstrap.Instance;
            Assert.IsNotNull(boot);
            int total = 0;
            foreach (var s in boot.SpotSpawners) total += s.Count;
            report.AppendLine($"monsters_total={total}");
            report.AppendLine($"renderers={Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include).Length}");
            report.AppendLine($"device={SystemInfo.graphicsDeviceType}");

            var cam = Camera.main;
            var target = new RenderTexture(1280, 720, 24);
            cam.targetTexture = target;
            var pixel = new Texture2D(1, 1, TextureFormat.RGB24, false);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;

            var places = new (string name, Vector3 position)[]
            {
                ("town", boot.RespawnPoint),
                ("lv1", PrototypeBootstrap.SpotArrivalPoint(1)),
                ("lv15", PrototypeBootstrap.SpotArrivalPoint(15)),
                ("lv30", PrototypeBootstrap.SpotArrivalPoint(30)),
                ("lv60", PrototypeBootstrap.SpotArrivalPoint(60)),
            };
            foreach (var (name, position) in places)
            {
                var player = PrototypeBootstrap.Player;
                player.Teleport(new Vector3(position.x, player.transform.position.y, position.z));
                cam.GetComponent<QuarterViewCamera>().SnapToTarget();
                var samples = new double[SampleFrames];
                int most = 0;
                for (int f = 0; f < WarmUpFrames + SampleFrames; f++)
                {
                    watch.Restart();
                    yield return null;
                    cam.Render();
                    RenderTexture.active = target;
                    pixel.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); // wait for the GPU
                    RenderTexture.active = null;
                    watch.Stop();
                    if (f < WarmUpFrames) continue; // the spot left behind may still be awake
                    samples[f - WarmUpFrames] = watch.Elapsed.TotalMilliseconds;
                    int monsters = 0;
                    foreach (var c in CombatantRegistry.Combatants)
                        if (c.Team == Team.Monster) monsters++;
                    most = Mathf.Max(most, monsters);
                }
                System.Array.Sort(samples);
                double sum = 0;
                foreach (double v in samples) sum += v;
                report.AppendLine($"{name}: avg_ms={sum / samples.Length:0.00} p95_ms={samples[(int)(samples.Length * 0.95)]:0.00} " +
                                  $"fps={1000 * samples.Length / sum:0} active_monsters={most}");
            }
            cam.targetTexture = null;
            Object.Destroy(target);
            Object.Destroy(pixel);

            string path = System.Environment.GetEnvironmentVariable("MAP_PERF_OUT");
            if (!string.IsNullOrEmpty(path)) File.WriteAllText(path, report.ToString());
            UnityEngine.Debug.Log(report.ToString());
            // Leave an empty scene behind (the title would touch the real account folder).
            var game = SceneManager.GetActiveScene();
            SceneManager.SetActiveScene(SceneManager.CreateScene("AfterMeasure"));
            yield return SceneManager.UnloadSceneAsync(game);
        }
    }
}
