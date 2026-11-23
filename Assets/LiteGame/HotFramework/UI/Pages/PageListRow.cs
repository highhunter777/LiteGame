using System;
using UnityEngine;

namespace LiteGame.HotFramework.UI.Pages
{
    public abstract class PageListRow : MonoBehaviour
    {
        public abstract void ValidateBindings(Action<string> reportMissing);

        protected static void Required(UnityEngine.Object value, string name, Action<string> reportMissing)
        {
            if (value == null) reportMissing(name);
        }
    }
}
