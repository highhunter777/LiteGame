using System;
using System.Collections.Generic;
using LiteFramework.Services.UI.Form;
using LiteFramework.Services.UI.Service;

namespace LiteFramework.Services.UI.Navigation
{
    internal sealed class UIModalStack
    {
        private readonly UIService _ui;
        private readonly HashSet<int> _registered = new HashSet<int>();
        private readonly List<UIForm> _open = new List<UIForm>();

        internal UIModalStack(UIService ui)
        {
            _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        }

        public void Register(int formId) => _registered.Add(formId);
        public void Unregister(int formId) => _registered.Remove(formId);
        public bool IsModalOpen => TopModal() != null;
        public int TopModalId => TopModal()?.Id ?? 0;

        private UIForm TopModal()
        {
            CollectOpen();
            UIForm top = null;
            foreach (var form in _open)
            {
                if (!_registered.Contains(form.Id)) continue;
                if (top == null || form.Canvas.sortingOrder > top.Canvas.sortingOrder) top = form;
            }
            return top;
        }

        public bool TryGetBackTarget(out int formId)
        {
            var modal = TopModal();
            if (modal != null)
            {
                formId = modal.Id;
                return true;
            }

            for (int layer = _ui.HighestLayer; layer >= 0; layer--)
            {
                var stack = _ui.StackOf(layer);
                for (int i = stack.Count - 1; i >= 0; i--)
                {
                    if (!stack[i].IsOpen) continue;
                    formId = stack[i].Id;
                    return true;
                }
            }
            formId = 0;
            return false;
        }

        // Keep the covering page hittable even when its controls are locked for a transition.
        public void RecomputeBlocking()
        {
            CollectOpen();
            int blockingOrder = int.MinValue;
            foreach (var form in _open)
            {
                if (form.Info.FullScreen || _registered.Contains(form.Id))
                    blockingOrder = Math.Max(blockingOrder, form.Canvas.sortingOrder);
            }
            foreach (var form in _open)
                form.CanvasGroup.blocksRaycasts = form.Canvas.sortingOrder >= blockingOrder;
        }

        private void CollectOpen()
        {
            _open.Clear();
            _ui.CollectOpen(_open);
        }
    }
}
