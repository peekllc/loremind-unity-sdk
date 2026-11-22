namespace Peek.LoreMind.Audio
{
    /// <summary>
    /// Decides when to stop waiting for a runtime permission callback that may never
    /// come. On Unity 2022.3, Android's PermissionCallbacks has no
    /// PermissionRequestDismissed event (it arrived in 2023.1), so a dialog dismissed
    /// without an answer reports nothing and a plain "wait for a callback" loop never ends.
    ///
    /// The permission dialog takes the app's focus while it shows. So the wait ends:
    /// <list type="bullet">
    /// <item>a few frames after focus returns, when no callback arrived (dismissed); or</item>
    /// <item>after <see cref="NoDialogTimeoutSeconds"/> when focus was never lost (no
    /// dialog appeared at all, for example after "Don't ask again").</item>
    /// </list>
    /// The caller then reads the permission state itself. While the dialog is showing
    /// (focus lost) there is no time limit: the player may take their time.
    /// https://docs.unity3d.com/2022.3/Documentation/ScriptReference/Android.PermissionCallbacks.html
    /// https://docs.unity3d.com/ScriptReference/Android.PermissionCallbacks.html
    /// Kept free of platform APIs so it compiles everywhere.
    /// </summary>
    internal sealed class PermissionDialogWait
    {
        /// <summary>Seconds to wait for a dialog (a focus loss) before giving up.</summary>
        internal const float NoDialogTimeoutSeconds = 30f;

        /// <summary>Frames with focus back, after the dialog, before giving up on a callback.</summary>
        internal const int FocusedFramesAfterDialog = 10;

        private readonly float _startTime;
        private bool _sawFocusLoss;
        private int _focusedFramesAfterLoss;

        /// <param name="now">The current real time (for example Time.realtimeSinceStartup)</param>
        public PermissionDialogWait(float now)
        {
            _startTime = now;
        }

        /// <summary>
        /// Call once per frame while no callback has arrived. Returns true when the wait
        /// should end without one.
        /// </summary>
        /// <param name="appFocused">Application.isFocused this frame</param>
        /// <param name="now">The current real time</param>
        public bool ShouldStopWaiting(bool appFocused, float now)
        {
            if (!appFocused)
            {
                _sawFocusLoss = true;
                _focusedFramesAfterLoss = 0;
                return false;
            }

            if (_sawFocusLoss)
                return ++_focusedFramesAfterLoss > FocusedFramesAfterDialog;

            return now - _startTime > NoDialogTimeoutSeconds;
        }
    }
}
