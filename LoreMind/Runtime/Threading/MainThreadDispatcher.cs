using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using Peek.LoreMind.Core;

namespace Peek.LoreMind.Threading
{
    /// <summary>
    /// Runs code on Unity's main thread from any thread.
    ///
    /// The main thread and its <see cref="SynchronizationContext"/> are captured when
    /// the runtime starts (before any scene loads), so a call from a worker thread is
    /// posted to the main thread without creating anything from that worker thread.
    /// <see cref="RunOnMainThreadAsync(Action)"/> creates no GameObject. The component
    /// remains for existing code that uses <see cref="Instance"/>.
    /// https://docs.unity3d.com/ScriptReference/RuntimeInitializeOnLoadMethodAttribute.html
    /// </summary>
    public class MainThreadDispatcher : MonoBehaviour
    {
        private static int _mainThreadId = -1;
        private static SynchronizationContext _mainContext;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void CaptureMainThread()
        {
            _mainThreadId = Thread.CurrentThread.ManagedThreadId;
            _mainContext = SynchronizationContext.Current;
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        private static void CaptureEditorMainThread()
        {
            CaptureMainThread();
        }
#endif

        /// <summary>
        /// True when called on Unity's main thread.
        /// </summary>
        public static bool IsMainThread =>
            _mainThreadId >= 0 && Thread.CurrentThread.ManagedThreadId == _mainThreadId;

        private static MainThreadDispatcher _instance;

        /// <summary>
        /// A dispatcher component on a hidden object that is kept across scene loads, for
        /// existing code that uses it (for example to start coroutines). Created on first
        /// use; call it from the main thread. <see cref="RunOnMainThreadAsync(Action)"/>
        /// does not need it.
        /// </summary>
        [Obsolete("MainThreadDispatcher no longer uses a scene object; call RunOnMainThreadAsync directly.")]
        public static MainThreadDispatcher Instance
        {
            get
            {
                if (_instance != null)
                    return _instance;

                var go = new GameObject(nameof(MainThreadDispatcher));
                if (Application.isPlaying)
                {
                    go.hideFlags = HideFlags.HideInHierarchy;
                    DontDestroyOnLoad(go);
                }
                else
                {
                    // Edit mode: never saved into the open scene
                    go.hideFlags = HideFlags.HideAndDontSave;
                }

                _instance = go.AddComponent<MainThreadDispatcher>();
                return _instance;
            }
        }

        private void Awake()
        {
            // A dispatcher placed in a scene by older code becomes the shared instance
            if (_instance == null)
                _instance = this;
        }

        private void OnDestroy()
        {
            if (_instance == this)
                _instance = null;
        }

        /// <summary>
        /// Runs <paramref name="action"/> on the main thread: immediately when already
        /// on it, otherwise posted to the main thread's SynchronizationContext.
        /// </summary>
        public static Task RunOnMainThreadAsync(Action action)
        {
            if (action == null)
                throw new ArgumentNullException(nameof(action));

            return RunOnMainThreadAsync(() =>
            {
                action();
                return true;
            });
        }

        /// <summary>
        /// Runs <paramref name="function"/> on the main thread and returns its result.
        /// </summary>
        public static Task<T> RunOnMainThreadAsync<T>(Func<T> function)
        {
            if (function == null)
                throw new ArgumentNullException(nameof(function));

            if (IsMainThread || _mainContext == null)
            {
                if (!IsMainThread)
                {
                    LoreMindLogger.LogError(LogCategory.Services,
                        "MainThreadDispatcher: the main thread has not been captured yet; running on the calling thread.");
                }

                try
                {
                    return Task.FromResult(function());
                }
                catch (Exception e)
                {
                    return Task.FromException<T>(e);
                }
            }

            var tcs = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
            _mainContext.Post(_ =>
            {
                try
                {
                    tcs.SetResult(function());
                }
                catch (Exception e)
                {
                    LoreMindLogger.LogError(LogCategory.Services, $"Error in MainThreadDispatcher: {e.Message}");
                    tcs.SetException(e);
                }
            }, null);
            return tcs.Task;
        }
    }
}
