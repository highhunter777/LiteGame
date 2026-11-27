using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Battle.Hud.Presentation.Drivers
{
    /// <summary>
    /// 死斗局内武器选择浮层视图组件（挂在 <c>Hud_LoadoutPanel.prefab</c> 根上，序列化引用即契约）。
    /// </summary>
    public sealed class BattleLoadoutPanelView : MonoBehaviour
    {
        public const string PrefabLocation = "Assets/LiteGame/Battle/Content/Hud/Hud_LoadoutPanel.prefab";

        [Header("HUD 换枪窗口提示条（底部居中微标，可换时显、打开面板时隐）")]
        [SerializeField] private GameObject _hintRoot;
        [SerializeField] private TextMeshProUGUI _hintText;

        [Header("武器选择浮层主体（罗德岛切角终端卡，默认隐藏）")]
        [SerializeField] private GameObject _bodyRoot;
        [SerializeField] private TextMeshProUGUI _statusText;
        [SerializeField] private Button _closeButton;

        [Header("主武器槽（槽 0：M4/AK74/M249/M107/AWM/Vector）")]
        [SerializeField] private int[] _primaryWeaponIds = { 0, 2, 3, 4, 5, 6 };
        [SerializeField] private Button[] _primaryButtons;
        [SerializeField] private Image[] _primaryHighlights;

        [Header("副武器槽（槽 1：霰弹枪/UZI）")]
        [SerializeField] private int[] _secondaryWeaponIds = { 1, 7 };
        [SerializeField] private Button[] _secondaryButtons;
        [SerializeField] private Image[] _secondaryHighlights;

        public GameObject HintRoot => _hintRoot;
        public TextMeshProUGUI HintText => _hintText;
        public GameObject BodyRoot => _bodyRoot;
        public TextMeshProUGUI StatusText => _statusText;
        public Button CloseButton => _closeButton;
        public int[] PrimaryWeaponIds => _primaryWeaponIds;
        public Button[] PrimaryButtons => _primaryButtons;
        public Image[] PrimaryHighlights => _primaryHighlights;
        public int[] SecondaryWeaponIds => _secondaryWeaponIds;
        public Button[] SecondaryButtons => _secondaryButtons;
        public Image[] SecondaryHighlights => _secondaryHighlights;
    }
}
