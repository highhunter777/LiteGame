using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using LiteGame.Editor.Baking.Targets;
using LiteSim.Combat.Config;
using LiteSim.Determinism;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LiteGame.Editor.Baking.Body
{
    /// <summary>
    /// 人形多胶囊受击盒可视化校准与烘焙器（寄宿在 <c>BakingToolbox</c>「人形受击盒」页）：
    /// 以 <c>HideFlags.DontSave</c> 在 Scene 临时预览角色（采样 AimIdle t=0），可视化拖拽 7 颗受击胶囊端点/半径，
    /// 支持按人形骨骼一键贴合，并导出至单一表源 <c>Luban/Data/hitbox.xlsx</c>。
    /// </summary>
    public sealed class HumanoidHitboxTuner
    {
        private const string HitboxTableRelPath = "Luban/Data/hitbox.xlsx";
        private const string HitboxBytesPath = "Assets/GameData/Config/Combat/tbhitbox.bytes";

        private sealed class EditableCapsule
        {
            public int Id;
            public string Name;
            public HitboxZone Zone;
            public Vector3 A;
            public Vector3 B;
            public float Radius;
        }

        private readonly List<EditableCapsule> _capsules = new List<EditableCapsule>();
        private int _selectedIndex;
        private bool _active;
        private GameObject _preview;
        private string _status = string.Empty;

        public void Activate()
        {
            if (_active) return;
            _active = true;
            LoadFromTableOrDefault();
            SpawnPreview();
            SceneView.duringSceneGui += OnSceneGui;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            SceneView.RepaintAll();
        }

        public void Deactivate()
        {
            if (!_active) return;
            _active = false;
            SceneView.duringSceneGui -= OnSceneGui;
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            DestroyPreview();
            SceneView.RepaintAll();
        }

        private void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
                Deactivate();
        }

        public void DrawGUI()
        {
            EditorGUILayout.HelpBox(
                "人形多胶囊受击盒校准（HideFlags.DontSave 临时预览，切页/关窗/进 Play 自动清理）。\n"
                + "坐标系：X=右、Y=上、Z=前（与 SimRaycast 局部系同口径）。导出后执行：\n"
                + "python scripts/codegen/toolbox.py luban → python scripts/codegen/toolbox.py build-hash",
                MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("重读现表")) LoadFromTableOrDefault();
                if (GUILayout.Button("按人形骨骼自动贴合")) FitFromHumanoidBones();
                if (GUILayout.Button("聚焦预览")) FramePreview();
            }

            EditorGUILayout.Space(4f);
            for (int i = 0; i < _capsules.Count; i++)
            {
                EditableCapsule cap = _capsules[i];
                bool sel = i == _selectedIndex;
                GUIStyle style = sel ? EditorStyles.boldLabel : EditorStyles.label;
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Toggle(sel, $"{cap.Id}. {cap.Name} [{cap.Zone}] r={cap.Radius:F3}", "Button", GUILayout.Height(20f)))
                    {
                        if (_selectedIndex != i)
                        {
                            _selectedIndex = i;
                            SceneView.RepaintAll();
                        }
                    }
                }
            }

            if (_selectedIndex >= 0 && _selectedIndex < _capsules.Count)
            {
                EditableCapsule cur = _capsules[_selectedIndex];
                EditorGUILayout.Space(6f);
                EditorGUILayout.LabelField($"编辑胶囊：{cur.Name}", EditorStyles.boldLabel);
                EditorGUI.BeginChangeCheck();
                cur.Zone = (HitboxZone)EditorGUILayout.EnumPopup("判定部位", cur.Zone);
                cur.A = EditorGUILayout.Vector3Field("端点 A (右/高/前)", cur.A);
                cur.B = EditorGUILayout.Vector3Field("端点 B (右/高/前)", cur.B);
                cur.Radius = EditorGUILayout.Slider("半径 (m)", cur.Radius, 0.02f, 0.35f);
                if (EditorGUI.EndChangeCheck())
                    SceneView.RepaintAll();
            }

            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("预览导出 (Dry-Run)", GUILayout.Height(26f)))
                    _status = ExportToExcel(write: false);
                if (GUILayout.Button("写入 hitbox.xlsx", GUILayout.Height(26f)))
                    _status = ExportToExcel(write: true);
            }

            if (!string.IsNullOrEmpty(_status))
                EditorGUILayout.HelpBox(_status, MessageType.None);
        }

        private void LoadFromTableOrDefault()
        {
            _capsules.Clear();
            if (File.Exists(HitboxBytesPath))
            {
                try
                {
                    var table = new cfg.TbHitbox(new Luban.ByteBuf(File.ReadAllBytes(HitboxBytesPath)));
                    foreach (cfg.Hitbox row in table.DataList)
                    {
                        _capsules.Add(new EditableCapsule
                        {
                            Id = row.Id,
                            Name = row.Name,
                            Zone = (HitboxZone)row.Zone,
                            A = new Vector3(row.Ax, row.Ay, row.Az),
                            B = new Vector3(row.Bx, row.By, row.Bz),
                            Radius = row.Radius,
                        });
                    }
                    _status = $"已从 {HitboxBytesPath} 载入 {_capsules.Count} 颗胶囊。";
                    return;
                }
                catch (Exception ex)
                {
                    _status = $"读取 {HitboxBytesPath} 失败，回落内置默认：{ex.Message}";
                }
            }

            HumanoidHitboxProfile def = HumanoidHitboxProfile.Default;
            for (int i = 0; i < def.Count; i++)
            {
                ref readonly HitboxCapsule c = ref def[i];
                _capsules.Add(new EditableCapsule
                {
                    Id = i + 1,
                    Name = c.Name,
                    Zone = c.Zone,
                    A = new Vector3(c.LocalA.X, c.LocalA.Y, c.LocalA.Z),
                    B = new Vector3(c.LocalB.X, c.LocalB.Y, c.LocalB.Z),
                    Radius = c.Radius,
                });
            }
            if (string.IsNullOrEmpty(_status))
                _status = $"已载入默认 {_capsules.Count} 颗胶囊。";
        }

        private void SpawnPreview()
        {
            DestroyPreview();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BakeTargets.PrefabPath);
            if (prefab == null) return;
            _preview = Object.Instantiate(prefab);
            _preview.name = "[HumanoidHitbox_Preview]";
            _preview.hideFlags = HideFlags.DontSave;
            _preview.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            AnimationClip clip = BakeTargets.LoadReferenceClip();
            if (clip != null)
            {
                clip.SampleAnimation(_preview, 0f);
                Physics.SyncTransforms();
            }
        }

        private void DestroyPreview()
        {
            if (_preview != null) Object.DestroyImmediate(_preview);
            _preview = null;
        }

        private void FramePreview()
        {
            if (_preview == null || SceneView.lastActiveSceneView == null) return;
            SceneView.lastActiveSceneView.LookAt(new Vector3(0f, 0.9f, 0f), Quaternion.Euler(12f, 180f, 0f), 2.2f);
        }

        private void FitFromHumanoidBones()
        {
            if (_preview == null) SpawnPreview();
            Animator anim = _preview != null ? _preview.GetComponent<Animator>() : null;
            if (anim == null || !anim.isHuman)
            {
                _status = "预览角色缺少人形 Animator，无法自动贴合。";
                return;
            }

            Vector3 Bone(HumanBodyBones b, Vector3 fallback)
            {
                Transform t = anim.GetBoneTransform(b);
                return t != null ? _preview.transform.InverseTransformPoint(t.position) : fallback;
            }

            Vector3 head = Bone(HumanBodyBones.Head, new Vector3(0f, 1.35f, 0.02f));
            Vector3 neck = Bone(HumanBodyBones.Neck, new Vector3(0f, 1.27f, 0f));
            Vector3 chest = Bone(HumanBodyBones.Chest, new Vector3(0f, 1.02f, -0.04f));
            Vector3 hips = Bone(HumanBodyBones.Hips, new Vector3(0f, 0.85f, 0f));
            Vector3 lArmA = Bone(HumanBodyBones.LeftUpperArm, new Vector3(-0.116f, 1.219f, 0.072f));
            Vector3 lArmM = Bone(HumanBodyBones.LeftLowerArm, new Vector3(-0.067f, 1.131f, 0.273f));
            Vector3 lArmB = Bone(HumanBodyBones.LeftHand, new Vector3(0.034f, 1.254f, 0.451f));
            Vector3 rArmA = Bone(HumanBodyBones.RightUpperArm, new Vector3(0.072f, 1.265f, -0.097f));
            Vector3 rArmM = Bone(HumanBodyBones.RightLowerArm, new Vector3(0.212f, 1.097f, -0.046f));
            Vector3 rArmB = Bone(HumanBodyBones.RightHand, new Vector3(0.096f, 1.220f, 0.122f));
            Vector3 lLegA = Bone(HumanBodyBones.LeftUpperLeg, new Vector3(-0.056f, 0.879f, 0.052f));
            Vector3 lLegM = Bone(HumanBodyBones.LeftLowerLeg, new Vector3(-0.062f, 0.480f, 0.258f));
            Vector3 lLegB = Bone(HumanBodyBones.LeftFoot, new Vector3(-0.249f, 0.105f, 0.150f));
            Vector3 rLegA = Bone(HumanBodyBones.RightUpperLeg, new Vector3(0.057f, 0.855f, -0.054f));
            Vector3 rLegM = Bone(HumanBodyBones.RightLowerLeg, new Vector3(0.248f, 0.452f, -0.004f));
            Vector3 rLegB = Bone(HumanBodyBones.RightFoot, new Vector3(0.256f, 0.110f, -0.270f));

            _capsules.Clear();
            _capsules.Add(new EditableCapsule { Id = 1, Name = "Head", Zone = HitboxZone.Head, A = head, B = head + new Vector3(0f, 0.13f, 0f), Radius = 0.120f });
            _capsules.Add(new EditableCapsule { Id = 2, Name = "UpperTorso", Zone = HitboxZone.Torso, A = chest, B = neck, Radius = 0.145f });
            _capsules.Add(new EditableCapsule { Id = 3, Name = "LowerTorso", Zone = HitboxZone.Torso, A = hips, B = chest, Radius = 0.140f });
            _capsules.Add(new EditableCapsule { Id = 4, Name = "LeftUpperArm", Zone = HitboxZone.Limb, A = lArmA, B = lArmM, Radius = 0.065f });
            _capsules.Add(new EditableCapsule { Id = 5, Name = "LeftForearm", Zone = HitboxZone.Limb, A = lArmM, B = lArmB, Radius = 0.060f });
            _capsules.Add(new EditableCapsule { Id = 6, Name = "RightUpperArm", Zone = HitboxZone.Limb, A = rArmA, B = rArmM, Radius = 0.065f });
            _capsules.Add(new EditableCapsule { Id = 7, Name = "RightForearm", Zone = HitboxZone.Limb, A = rArmM, B = rArmB, Radius = 0.060f });
            _capsules.Add(new EditableCapsule { Id = 8, Name = "LeftThigh", Zone = HitboxZone.Limb, A = lLegA, B = lLegM, Radius = 0.098f });
            _capsules.Add(new EditableCapsule { Id = 9, Name = "LeftCalf", Zone = HitboxZone.Limb, A = lLegM, B = lLegB, Radius = 0.078f });
            _capsules.Add(new EditableCapsule { Id = 10, Name = "RightThigh", Zone = HitboxZone.Limb, A = rLegA, B = rLegM, Radius = 0.098f });
            _capsules.Add(new EditableCapsule { Id = 11, Name = "RightCalf", Zone = HitboxZone.Limb, A = rLegM, B = rLegB, Radius = 0.078f });
            _status = "已按角色人形骨骼自动贴合 11 颗胶囊（大腿/小腿、上臂/前臂分段）。";
            SceneView.RepaintAll();
        }

        private void OnSceneGui(SceneView view)
        {
            if (!_active || _preview == null) return;
            Transform root = _preview.transform;

            for (int i = 0; i < _capsules.Count; i++)
            {
                EditableCapsule cap = _capsules[i];
                bool selected = i == _selectedIndex;
                Color color = cap.Zone switch
                {
                    HitboxZone.Head => selected ? Color.red : new Color(1f, 0.85f, 0.1f, 0.85f),
                    HitboxZone.Torso => selected ? Color.green : new Color(0.2f, 0.9f, 0.4f, 0.7f),
                    _ => selected ? Color.cyan : new Color(0.2f, 0.75f, 1f, 0.65f),
                };

                Vector3 wa = root.TransformPoint(cap.A);
                Vector3 wb = root.TransformPoint(cap.B);
                DrawWireCapsule(wa, wb, cap.Radius, color);
                Handles.Label((wa + wb) * 0.5f + Vector3.right * (cap.Radius + 0.02f), cap.Name);

                if (selected)
                {
                    EditorGUI.BeginChangeCheck();
                    Vector3 newWa = Handles.PositionHandle(wa, Quaternion.identity);
                    Vector3 newWb = Handles.PositionHandle(wb, Quaternion.identity);
                    if (EditorGUI.EndChangeCheck())
                    {
                        cap.A = root.InverseTransformPoint(newWa);
                        cap.B = root.InverseTransformPoint(newWb);
                        SceneView.RepaintAll();
                    }
                }
            }
        }

        private static void DrawWireCapsule(Vector3 a, Vector3 b, float radius, Color color)
        {
            Handles.color = color;
            Vector3 axis = b - a;
            float len = axis.magnitude;
            if (len < 1e-4f)
            {
                Handles.DrawWireDisc(a, Vector3.up, radius);
                Handles.DrawWireDisc(a, Vector3.right, radius);
                Handles.DrawWireDisc(a, Vector3.forward, radius);
                return;
            }

            Vector3 dir = axis / len;
            Vector3 ortho1 = Vector3.Cross(dir, Mathf.Abs(Vector3.Dot(dir, Vector3.up)) < 0.9f ? Vector3.up : Vector3.right).normalized;
            Vector3 ortho2 = Vector3.Cross(dir, ortho1).normalized;

            Handles.DrawWireDisc(a, dir, radius);
            Handles.DrawWireDisc(b, dir, radius);
            Handles.DrawWireArc(a, ortho1, ortho2, 180f, radius);
            Handles.DrawWireArc(a, ortho2, -ortho1, 180f, radius);
            Handles.DrawWireArc(b, ortho1, -ortho2, 180f, radius);
            Handles.DrawWireArc(b, ortho2, ortho1, 180f, radius);
            Handles.DrawLine(a + ortho1 * radius, b + ortho1 * radius);
            Handles.DrawLine(a - ortho1 * radius, b - ortho1 * radius);
            Handles.DrawLine(a + ortho2 * radius, b + ortho2 * radius);
            Handles.DrawLine(a - ortho2 * radius, b - ortho2 * radius);
        }

        private string ExportToExcel(bool write)
        {
            var inv = CultureInfo.InvariantCulture;
            var rows = new StringBuilder();
            rows.Append("[");
            for (int i = 0; i < _capsules.Count; i++)
            {
                EditableCapsule c = _capsules[i];
                if (i > 0) rows.Append(",");
                rows.AppendFormat(inv,
                    "[{0},\"{1}\",{2},{3:F4},{4:F4},{5:F4},{6:F4},{7:F4},{8:F4},{9:F4}]",
                    c.Id, c.Name.Replace("\"", ""), (int)c.Zone,
                    c.A.x, c.A.y, c.A.z, c.B.x, c.B.y, c.B.z, c.Radius);
            }
            rows.Append("]");

            if (!write)
                return $"Dry-Run 预览：将写 {_capsules.Count} 颗胶囊到 {HitboxTableRelPath}。\n下一步点击「写入 hitbox.xlsx」。";

            string script =
                "import json, openpyxl, sys\n" +
                "rows = json.loads(sys.argv[1])\n" +
                "wb = openpyxl.Workbook()\n" +
                "ws = wb.active\n" +
                "ws.title = 'hitbox'\n" +
                "ws.append(['##var','id','name','zone','ax','ay','az','bx','by','bz','radius'])\n" +
                "ws.append(['##type','int','string','int','float','float','float','float','float','float','float'])\n" +
                "ws.append(['##group','c,s','c,s','c,s','c,s','c,s','c,s','c,s','c,s','c,s','c,s'])\n" +
                "ws.append(['##','编号','部位名','判定区(0=Head,1=Torso,2=Limb)','端点A_右X','端点A_高Y','端点A_前Z','端点B_右X','端点B_高Y','端点B_前Z','半径'])\n" +
                "for r in rows: ws.append([None] + r)\n" +
                $"wb.save('{HitboxTableRelPath}')\n" +
                "print('OK')\n";

            var psi = new ProcessStartInfo("python", $"-c \"{script.Replace("\"", "\\\"")}\" \"{rows.ToString().Replace("\"", "\\\"")}\"")
            {
                WorkingDirectory = Directory.GetCurrentDirectory(),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using var proc = Process.Start(psi);
            string stdout = proc.StandardOutput.ReadToEnd();
            string stderr = proc.StandardError.ReadToEnd();
            proc.WaitForExit(10000);
            if (proc.ExitCode != 0)
                return "ABORT 写入 hitbox.xlsx 失败：" + stderr;

            return $"已写入 {_capsules.Count} 颗胶囊到 {HitboxTableRelPath}。\n下一步：python scripts/codegen/toolbox.py luban → python scripts/codegen/toolbox.py build-hash";
        }
    }
}
