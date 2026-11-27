using System;
using LiteGame.HotFramework.UI.Pages;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Business.Lobby.Rooms.Presentation
{
    public sealed class RoomListRow : PageListRow
    {
        [SerializeField] private Button _enterButton;
        [SerializeField] private TMP_Text _name;
        [SerializeField] private TMP_Text _state;

        public override void ValidateBindings(Action<string> reportMissing)
        {
            Required(_enterButton, nameof(_enterButton), reportMissing);
            Required(_name, nameof(_name), reportMissing);
            Required(_state, nameof(_state), reportMissing);
        }

        private string _roomId;
        private Action<string> _enter;

        private void Awake() => _enterButton.onClick.AddListener(Enter);

        private void OnDestroy() => _enterButton.onClick.RemoveListener(Enter);

        private void Enter() => _enter?.Invoke(_roomId);

        public void Render(string roomId, string name, string state, Action<string> enter)
        {
            _roomId = roomId;
            _enter = enter;
            _name.text = name;
            _state.text = state;
        }
    }
}
