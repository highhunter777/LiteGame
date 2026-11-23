using System;
using LiteGame.HotFramework.UI.Pages;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Battle.Settlement.Presentation
{
    public sealed class ResultRankRow : PageListRow
    {
        [SerializeField] private Text _rank;
        [SerializeField] private Text _name;
        [SerializeField] private Text _kills;
        [SerializeField] private Text _deaths;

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
