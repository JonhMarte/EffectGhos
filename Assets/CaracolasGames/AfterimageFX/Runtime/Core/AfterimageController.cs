using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// Public entry point of Afterimage FX for one character. Add it to the character, assign the
    /// SkinnedMeshRenderer and a profile, then call <see cref="Spawn"/> for single ghosts or
    /// <see cref="Play"/>/<see cref="Stop()"/> for a continuous trail.
    /// </summary>
    /// <remarks>
    /// <para><b>Independent of movement:</b> the controller never reads Rigidbody, CharacterController,
    /// NavMeshAgent or Animator. Triggers (speed, dash, animation events) and your own scripts drive it
    /// only through this API.</para>
    /// <para><b>States:</b> <see cref="IsPlaying"/> is false (Stopped) or true (Playing: one ghost every
    /// profile Spawn Interval). <see cref="Spawn"/> works in both states. Disabling the component stops
    /// playback and hides all ghosts; enabling it starts playback again only if Play On Enable is set.</para>
    /// <para><b>Incomplete setup:</b> without a target renderer every spawn returns
    /// <see cref="AfterimageSpawnResult.NotConfigured"/> and a single warning is logged. Without a profile
    /// a built-in default profile is used (one warning); it has no material, so ghosts use the
    /// character's own materials and do not fade unless those shaders expose _GhostColor.</para>
    /// <para><b>One ghost per frame:</b> however many triggers or scripts call <see cref="Spawn"/> in the
    /// same frame, only the first one spawns (the others get
    /// <see cref="AfterimageSpawnResult.AlreadySpawnedThisFrame"/>), since they would copy the same pose.</para>
    /// <para><b>Timing:</b> continuous ghosts are captured in LateUpdate, after the Animator has posed
    /// the character this frame. A <see cref="Spawn"/> call from Update captures the pose the character
    /// had at the end of the previous frame.</para>
    /// <para><b>Several renderers:</b> body, clothes, hair, armour and accessories can each be a
    /// SkinnedMeshRenderer. Put the main one in Target Renderer and the rest in Additional Renderers; every
    /// ghost then contains all of them as one logical instance (same fade, same lifetime, released together).
    /// Disabled renderers, inactive GameObjects and entries listed in Ignored Renderers are skipped at
    /// capture time. <see cref="FindUnassignedChildRenderers"/> lists candidates without assigning them, so the
    /// user can confirm the selection.</para>
    /// <para><b>Static parts (optional):</b> rigid MeshFilter + MeshRenderer parts (a sword, a helmet) go in
    /// Static Renderers. They use a separate capture path (<see cref="StaticPoseCapture"/>) that references their
    /// shared mesh instead of copying it, and join the same ghost as the skinned parts.</para>
    /// <para><b>Ownership:</b> the controller owns an <see cref="AfterimagePool"/> (ghost GameObjects,
    /// their meshes and their container) and destroys it in OnDestroy. Profiles and materials are
    /// assets owned by the user and are never modified.</para>
    /// </remarks>
    [AddComponentMenu("Caracolas Games/Afterimage FX/Afterimage Controller")]
    [DisallowMultipleComponent]
    public sealed class AfterimageController : MonoBehaviour
    {
        [SerializeField, Tooltip("Main renderer whose pose is copied into each ghost. It is also the pivot for the profile Offset and Scale.")]
        private SkinnedMeshRenderer targetRenderer;

        [SerializeField, Tooltip("Other renderers of the same character (clothes, hair, armour, accessories). Captured into the same ghost.")]
        private List<SkinnedMeshRenderer> additionalRenderers = new List<SkinnedMeshRenderer>();

        [SerializeField, Tooltip("Optional rigid parts (MeshFilter + MeshRenderer: weapons, helmets, props). Captured into the same ghost; their mesh is referenced, never copied or modified.")]
        private List<MeshRenderer> staticRenderers = new List<MeshRenderer>();

        [SerializeField, Tooltip("Renderers never captured, even if listed above, and never suggested by child discovery.")]
        private List<Renderer> ignoredRenderers = new List<Renderer>();

        [SerializeField, Tooltip("Look, timing and limits. Empty = built-in default (no material, no fade).")]
        private AfterimageProfile profile;

        [SerializeField, Range(0f, 1f), Tooltip("Multiplies the opacity of new ghosts. 0 = no ghosts are spawned.")]
        private float intensity = 1f;

        [SerializeField, Tooltip("Start playing whenever the component is enabled.")]
        private bool playOnEnable = false;

        [SerializeField, Tooltip("What Stop() does with ghosts already on screen.")]
        private AfterimageStopMode stopMode = AfterimageStopMode.LetGhostsFade;

        [SerializeField, Tooltip("Create Max Active Ghosts ghosts at startup so none is created during play.")]
        private bool prewarm = true;

        [SerializeField, Tooltip("Bake the Transform scale into the vertices instead of applying it to the ghost Transform. Leave off unless a scaled rig looks wrong.")]
        private bool bakeScaleIntoVertices = false;

        private AfterimagePool _pool;
        private AfterimageProfile _defaultProfile;
        private float _nextSpawnTime;
        private bool _warnedMissingRenderer;
        private bool _warnedMissingProfile;
        private int _lastSpawnFrame = -1;

        private static readonly ProfilerMarker s_CaptureMarker = new ProfilerMarker("AfterimageFX.Capture");
        private static readonly ProfilerMarker s_TickMarker = new ProfilerMarker("AfterimageFX.Tick");
        private readonly List<SkinnedMeshRenderer> _captureList = new List<SkinnedMeshRenderer>(8);
        private readonly List<MeshRenderer> _staticCaptureList = new List<MeshRenderer>(4);

        // ---- state -----------------------------------------------------------------

        /// <summary>True while ghosts are spawned continuously.</summary>
        public bool IsPlaying { get; private set; }

        /// <summary>True when at least one renderer (main, additional or static) is assigned and alive.</summary>
        public bool IsConfigured => targetRenderer != null || HasAny(additionalRenderers) || HasAny(staticRenderers);

        /// <summary>Result of the last <see cref="Spawn"/> (manual or continuous).</summary>
        public AfterimageSpawnResult LastSpawnResult { get; private set; } = AfterimageSpawnResult.Spawned;

        /// <summary>Capture status of the last spawn that reached the capture step.</summary>
        public CaptureStatus LastCaptureStatus { get; private set; } = CaptureStatus.Success;

        /// <summary>Opacity multiplier for new ghosts (0..1).</summary>
        public float Intensity => Mathf.Clamp01(intensity);

        /// <summary>
        /// The profile in use: the assigned one, or the built-in default when none is assigned.
        /// Never null.
        /// </summary>
        public AfterimageProfile Profile => profile != null ? profile : GetDefaultProfile();

        /// <summary>True when no profile is assigned and the built-in default is used.</summary>
        public bool UsesDefaultProfile => profile == null;

        /// <summary>Renderers captured by the last successful spawn (pieces of that ghost).</summary>
        public int LastCapturedPieceCount { get; private set; }

        /// <summary>Other renderers captured into the same ghost. Edit with <see cref="SetAdditionalRenderers"/>, <see cref="AddRenderer"/> and <see cref="RemoveRenderer"/>.</summary>
        public IReadOnlyList<SkinnedMeshRenderer> AdditionalRenderers => additionalRenderers;

        /// <summary>Renderers excluded from capture and from discovery.</summary>
        public IReadOnlyList<Renderer> IgnoredRenderers => ignoredRenderers;

        /// <summary>Static MeshRenderers captured into the same ghost. Edit with <see cref="AddStaticRenderer"/>, <see cref="RemoveStaticRenderer"/> and <see cref="SetStaticRenderers"/>.</summary>
        public IReadOnlyList<MeshRenderer> StaticRenderers => staticRenderers;

        /// <summary>Renderer copied into each ghost.</summary>
        public SkinnedMeshRenderer TargetRenderer
        {
            get => targetRenderer;
            set
            {
                targetRenderer = value;
                _warnedMissingRenderer = false;
            }
        }

        /// <summary>What <see cref="Stop()"/> does with existing ghosts.</summary>
        public AfterimageStopMode StopMode
        {
            get => stopMode;
            set => stopMode = value;
        }

        /// <summary>Number of ghosts currently on screen.</summary>
        public int ActiveGhostCount => _pool?.ActiveCount ?? 0;

        /// <summary>Pool counters for debugging.</summary>
        public AfterimagePoolStats Stats => _pool?.Stats ?? default;

        /// <summary>Ghosts successfully spawned by this controller since it was created (any source).</summary>
        public int SpawnCount { get; private set; }

        // ---- public API ------------------------------------------------------------

        /// <summary>
        /// Capture the current pose and start one ghost, whether or not the controller is playing.
        /// </summary>
        /// <returns>True if a ghost was spawned; see <see cref="LastSpawnResult"/> otherwise.</returns>
        public bool Spawn()
        {
            LastSpawnResult = SpawnInternal();
            return LastSpawnResult == AfterimageSpawnResult.Spawned;
        }

        /// <summary>
        /// Start spawning ghosts continuously at the profile's Spawn Interval. The first ghost is spawned
        /// in the next LateUpdate. Calling Play while playing does nothing.
        /// </summary>
        public void Play()
        {
            if (IsPlaying)
            {
                return;
            }

            IsPlaying = true;
            _nextSpawnTime = float.NegativeInfinity; // spawn on the next LateUpdate
        }

        /// <summary>Stop continuous spawning using the configured <see cref="StopMode"/>.</summary>
        public void Stop()
        {
            Stop(stopMode);
        }

        /// <summary>Stop continuous spawning with an explicit <paramref name="mode"/>.</summary>
        public void Stop(AfterimageStopMode mode)
        {
            IsPlaying = false;
            if (mode == AfterimageStopMode.ClearImmediately)
            {
                _pool?.ReleaseAll();
            }
        }

        /// <summary>Hide every ghost now without changing the playing state.</summary>
        public void ClearGhosts()
        {
            _pool?.ReleaseAll();
        }

        /// <summary>
        /// Set the opacity multiplier for ghosts spawned from now on (clamped to 0..1). Ghosts already
        /// on screen keep their opacity. At 0 no ghost is spawned (nothing is captured).
        /// </summary>
        public void SetIntensity(float value)
        {
            intensity = float.IsNaN(value) ? 0f : Mathf.Clamp01(value);
        }

        /// <summary>
        /// Use another profile from now on; null returns to the built-in default. Limits and saturation
        /// policy apply immediately; ghosts already on screen keep their look.
        /// </summary>
        public void SetProfile(AfterimageProfile newProfile)
        {
            profile = newProfile;
            _warnedMissingProfile = false;
            ApplyProfileLimits();
        }

        /// <summary>Replace the additional renderers (null entries and duplicates are dropped).</summary>
        public void SetAdditionalRenderers(IEnumerable<SkinnedMeshRenderer> renderers)
        {
            additionalRenderers.Clear();
            if (renderers != null)
            {
                foreach (SkinnedMeshRenderer r in renderers)
                {
                    AddRenderer(r);
                }
            }

            _warnedMissingRenderer = false;
        }

        /// <summary>
        /// Add a renderer to the ghost (as additional, or as Target Renderer when none is set).
        /// </summary>
        /// <returns>False if it is null or already assigned.</returns>
        public bool AddRenderer(SkinnedMeshRenderer renderer)
        {
            if (renderer == null || renderer == targetRenderer || additionalRenderers.Contains(renderer))
            {
                return false;
            }

            if (targetRenderer == null)
            {
                targetRenderer = renderer;
            }
            else
            {
                additionalRenderers.Add(renderer);
            }

            _warnedMissingRenderer = false;
            return true;
        }

        /// <summary>Remove a renderer from the additional list (the Target Renderer is not touched).</summary>
        public bool RemoveRenderer(SkinnedMeshRenderer renderer)
        {
            return renderer != null && additionalRenderers.Remove(renderer);
        }

        /// <summary>Exclude (<paramref name="ignored"/> true) or re-include a renderer.</summary>
        public void SetIgnored(Renderer renderer, bool ignored)
        {
            if (renderer == null)
            {
                return;
            }

            if (ignored && !ignoredRenderers.Contains(renderer))
            {
                ignoredRenderers.Add(renderer);
            }
            else if (!ignored)
            {
                ignoredRenderers.Remove(renderer);
            }
        }

        /// <summary>True when <paramref name="renderer"/> is in Ignored Renderers.</summary>
        public bool IsIgnored(Renderer renderer)
        {
            return renderer != null && ignoredRenderers.Contains(renderer);
        }

        /// <summary>
        /// List the SkinnedMeshRenderers under this GameObject that are not assigned and not ignored.
        /// Nothing is assigned: show the list to the user and pass the confirmed ones to
        /// <see cref="AddRenderer"/> or <see cref="SetAdditionalRenderers"/>.
        /// </summary>
        /// <param name="results">Cleared and filled with the candidates, in hierarchy order.</param>
        /// <param name="includeInactive">Also list renderers on inactive GameObjects.</param>
        public void FindUnassignedChildRenderers(List<SkinnedMeshRenderer> results, bool includeInactive = false)
        {
            if (results == null)
            {
                return;
            }

            GetComponentsInChildren(includeInactive, results);
            for (int i = results.Count - 1; i >= 0; i--)
            {
                SkinnedMeshRenderer r = results[i];
                if (r == targetRenderer || additionalRenderers.Contains(r) || ignoredRenderers.Contains(r))
                {
                    results.RemoveAt(i);
                }
            }
        }

        /// <summary>Replace the static renderers (null entries and duplicates are dropped).</summary>
        public void SetStaticRenderers(IEnumerable<MeshRenderer> renderers)
        {
            staticRenderers.Clear();
            if (renderers != null)
            {
                foreach (MeshRenderer r in renderers)
                {
                    AddStaticRenderer(r);
                }
            }

            _warnedMissingRenderer = false;
        }

        /// <summary>Add a static MeshRenderer part to the ghost.</summary>
        /// <returns>False if it is null or already assigned.</returns>
        public bool AddStaticRenderer(MeshRenderer renderer)
        {
            if (renderer == null || staticRenderers.Contains(renderer))
            {
                return false;
            }

            staticRenderers.Add(renderer);
            _warnedMissingRenderer = false;
            return true;
        }

        /// <summary>Remove a static MeshRenderer part.</summary>
        public bool RemoveStaticRenderer(MeshRenderer renderer)
        {
            return renderer != null && staticRenderers.Remove(renderer);
        }

        /// <summary>
        /// List the MeshRenderers (with a MeshFilter) under this GameObject that are not assigned and not
        /// ignored. Nothing is assigned: confirm the selection, then call <see cref="AddStaticRenderer"/>.
        /// </summary>
        /// <param name="results">Cleared and filled with the candidates, in hierarchy order.</param>
        /// <param name="includeInactive">Also list renderers on inactive GameObjects.</param>
        public void FindUnassignedChildStaticRenderers(List<MeshRenderer> results, bool includeInactive = false)
        {
            if (results == null)
            {
                return;
            }

            GetComponentsInChildren(includeInactive, results);
            for (int i = results.Count - 1; i >= 0; i--)
            {
                MeshRenderer r = results[i];
                if (staticRenderers.Contains(r) || ignoredRenderers.Contains(r) || !r.TryGetComponent(out MeshFilter _))
                {
                    results.RemoveAt(i);
                }
            }
        }

        // ---- Unity lifecycle -------------------------------------------------------

        private void Awake()
        {
            EnsurePool();
        }

        private void Start()
        {
            // Prewarm here, not in Awake: a controller added from code receives its profile (and its
            // limit) between AddComponent and Start. Prewarming in Awake built the default profile's
            // ghosts and trimmed them right after.
            if (prewarm && _pool != null)
            {
                _pool.Prewarm(Profile.MaxActiveGhosts);
            }
        }

        private void OnEnable()
        {
            if (playOnEnable)
            {
                Play();
            }
        }

        private void OnDisable()
        {
            IsPlaying = false;
            _pool?.ReleaseAll();
        }

        private void OnDestroy()
        {
            _pool?.Dispose();
            _pool = null;
            AfterimageObjectUtility.SafeDestroy(_defaultProfile);
            _defaultProfile = null;
        }

        private void LateUpdate()
        {
            ApplyProfileLimits();
            using (s_TickMarker.Auto())
            {
                _pool.Tick();
            }

            if (!IsPlaying)
            {
                return;
            }

            AfterimageProfile p = Profile;
            float now = p.UseUnscaledTime ? Time.unscaledTime : Time.time;
            if (now >= _nextSpawnTime)
            {
                // One ghost per frame at most: several ghosts in one frame would share the same pose.
                _nextSpawnTime = now + AfterimageQuality.ScaleInterval(p.SpawnInterval);
                if (!Spawn() && LastSpawnResult == AfterimageSpawnResult.FrameBudgetExceeded)
                {
                    _nextSpawnTime = now; // over the global budget: try again next frame
                }
            }
        }

        // ---- internals -------------------------------------------------------------

        private AfterimageSpawnResult SpawnInternal()
        {
            if (!Application.isPlaying)
            {
                return AfterimageSpawnResult.NotInPlayMode;
            }

            if (!isActiveAndEnabled)
            {
                return AfterimageSpawnResult.ControllerDisabled;
            }

            if (!IsConfigured)
            {
                if (!_warnedMissingRenderer)
                {
                    _warnedMissingRenderer = true;
                    Debug.LogWarning($"[Afterimage FX] '{name}': no Target Renderer, Additional Renderers or Static Renderers assigned; ghosts are not spawned.", this);
                }

                return AfterimageSpawnResult.NotConfigured;
            }

            if (Time.frameCount == _lastSpawnFrame)
            {
                return AfterimageSpawnResult.AlreadySpawnedThisFrame;
            }

            if (Intensity <= 0f)
            {
                return AfterimageSpawnResult.ZeroIntensity;
            }

            if (profile == null && !_warnedMissingProfile)
            {
                _warnedMissingProfile = true;
                Debug.LogWarning($"[Afterimage FX] '{name}': no Profile assigned; using the built-in default (no material, ghosts will not fade).", this);
            }

            AfterimageProfile p = Profile;
            if (p.Duration <= 0f)
            {
                return AfterimageSpawnResult.ZeroDuration;
            }

            if (!AfterimageQuality.HasCaptureBudget)
            {
                return AfterimageSpawnResult.FrameBudgetExceeded;
            }

            EnsurePool();
            ApplyProfileLimits();
            if (!_pool.TryAcquire(out AfterimageInstance ghost))
            {
                return AfterimageSpawnResult.PoolFull;
            }

            var options = new CaptureOptions(bakeScaleIntoVertices, recalculateBounds: false, allowDisabledRenderer: false);
            using (s_CaptureMarker.Auto())
            {
                LastCaptureStatus = Capture(ghost, p, options);
            }

            AfterimageQuality.RegisterCapture();
            if (LastCaptureStatus != CaptureStatus.Success)
            {
                _pool.Activate(ghost); // not playing → straight back to the pool
                return AfterimageSpawnResult.CaptureFailed;
            }

            ghost.Begin(FadeWithIntensity(p));
            _pool.Activate(ghost);
            _lastSpawnFrame = Time.frameCount;
            SpawnCount++;
            return AfterimageSpawnResult.Spawned;
        }

        private CaptureStatus Capture(AfterimageInstance ghost, AfterimageProfile p, in CaptureOptions options)
        {
            BuildCaptureList();
            AfterimagePlacement placement = p.ToPlacement();
            CaptureStatus status;

            if (_captureList.Count == 1 && _staticCaptureList.Count == 0)
            {
                // Single renderer: keep the detailed failure reason (disabled, inactive, no mesh…).
                status = ghost.CaptureFrom(_captureList[0], p.Material, options, placement);
                LastCapturedPieceCount = status == CaptureStatus.Success ? 1 : 0;
            }
            else
            {
                status = ghost.CaptureFrom(_captureList, _staticCaptureList, p.Material, options, placement, out int pieces);
                LastCapturedPieceCount = pieces;
            }

            _captureList.Clear(); // do not keep references alive between spawns
            _staticCaptureList.Clear();
            return status;
        }

        /// <summary>Target Renderer first (pivot), then the additional ones, then static parts, minus ignored entries.</summary>
        private void BuildCaptureList()
        {
            _captureList.Clear();
            if (targetRenderer != null && !ignoredRenderers.Contains(targetRenderer))
            {
                _captureList.Add(targetRenderer);
            }

            for (int i = 0; i < additionalRenderers.Count; i++)
            {
                SkinnedMeshRenderer r = additionalRenderers[i];
                if (r != null && !ignoredRenderers.Contains(r))
                {
                    _captureList.Add(r);
                }
            }

            _staticCaptureList.Clear();
            for (int i = 0; i < staticRenderers.Count; i++)
            {
                MeshRenderer r = staticRenderers[i];
                if (r != null && !ignoredRenderers.Contains(r))
                {
                    _staticCaptureList.Add(r);
                }
            }
        }

        private static bool HasAny<T>(List<T> renderers) where T : Renderer
        {
            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] != null)
                {
                    return true;
                }
            }

            return false;
        }

        private AfterimageFadeSettings FadeWithIntensity(AfterimageProfile p)
        {
            Color color = p.Color;
            color.a *= Intensity;
            return new AfterimageFadeSettings(p.Duration, p.StartOpacity, p.EndOpacity, color, p.FadeCurve, p.UseUnscaledTime);
        }

        private void EnsurePool()
        {
            if (_pool != null)
            {
                return;
            }

            AfterimageProfile p = Profile;
            _pool = new AfterimagePool(p.MaxActiveGhosts, p.SaturationPolicy, $"Afterimages ({name})"); // prewarmed in Start
        }

        private void ApplyProfileLimits()
        {
            if (_pool == null)
            {
                return;
            }

            AfterimageProfile p = Profile;
            _pool.MaxActive = p.MaxActiveGhosts;
            _pool.Policy = p.SaturationPolicy;
        }

        private AfterimageProfile GetDefaultProfile()
        {
            if (_defaultProfile == null)
            {
                _defaultProfile = ScriptableObject.CreateInstance<AfterimageProfile>();
                _defaultProfile.name = "Afterimage Default Profile (runtime)";
                _defaultProfile.hideFlags = HideFlags.DontSave;
            }

            return _defaultProfile;
        }
    }
}
