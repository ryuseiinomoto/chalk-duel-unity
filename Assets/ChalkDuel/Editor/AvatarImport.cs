using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ChalkDuel.EditorTools
{
    /// <summary>
    /// スキン「ねこ耳パーカー」のモデル（Art/Avatar/Resources/Avatar/girl.vrm。UniVRM の ScriptedImporter が prefab にする）。
    ///
    /// 読みこみの失敗を自動で直す：
    /// まっさらな Library で開くと、MToon10（URP）のシェーダーより先に girl.vrm が読みこまれることがあり、
    /// UniVRM の Shader.Find が null を返して「ArgumentNullException: Shader」で読みこみに失敗する（2026-12-03 に起きた）。
    /// - 読みこんだあと（OnPostprocessAllAssets）と、スクリプトを読み直したあと（InitializeOnLoad）：
    ///   girl.vrm がこわれていて（prefab がない・材質のシェーダーがない）、シェーダーはもうあるなら、1回だけ読み直す
    /// - アプリを作る前（IPreprocessBuildWithReport）：こわれていたら読み直し、それでもだめならビルドを止める
    ///
    /// 2026-12-03 に、Library のないコピーで確かめた：1回目は失敗し、OnPostprocessAllAssets が読み直して直った（broken=False）。
    /// （読みこむ前に DependsOnArtifact でシェーダーへの依存を登録する方法は、UniVRM がシェーダーを Shader.Find で探すため
    /// 「使われていない依存」として登録されず、効かなかった）
    ///
    /// バッチ: Unity -batchmode -projectPath . -executeMethod ChalkDuel.EditorTools.AvatarImport.Run -quit
    /// （読み直して、骨・材質・表情などを Console に出す）
    /// </summary>
    public static class AvatarImport
    {
        public const string VrmPath = "Assets/ChalkDuel/Art/Avatar/Resources/Avatar/girl.vrm";
        public const string ShaderName = "VRM10/Universal Render Pipeline/MToon10";
        public const string ShaderPath = "Packages/com.vrmc.vrm/MToon10/Shaders/vrmc_materials_mtoon_urp.shader";
        private const string RetryKey = "ChalkDuel.AvatarImport.Retry";
        private const int MaxRetry = 2;

        [MenuItem("ChalkDuel/開発/ねこ耳のモデルを読み直す")]
        public static void Run()
        {
            AssetDatabase.ImportAsset(VrmPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            Dump();
        }

        /// <summary>girl.vrm がこわれているか（ファイルはあるのに prefab がない、または材質のシェーダーがない）</summary>
        public static bool Broken()
        {
            if (string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(VrmPath))) return false; // ファイルがない（ほかの原因。ここでは直さない）
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(VrmPath);
            if (go == null) return true;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null || m.shader == null || !m.shader.isSupported || m.shader.name == "Hidden/InternalErrorShader") return true;
                }
            }
            return false;
        }

        /// <summary>こわれていて、シェーダーがもうあるなら読み直す（1回の起動で MaxRetry 回まで）。読み直したら true</summary>
        public static bool RepairIfNeeded(string why)
        {
            if (!Broken()) return false;
            if (Shader.Find(ShaderName) == null) return false; // まだシェーダーがない。できたら依存で読み直される
            int n = SessionState.GetInt(RetryKey, 0);
            if (n >= MaxRetry) return false;
            SessionState.SetInt(RetryKey, n + 1);
            Debug.Log("[ChalkDuel] girl.vrm の読みこみに失敗していたので、読み直す（" + why + "）");
            AssetDatabase.ImportAsset(VrmPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            if (Broken()) Debug.LogWarning("[ChalkDuel] girl.vrm を読み直したが、まだこわれている");
            return true;
        }

        /// <summary>骨・材質・表情・ばね骨を Console に出す（調べる用）</summary>
        public static void Dump()
        {
            GameObject main = AssetDatabase.LoadAssetAtPath<GameObject>(VrmPath);
            Debug.Log("[ChalkDuel] girl.vrm: main=" + (main != null ? main.name : "null") + " broken=" + Broken());
            if (main == null) return;
            var sb = new StringBuilder();
            Animator an = main.GetComponent<Animator>();
            var hum = main.GetComponent<UniHumanoid.Humanoid>();
            sb.AppendLine("animator=" + (an != null) + " humanoid=" + (hum != null));
            if (hum != null)
            {
                for (int i = 0; i < (int)HumanBodyBones.LastBone; i++)
                {
                    Transform t = hum.GetBoneTransform((HumanBodyBones)i);
                    if (t == null) continue;
                    Vector3 p = main.transform.InverseTransformPoint(t.position);
                    sb.AppendLine("  bone " + (HumanBodyBones)i + " " + t.name + " pos=" + p.ToString("F4") + " rot=" + t.rotation.eulerAngles.ToString("F1"));
                }
            }
            foreach (SkinnedMeshRenderer r in main.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                sb.AppendLine("smr " + r.name + " bones=" + r.bones.Length + " root=" + (r.rootBone != null ? r.rootBone.name : "-") + " bounds=" + r.localBounds);
                Mesh mesh = r.sharedMesh;
                if (mesh != null)
                {
                    sb.Append("  blend " + mesh.blendShapeCount + ":");
                    for (int i = 0; i < mesh.blendShapeCount; i++) sb.Append(" " + mesh.GetBlendShapeName(i));
                    sb.AppendLine();
                }
                foreach (Material m in r.sharedMaterials)
                {
                    if (m == null) { sb.AppendLine("  mat null"); continue; }
                    sb.Append("  mat " + m.name + " q=" + m.renderQueue + " kw=" + string.Join(",", m.shaderKeywords));
                    Shader s = m.shader;
                    for (int i = 0; i < s.GetPropertyCount(); i++)
                    {
                        string pn = s.GetPropertyName(i);
                        switch (s.GetPropertyType(i))
                        {
                            case UnityEngine.Rendering.ShaderPropertyType.Color: sb.Append(" " + pn + "=" + m.GetColor(pn)); break;
                            case UnityEngine.Rendering.ShaderPropertyType.Float:
                            case UnityEngine.Rendering.ShaderPropertyType.Range: sb.Append(" " + pn + "=" + m.GetFloat(pn).ToString("0.###")); break;
                            case UnityEngine.Rendering.ShaderPropertyType.Texture:
                                Texture tx = m.GetTexture(pn);
                                if (tx != null) sb.Append(" " + pn + "=" + tx.name + "(" + tx.width + "x" + tx.height + ")");
                                break;
                        }
                    }
                    sb.AppendLine();
                }
            }
            var vi = main.GetComponent<UniVRM10.Vrm10Instance>();
            if (vi != null)
            {
                sb.AppendLine("springs=" + vi.SpringBone.Springs.Count + " colliderGroups=" + vi.SpringBone.ColliderGroups.Count);
                foreach (var sp in vi.SpringBone.Springs) sb.AppendLine("  spring " + sp.Name + " joints=" + sp.Joints.Count + " groups=" + sp.ColliderGroups.Count + " first=" + (sp.Joints.Count > 0 && sp.Joints[0] != null ? sp.Joints[0].name : "-"));
                if (vi.Vrm != null)
                {
                    foreach (var c in vi.Vrm.Expression.Clips) sb.AppendLine("  expr " + c.Preset + " " + (c.Clip != null ? c.Clip.name : "null") + " binds=" + (c.Clip != null ? c.Clip.MorphTargetBindings.Length : 0));
                }
            }
            sb.AppendLine("constraints=" + main.GetComponentsInChildren<UniVRM10.IVrm10Constraint>(true).Length);
            Debug.Log("[ChalkDuel] girl.vrm dump\n" + sb);
        }
    }

    /// <summary>girl.vrm を読みこんだあと（AvatarImport を見てな）</summary>
    public sealed class AvatarImportGuard : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            bool touch = false;
            foreach (string p in imported)
            {
                if (p == AvatarImport.VrmPath || p == AvatarImport.ShaderPath || p.EndsWith(".shader")) { touch = true; break; }
            }
            if (!touch) return;
            AvatarImport.RepairIfNeeded("読みこみのあと");
        }
    }

    /// <summary>スクリプトを読み直したあとに1回確かめる</summary>
    [InitializeOnLoad]
    internal static class AvatarImportCheckOnLoad
    {
        static AvatarImportCheckOnLoad()
        {
            EditorApplication.delayCall += () => AvatarImport.RepairIfNeeded("起動のあと");
        }
    }

    /// <summary>アプリを作る前に、モデルがこわれていないか確かめる（こわれたままだと、アプリではねこ耳パーカーがチョーク人形になる）</summary>
    internal sealed class AvatarImportBuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder { get { return 0; } }

        public void OnPreprocessBuild(BuildReport report)
        {
            AvatarImport.RepairIfNeeded("アプリを作る前");
            if (AvatarImport.Broken()) throw new BuildFailedException("[ChalkDuel] girl.vrm の読みこみに失敗している（ChalkDuel > 開発 > ねこ耳のモデルを読み直す）");
        }
    }
}
