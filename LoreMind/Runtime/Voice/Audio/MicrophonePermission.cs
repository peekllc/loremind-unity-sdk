// Compiled only where Unity's Microphone class is used (see UnityMicrophoneProvider.cs):
// voice projects (whisper.unity installed, LOREMIND_WHISPER) or projects that opt in
// with the LOREMIND_MICROPHONE scripting define. Text-only games compile without it.
#if !UNITY_WEBGL && (LOREMIND_WHISPER || LOREMIND_MICROPHONE)
using System;
using System.Collections;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace Peek.LoreMind.Audio
{
    /// <summary>
    /// Asks for microphone permission just before voice capture starts, the
    /// platforms' recommended moment.
    /// Android: https://docs.unity3d.com/ScriptReference/Android.Permission.RequestUserPermission.html
    /// iOS: https://docs.unity3d.com/ScriptReference/Application.RequestUserAuthorization.html
    /// Other platforms need no runtime request and always report granted.
    /// </summary>
    public static class MicrophonePermission
    {
        /// <summary>True when the app may record from the microphone right now.</summary>
        public static bool IsGranted
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Permission.HasUserAuthorizedPermission(Permission.Microphone);
#elif UNITY_IOS && !UNITY_EDITOR
                return Application.HasUserAuthorization(UserAuthorization.Microphone);
#else
                return true;
#endif
            }
        }

        /// <summary>
        /// Coroutine that asks the player for microphone permission when it is not
        /// granted yet, then reports the answer. Shows nothing when already granted.
        /// </summary>
        /// <param name="onResult">Called once with true when recording is allowed</param>
        public static IEnumerator Request(Action<bool> onResult)
        {
            if (onResult == null)
                throw new ArgumentNullException(nameof(onResult));

            if (IsGranted)
            {
                onResult(true);
                yield break;
            }

#if UNITY_ANDROID && !UNITY_EDITOR
            bool? granted = null;
            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ => granted = true;
            callbacks.PermissionDenied += _ => granted = false;
#if UNITY_2023_1_OR_NEWER
            callbacks.PermissionRequestDismissed += _ => granted = false;
#else
            callbacks.PermissionDeniedAndDontAskAgain += _ => granted = false;
#endif
            Permission.RequestUserPermission(Permission.Microphone, callbacks);

            // On 2022.3 a dialog dismissed without an answer raises no callback at all,
            // so the wait also ends when focus returns without one (or no dialog showed);
            // the permission state is then read directly.
            var wait = new PermissionDialogWait(Time.realtimeSinceStartup);
            while (!granted.HasValue)
            {
                if (wait.ShouldStopWaiting(Application.isFocused, Time.realtimeSinceStartup))
                {
                    granted = IsGranted;
                    break;
                }
                yield return null;
            }

            onResult(granted.Value);
#elif UNITY_IOS && !UNITY_EDITOR
            yield return Application.RequestUserAuthorization(UserAuthorization.Microphone);
            onResult(Application.HasUserAuthorization(UserAuthorization.Microphone));
#else
            onResult(true);
#endif
        }
    }
}
#endif
