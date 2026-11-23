using System;
using LiteGame.HotFramework.UI.Pages;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Business.Lobby.Records.Presentation
{
    public sealed class MatchRecordRow : PageListRow
    {
        [SerializeField] private Text _time;
        [SerializeField] private Text _kills;
        [SerializeField] private Text _reason;

        public override void ValidateBindings(Action<string> reportMissing)
        {
            Required(_time, nameof(_time), reportMissing);
            Required(_kills, nameof(_kills), reportMissing);
            Required(_reason, nameof(_reason), reportMissing);
        }

        public void Render(string time, string kills, string reason)
        {
            _time.text = time;
            _kills.text = kills;
            _reason.text = reason;
        }
    }
}
