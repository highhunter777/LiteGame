using System;
using LiteGame.HotFramework.UI.Pages;
using TMPro;
using UnityEngine;

namespace LiteGame.Battle.Settlement.Presentation
{
    public sealed class ResultRankRow : PageListRow
    {
        [SerializeField] private TMP_Text _rank;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _kills;
        [SerializeField] private TMP_Text _deaths;

        public override void ValidateBindings(Action<string> reportMissing)
        {
            Required(_rank, nameof(_rank), reportMissing);
            Required(_name, nameof(_name), reportMissing);
            Required(_kills, nameof(_kills), reportMissing);
            Required(_deaths, nameof(_deaths), reportMissing);
        }

        public void Render(string rank, string name, string kills, string deaths)
        {
            _rank.text = rank;
            _name.text = name;
            _kills.text = kills;
            _deaths.text = deaths;
        }
    }
}
