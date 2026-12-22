using System.IO;
using System.Linq;
using Mleczarka.Characters;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Mleczarka.EditorTools
{
    /// <summary>Mieszkaniec i mieszkanka: ciało UBC (sama głowa) + strój Peasant + włosy, kontroler Mieszkaniec (kopia rolnika + rozmowa i siedzenie).</summary>
    public static partial class DemoFarmBuilder
    {
        const string UAL2 = Q + "UniversalAnimationLibrary2/UAL2_Standard.fbx";

        public static (GameObject male, GameObject female) BuildVillagerPrefabs(System.Text.StringBuilder log)
        {
            string rol = GEN + "Characters/Rolnik.controller", path = GEN + "Characters/Mieszkaniec.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(path)) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CopyAsset(rol, path);
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            var clips = new[] { UAL1, UAL2 }.SelectMany(f => AssetDatabase.LoadAllAssetsAtPath(f).OfType<AnimationClip>()).Where(c => !c.name.StartsWith("__preview")).ToList();
            AnimationClip C(string n) { var c = clips.FirstOrDefault(x => x.name == n); if (!c) log.AppendLine("brak klipu " + n); return c; }
            var sm = ctrl.layers[0].stateMachine; var loco = sm.states.Select(s => s.state).First(s => s.name == "Ruch");
            void Bool(string prm, string clip, bool idleOnly)
            {
                ctrl.AddParameter(prm, AnimatorControllerParameterType.Bool); var st = sm.AddState(prm == "Talk" ? "Rozmawia" : "Siedzi"); st.motion = C(clip);
                var a = loco.AddTransition(st); a.AddCondition(AnimatorConditionMode.If, 0, prm); if (idleOnly) a.AddCondition(AnimatorConditionMode.Less, 0.5f, "Speed"); a.hasExitTime = false; a.duration = 0.3f;
                var b = st.AddTransition(loco); b.AddCondition(AnimatorConditionMode.IfNot, 0, prm); b.hasExitTime = false; b.duration = 0.3f;
            }
            Bool("Talk", "Idle_Talking_Loop", true); Bool("Sit", "Sitting_Idle_Loop", false);
            // pozostali mieszkańcy chodzą spokojnie: spacer zamiast zwykłego chodu przy 1,3 m/s
            EditorUtility.SetDirty(ctrl); AssetDatabase.SaveAssets();
            var male = Person("Mieszkaniec", "Bodies/Superhero_Male_FullBody.fbx", "Superhero_Male_Head", "Outfits/Male_Peasant.fbx", new[] { "Hair/Hair_SimpleParted.fbx", "Hair/Eyebrows_Regular.fbx" }, ctrl, log);
            var female = Person("Mieszkanka", "Bodies/Superhero_Female_FullBody.fbx", "Superhero_Female_Head", "Outfits/Female_Peasant.fbx", new[] { "Hair/Hair_Buns.fbx", "Hair/Eyebrows_Female.fbx" }, ctrl, log);
            return (male, female);
        }

        static GameObject Person(string name, string bodyFile, string headAsset, string outfit, string[] hair, RuntimeAnimatorController ctrl, System.Text.StringBuilder log)
        {
            var body = Load(UBC + bodyFile); if (!body) { log.AppendLine("brak " + bodyFile); return null; }
            var holder = new GameObject(name); var root = (GameObject)PrefabUtility.InstantiatePrefab(body);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.name = "Model"; root.transform.SetParent(holder.transform, false); root.transform.localPosition = Vector3.zero; root.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            var bones = SkinnedPartBinder.MapBones(root.transform);
            var headMesh = AssetDatabase.LoadAssetAtPath<Mesh>(GEN + "Characters/" + headAsset + ".asset");
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (smr.sharedMaterials.Any(m => m && m.name.StartsWith("MI_Superhero"))) smr.sharedMesh = headMesh ? headMesh : HeadOnly(smr, headAsset);
            foreach (var part in new[] { OUT + outfit }.Concat(hair.Select(h => UBC + h)))
            {
                var src = Load(part); if (!src) continue; var inst = Object.Instantiate(src); int missing = 0;
                foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToList()) missing += SkinnedPartBinder.Bind(smr, root.transform, bones);
                if (missing > 0) log.AppendLine($"{Path.GetFileName(part)}: {missing} kości bez odpowiednika"); Object.DestroyImmediate(inst);
            }
            var a = root.GetComponent<Animator>(); if (!a) a = root.AddComponent<Animator>();
            a.applyRootMotion = false; a.cullingMode = AnimatorCullingMode.CullUpdateTransforms; a.runtimeAnimatorController = ctrl;
            string p = "Assets/_Mleczarka/Prefabs/World/" + name + ".prefab"; Directory.CreateDirectory(Path.GetDirectoryName(p));
            log.AppendLine($"{name}: wysokość {WorldBounds(root).size.y:0.00} m, części {root.GetComponentsInChildren<SkinnedMeshRenderer>().Length}, materiały {string.Join(", ", root.GetComponentsInChildren<Renderer>().Select(r => r.sharedMaterial ? r.sharedMaterial.name : "-").Distinct())}");
            var pf = PrefabUtility.SaveAsPrefabAsset(holder, p); Object.DestroyImmediate(holder); return pf;
        }
    }
}
