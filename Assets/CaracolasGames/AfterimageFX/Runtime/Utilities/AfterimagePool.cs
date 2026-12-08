using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>Debug counters of an <see cref="AfterimagePool"/>.</summary>
    public struct AfterimagePoolStats
    {
        /// <summary>Ghosts currently fading.</summary>
        public int Active;

        /// <summary>Hidden ghosts waiting to be reused.</summary>
        public int Inactive;

        /// <summary>Ghost GameObjects created since the pool was made (each owns one mesh).</summary>
        public int Created;

        /// <summary>Ghost GameObjects destroyed by the pool.</summary>
        public int Destroyed;

        /// <summary>Times the oldest active ghost was cut short and reused (RecycleOldest).</summary>
        public int Recycled;

        /// <summary>Requests dropped because the pool was full (DiscardNew).</summary>
        public int Discarded;
    }

    /// <summary>
    /// Reuses <see cref="AfterimageInstance"/> ghosts for one character and enforces the maximum
    /// number alive at once, so spawning creates no GameObjects or meshes once warmed up.
    /// </summary>
    /// <remarks>
    /// <para><b>Usage per spawn:</b> <see cref="TryAcquire"/> → capture and <c>Begin</c> on the
    /// instance → <see cref="Activate"/>. <see cref="Activate"/> also accepts ghosts whose capture or
    /// Begin failed and simply returns them to the pool. The owner calls <see cref="Tick()"/> every
    /// frame, <see cref="ReleaseAll"/> in OnDisable and <see cref="Dispose"/> in OnDestroy.</para>
    /// <para><b>Mesh safety:</b> every instance owns one mesh for its whole life. A ghost is only
    /// reused after it has been hidden and removed from the active set, so two visible ghosts can
    /// never share a mesh.</para>
    /// <para><b>Bounded size:</b> active + inactive ghosts never exceed <see cref="MaxActive"/>
    /// (plus at most the ghosts acquired and not yet activated in the same frame). Extra ghosts are
    /// destroyed when the limit shrinks.</para>
    /// <para><b>Hierarchy and scenes:</b> ghosts live under a container GameObject at the scene root
    /// (never under the character, or they would follow it). Unloading the container's scene destroys
    /// the ghosts and their meshes; the pool notices the destroyed objects and starts over with a new
    /// container on the next request.</para>
    /// </remarks>
    public sealed class AfterimagePool : IDisposable
    {
        private readonly List<AfterimageInstance> _inactive;
        private readonly AfterimageActiveSet _active;
        private readonly string _containerName;
        private Transform _container;
        private int _maxActive;
        private AfterimagePoolStats _stats;
        private bool _disposed;

        /// <param name="maxActive">Maximum ghosts alive at once (at least 1).</param>
        /// <param name="policy">Behaviour when full.</param>
        /// <param name="containerName">Name of the GameObject that holds the ghosts.</param>
        public AfterimagePool(int maxActive, AfterimageSaturationPolicy policy, string containerName = "Afterimages")
        {
            _maxActive = Mathf.Max(1, maxActive);
            Policy = policy;
            _containerName = string.IsNullOrEmpty(containerName) ? "Afterimages" : containerName;
            _inactive = new List<AfterimageInstance>(_maxActive);
            _active = new AfterimageActiveSet(ReturnToPool);
        }

        /// <summary>Behaviour when a ghost is requested while the pool is full.</summary>
        public AfterimageSaturationPolicy Policy { get; set; }

        /// <summary>
        /// Maximum ghosts alive at once (at least 1). Lowering it releases the oldest active ghosts
        /// and destroys surplus inactive ones immediately.
        /// </summary>
        public int MaxActive
        {
            get => _maxActive;
            set
            {
                int clamped = Mathf.Max(1, value);
                if (clamped == _maxActive)
                {
                    return;
                }

                _maxActive = clamped;
                EnforceLimit();
            }
        }

        /// <summary>Ghosts currently fading.</summary>
        public int ActiveCount => _active.Count;

        /// <summary>Hidden ghosts ready for reuse.</summary>
        public int InactiveCount => _inactive.Count;

        /// <summary>Snapshot of the debug counters.</summary>
        public AfterimagePoolStats Stats
        {
            get
            {
                AfterimagePoolStats s = _stats;
                s.Active = _active.Count;
                s.Inactive = _inactive.Count;
                return s;
            }
        }

        /// <summary>Read-only view of the fading ghosts, oldest first.</summary>
        public IReadOnlyList<AfterimageInstance> Active => _active.Active;

        /// <summary>The container GameObject's Transform (created on demand).</summary>
        public Transform Container
        {
            get
            {
                if (_container == null)
                {
                    var go = new GameObject(_containerName);
                    if (!Application.isPlaying)
                    {
                        go.hideFlags = HideFlags.DontSave;
                    }

                    _container = go.transform;
                }

                return _container;
            }
        }

        /// <summary>
        /// Get a hidden ghost to capture into. The caller owns it until it is passed to
        /// <see cref="Activate"/>, which must happen in the same frame.
        /// </summary>
        /// <returns>False when the pool is full and the policy is <see cref="AfterimageSaturationPolicy.DiscardNew"/>.</returns>
        /// <exception cref="ObjectDisposedException">The pool has been disposed.</exception>
        public bool TryAcquire(out AfterimageInstance instance)
        {
            ThrowIfDisposed();
            PurgeDestroyed();

            if (_active.Count >= _maxActive)
            {
                if (Policy == AfterimageSaturationPolicy.DiscardNew || !_active.TryTakeOldest(out instance))
                {
                    _stats.Discarded++;
                    instance = null;
                    return false;
                }

                instance.Hide();
                _stats.Recycled++;
                return true;
            }

            instance = PopInactive() ?? CreateInstance();
            return true;
        }

        /// <summary>
        /// Hand an acquired ghost back. If it is playing it joins the active set; otherwise
        /// (failed capture, zero duration) it goes straight back to the pool.
        /// </summary>
        public void Activate(AfterimageInstance instance)
        {
            if (instance == null)
            {
                return;
            }

            if (_disposed)
            {
                DestroyInstance(instance);
                return;
            }

            _active.Add(instance); // calls ReturnToPool when the ghost is not playing
        }

        /// <summary>Make sure up to <paramref name="count"/> ghosts exist (capped at <see cref="MaxActive"/>), to avoid creating them mid-game.</summary>
        public void Prewarm(int count)
        {
            ThrowIfDisposed();
            PurgeDestroyed();
            int target = Mathf.Min(count, _maxActive) - _active.Count;
            while (_inactive.Count < target)
            {
                _inactive.Add(CreateInstance());
            }
        }

        /// <summary>Advance the fades with each ghost's own clock and recycle the finished ones.</summary>
        public void Tick()
        {
            if (!_disposed)
            {
                _active.Tick();
            }
        }

        /// <summary>Advance the fades to <paramref name="now"/> and recycle the finished ones.</summary>
        public void Tick(float now)
        {
            if (!_disposed)
            {
                _active.Tick(now);
            }
        }

        /// <summary>Hide every active ghost now and keep them for reuse.</summary>
        public void ReleaseAll()
        {
            _active.ReleaseAll();
        }

        /// <summary>Destroy every ghost (active and inactive) and the container. The pool stays usable.</summary>
        public void Clear()
        {
            bool wasDisposed = _disposed;
            _disposed = true; // makes ReturnToPool destroy instead of keep
            _active.ReleaseAll();
            DestroyInactive();
            _disposed = wasDisposed;

            if (_container != null)
            {
                AfterimageObjectUtility.SafeDestroy(_container.gameObject);
            }

            _container = null;
        }

        /// <summary>Destroy every ghost and the container; further requests throw. Safe to call twice.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            Clear();
            _disposed = true;
            _active.Dispose();
        }

        private void ReturnToPool(AfterimageInstance instance)
        {
            if (instance == null)
            {
                return;
            }

            instance.Hide();
            if (_disposed || _inactive.Contains(instance))
            {
                if (_disposed)
                {
                    DestroyInstance(instance);
                }

                return;
            }

            // Moving a ghost from active (or acquired) to inactive never grows the pool, so no limit
            // check is needed here. Do NOT compare against _active.Count: during Tick/ReleaseAll the
            // active set still counts the ghosts being released. Shrinking is handled by EnforceLimit.
            _inactive.Add(instance);
        }

        private void EnforceLimit()
        {
            while (_active.Count > _maxActive && _active.TryTakeOldest(out AfterimageInstance oldest))
            {
                ReturnToPool(oldest);
            }

            while (_inactive.Count > 0 && _active.Count + _inactive.Count > _maxActive)
            {
                AfterimageInstance surplus = _inactive[_inactive.Count - 1];
                _inactive.RemoveAt(_inactive.Count - 1);
                DestroyInstance(surplus);
            }
        }

        private AfterimageInstance PopInactive()
        {
            int last = _inactive.Count - 1;
            if (last < 0)
            {
                return null;
            }

            AfterimageInstance instance = _inactive[last];
            _inactive.RemoveAt(last);
            return instance;
        }

        private AfterimageInstance CreateInstance()
        {
            AfterimageInstance instance = AfterimageInstance.Create($"Afterimage {_stats.Created}");
            instance.transform.SetParent(Container, false);
            _stats.Created++;
            return instance;
        }

        private void DestroyInstance(AfterimageInstance instance)
        {
            if (instance == null)
            {
                return;
            }

            AfterimageObjectUtility.SafeDestroy(instance.gameObject);
            _stats.Destroyed++;
        }

        private void DestroyInactive()
        {
            for (int i = 0; i < _inactive.Count; i++)
            {
                DestroyInstance(_inactive[i]);
            }

            _inactive.Clear();
        }

        private void PurgeDestroyed()
        {
            // Ghosts destroyed from outside (scene unload, user code). Unity's == null detects them.
            _inactive.RemoveAll(i => i == null);
            _active.RemoveDestroyed();
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(AfterimagePool));
            }
        }
    }
}
