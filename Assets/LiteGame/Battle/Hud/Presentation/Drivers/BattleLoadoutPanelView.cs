using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LiteGame.Battle.Hud.Presentation.Drivers
{
    /// <summary>
    /// CS2 风格局内武器选择浮层视图组件（挂在 <c>Hud_LoadoutPanel.prefab</c> 根上，序列化引用即契约）：
    /// 左侧展示当前配装（主武/副武/近战），右侧顶部分类页签 + 武器卡片网格。
    /// </summary>
    public sealed class BattleLoadoutPanelView : MonoBehaviour
    {
        public const string PrefabLocation = LiteGame.App.Contracts.AssetKeys.UI.HudLoadoutPanel;

        [Header("HUD 换枪窗口提示条（底部居中微标，可换时显、打开面板时隐）")]
        [SerializeField] private GameObject _hintRoot;
        [SerializeField] private TextMeshProUGUI _hintText;

        [Header("武器选择浮层主体（默认隐藏）")]
        [SerializeField] private GameObject _bodyRoot;
        [SerializeField] private TextMeshProUGUI _statusText;
        [SerializeField] private Button _closeButton;

        [Header("左侧：当前配装三槽（主武 / 副武 / 近战）")]
        [SerializeField] private Button _primarySlotButton;
        [SerializeField] private Image _primarySlotHighlight;
        [SerializeField] private Image _primarySlotIcon;
        [SerializeField] private TextMeshProUGUI _primarySlotName;
        [SerializeField] private TextMeshProUGUI _primarySlotStats;

        [SerializeField] private Button _secondarySlotButton;
        [SerializeField] private Image _secondarySlotHighlight;
        [SerializeField] private Image _secondarySlotIcon;
        [SerializeField] private TextMeshProUGUI _secondarySlotName;
        [SerializeField] private TextMeshProUGUI _secondarySlotStats;

        [SerializeField] private Image _meleeSlotIcon;
        [SerializeField] private TextMeshProUGUI _meleeSlotName;

        [Header("右侧：顶部分类栏与武器网格")]
        [SerializeField] private RectTransform _categoryTabsContainer;
        [SerializeField] private Button _categoryTabTemplate;
        [SerializeField] private RectTransform _weaponGridContainer;
        [SerializeField] private Button _weaponCardTemplate;

        public GameObject HintRoot => _hintRoot;
        public TextMeshProUGUI HintText => _hintText;
        public GameObject BodyRoot => _bodyRoot;
        public TextMeshProUGUI StatusText => _statusText;
        public Button CloseButton => _closeButton;

        public Button PrimarySlotButton => _primarySlotButton;
        public Image PrimarySlotHighlight => _primarySlotHighlight;
        public Image PrimarySlotIcon => _primarySlotIcon;
        public TextMeshProUGUI PrimarySlotName => _primarySlotName;
        public TextMeshProUGUI PrimarySlotStats => _primarySlotStats;

        public Button SecondarySlotButton => _secondarySlotButton;
        public Image SecondarySlotHighlight => _secondarySlotHighlight;
        public Image SecondarySlotIcon => _secondarySlotIcon;
        public TextMeshProUGUI SecondarySlotName => _secondarySlotName;
        public TextMeshProUGUI SecondarySlotStats => _secondarySlotStats;

        public Image MeleeSlotIcon => _meleeSlotIcon;
        public TextMeshProUGUI MeleeSlotName => _meleeSlotName;

        public RectTransform CategoryTabsContainer => _categoryTabsContainer;
        public Button CategoryTabTemplate => _categoryTabTemplate;
        public RectTransform WeaponGridContainer => _weaponGridContainer;
        public Button WeaponCardTemplate => _weaponCardTemplate;
    }
}
