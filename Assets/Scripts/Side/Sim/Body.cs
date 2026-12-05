using UnityEngine;

namespace Kfitsa3D.Side
{
    /// An axis-aligned box moving through the tile grid; x is the centre, y the feet (port of the original Body).
    public class Body
    {
        protected const float Eps = 0.001f;
        public World w;
        public float x, y, wdt, h, vx, vy;
        public bool grounded;
        public Platform on;

        public float Left => x - wdt / 2;
        public float Right => x + wdt / 2;
        public float Top => y + h;
        public bool Overlaps(Body o) => Left < o.Right && Right > o.Left && y < o.Top && Top > o.y;
        public bool Overlaps(Vector2 c, float rx, float ry) => Left < c.x + rx && Right > c.x - rx && y < c.y + ry && Top > c.y - ry;

        protected int RowLo => Mathf.FloorToInt(y + Eps);
        protected int RowHi => Mathf.FloorToInt(Top - Eps);
        protected int ColLo => Mathf.FloorToInt(Left + Eps);
        protected int ColHi => Mathf.FloorToInt(Right - Eps);

        /// True if a wall stopped the move.
        public bool MoveX(float dx)
        {
            x += dx;
            if (dx == 0) return false;
            int col = Mathf.FloorToInt(dx > 0 ? Right : Left);
            for (int r = RowLo; r <= RowHi; r++)
                if (w.Solid(col, r))
                {
                    x = dx > 0 ? col - wdt / 2 - Eps : col + 1 + wdt / 2 + Eps;
                    vx = 0;
                    return true;
                }
            return false;
        }

        public void MoveY(float dy)
        {
            y += dy;
            grounded = false; on = null;
            if (dy < 0)
            {
                var ps = w.platforms;
                for (int i = 0; i < ps.Count; i++)
                {
                    var p = ps[i];
                    if (p.magic && !w.magicOn) continue;
                    if (y - dy >= p.Top - Tune.PlatformCatch && y <= p.Top && Right > p.Left && Left < p.Right)
                    {
                        y = p.Top; vy = 0; grounded = true; on = p;
                        return;
                    }
                }
                int row = Mathf.FloorToInt(y);
                for (int c = ColLo; c <= ColHi; c++)
                    if (w.Solid(c, row))
                    {
                        Landed(c, row);
                        y = row + 1; vy = 0; grounded = true;
                        return;
                    }
            }
            else if (dy > 0)
            {
                int row = Mathf.FloorToInt(Top);
                int hit = int.MinValue, hits = 0;
                for (int c = ColLo; c <= ColHi; c++)
                    if (w.SolidFromBelow(c, row)) { hits++; hit = c; }
                if (hits > 0) HitHead(row, hits, hit);
            }
        }

        protected virtual void Landed(int c, int row) { }

        protected virtual void HitHead(int row, int hits, int col)
        {
            y = row - h - Eps;
            vy = 0;
        }

        public bool SolidAround(float x0, float x1, float y0, float y1)
        {
            for (int r = Mathf.FloorToInt(y0 + Eps); r <= Mathf.FloorToInt(y1 - Eps); r++)
                for (int c = Mathf.FloorToInt(x0 + Eps); c <= Mathf.FloorToInt(x1 - Eps); c++)
                    if (w.Solid(c, r)) return true;
            return false;
        }
    }
}
