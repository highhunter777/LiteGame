using System;
using LiteGame.HotFramework.UI.Pages;
using TMPro;
using UnityEngine;

namespace LiteGame.Business.Lobby.Records.Presentation
{
    public sealed class MatchRecordRow : PageListRow
    {
        [SerializeField] private TMP_Text _time;
        [SerializeField] private TMP_Text _kills;
        [SerializeField] private TMP_Text _reason;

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
