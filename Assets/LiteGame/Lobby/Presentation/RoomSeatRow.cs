using System;
using LiteGame.App.Pages;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Lobby.Presentation
{
    public sealed class RoomSeatRow : PageListRow
    {
        [SerializeField] private Text _name;
        [SerializeField] private Text _state;

        public override void ValidateBindings(Action<string> reportMissing)
        {
            Required(_name, nameof(_name), reportMissing);
            Required(_state, nameof(_state), reportMissing);
        }

        public void Render(string name, string state)
        {
            _name.text = name;
            _state.text = state;
        }
    }
}
