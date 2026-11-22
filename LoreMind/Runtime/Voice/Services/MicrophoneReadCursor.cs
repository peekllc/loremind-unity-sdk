namespace Peek.LoreMind.Services
{
    /// <summary>
    /// Arithmetic for reading a looping microphone clip without gaps: how many whole
    /// analysis windows have been recorded since the last read, and where the next
    /// read starts.
    /// </summary>
    internal static class MicrophoneReadCursor
    {
        /// <summary>
        /// Samples recorded since <paramref name="lastReadPosition"/>, given the
        /// recorder is now at <paramref name="currentPosition"/> in a looping clip.
        /// </summary>
        public static int AvailableSamples(int lastReadPosition, int currentPosition, int clipSamples)
        {
            if (clipSamples <= 0)
                return 0;
            return ((currentPosition - lastReadPosition) % clipSamples + clipSamples) % clipSamples;
        }

        /// <summary>
        /// Whole windows of <paramref name="windowSamples"/> available to read now.
        /// </summary>
        public static int CompleteWindows(int lastReadPosition, int currentPosition, int clipSamples, int windowSamples)
        {
            if (windowSamples <= 0)
                return 0;
            return AvailableSamples(lastReadPosition, currentPosition, clipSamples) / windowSamples;
        }

        /// <summary>
        /// After a long stall (a loading hitch, the app in the background) more audio is
        /// waiting than is worth processing in one frame, and the oldest part may already
        /// be overwritten by the looping recorder. Returns the read position that keeps at
        /// most <paramref name="maxSamples"/> of the newest samples; the position is
        /// unchanged when less is waiting.
        /// </summary>
        public static int SkipStale(int lastReadPosition, int currentPosition, int clipSamples, int maxSamples)
        {
            if (clipSamples <= 0 || maxSamples <= 0)
                return lastReadPosition;
            if (AvailableSamples(lastReadPosition, currentPosition, clipSamples) <= maxSamples)
                return lastReadPosition;
            return ((currentPosition - maxSamples) % clipSamples + clipSamples) % clipSamples;
        }

        /// <summary>
        /// Most samples read in one frame: two seconds of audio, and never more than half
        /// the looping clip (the recorder keeps writing the other half).
        /// </summary>
        public static int MaxCatchUpSamples(int clipSamples, int frequency)
        {
            return System.Math.Max(0, System.Math.Min(clipSamples / 2, frequency * 2));
        }

        /// <summary>
        /// The read position after reading <paramref name="samples"/> samples, wrapping around the clip.
        /// </summary>
        public static int Advance(int position, int samples, int clipSamples)
        {
            if (clipSamples <= 0)
                return 0;
            return (position + samples) % clipSamples;
        }
    }
}
