using System;
using System.Collections.Generic;

namespace CaracolasGames.AfterimageFX
{
    /// <summary>
    /// Owns the ghosts that are currently fading: advances them and hands each one to a release
    /// callback exactly once when its life ends, when <see cref="ReleaseAll"/> is called or when
    /// the set is disposed.
    /// </summary>
    /// <remarks>
    /// <para>Ownership: once added, an instance belongs to the set until it is released. The default
    /// release destroys the instance's GameObject, which also destroys its mesh. The object pool
    /// (Phase 6) will supply a release callback that returns instances to the pool instead.</para>
    /// <para>The owner (a MonoBehaviour such as the future AfterimageController) must call
    /// <see cref="Tick(float)"/> once per frame, <see cref="ReleaseAll"/> in OnDisable and
    /// <see cref="Dispose"/> in OnDestroy.</para>
    /// <para>Instances destroyed from outside (for example by a scene unload) are dropped without
    /// calling the release callback, since there is nothing left to release.</para>
    /// </remarks>
    public sealed class AfterimageActiveSet : IDisposable
    {
        private readonly List<AfterimageInstance> _active = new List<AfterimageInstance>(16);
        private readonly Action<AfterimageInstance> _release;
        private bool _disposed;

        /// <param name="release">
        /// Called once for every instance that leaves the set. Null = destroy its GameObject.
        /// The callback must not add instances back to this set.
        /// </param>
        public AfterimageActiveSet(Action<AfterimageInstance> release = null)
        {
            _release = release ?? DestroyInstance;
        }

        /// <summary>Number of ghosts currently owned.</summary>
        public int Count => _active.Count;

        /// <summary>Read-only view of the owned ghosts, oldest first.</summary>
        public IReadOnlyList<AfterimageInstance> Active => _active;

        /// <summary>
        /// Take ownership of a ghost that has already begun its fade. Ghosts that are not playing
        /// (for example duration 0) are released immediately.
        /// </summary>
        /// <exception cref="ObjectDisposedException">The set has been disposed.</exception>
        public void Add(AfterimageInstance instance)
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(AfterimageActiveSet));
            }

            if (instance == null)
            {
                return;
            }

            if (_active.Contains(instance))
            {
                return; // never own (and later release) the same ghost twice
            }

            if (!instance.IsPlaying)
            {
                _release(instance);
                return;
            }

            _active.Add(instance);
        }

        /// <summary>Drop ghosts destroyed from outside (no release callback). Returns how many were dropped.</summary>
        public int RemoveDestroyed()
        {
            return _active.RemoveAll(i => i == null);
        }

        /// <summary>True if the set currently owns <paramref name="instance"/>.</summary>
        public bool Contains(AfterimageInstance instance)
        {
            return instance != null && _active.Contains(instance);
        }

        /// <summary>
        /// Remove the oldest live ghost WITHOUT calling the release callback and hand it to the
        /// caller, who becomes its owner (used to recycle the oldest ghost when the pool is full).
        /// Ghosts destroyed from outside are skipped and dropped.
        /// </summary>
        /// <returns>False when the set holds no live ghost.</returns>
        public bool TryTakeOldest(out AfterimageInstance instance)
        {
            while (_active.Count > 0)
            {
                instance = _active[0];
                _active.RemoveAt(0); // small lists (≤ 128): the shift is cheaper than a ring buffer's complexity
                if (instance != null)
                {
                    return true;
                }
            }

            instance = null;
            return false;
        }

        /// <summary>Advance every ghost to <paramref name="now"/> and release the finished ones.</summary>
        public void Tick(float now)
        {
            TickAll(useOwnClock: false, now);
        }

        /// <summary>Advance every ghost using each one's own clock (scaled or unscaled).</summary>
        public void Tick()
        {
            TickAll(useOwnClock: true, 0f);
        }

        private void TickAll(bool useOwnClock, float now)
        {
            int write = 0;
            for (int read = 0; read < _active.Count; read++)
            {
                AfterimageInstance instance = _active[read];
                if (instance == null)
                {
                    continue; // destroyed from outside
                }

                bool alive = useOwnClock ? instance.Tick() : instance.Tick(now);
                if (alive)
                {
                    _active[write++] = instance;
                }
                else
                {
                    _release(instance);
                }
            }

            _active.RemoveRange(write, _active.Count - write);
        }

        /// <summary>Hide and release every ghost now.</summary>
        public void ReleaseAll()
        {
            // Entries are nulled before the callback runs, so an exception in one callback
            // can never cause a second release of the same ghost.
            int count = _active.Count;
            for (int i = 0; i < count; i++)
            {
                AfterimageInstance instance = _active[i];
                _active[i] = null;
                if (instance != null)
                {
                    instance.Hide();
                    _release(instance);
                }
            }

            _active.Clear();
        }

        /// <summary>Release every ghost and refuse further additions. Safe to call more than once.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            ReleaseAll();
            _disposed = true;
        }

        private static void DestroyInstance(AfterimageInstance instance)
        {
            if (instance != null)
            {
                AfterimageObjectUtility.SafeDestroy(instance.gameObject);
            }
        }
    }
}
