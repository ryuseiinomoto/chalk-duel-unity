namespace ChalkDuel.Core
{
    /// <summary>
    /// Core 用の小さな3次元ベクトル（UnityEngine.Vector3 のかわり）。
    /// 座標の向きは Web 版（three.js）のまま。Y が上、キャラの前は (sin yaw, 0, cos yaw)。
    /// </summary>
    public struct Vec3
    {
        public float x;
        public float y;
        public float z;

        public Vec3(float x, float y, float z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }

        public static readonly Vec3 Zero = new Vec3(0f, 0f, 0f);

        public static Vec3 operator +(Vec3 a, Vec3 b) { return new Vec3(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vec3 operator -(Vec3 a, Vec3 b) { return new Vec3(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static Vec3 operator -(Vec3 a) { return new Vec3(-a.x, -a.y, -a.z); }
        public static Vec3 operator *(Vec3 a, float k) { return new Vec3(a.x * k, a.y * k, a.z * k); }
        public static Vec3 operator *(float k, Vec3 a) { return new Vec3(a.x * k, a.y * k, a.z * k); }

        /// <summary>高さもふくめた長さ（three.js の length）</summary>
        public float Length { get { return (float)System.Math.Sqrt((double)x * x + (double)y * y + (double)z * z); } }

        /// <summary>横と奥だけの長さ（高さは見ない）</summary>
        public float LengthXZ { get { return M.Hypot(x, z); } }

        /// <summary>長さ 1 にする。長さ 0 のときは 0 のまま（three.js の normalize と同じ）</summary>
        public Vec3 Normalized()
        {
            float l = Length;
            if (l > 0f) return new Vec3(x / l, y / l, z / l);
            return Zero;
        }

        public static float Dot(Vec3 a, Vec3 b) { return a.x * b.x + a.y * b.y + a.z * b.z; }

        /// <summary>高さもふくめた距離（three.js の distanceTo）</summary>
        public static float Distance(Vec3 a, Vec3 b) { return (a - b).Length; }

        /// <summary>横と奥だけの距離（JS の dist2）</summary>
        public static float DistXZ(Vec3 a, Vec3 b) { return M.Hypot(a.x - b.x, a.z - b.z); }

        public override string ToString() { return "(" + x + ", " + y + ", " + z + ")"; }
    }

    /// <summary>画面の点（線を描くときに使う）。左上が原点、下が +y（canvas と同じ）</summary>
    public struct Vec2
    {
        public float x;
        public float y;

        public Vec2(float x, float y)
        {
            this.x = x;
            this.y = y;
        }
    }
}
