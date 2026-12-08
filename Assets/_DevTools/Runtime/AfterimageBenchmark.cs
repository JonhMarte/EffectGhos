using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CaracolasGames.AfterimageFX.Samples;
using Unity.Profiling;
using UnityEngine;

namespace CaracolasGames.AfterimageFX.DevTools
{
    /// <summary>
    /// Development-only reproducible benchmark. Spawns N placeholder mannequins with a continuous trail,
    /// waits a warm-up, records per-frame data for a fixed time and writes a report (log + CSV row).
    /// It measures; it does not judge. Run it in a Development Build on the target device for real numbers.
    /// </summary>
    /// <remarks>
    /// Command-line overrides (player builds and batch mode):
    /// <c>-afxCharacters 20 -afxSkinnedParts 5 -afxStaticHead 1 -afxInterval 0.05 -afxMaxGhosts 10
    /// -afxWarmup 2 -afxSeconds 10 -afxPreset 0 -afxMaxCapturesPerFrame 0 -afxQuit 1</c>.
    /// Render counters (draw calls, batches) exist only in the Editor and in Development Builds.
    /// </remarks>
    [AddComponentMenu("Afterimage FX Dev/Benchmark")]
    public sealed class AfterimageBenchmark : MonoBehaviour
    {
        [Header("Scenario")]
        [SerializeField] private GameObject characterPrefab;
        [SerializeField] private AfterimageProfile[] presets = new AfterimageProfile[0];
        [SerializeField] private int presetIndex;
        [SerializeField, Min(1)] private int characters = 10;
        [SerializeField, Range(1, 5)] private int skinnedParts = 5;
        [SerializeField] private bool staticHead = true;
        [SerializeField, Min(0f), Tooltip("0 = the preset's interval.")] private float spawnInterval;
        [SerializeField, Min(0), Tooltip("0 = the preset's limit.")] private int maxGhosts;
        [SerializeField, Min(0), Tooltip("AfterimageQuality.MaxCapturesPerFrame. 0 = unlimited.")] private int maxCapturesPerFrame;
        [SerializeField, Min(0f)] private float characterSpeed = 4f;
        [SerializeField, Min(0.5f)] private float spacing = 1.6f;

        [Header("Timing")]
        [SerializeField, Min(0f)] private float warmupSeconds = 2f;
        [SerializeField, Min(0.1f)] private float sampleSeconds = 10f;
        [SerializeField] private bool quitWhenDone;
        [SerializeField, Tooltip("Append the result to AfterimageFX_Benchmark.csv in persistentDataPath.")] private bool writeCsv = true;

        private readonly List<AfterimageController> _controllers = new List<AfterimageController>();
        private readonly List<float> _frameMs = new List<float>(4096);
        private AfterimageProfile _runtimeProfile;
        private ProfilerRecorder _mainThread, _gcAlloc, _drawCalls, _batches, _capture, _tick;
        private float _startTime;
        private int _spawnsAtStart;
        private int _samples;
        private double _sumMain, _sumGc, _sumDraw, _sumBatches, _sumCapture, _sumTick, _sumGhosts;
        private long _maxGc;
        private double _maxCapture;
        private int _maxGhosts;

        /// <summary>Last report line (empty until the run ends).</summary>
        public string Report { get; private set; } = string.Empty;

        /// <summary>True once the sampling finished and the report was written.</summary>
        public bool Finished { get; private set; }

        /// <summary>Frames recorded during sampling.</summary>
        public int SampleCount => _samples;

        /// <summary>Configure from code (used by the smoke test) before Start runs.</summary>
        public void Configure(GameObject prefab, AfterimageProfile[] profiles, int characterCount, float warmup, float seconds)
        {
            characterPrefab = prefab;
            presets = profiles ?? new AfterimageProfile[0];
            characters = Mathf.Max(1, characterCount);
            warmupSeconds = Mathf.Max(0f, warmup);
            sampleSeconds = Mathf.Max(0.1f, seconds);
            writeCsv = false;
        }

        private void Start()
        {
            ReadCommandLine();
            AfterimageQuality.MaxCapturesPerFrame = maxCapturesPerFrame;

            AfterimageProfile source = presets.Length > 0 ? presets[Mathf.Clamp(presetIndex, 0, presets.Length - 1)] : null;
            if (source != null)
            {
                _runtimeProfile = Instantiate(source);
                _runtimeProfile.hideFlags = HideFlags.DontSave;
                var overrides = new StringBuilder("{");
                if (spawnInterval > 0f)
                {
                    overrides.Append("\"spawnInterval\":").Append(spawnInterval.ToString(CultureInfo.InvariantCulture));
                }

                if (maxGhosts > 0)
                {
                    overrides.Append(overrides.Length > 1 ? "," : string.Empty).Append("\"maxActiveGhosts\":").Append(maxGhosts);
                }

                JsonUtility.FromJsonOverwrite(overrides.Append('}').ToString(), _runtimeProfile);
            }

            int columns = Mathf.CeilToInt(Mathf.Sqrt(characters));
            for (int i = 0; i < characters; i++)
            {
                var pos = new Vector3(-7f, 0f, (i / columns) * spacing + (i % columns) * spacing * 0.37f);
                GameObject go = Instantiate(characterPrefab, pos, Quaternion.identity);
                go.name = $"Bench {i}";
                var c = go.GetComponent<AfterimageController>();
                var all = new List<SkinnedMeshRenderer>(c.AdditionalRenderers);
                c.SetAdditionalRenderers(all.GetRange(0, Mathf.Clamp(skinnedParts - 1, 0, all.Count)));
                if (!staticHead)
                {
                    c.SetStaticRenderers(Array.Empty<MeshRenderer>());
                }

                if (_runtimeProfile != null)
                {
                    c.SetProfile(_runtimeProfile);
                }

                var mover = go.GetComponent<DemoMover>();
                if (mover != null)
                {
                    mover.Speed = characterSpeed;
                }

                // Stagger the movement so the characters are not in lockstep.
                go.transform.position += new Vector3((i * 1.37f) % 14f, 0f, 0f);
                c.Play();
                _controllers.Add(c);
            }

            _mainThread = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
            _gcAlloc = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame", 1);
            _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 1);
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count", 1);
            _capture = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "AfterimageFX.Capture", 1);
            _tick = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "AfterimageFX.Tick", 1);
            _startTime = Time.realtimeSinceStartup;
        }

        private void Update()
        {
            if (Finished)
            {
                return;
            }

            float elapsed = Time.realtimeSinceStartup - _startTime;
            if (elapsed < warmupSeconds)
            {
                _spawnsAtStart = TotalSpawns();
                return;
            }

            if (elapsed < warmupSeconds + sampleSeconds)
            {
                Sample();
                return;
            }

            Finish();
        }

        private void Sample()
        {
            _samples++;
            _frameMs.Add(Time.unscaledDeltaTime * 1000f);
            _sumMain += _mainThread.Valid ? _mainThread.LastValue * 1e-6 : 0.0;
            long gc = _gcAlloc.Valid ? _gcAlloc.LastValue : 0;
            _sumGc += gc;
            _maxGc = Math.Max(_maxGc, gc);
            _sumDraw += _drawCalls.Valid ? _drawCalls.LastValue : 0;
            _sumBatches += _batches.Valid ? _batches.LastValue : 0;
            double capture = _capture.Valid ? _capture.LastValue * 1e-6 : 0.0;
            _sumCapture += capture;
            _maxCapture = Math.Max(_maxCapture, capture);
            _sumTick += _tick.Valid ? _tick.LastValue * 1e-6 : 0.0;
            int ghosts = 0;
            foreach (AfterimageController c in _controllers)
            {
                ghosts += c != null ? c.ActiveGhostCount : 0;
            }

            _sumGhosts += ghosts;
            _maxGhosts = Math.Max(_maxGhosts, ghosts);
        }

        private int TotalSpawns()
        {
            int total = 0;
            foreach (AfterimageController c in _controllers)
            {
                total += c != null ? c.SpawnCount : 0;
            }

            return total;
        }

        private void Finish()
        {
            Finished = true;
            int n = Mathf.Max(1, _samples);
            _frameMs.Sort();
            float p95 = _frameMs.Count > 0 ? _frameMs[Mathf.Min(_frameMs.Count - 1, Mathf.FloorToInt(_frameMs.Count * 0.95f))] : 0f;
            float maxFrame = _frameMs.Count > 0 ? _frameMs[_frameMs.Count - 1] : 0f;
            double avgFrame = 0;
            foreach (float f in _frameMs)
            {
                avgFrame += f;
            }

            avgFrame /= n;
            double spawnsPerSecond = (TotalSpawns() - _spawnsAtStart) / (double)sampleSeconds;
            AfterimageProfile p = _controllers.Count > 0 && _controllers[0] != null ? _controllers[0].Profile : null;
            int pieces = skinnedParts + (staticHead ? 1 : 0);

            var inv = CultureInfo.InvariantCulture;
            string header = "date,unity,platform,device,cpu,gpu,resolution,quality,devBuild,characters,skinnedParts,staticHead,pieces,interval,maxGhosts,maxCapturesPerFrame,frames,avgFrameMs,p95FrameMs,maxFrameMs,avgMainThreadMs,avgCaptureMs,maxCaptureMs,avgTickMs,avgGcBytes,maxGcBytes,avgDrawCalls,avgBatches,avgGhosts,maxGhosts,spawnsPerSec,bakesPerSec";
            string row = string.Join(",",
                DateTime.Now.ToString("yyyy-MM-dd HH:mm", inv), Application.unityVersion, Application.platform,
                Csv(SystemInfo.deviceModel), Csv(SystemInfo.processorType), Csv(SystemInfo.graphicsDeviceName),
                $"{Screen.width}x{Screen.height}", Csv(QualitySettings.names[QualitySettings.GetQualityLevel()]),
                Debug.isDebugBuild, characters, skinnedParts, staticHead, pieces,
                (p != null ? p.SpawnInterval : 0f).ToString("0.###", inv), p != null ? p.MaxActiveGhosts : 0, maxCapturesPerFrame, _samples,
                avgFrame.ToString("0.00", inv), p95.ToString("0.00", inv), maxFrame.ToString("0.00", inv),
                (_sumMain / n).ToString("0.00", inv), (_sumCapture / n).ToString("0.000", inv), _maxCapture.ToString("0.000", inv),
                (_sumTick / n).ToString("0.000", inv), (_sumGc / n).ToString("0", inv), _maxGc,
                (_sumDraw / n).ToString("0", inv), (_sumBatches / n).ToString("0", inv),
                (_sumGhosts / n).ToString("0.0", inv), _maxGhosts,
                spawnsPerSecond.ToString("0.0", inv), (spawnsPerSecond * skinnedParts).ToString("0.0", inv));

            Report = row;
            string saved = "not saved";
            if (writeCsv)
            {
                string path = Path.Combine(Application.persistentDataPath, "AfterimageFX_Benchmark.csv");
                bool newFile = !File.Exists(path);
                File.AppendAllText(path, (newFile ? header + "\n" : string.Empty) + row + "\n");
                saved = "saved to " + path;
            }

            Debug.Log($"[Afterimage FX Benchmark] {header}\n{row}\n({saved})");

            _mainThread.Dispose();
            _gcAlloc.Dispose();
            _drawCalls.Dispose();
            _batches.Dispose();
            _capture.Dispose();
            _tick.Dispose();

            if (quitWhenDone && !Application.isEditor)
            {
                Application.Quit();
            }
        }

        private static string Csv(string value) => "\"" + (value ?? string.Empty).Replace("\"", "'") + "\"";

        private void ReadCommandLine()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                string v = args[i + 1];
                switch (args[i])
                {
                    case "-afxCharacters": characters = Mathf.Max(1, ParseInt(v, characters)); break;
                    case "-afxSkinnedParts": skinnedParts = Mathf.Clamp(ParseInt(v, skinnedParts), 1, 5); break;
                    case "-afxStaticHead": staticHead = ParseInt(v, 1) != 0; break;
                    case "-afxInterval": spawnInterval = ParseFloat(v, spawnInterval); break;
                    case "-afxMaxGhosts": maxGhosts = ParseInt(v, maxGhosts); break;
                    case "-afxWarmup": warmupSeconds = ParseFloat(v, warmupSeconds); break;
                    case "-afxSeconds": sampleSeconds = Mathf.Max(0.1f, ParseFloat(v, sampleSeconds)); break;
                    case "-afxPreset": presetIndex = ParseInt(v, presetIndex); break;
                    case "-afxMaxCapturesPerFrame": maxCapturesPerFrame = ParseInt(v, maxCapturesPerFrame); break;
                    case "-afxQuit": quitWhenDone = ParseInt(v, 0) != 0; break;
                }
            }
        }

        private static int ParseInt(string s, int fallback) =>
            int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;

        private static float ParseFloat(string s, float fallback) =>
            float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;

        private void OnGUI()
        {
            float elapsed = Time.realtimeSinceStartup - _startTime;
            string state = Finished ? "done" : elapsed < warmupSeconds ? "warm-up" : $"sampling {elapsed - warmupSeconds:0.0}/{sampleSeconds:0.0} s";
            GUI.Label(new Rect(10, 10, 1200, 22), $"Afterimage FX benchmark – {characters} characters × {skinnedParts + (staticHead ? 1 : 0)} pieces – {state}");
            if (Finished)
            {
                GUI.Label(new Rect(10, 32, 1800, 40), Report);
            }
        }

        private void OnDestroy()
        {
            if (_runtimeProfile != null)
            {
                Destroy(_runtimeProfile);
            }

            AfterimageQuality.ResetToDefaults();
        }
    }
}
