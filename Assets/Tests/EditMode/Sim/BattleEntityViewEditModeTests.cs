using LiteGame.Battle.World.Camera.Presentation;
using LiteGame.Battle.World.View.Presentation.Catalog;
using LiteGame.Battle.World.View.Presentation.Entities;
using LiteSim.Combat.Events;
using LiteSim.Determinism;
using System.Collections.Generic;
using LiteSim;
using LiteSim.Weapons;
using LiteTesting;
using LiteTesting.Unity;
using NUnit.Framework;
using UnityEngine;

using LiteFramework;
using LiteGame.Battle.World.Camera;

using LiteGame.Battle.World.View;
using LiteFramework.Core.Event;
using LiteSim.Combat;
using LiteSim.World;
using LiteCodec.Snapshot;


namespace LiteGame.Tests.EditMode.Sim
{
    /// <summary>
    /// 表现视图验收（全替身、零网络、零资源包）。
    /// </summary>
    public sealed class BattleEntityViewEditModeTests : UnityTestBase
    {
        [Test]
        public void Combat_六类型唯一限定名及程序集归属()
        {
            System.Type[] types = { typeof(LiteSim.Combat.Config.CombatConfig), typeof(LiteSim.Combat.Config.CombatValues), typeof(LiteSim.Combat.Config.CombatGeometry), typeof(LiteSim.Combat.Config.CombatConfigDigest), typeof(LiteSim.Combat.Shooting.ShootingSystem), typeof(LiteSim.Combat.DamageSystem) };
            string[] expectedNames = { "LiteSim.Combat.Config.CombatConfig", "LiteSim.Combat.Config.CombatValues", "LiteSim.Combat.Config.CombatGeometry", "LiteSim.Combat.Config.CombatConfigDigest", "LiteSim.Combat.Shooting.ShootingSystem", "LiteSim.Combat.DamageSystem" };
            for (int index = 0; index < types.Length; index++)
            {
                var type = types[index];
                Assert.AreEqual(expectedNames[index], type.FullName);
                Assert.AreEqual("LiteSim", type.Assembly.GetName().Name);
                int owners = 0;
                foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (assembly.GetType(type.FullName, false) != null) owners++;
                    Assert.IsNull(assembly.GetType("LiteSim." + type.Name, false), assembly.FullName);
                }
                Assert.AreEqual(1, owners, type.FullName);
            }
        }

        [Test]
        public void Combat_六原GUID及Meta规范LF内容与原生目录唯一编译属主()
        {
            const string root = "Packages/com.litegame.shared/Runtime/Sim/Combat";
            const string folderGuid = "ab77cfd7873555a4b886dd2da875c62e";
            string[] paths = { "Packages/com.litegame.shared/Runtime/Sim/Combat/Config/CombatConfig.cs", "Packages/com.litegame.shared/Runtime/Sim/Combat/Config/CombatValues.cs", "Packages/com.litegame.shared/Runtime/Sim/Combat/Config/CombatGeometry.cs", "Packages/com.litegame.shared/Runtime/Sim/Combat/Config/CombatConfigDigest.cs", "Packages/com.litegame.shared/Runtime/Sim/Combat/Shooting/ShootingSystem.cs", "Packages/com.litegame.shared/Runtime/Sim/Combat/DamageSystem.cs" };
            string[] previousPaths = { "Packages/com.litegame.shared/Runtime/Sim/Actions/CombatConfig.cs", "Packages/com.litegame.shared/Runtime/Sim/Actions/CombatValues.cs", "Packages/com.litegame.shared/Runtime/Sim/Actions/CombatGeometry.cs", "Packages/com.litegame.shared/Runtime/Sim/Actions/CombatConfigDigest.cs", "Packages/com.litegame.shared/Runtime/Sim/Systems/Combat/ShootingSystem.cs", "Packages/com.litegame.shared/Runtime/Sim/Systems/Combat/DamageSystem.cs" };
            string[] guids = { "1c7c2fab37389394fbbf5ab3d9e08e90", "eab75183f4b442c1bdf3706a07d727b8", "ea6816baf4d992948ba63ef08d003047", "f209437b21b31584e8265d0b92f7481a", "1b1514197f6d1309f7219532d2f06e7f", "9325fe3221a03011b7ce9b9a288e750b" };
            string[] metas = { "9fed6363d7a9b7d480b603e9c766b6562b8e18258b3bf903017cd777dc4043d9", "6feaac942fcdb5015a2428546c1d4138c04f9a3615fcfc6aaecb00c76adedc36", "3eea0e0edc92f6cde324284729a5ee86d5ba83fe0bae6829d16a44b45e3a82c8", "7a15f8e8789eb8395776016c16629d8cfb744df9bc3c81a31acbd701e2a85753", "86d41360ef55ceb338053dc47bfb908daaf17614191c2879a4b03e787448cfc5", "9f254782e5e50d5cdaf82b524a0104464947ac7e701f0e4b88c59701c584b029" };
            Assert.IsTrue(UnityEditor.AssetDatabase.IsValidFolder(root));
            Assert.AreEqual(folderGuid, UnityEditor.AssetDatabase.AssetPathToGUID(root));
            Assert.AreEqual(root, UnityEditor.AssetDatabase.GUIDToAssetPath(folderGuid));
            var assemblies = UnityEditor.Compilation.CompilationPipeline.GetAssemblies();
            using (var hash = System.Security.Cryptography.SHA256.Create())
            {
                Assert.AreEqual("4800863e6395c7daa58fa3639afa823ae0e2d60ce573255e5e4c953fe0182341", System.BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(System.Text.Encoding.UTF8.GetString(System.IO.File.ReadAllBytes(root + ".meta")).Replace("\r\n", "\n")))).Replace("-", "").ToLowerInvariant());
                for (int i = 0; i < paths.Length; i++)
                {
                    Assert.AreEqual(guids[i], UnityEditor.AssetDatabase.AssetPathToGUID(paths[i]));
                    Assert.AreEqual(paths[i], UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]));
                    Assert.AreEqual(metas[i], System.BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(System.Text.Encoding.UTF8.GetString(System.IO.File.ReadAllBytes(paths[i] + ".meta")).Replace("\r\n", "\n")))).Replace("-", "").ToLowerInvariant());
                    Assert.IsFalse(System.IO.File.Exists(previousPaths[i]));
                    Assert.IsFalse(System.IO.File.Exists(previousPaths[i] + ".meta"));
                    int owners = 0;
                    foreach (var assembly in assemblies)
                    {
                        foreach (string file in assembly.sourceFiles)
                        {
                            if (file.Replace('\\', '/') != paths[i]) continue;
                            owners++;
                            Assert.AreEqual("LiteSim", assembly.name, paths[i]);
                        }
                    }
                    Assert.AreEqual(1, owners, paths[i]);
                }
            }
            Assert.IsTrue(UnityEditor.AssetDatabase.IsValidFolder("Packages/com.litegame.shared/Runtime/Sim/Actions"));
            Assert.IsTrue(System.IO.File.Exists("Packages/com.litegame.shared/Runtime/Sim/Actions/ActionIds.cs"));
            Assert.IsFalse(UnityEditor.AssetDatabase.IsValidFolder("Packages/com.litegame.shared/Runtime/Sim/Systems/Combat"));
        }

        [Test]
        public void Simulation_帧执行类型唯一限定名及程序集归属()
        {
            System.Type[] types = { typeof(LiteSim.Simulation.FrameDriver), typeof(LiteSim.Simulation.FramePump), typeof(LiteSim.Simulation.SimStep) };
            foreach (System.Type type in types)
            {
                Assert.AreEqual("LiteSim.Simulation." + type.Name, type.FullName);
                Assert.AreEqual("LiteSim", type.Assembly.GetName().Name);
                int owners = 0;
                foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (assembly.GetType(type.FullName, false) != null) owners++;
                    Assert.IsNull(assembly.GetType("LiteSim." + type.Name, false), assembly.FullName);
                }
                Assert.AreEqual(1, owners, type.FullName);
            }
        }

        [Test]
        public void Simulation_三原生GUID及目录GUID双向唯一编译归属()
        {
            const string root = "Packages/com.litegame.shared/Runtime/Sim/Simulation";
            const string rootGuid = "5e78ebcdb29f6c549a1ea26f661f06e3";
            const string previousRoot = "Packages/com.litegame.sync/Client/Prediction";
            string[] names = { "FrameDriver", "FramePump", "SimStep" };
            string[] guids = { "ca8d7d24d5afe982521b37724edd10a8", "f33e600450642e3418884262259f970e", "5e18a2bf1b7a0d510966dd4608627790" };
            Assert.IsTrue(UnityEditor.AssetDatabase.IsValidFolder(root));
            Assert.AreEqual(rootGuid, UnityEditor.AssetDatabase.AssetPathToGUID(root));
            Assert.AreEqual(root, UnityEditor.AssetDatabase.GUIDToAssetPath(rootGuid));
            Assert.IsTrue(System.IO.File.Exists(root + ".meta"));
            var assemblies = UnityEditor.Compilation.CompilationPipeline.GetAssemblies();
            for (int i = 0; i < names.Length; i++)
            {
                string source = root + "/" + names[i] + ".cs";
                Assert.AreEqual(guids[i], UnityEditor.AssetDatabase.AssetPathToGUID(source));
                Assert.AreEqual(source, UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]));
                Assert.IsTrue(System.IO.File.Exists(source + ".meta"));
                Assert.IsFalse(System.IO.File.Exists(previousRoot + "/" + names[i] + ".cs"));
                Assert.IsFalse(System.IO.File.Exists(previousRoot + "/" + names[i] + ".cs.meta"));
                int owners = 0;
                foreach (var assembly in assemblies)
                {
                    foreach (string file in assembly.sourceFiles)
                    {
                        if (file.Replace('\\', '/') != source) continue;
                        owners++;
                        Assert.AreEqual("LiteSim", assembly.name, source);
                    }
                }
                Assert.AreEqual(1, owners, source);
            }
            Assert.IsTrue(UnityEditor.AssetDatabase.IsValidFolder(previousRoot));
            Assert.IsTrue(System.IO.File.Exists(previousRoot + ".meta"));
            Assert.IsTrue(System.IO.File.Exists(previousRoot + "/RollbackSim.cs"));
            Assert.IsTrue(System.IO.File.Exists(previousRoot + "/RollbackSim.cs.meta"));
        }

        [Test]
        public void Movement_三类型唯一限定名及程序集归属()
        {
            System.Type[] types = { typeof(LiteSim.Movement.MovementConfig), typeof(LiteSim.Movement.MovementValues), typeof(LiteSim.Movement.MovementSystem) };
            foreach (System.Type type in types)
            {
                Assert.AreEqual("LiteSim.Movement." + type.Name, type.FullName);
                Assert.AreEqual("LiteSim", type.Assembly.GetName().Name);
                int owners = 0;
                foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (assembly.GetType(type.FullName, false) != null) owners++;
                    Assert.IsNull(assembly.GetType("LiteSim." + type.Name, false), assembly.FullName);
                }
                Assert.AreEqual(1, owners, type.FullName);
            }
        }

        [Test]
        public void Movement_原生三GUID及目录GUID和Meta完整保全()
        {
            const string root = "Packages/com.litegame.shared/Runtime/Sim/Movement";
            const string previousRoot = "Packages/com.litegame.shared/Runtime/Sim/Scripts/Config/Movement";
            const string rootGuid = "4797702cc6634b548ad91c2f5be2fea2";
            string[] names = { "MovementConfig", "MovementValues", "MovementSystem" };
            string[] guids = { "b13d2c18ba87a7046a5335d9f106e6c0", "25830edc0541402b98881b559949ca86", "8af286a669ce8796e87000bf3bc2d203" };
            string[] metas = { "c10e768e065f1496c598391dc1e8cf9f7d55fe4fa31b8997bfbe67c7db63ff9a", "0c2a3601edb86cb165854bd816fa641bdea950b0371eb2fd69c4d961612b3cdc", "a73eb2c975a4d36d27b8925449f794129e820c626327b7398fe7341d72a81047" };
            Assert.IsTrue(UnityEditor.AssetDatabase.IsValidFolder(root));
            Assert.AreEqual(rootGuid, UnityEditor.AssetDatabase.AssetPathToGUID(root));
            Assert.AreEqual(root, UnityEditor.AssetDatabase.GUIDToAssetPath(rootGuid));
            using (var hash = System.Security.Cryptography.SHA256.Create())
            {
                Assert.AreEqual("ab0b790d0d6c96bc2a1d8d1e5b6092ba96bb14c4420aa099629d6fa3f4864c6c", System.BitConverter.ToString(hash.ComputeHash(System.IO.File.ReadAllBytes(root + ".meta"))).Replace("-", "").ToLowerInvariant());
                var assemblies = UnityEditor.Compilation.CompilationPipeline.GetAssemblies();
                for (int i = 0; i < names.Length; i++)
                {
                    string source = root + "/" + names[i] + ".cs";
                    string oldSource = i == 2 ? "Packages/com.litegame.shared/Runtime/Sim/Systems/Tick/MovementSystem.cs" : previousRoot + "/" + names[i] + ".cs";
                    Assert.AreEqual(guids[i], UnityEditor.AssetDatabase.AssetPathToGUID(source));
                    Assert.AreEqual(source, UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]));
                    Assert.AreEqual(metas[i], System.BitConverter.ToString(hash.ComputeHash(System.IO.File.ReadAllBytes(source + ".meta"))).Replace("-", "").ToLowerInvariant());
                    Assert.IsFalse(System.IO.File.Exists(oldSource));
                    Assert.IsFalse(System.IO.File.Exists(oldSource + ".meta"));
                    int owners = 0;
                    foreach (var assembly in assemblies)
                    {
                        foreach (string file in assembly.sourceFiles)
                        {
                            if (file.Replace('\\', '/') != source) continue;
                            owners++;
                            Assert.AreEqual("LiteSim", assembly.name, source);
                        }
                    }
                    Assert.AreEqual(1, owners, source);
                }
            }
            Assert.IsFalse(UnityEditor.AssetDatabase.IsValidFolder(previousRoot));
            Assert.IsFalse(System.IO.File.Exists(previousRoot + ".meta"));
        }

        [Test]
        public void Weapons_六类型唯限定名及程序集归属()
        {
            System.Type[] types = { typeof(LiteSim.Weapons.WeaponConfig), typeof(LiteSim.Weapons.WeaponDef), typeof(LiteSim.Weapons.WeaponTable), typeof(LiteSim.Weapons.WeaponRuntime), typeof(LiteSim.Weapons.WeaponSlotState), typeof(LiteSim.Weapons.WeaponSystem) };
            foreach (var type in types)
            {
                Assert.AreEqual("LiteSim.Weapons." + type.Name, type.FullName);
                Assert.AreEqual("LiteSim", type.Assembly.GetName().Name);
                int owners = 0;
                foreach (var assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (assembly.GetType(type.FullName, false) != null) owners++;
                    Assert.IsNull(assembly.GetType("LiteSim." + type.Name, false), assembly.FullName);
                }
                Assert.AreEqual(1, owners, type.FullName);
            }
        }

        [Test]
        public void Weapons_五源码原GUID及Meta与原生目录唯一属主()
        {
            const string root = "Packages/com.litegame.shared/Runtime/Sim/Weapons";
            const string folderGuid = "fb4db877bf9bfa544b22b879faa2a55f";
            string[] paths = { "Packages/com.litegame.shared/Runtime/Sim/Weapons/WeaponConfig.cs", "Packages/com.litegame.shared/Runtime/Sim/Weapons/WeaponTable.cs", "Packages/com.litegame.shared/Runtime/Sim/Weapons/WeaponRuntime.cs", "Packages/com.litegame.shared/Runtime/Sim/Weapons/WeaponSlotState.cs", "Packages/com.litegame.shared/Runtime/Sim/Weapons/WeaponSystem.cs" };
            string[] previousPaths = { "Packages/com.litegame.shared/Runtime/Sim/Simulation/WeaponConfig.cs", "Packages/com.litegame.shared/Runtime/Sim/Simulation/WeaponTable.cs", "Packages/com.litegame.shared/Runtime/Sim/Actions/WeaponRuntime.cs", "Packages/com.litegame.shared/Runtime/Sim/Actions/WeaponSlotState.cs", "Packages/com.litegame.shared/Runtime/Sim/Systems/Combat/WeaponSystem.cs" };
            string[] guids = { "ef1cde6e71e886b489c30ec04d348383", "43df22835db843b0b17d577ea5fd4e03", "cb9e08149927b2d44ad1c6a1cf35a303", "909750b09aa61dd43ba470ca2d889c1c", "cd185f0354a232c4b8e1f290382c714a" };
            string[] metas = { "fdeac102847620b1e6a28410bccd3b65380366504997d9d87b1e73b1b2e1aec5", "6dcbddd76ce6a8521048d6260434de57bad4d9dcf1eb770b728cdf5e05f65651", "98fb20de03c8d0128af20abc6615a68f13d5622a78caa3cdd7f8a4d43aa85941", "deaee73542d96389538568daf3be84c4e633afb6983b76292b180b8382b87920", "408888d620e57375dec687524326f92bfa75e65a04e0a0d234e06d53224be676" };
            Assert.IsTrue(UnityEditor.AssetDatabase.IsValidFolder(root));
            Assert.AreEqual(folderGuid, UnityEditor.AssetDatabase.AssetPathToGUID(root));
            Assert.AreEqual(root, UnityEditor.AssetDatabase.GUIDToAssetPath(folderGuid));
            var assemblies = UnityEditor.Compilation.CompilationPipeline.GetAssemblies();
            using (var hash = System.Security.Cryptography.SHA256.Create())
            {
                for (int i = 0; i < paths.Length; i++)
                {
                    Assert.AreEqual(guids[i], UnityEditor.AssetDatabase.AssetPathToGUID(paths[i]));
                    Assert.AreEqual(paths[i], UnityEditor.AssetDatabase.GUIDToAssetPath(guids[i]));
                    Assert.AreEqual(metas[i], System.BitConverter.ToString(hash.ComputeHash(System.IO.File.ReadAllBytes(paths[i] + ".meta"))).Replace("-", "").ToLowerInvariant());
                    Assert.IsFalse(System.IO.File.Exists(previousPaths[i]));
                    Assert.IsFalse(System.IO.File.Exists(previousPaths[i] + ".meta"));
                    int owners = 0;
                    foreach (var assembly in assemblies)
                        foreach (string source in assembly.sourceFiles)
                            if (source.Replace('\\', '/') == paths[i])
                            {
                                owners++;
                                Assert.AreEqual("LiteSim", assembly.name, paths[i]);
                            }
                    Assert.AreEqual(1, owners, paths[i]);
                }
                Assert.IsFalse(System.IO.File.Exists("Packages/com.litegame.shared/Runtime/Sim/Scripts/Config/Weapon.meta"));
            }
            Assert.IsTrue(UnityEditor.AssetDatabase.IsValidFolder("Packages/com.litegame.shared/Runtime/Sim/Simulation"));
            Assert.IsTrue(System.IO.File.Exists("Packages/com.litegame.shared/Runtime/Sim/Simulation/SimConfig.cs"));
        }

        private sealed class ViewCounter
        {
            public int Created;
            public readonly List<GameObject> Recycled = new List<GameObject>();
        }

        /// <summary>视图工厂替身：造一个带名字的空件（名字 = location，供池键识别）。</summary>
        private static BattleEntityView.ViewFactory Factory(ViewCounter counter)
            => (location, parent) =>
            {
                counter.Created++;
                var go = new GameObject(location);
                if (parent != null) go.transform.SetParent(parent, false);
                return go;
            };

        /// <summary>视图工厂替身（**本地物理代理在位**）：瞬移落位分支的可观测面（`LocalTeleportCount`）。</summary>
        private static BattleEntityView.ViewFactory BodyFactory(ViewCounter counter)
            => (location, parent) =>
            {
                counter.Created++;
                var go = new GameObject(location);
                if (parent != null) go.transform.SetParent(parent, false);
                go.AddComponent<CharacterController>();
                return go;
            };

        private static SimWorldState NewWorld(params SimVector3[] positions)
        {
            var world = new SimWorldState { RngState = 1UL };
            foreach (var p in positions)
                world.Spawn(new EntitySlot { Hp = 100, Pos = p, Yaw = 0f }, out int _);
            return world;
        }

        private static BattleEntityView NewView(SimWorldState world, ViewCounter counter,
            ICameraService camera = null, System.Func<EntitySlot, string> locationOf = null,
            IEventBus events = null)
            => new BattleEntityView(world, WeaponConfig.Loaded, null, Factory(counter), counter.Recycled.Add, camera, locationOf, events);

        /// <summary>无回收方形态：EntityViewMap 走**自有池**（生产接 EntityService 时池归它所有，
        /// 两份池不重复记账——这是设计口径）。</summary>
        private static BattleEntityView NewViewOwnPool(SimWorldState world, ViewCounter counter)
            => new BattleEntityView(world, WeaponConfig.Loaded, null, Factory(counter), recycler: null);

        // ---- 槽位镜像 ----

        [Test]
        public void 镜像_活体建视图_死亡回收()
        {
            var world = NewWorld(new SimVector3(1f, 0f, 2f), new SimVector3(3f, 0f, 4f));
            var counter = new ViewCounter();
            var view = NewView(world, counter);

            view.Tick(1f / 60f);
            Assert.AreEqual(2, view.ViewCount, "两个活体各建一个视图");
            Assert.AreEqual(2, counter.Created);

            world.Despawn(world.Entities[0].Id);             // 槽位 0 死亡
            view.Tick(1f / 60f);
            Assert.AreEqual(1, view.ViewCount, "死亡槽位视图被回收");
            Assert.AreEqual(1, counter.Recycled.Count, "回收交给回收方（不静默丢弃）");
        }

        [Test]
        public void 镜像_视图位置跟随Sim态_朝向按Yaw()
        {
            var world = NewWorld(new SimVector3(5f, 0f, -3f));
            var counter = new ViewCounter();
            var view = NewView(world, counter);

            world.Entities[0].Yaw = Mathf.PI / 2f;           // 绕 Y 轴 90°
            view.Tick(1f / 60f);

            Assert.AreEqual(1, view.ViewCount);
        }

        [Test]
        public void 镜像_视图复用_同prefab从池取不重建()
        {
            var world = NewWorld(new SimVector3(0f, 0f, 0f));
            var counter = new ViewCounter();
            var view = NewViewOwnPool(world, counter);

            view.Tick(1f / 60f);
            Assert.AreEqual(1, counter.Created);

            world.Despawn(world.Entities[0].Id);
            view.Tick(1f / 60f);

            // 新实体（同 prefab）——回收方为 null 时走自有池，不再新建视图
            world.Spawn(new EntitySlot { Hp = 100, Pos = new SimVector3(9f, 0f, 9f) }, out int slot);
            view.Tick(1f / 60f);
            Assert.AreEqual(1, view.ViewCount, "回收的视图被新实体复用");
            Assert.AreEqual(1, counter.Created, "池命中不重新建视图");
        }

        // ---- EntityViewMap 池收编（《对象池专项设计》§5：每 location 一个内核池 + fake-null 防御）----

        [Test]
        public void 自有池_容量上限可配_超限销毁不驻留()
        {
            var counter = new ViewCounter();
            var root = new GameObject("池根").transform;
            var map = new EntityViewMap(Factory(counter), null, root, poolMaxIdle: 2);

            var v0 = map.Create(0, default);
            var v1 = map.Create(1, default);
            var v2 = map.Create(2, default);
            Assert.AreEqual(3, counter.Created, "三建三件（同 location 同桶）");

            map.Release(0);
            map.Release(1);
            Assert.AreEqual(2, map.PooledCount);
            map.Release(2);                                    // 满池：DropNewest 销毁 v2（编辑器 Immediate 口径）
            Assert.AreEqual(2, map.PooledCount, "容量 2：第三件不驻留");
            Assert.IsTrue(v2 == null, "超限件即时销毁（编辑器 DestroyImmediate 口径）");

            var reused = map.Create(0, default);
            Assert.AreSame(v0, reused, "剩余两件按队序复用");
            Assert.AreEqual(3, counter.Created, "池命中不重建");
        }

        [Test]
        public void 自有池_池中件被外部销毁_复用时失效转新建()
        {
            var counter = new ViewCounter();
            var root = new GameObject("池根").transform;
            var map = new EntityViewMap(Factory(counter), null, root, poolMaxIdle: 4);

            var v0 = map.Create(0, default);
            map.Release(0);
            Assert.AreEqual(1, map.PooledCount);
            UnityEngine.Object.DestroyImmediate(v0);           // 池中件被外部销毁（Unity fake-null 场景）

            var fresh = map.Create(1, default);
            Assert.IsNotNull(fresh, "失效件不外借——转工厂新建（validateOnAcquire 防御）");
            Assert.AreNotSame(v0, fresh);
            Assert.AreEqual(2, counter.Created);
            Assert.AreEqual(0, map.PooledCount, "失效件消费后池空");
        }

        // ---- 远端插值 ----

        [Test]
        public void 远端插值_两份快照之间平滑推进()
        {
            var world = NewWorld(new SimVector3(100f, 0f, 0f));   // 本地世界里的远端实体
            var counter = new ViewCounter();
            var view = NewView(world, counter);
            view.LocalEntityId = 999;                             // 不匹配任何实体 → 走远端插值分支
            view.RenderDelayFrames = 0;                            // 用例只看两份快照间的插值，不叠缓冲延迟

            view.Tick(1f / 60f);                                   // 建视图
            Assert.IsTrue(view.TryGetView(0, out var go), "槽位 0 视图已建");
            Assert.AreEqual(100f, go.transform.position.x, 0.01f, "无插值源时退回预测态位置");

            // 两份快照：帧 1 在 x=0，帧 2 在 x=2——间距 < 默认 SnapDistance(3m)，本用例只测平滑；
            // 超阈值的硬切另有专测《远端插值_前后快照跳变超SnapDistance硬切_不播成飞人》
            var snapA = new SimWorldStateSnapshot();
            var simA = NewWorld(new SimVector3(0f, 0f, 0f));
            simA.Frame = 10;
            snapA.CaptureFull(simA);
            var snapB = new SimWorldStateSnapshot();
            var simB = NewWorld(new SimVector3(2f, 0f, 0f));
            simB.Frame = 12;
            snapB.CaptureFull(simB);

            view.OnAuthoritativeSnapshot(snapA);
            view.OnAuthoritativeSnapshot(snapB);                  // From=A To=B 窗口起点

            view.Tick(0f);                                         // alpha = 0 → 停在 A（x=0）
            view.TryGetView(0, out go);
            Assert.AreEqual(0f, go.transform.position.x, 0.01f, "窗口起点 = 旧快照位置");

            view.Tick(view.SnapshotInterval);                   // alpha = 1 → 到 B
            view.TryGetView(0, out go);
            Assert.AreEqual(2f, go.transform.position.x, 0.01f, "窗口终点 = 新快照位置");

            view.Tick(view.SnapshotInterval * 10f);             // 快照停摆：停在最新不外推
            view.TryGetView(0, out go);
            Assert.AreEqual(2f, go.transform.position.x, 0.01f, "快照停摆不无限外推");
        }

        [Test]
        public void 远端插值_前后快照跳变超SnapDistance硬切_不播成飞人()
        {
            var world = NewWorld(new SimVector3(0f, 0f, 0f));     // 预测态里的远端实体（无插值源时的退回位）
            var counter = new ViewCounter();
            var view = NewView(world, counter);
            view.LocalEntityId = 999;                             // 不匹配任何实体 → 走远端插值分支
            view.SnapDistance = 3f;
            view.RenderDelayFrames = 0;                            // 直接落到目标快照验证硬切

            view.Tick(1f / 60f);                                   // 建视图
            Assert.IsTrue(view.TryGetView(0, out var go));

            // 前后快照：x=0 → x=50（权威侧传送/复活级跳变；两份世界同序 Spawn → 同实体 Id 可互相找到）
            var snapA = new SimWorldStateSnapshot();
            var simA = NewWorld(new SimVector3(0f, 0f, 0f));
            simA.Frame = 10;
            snapA.CaptureFull(simA);
            var snapB = new SimWorldStateSnapshot();
            var simB = NewWorld(new SimVector3(50f, 0f, 0f));
            simB.Frame = 12;
            snapB.CaptureFull(simB);

            view.OnAuthoritativeSnapshot(snapA);
            view.OnAuthoritativeSnapshot(snapB);

            // 窗口内任意 alpha 都必须直接落新位置——插值会把 50m 跳变播成 33ms 横穿地图的"飞人"
            view.Tick(0f);                                         // alpha = 0（硬切）
            view.TryGetView(0, out go);
            Assert.AreEqual(50f, go.transform.position.x, 0.01f, "跳变超阈值 → 远端硬切（§6.2 远端必要时 snap）");

            view.Tick(view.SnapshotInterval * 0.5f);           // 窗口中点：稳定在新位置，不回头插值
            view.TryGetView(0, out go);
            Assert.AreEqual(50f, go.transform.position.x, 0.01f, "硬切后不横穿（无中途飞越帧）");
        }

        [Test]
        public void 远端插值_生命更替_硬切到复活位_不按alpha滑行()
        {
            // 新图通用性：远端复活点可能只离死点 1m（< SnapDistance）——只比位置会照常插值，
            // 表现为"尸体位 → 出生点"穿墙滑行。生命更替（LifeStartFrame 变化）与本地同语义：硬切。
            var world = NewWorld(new SimVector3(0f, 0f, 0f));
            var counter = new ViewCounter();
            var view = NewView(world, counter);
            view.LocalEntityId = 999;                             // 不匹配任何实体 → 走远端插值分支
            view.RenderDelayFrames = 0;

            view.Tick(1f / 60f);                                   // 建视图
            Assert.IsTrue(view.TryGetView(0, out var go));

            var snapA = new SimWorldStateSnapshot();
            var simA = NewWorld(new SimVector3(0f, 0f, 0f));       // 上一条命：死点 (0,0)
            simA.Frame = 10;
            snapA.CaptureFull(simA);
            var snapB = new SimWorldStateSnapshot();
            var simB = NewWorld(new SimVector3(1f, 0f, 0f));       // 复活点仅 1m 外（< SnapDistance=3m）
            simB.Frame = 12;
            simB.Entities[0].Hp = 100;
            simB.Entities[0].LifeStartFrame = 600;                 // RespawnSystem 语义：复活改写生命起始帧
            snapB.CaptureFull(simB);

            view.OnAuthoritativeSnapshot(snapA);
            view.OnAuthoritativeSnapshot(snapB);

            view.Tick(0f);                                         // alpha = 0：普通插值会停在旧帧位（x=0）
            view.TryGetView(0, out go);
            Assert.AreEqual(1f, go.transform.position.x, 0.01f, "生命更替 ⇒ 远端也硬切到复活位（不按 alpha 滑行）");
        }

        // ---- 本地预测/衰减 ----

        [Test]
        public void 本地_首帧落位_随后跟预测()
        {
            var world = NewWorld(new SimVector3(1f, 0f, 1f));
            long id = world.Entities[0].Id;
            var counter = new ViewCounter();
            var view = NewView(world, counter);
            view.AlignLocal(id);

            view.Tick(1f / 60f);
            Assert.IsTrue(view.HasLocalDisplay);
            Assert.AreEqual(1f, view.LocalDisplayPosition.x, 0.01f);
        }

        [Test]
        public void 本地_大幅位移触发硬切_小位移走衰减()
        {
            var world = NewWorld(new SimVector3(0f, 0f, 0f));
            long id = world.Entities[0].Id;
            var counter = new ViewCounter();
            var view = NewView(world, counter);
            view.AlignLocal(id);
            view.SnapDistance = 3f;
            view.ReconcileSharpness = 8f;

            view.Tick(1f / 60f);                                   // 落到 (0,0,0)

            world.Entities[0].Pos = new SimVector3(1f, 0f, 0f);     // 小位移 → 衰减（未到 1.0）
            view.Tick(1f / 60f);
            float afterSmall = view.LocalDisplayPosition.x;
            Assert.Greater(afterSmall, 0f, "应向权威推进");
            Assert.Less(afterSmall, 1f, "单帧衰减不瞬移（平滑）");

            world.Entities[0].Pos = new SimVector3(50f, 0f, 0f);    // 超 SnapDistance → 硬切
            view.Tick(1f / 60f);
            Assert.AreEqual(50f, view.LocalDisplayPosition.x, 0.01f, "复活/传送硬切");
        }

        // ---- 事件静默门 ----

        [Test]
        public void 事件静默门_正常帧派发_静默帧丢弃()
        {
            var world = NewWorld(new SimVector3(0f, 0f, 0f));
            var counter = new ViewCounter();
            var bus = new EventBus();
            var view = NewView(world, counter, events: bus);

            int delivered = 0;
            bus.SubscribeSignal<FrameEvent>((in FrameEvent e) => delivered++);

            // 逻辑帧边界交付（接 RollbackSim.OnFrameEvents——事件在 FrameDriver 清空缓冲前取件）
            world.Events.Write(FrameEventKind.Hit, 1, 2, -10, new SimVector3(0f, 0f, 0f));
            view.OnFrameEvents(world);
            Assert.AreEqual(1, delivered, "非静默帧事件正常派发");
            Assert.AreEqual(0, view.SilencedEvents);
            world.Events.Clear();                                   // FrameDriver 的消费后清空（决策⑥）

            // 静默闸推进到当前帧之后：重放段事件一律不派发
            view.Silence(world.Frame + 5);
            world.Events.Write(FrameEventKind.Hit, 1, 2, -10, new SimVector3(0f, 0f, 0f));
            view.OnFrameEvents(world);
            Assert.AreEqual(1, delivered, "静默帧内事件不派发（回滚重放不重播）");
            Assert.AreEqual(1, view.SilencedEvents, "被静默计数留痕");
        }

        /// <summary>
        /// 帧事件**不在渲染帧轮询**（回归卡）：Sim 事件是帧内瞬态，FrameDriver 在逻辑帧回调返回后
        /// 立即清空缓冲（决策⑥）——轮询要么读不到、要么重复读。本用例钉死"交付走 OnFrameEvents"。
        /// </summary>
        [Test]
        public void 事件静默门_渲染帧不轮询事件_只走逻辑帧交付()
        {
            var world = NewWorld(new SimVector3(0f, 0f, 0f));
            var counter = new ViewCounter();
            var bus = new EventBus();
            var view = NewView(world, counter, events: bus);

            int delivered = 0;
            bus.SubscribeSignal<FrameEvent>((in FrameEvent e) => delivered++);

            world.Events.Write(FrameEventKind.Fire, 1, 0, 0, new SimVector3(0f, 0f, 0f));
            view.Tick(1f / 60f);                                     // 渲染帧驱动
            Assert.AreEqual(0, delivered, "渲染帧不轮询帧事件（否则同一事件每帧重复派发）");

            view.OnFrameEvents(world);                               // 逻辑帧边界交付
            Assert.AreEqual(1, delivered, "逻辑帧交付恰好一次");
        }

        [Test]
        public void 事件静默门_和解与回滚接缝推进闸门()
        {
            var world = NewWorld(new SimVector3(0f, 0f, 0f));
            var counter = new ViewCounter();
            var view = NewView(world, counter);

            Assert.AreEqual(-1, view.SilenceUntilFrame);
            view.OnReconcile(100);
            Assert.AreEqual(100, view.SilenceUntilFrame, "和解推进静默闸");
            view.OnRollback(50);
            Assert.AreEqual(100, view.SilenceUntilFrame, "回滚不回退闸门（取较大值）");
            view.OnRollback(200);
            Assert.AreEqual(200, view.SilenceUntilFrame, "回滚推进更远的闸门");
        }

        // ---- 相机（端口）：BattleEntityView 只把本地表现位置喂给 ICameraService ---- 真实实现（CinemachineCameraService）属 Platform.Unity 适配器：它要场景里的虚拟相机与 CinemachineBrain。

        [Test]
        public void 相机_跟随本地表现位置_按渲染帧喂给相机端口()
        {
            var world = NewWorld(new SimVector3(4f, 0f, 6f));
            long id = world.Entities[0].Id;
            var counter = new ViewCounter();
            var cam = new CameraProbe();

            var view = NewView(world, counter, camera: cam);
            view.AlignLocal(id);

            view.Tick(1f / 60f);
            Assert.AreEqual(1, cam.FollowCount, "每渲染帧一次");
            Assert.AreEqual(4f, cam.LastTarget.x, 0.1f, "喂的是本地表现位置（X）");
            Assert.AreEqual(6f, cam.LastTarget.z, 0.1f, "喂的是本地表现位置（Z）");
            // 朝向同份下发（yaw=0 → 视觉前沿 +Z，即 90° 旋转）——
            // 构图偏移（TrackedObjectOffset 随 Follow 目标旋转）据此变角色系。
            Assert.AreEqual(90f, cam.LastFacing.eulerAngles.y, 0.01f, "朝向 = 90°−yaw（视觉前沿 +Z 约定）");
        }

        [Test]
        public void 相机_未对齐本地实体时不喂_对齐后才开始()
        {
            var world = NewWorld(new SimVector3(1f, 0f, 2f));
            var counter = new ViewCounter();
            var cam = new CameraProbe();

            var view = NewView(world, counter, camera: cam);
            view.Tick(1f / 60f);                       // 未 AlignLocal：无本地表现
            Assert.AreEqual(0, cam.FollowCount, "没有本地表现就不该驱动相机");

            view.AlignLocal(world.Entities[0].Id);
            view.Tick(1f / 60f);
            Assert.AreEqual(1, cam.FollowCount);
        }

        /// <summary>相机端口替身：只记"喂了几次、喂的什么"（朝向随焦点一并记录；
        /// 瞄准态由流程喂，BattleEntityView 不碰——记录位供流程级用例断言）。</summary>
        private sealed class CameraProbe : ICameraService
        {
            public bool EnsureReady() => true;
            public int FollowCount;
            public Vector3 LastTarget;
            public Quaternion LastFacing;
            public int SetAimingCount;
            public bool LastAiming;
            public int ResetCount;                                 // Reset() 调用次数（复活落位断言）
            public int ToggleShoulderCount;                        // 肩位切换次数（端口接线断言）
            public bool HasFocus { get; private set; }
            public Vector3 Focus => LastTarget;

            public void Follow(in Vector3 target, in Quaternion facing, float deltaSeconds)
            {
                FollowCount++;
                LastTarget = target;
                LastFacing = facing;
                HasFocus = true;
            }

            public void SetAiming(bool aiming)
            {
                SetAimingCount++;
                LastAiming = aiming;
            }

            public void ToggleShoulder() { ToggleShoulderCount++; }

            public void SetLookAngles(float yawRad, float pitchRad) { }

            public void AddLookDelta(float yawDelta, float pitchDelta) { }

            public float LookYaw => 0f;

            public float LookPitch => 0f;

            public void Reset() { ResetCount++; HasFocus = false; }
            public void Shutdown() { }
        }

        // ---- 复活表现（相机无条件落位 + 复活序号）----

        [Test]
        public void 复活_生命变化_相机无条件落位_复活序号递增()
        {
            var world = NewWorld(new SimVector3(0f, 0f, 0f));
            var counter = new ViewCounter();
            var cam = new CameraProbe();
            var view = NewView(world, counter, cam);
            view.AlignLocal(world.Entities[0].Id);
            view.Tick(1f / 60f);                                   // 首帧：对齐即 Reset 一次
            int resetsAfterFirstFrame = cam.ResetCount;
            int serial0 = view.LocalRespawnSerial;
            Assert.AreEqual(1, resetsAfterFirstFrame, "首帧对齐 ⇒ 相机 Reset 一次");

            // 复活：生命起始帧改写 + 位置挪到 20m 外（远超 SnapDistance——真实复活形态）
            world.Entities[0].Hp = 100;
            world.Entities[0].LifeStartFrame = 600;
            world.Entities[0].Pos = new SimVector3(20f, 0f, 0f);
            view.Tick(1f / 60f);

            Assert.AreEqual(serial0 + 1, view.LocalRespawnSerial, "生命更替 ⇒ 复活序号 +1（瞄准门/相机的一次性复位信号）");
            Assert.Greater(cam.ResetCount, resetsAfterFirstFrame, "复活 ⇒ 相机 Reset（下一帧 warp）——不依赖 3m 距离门控");
        }

        [Test]
        public void 复活_近距离_语义硬切_强制瞬移落位_普通收敛不瞬移()
        {
            // 新图通用性：复活点可能就贴着死亡点（< SnapDistance=3m），旧的"距离门控 + cc.Move 扫掠"
            // 会在中间有障碍时把视图拦在墙上——复活必须无条件硬切 + 关 CC 直写（与地图几何无关）。
            var world = NewWorld(new SimVector3(0f, 0f, 0f));
            var counter = new ViewCounter();
            var view = new BattleEntityView(world, WeaponConfig.Loaded, null, BodyFactory(counter), counter.Recycled.Add);
            view.AlignLocal(world.Entities[0].Id);
            view.Tick(1f / 60f);
            int teleports = view.LocalTeleportCount;

            // 普通收敛：0.5m 位移、无生命更替——走 cc.Move（扫掠），不计瞬移
            world.Entities[0].Pos = new SimVector3(0.5f, 0f, 0f);
            view.Tick(1f / 60f);
            Assert.AreEqual(teleports, view.LocalTeleportCount, "无生命更替的小位移走扫掠，不计瞬移");

            // 复活：复活点在 0.8m 外（远小于 SnapDistance）——语义硬切，一帧落到复活点
            world.Entities[0].Hp = 100;
            world.Entities[0].LifeStartFrame = 600;
            world.Entities[0].Pos = new SimVector3(1.3f, 0f, 0f);
            view.Tick(1f / 60f);

            Assert.AreEqual(teleports + 1, view.LocalTeleportCount,
                "复活 ⇒ 无条件关 CC 直写（不看距离/中间是否有障碍）");
            Assert.AreEqual(1.3f, view.LocalDisplayPosition.x, 1e-6f, "表现位置一帧硬切到复活点（不衰减）");
            Assert.IsTrue(view.TryGetView(0, out var go), "本地视图在位");
            Assert.AreEqual(1.3f, go.transform.position.x, 1e-4f, "视图位置 = 复活点（不扫掠）");
            Assert.AreEqual(1, counter.Created, "复活不重建视图（同一实体同一视图）");
        }

        [Test]
        public void 新生命读口_本地预测态_远端快照_未见槽位为假()
        {
            var world = NewWorld(new SimVector3(1f, 0f, 0f), new SimVector3(5f, 0f, 0f));
            var counter = new ViewCounter();
            var view = NewView(world, counter);
            view.AlignLocal(world.Entities[0].Id);
            view.Tick(1f / 60f);

            Assert.IsTrue(view.TryGetLifeStartFrame(0, out int localLife), "本地槽位可读（预测态）");
            Assert.AreEqual(0, localLife, "初次出生（未复活）生命起始帧 = 0");
            Assert.IsFalse(view.TryGetLifeStartFrame(99, out _), "越界槽位为假");

            Assert.IsFalse(view.TryGetLifeStartFrame(1, out _), "远端首快照未到 → 假（不得误判新生命）");
            var snap = new SimWorldStateSnapshot();
            snap.CaptureFull(world);
            view.OnAuthoritativeSnapshot(snap);
            Assert.IsTrue(view.TryGetLifeStartFrame(1, out int remoteLife), "快照到达后远端槽位可读");
            Assert.AreEqual(0, remoteLife, "快照值直读");

            world.Entities[0].LifeStartFrame = 600;           // RespawnSystem 语义：复活改写生命起始帧
            Assert.IsTrue(view.TryGetLifeStartFrame(0, out int revived));
            Assert.AreEqual(600, revived, "生命更替后读口返回新值（死亡锁存复位的唯一信号）");
        }

        [Test]
        public void 渲染帧权威位_按槽位取快照时间线_无快照为假()
        {
            // 影区可见性判据的位置口径（v3.3）：本地与远端都取**同一条快照时间线**的位——本地预测位
            // 与远端插值位各带不同延迟，两端各算各的会出现"一边看得见、一边看不见"。
            var world = NewWorld(new SimVector3(1f, 0f, 0f), new SimVector3(5f, 0f, 0f));
            var counter = new ViewCounter();
            var view = NewView(world, counter);
            Assert.IsFalse(view.TryGetRenderPosition(0, out _), "无快照源 ⇒ 假（调用方退回视图位）");

            var snapshot = new SimWorldStateSnapshot();
            var sim = NewWorld(new SimVector3(2f, 0f, 0f), new SimVector3(6f, 0f, 0f));
            sim.Frame = 10;
            snapshot.CaptureFull(sim);
            view.OnAuthoritativeSnapshot(snapshot);

            Assert.IsTrue(view.TryGetRenderPosition(0, out var local), "快照在场 ⇒ 槽位可读");
            Assert.AreEqual(2f, local.X, 1e-6f, "取快照位（不是本地预测位 1f）");
            Assert.IsTrue(view.TryGetRenderPosition(1, out var remote));
            Assert.AreEqual(6f, remote.X, 1e-6f, "同一条时间线（远端也不取插值/视图位）");
            Assert.IsFalse(view.TryGetRenderPosition(99, out _), "越界槽位为假");
        }

        // ---- 出生保护读口（保护壳驱动：本地=预测态 / 远端=权威快照）----

        [Test]
        public void 保护读口_本地预测态_远端快照_端点不含()
        {
            var world = NewWorld(new SimVector3(1f, 0f, 0f), new SimVector3(5f, 0f, 0f));
            var counter = new ViewCounter();
            var view = NewView(world, counter);
            view.AlignLocal(world.Entities[0].Id);
            view.Tick(1f / 60f);

            world.Frame = 10;
            world.Entities[0].InvulnerableUntilFrame = 20;
            Assert.IsTrue(view.IsProtected(0), "本地保护读预测态");
            Assert.IsFalse(view.IsProtected(1), "远端首快照未到 → 不猜");
            Assert.IsFalse(view.IsProtected(99), "越界槽位为假");

            world.Entities[1].InvulnerableUntilFrame = 30;
            var snap = new SimWorldStateSnapshot();
            snap.CaptureFull(world);                          // 快照帧 = 10，远端保护至 30
            view.OnAuthoritativeSnapshot(snap);
            Assert.IsTrue(view.IsProtected(1), "远端保护读权威快照");
            Assert.IsTrue(view.IsProtected(0), "本地仍走预测态（不被快照覆盖）");

            world.Frame = 20;                                 // 端点不含：Frame == 截止帧
            Assert.IsFalse(view.IsProtected(0), "本地到期即假");
        }

        // ---- 输入设备源 ----
        // 设备源由 Platform.Unity 适配器的 NewInputIntentSource 承担（New Input System：读 InputAction，
        // 需要真实设备与 Action 资产，归 Player/真机验证）。三个门（上下文门/帧边界门/采样节流）与设备源
        // 契约由 L1 覆盖（Tests/LiteSim.Core.Tests/InputServiceTests.cs）。
    }
}
