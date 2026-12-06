using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using LiteFramework;
using UnityEngine;
using UnityEngine.Profiling;
using LiteFramework.Services.Content.Loading;
using LiteFramework.Services.Pool;
using LiteFramework.Adapters.Unity;

namespace LiteGame.Dev.Probes
{
    /// <summary>Player 循环内存与驻留上限实测探针（-memloop）。</summary>
    public static class MemoryLoopProbe
    {
        private const string Arg = "-memloop";
        private const int Cycles = 30;
        private const float ReadyTimeoutSec = 180f;
        private const float RetryIntervalSec = 0.5f;

        public static bool TryArm(PrefabLeaseCache leases)
        {
            if (Array.IndexOf(Environment.GetCommandLineArgs(), Arg) < 0) return false;
            RunAsync(leases).ForgetLogged("MemoryLoopProbe");
            return true;
        }

        private static async UniTask RunAsync(PrefabLeaseCache leases)
        {
            using var pool = new GameObjectPool();
            try
            {
                string location = global::LiteGame.Battle.World.View.Presentation.BattleViewPaths.DefaultEntityPrefab;
                GameObject prefab = null;
                int attempts = 0;
                float deadline = Time.realtimeSinceStartup + ReadyTimeoutSec;
                while (prefab == null)
                {
                    attempts++;
                    try
                    {
                        prefab = await leases.GetAsync(location, CancellationToken.None);
                    }
                    catch (OperationCanceledException) { throw; }
                    catch (Exception) { prefab = null; }
                    if (prefab == null)
                    {
                        if (Time.realtimeSinceStartup > deadline)
                        {
                            Fail($"ready-timeout attempts={attempts} location={location}");
                            return;
                        }
                        await UniTask.Delay(TimeSpan.FromSeconds(RetryIntervalSec));
                    }
                }

                for (int i = 1; i <= Cycles; i++)
                {
                    GameObject go = pool.Spawn(prefab);
                    pool.Release(go);
                    Debug.Log($"[MemLoop] cycle={i} allocMB={MB(Profiler.GetTotalAllocatedMemoryLong()):F1} " +
                              $"monoMB={MB(Profiler.GetMonoUsedSizeLong()):F1} " +
                              $"pooled={pool.PooledTotal} held={leases.HeldLocations}");
                    await UniTask.NextFrame();
                }

                Debug.Log($"[MemLoop] done cycles={Cycles} allocMB={MB(Profiler.GetTotalAllocatedMemoryLong()):F1} " +
                          $"monoMB={MB(Profiler.GetMonoUsedSizeLong()):F1} " +
                          $"pooled={pool.PooledTotal} held={leases.HeldLocations}");
                Application.Quit();
            }
            catch (Exception ex)
            {
                Fail($"{ex.GetType().Name}: {ex.Message}");
            }
        }

        private static void Fail(string reason)
        {
            Debug.Log($"[MemLoop] fail {reason}");
            Application.Quit();
        }

        private static double MB(long bytes) => bytes / (1024.0 * 1024.0);
    }
}
