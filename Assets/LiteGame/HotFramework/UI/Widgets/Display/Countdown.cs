// 一类一文件：非首个 MonoBehaviour 无法序列化进 prefab。
using TMPro;
using System;
using LiteFramework.Services.UI.Anim;
using UnityEngine;
using UnityEngine.UI;

namespace LiteFramework.Services.UI.Widgets.Display
{
    /// <summary>倒计时随 UI 时钟推进，OnDone 一次性回调。格式默认 mm:ss。
    /// Awake 惰性初始化 OnDone——运行时 AddComponent 不走反序列化，UnityEvent 字段为 null。</summary>
    public class Countdown : MonoBehaviour
    {
        public TMP_Text Label;
        public UnityEngine.Events.UnityEvent OnDone;

        private float _remaining;
        private bool _running;
        public bool Running => _running;

        protected virtual void Awake()
        {
            if (OnDone == null) OnDone = new UnityEngine.Events.UnityEvent();
        }

        public void StartCountdown(float seconds)
        {
            _remaining = seconds;
            _running = seconds > 0f;
            Render();
        }

        public void Stop() => _running = false;

        /// <summary>按调用方提供的步长推进。</summary>
        public void Tick(float deltaTime)
        {
            if (!_running) return;
            _remaining -= deltaTime;
            if (_remaining <= 0f)
            {
                _remaining = 0f;
                _running = false;
                Render();
                OnDone?.Invoke();
                return;
            }
            Render();
        }

        private void Update() => Tick(UIAnimationClock.Delta);

        private void Render()
        {
            if (Label == null) return;
            var t = TimeSpan.FromSeconds(Math.Max(0, _remaining));
            Label.text = $"{(int)t.TotalMinutes:00}:{t.Seconds:00}";
        }
    }

}
