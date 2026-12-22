using System;

namespace Cuidacoches.Gameplay.Parking
{
    public sealed class WindshieldDirtGrid
    {
        private readonly int _cols;
        private readonly int _rows;
        private readonly float[] _cells;
        private readonly float _initialTotal;

        public float CleanRatio { get; private set; }
        public bool IsCleanComplete => CleanRatio >= 0.80f;

        public WindshieldDirtGrid(int cols = 8, int rows = 4, float initialDirt = 1f)
        {
            _cols = Math.Max(1, cols);
            _rows = Math.Max(1, rows);
            float safeInit = Math.Max(0.1f, Math.Min(1f, initialDirt));
            _cells = new float[_cols * _rows];
            for (int i = 0; i < _cells.Length; i++) _cells[i] = safeInit;
            _initialTotal = _cells.Length * safeInit;
            CleanRatio = 0f;
        }

        public void CleanAt(float u, float v, float radius, float strength)
        {
            if (radius <= 0f || strength <= 0f) return;
            float rSq = radius * radius;
            float remaining = 0f;

            for (int r = 0; r < _rows; r++)
            {
                float cy = (r + 0.5f) / _rows;
                float dy = cy - v;
                for (int c = 0; c < _cols; c++)
                {
                    int idx = r * _cols + c;
                    float cx = (c + 0.5f) / _cols;
                    float dx = cx - u;
                    float dSq = dx * dx + dy * dy;
                    if (dSq <= rSq && _cells[idx] > 0f)
                    {
                        float falloff = 1f - (float)Math.Sqrt(dSq) / radius;
                        _cells[idx] = Math.Max(0f, _cells[idx] - strength * Math.Max(0.35f, falloff));
                    }
                    remaining += _cells[idx];
                }
            }

            CleanRatio = Math.Max(0f, Math.Min(1f, 1f - remaining / _initialTotal));
        }
    }
}
