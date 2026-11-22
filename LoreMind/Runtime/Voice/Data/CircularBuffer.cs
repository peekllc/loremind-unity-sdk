using System;

namespace Peek.LoreMind.Data
{
    /// <summary>
    /// Efficient circular buffer implementation for audio samples
    /// </summary>
    public class CircularBuffer
    {
        private readonly float[] _buffer;
        private int _writePosition;
        private int _count;

        public CircularBuffer(int capacity)
        {
            _buffer = new float[capacity];
            _writePosition = 0;
            _count = 0;
        }

        public void Write(float sample)
        {
            _buffer[_writePosition] = sample;
            _writePosition = (_writePosition + 1) % _buffer.Length;
            _count = Math.Min(_count + 1, _buffer.Length);
        }

        public float[] GetLatest(int count)
        {
            count = Math.Min(count, _count);
            float[] result = new float[count];

            int startPos = (_writePosition - count + _buffer.Length) % _buffer.Length;
            for (int i = 0; i < count; i++)
            {
                result[i] = _buffer[(startPos + i) % _buffer.Length];
            }

            return result;
        }

        public void Clear()
        {
            _writePosition = 0;
            _count = 0;
        }

        public int Count => _count;
    }
}
