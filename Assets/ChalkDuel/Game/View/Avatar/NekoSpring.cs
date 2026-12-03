using System.Threading.Tasks;
using UniGLTF;
using UniGLTF.SpringBoneJobs.Blittables;
using UnityEngine;
using UniVRM10;

namespace ChalkDuel.Game.View.Avatar
{
    /// <summary>
    /// ばね骨（髪・服のゆれ）を、ゲームの時間（ゆっくり再生とヒットストップ）で動かすためのもの。
    /// UniVRM の Vrm10Runtime.Process は Time.deltaTime でばね骨を進めるので、同じ GameObject にこれを付けて
    /// ばね骨の動かし方を差しかえる（Vrm10Instance が Runtime を作るときに GetComponent で探す）。
    /// 中身は UniVRM の Vrm10FastSpringboneRuntimeStandalone。Process の時間だけを Dt にする（0 なら進めない）。
    /// </summary>
    public sealed class NekoSpringProvider : MonoBehaviour, IVrm10SpringBoneRuntimeProvider
    {
        public readonly NekoSpringRuntime Spring = new NekoSpringRuntime();

        public IVrm10SpringBoneRuntime CreateSpringBoneRuntime()
        {
            return Spring;
        }
    }

    public sealed class NekoSpringRuntime : IVrm10SpringBoneRuntime
    {
        private readonly Vrm10FastSpringboneRuntimeStandalone inner = new Vrm10FastSpringboneRuntimeStandalone();

        /// <summary>次の Process で進める秒（ゲームの時間）。0 以下なら進めない</summary>
        public float Dt;

        public Task InitializeAsync(Vrm10Instance instance, IAwaitCaller awaitCaller) { return inner.InitializeAsync(instance, awaitCaller); }
        public bool ReconstructSpringBone() { return inner.ReconstructSpringBone(); }
        public void RestoreInitialTransform() { inner.RestoreInitialTransform(); }
        public void SetJointLevel(Transform joint, BlittableJointMutable jointSettings) { inner.SetJointLevel(joint, jointSettings); }
        public void SetModelLevel(Transform modelRoot, BlittableModelLevel modelSettings) { inner.SetModelLevel(modelRoot, modelSettings); }
        public void DrawGizmos() { inner.DrawGizmos(); }
        public void Dispose() { inner.Dispose(); }

        public void Process(float deltaTime)
        {
            float dt = Mathf.Min(Dt, 0.05f);
            if (dt <= 0f) return;
            inner.Process(dt);
        }
    }
}
