// Just enough of UnityEngine for the pure simulation to compile and run under plain .NET.
using System;
namespace UnityEngine
{
    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0, 0);
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator *(Vector2 a, float k) => new Vector2(a.x * k, a.y * k);
        public float magnitude => MathF.Sqrt(x * x + y * y);
        public override string ToString() => $"({x:F2}, {y:F2})";
    }
    public static class Mathf
    {
        public const float PI = MathF.PI;
        public static float Abs(float v) => MathF.Abs(v);
        public static int Abs(int v) => Math.Abs(v);
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v;
        public static float Clamp01(float v) => Clamp(v, 0, 1);
        public static int FloorToInt(float v) => (int)MathF.Floor(v);
        public static int RoundToInt(float v) => (int)MathF.Round(v, MidpointRounding.ToEven);
        public static float InverseLerp(float a, float b, float v) => a != b ? Clamp01((v - a) / (b - a)) : 0;
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float Max(float a, float b) => a > b ? a : b;
        public static float Min(float a, float b) => a < b ? a : b;
        public static int Max(int a, int b) => a > b ? a : b;
        public static int Min(int a, int b) => a < b ? a : b;
        public static float MoveTowards(float c, float t, float d) => MathF.Abs(t - c) <= d ? t : c + MathF.Sign(t - c) * d;
        public static float Repeat(float t, float l) => Clamp(t - MathF.Floor(t / l) * l, 0, l);
        public static float Sin(float v) => MathF.Sin(v);
        public static float Cos(float v) => MathF.Cos(v);
        public static float Sign(float v) => v >= 0 ? 1 : -1;
        public static float Sqrt(float v) => MathF.Sqrt(v);
    }
    public static class Debug { public static void Log(object o) => Console.WriteLine(o); }
}
