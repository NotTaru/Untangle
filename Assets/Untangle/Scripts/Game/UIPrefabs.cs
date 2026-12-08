using UnityEngine;

namespace Untangle.Game
{
    /// Every prefab the game instantiates at runtime, in one asset (Assets/Untangle/Prefabs/UIPrefabs.asset).
    [CreateAssetMenu(menuName = "Untangle/UI Prefabs", fileName = "UIPrefabs")]
    public class UIPrefabs : ScriptableObject
    {
        [Header("Sheets")]
        public PauseSheet pause;
        public SettingsSheet settings;
        public OutOfMovesSheet outOfMoves;
        public WinSheet win;
        public NeedCoinsSheet needCoins;
        public DiamondsSheet diamonds;
        public MechanicIntroSheet mechanicIntro;

        [Header("Overlays")]
        public ToastView toast;
        public AdOverlay adOverlay;

        [Header("Board pieces")]
        public YarnView yarn;
        public SlotView slotNormal;
        public SlotView slotSwitch;
        public SlotView slotThin;
        public WireView wire;
        public ObstacleView obstacle;

        public SlotView Slot(Core.SlotType t) => t == Core.SlotType.Switch ? slotSwitch : t == Core.SlotType.Thin ? slotThin : slotNormal;
    }
}
