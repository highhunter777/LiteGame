using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Battle.ShootingRange.Presentation
{
    /// <summary>
    /// 靶场控制面板预制体视图组件（挂在 <c>Hud_ShootingRangePanel.prefab</c> 根上，序列化引用即契约）。
    /// </summary>
    public sealed class ShootingRangePanelView : MonoBehaviour
    {
        public const string PrefabLocation = "Assets/LiteGame/Battle/Content/Hud/Hud_ShootingRangePanel.prefab";

        [SerializeField] private Button _toggleButton;
        [SerializeField] private GameObject _bodyRoot;
        [SerializeField] private TextMeshProUGUI _botCountText;
        [SerializeField] private Button _spawnBotButton;
        [SerializeField] private Button _clearBotsButton;
        [SerializeField] private Button _botFireButton;
        [SerializeField] private TextMeshProUGUI _botFireBtnText;
        [SerializeField] private Button _infiniteAmmoButton;
        [SerializeField] private TextMeshProUGUI _infiniteAmmoBtnText;
        [SerializeField] private Button _noDeathButton;
        [SerializeField] private TextMeshProUGUI _noDeathBtnText;
        [SerializeField] private Button _refillButton;
        [SerializeField] private Button _testProtectionButton;
        [SerializeField] private Button _resetRangeButton;
        [SerializeField] private Button _slot0WeaponButton;
        [SerializeField] private TextMeshProUGUI _slot0WeaponBtnText;
        [SerializeField] private Button _slot1WeaponButton;
        [SerializeField] private TextMeshProUGUI _slot1WeaponBtnText;

        public Button ToggleButton => _toggleButton;
        public GameObject BodyRoot => _bodyRoot;
        public TextMeshProUGUI BotCountText => _botCountText;
        public Button SpawnBotButton => _spawnBotButton;
        public Button ClearBotsButton => _clearBotsButton;
        public Button BotFireButton => _botFireButton;
        public TextMeshProUGUI BotFireBtnText => _botFireBtnText;
        public Button InfiniteAmmoButton => _infiniteAmmoButton;
        public TextMeshProUGUI InfiniteAmmoBtnText => _infiniteAmmoBtnText;
        public Button NoDeathButton => _noDeathButton;
        public TextMeshProUGUI NoDeathBtnText => _noDeathBtnText;
        public Button RefillButton => _refillButton;
        public Button TestProtectionButton => _testProtectionButton;
        public Button ResetRangeButton => _resetRangeButton;
        public Button Slot0WeaponButton => _slot0WeaponButton;
        public TextMeshProUGUI Slot0WeaponBtnText => _slot0WeaponBtnText;
        public Button Slot1WeaponButton => _slot1WeaponButton;
        public TextMeshProUGUI Slot1WeaponBtnText => _slot1WeaponBtnText;
    }
}
