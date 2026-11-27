using System;
using LiteGame.HotFramework.UI.Pages;
using TMPro;
using UnityEngine;

namespace LiteGame.Business.Lobby.Rooms.Presentation
{
    public sealed class RoomSeatRow : PageListRow
    {
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _state;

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
