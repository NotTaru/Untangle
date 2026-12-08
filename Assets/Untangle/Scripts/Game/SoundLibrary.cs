using System.Collections.Generic;
using UnityEngine;

namespace Untangle.Game
{
    /// One sound slot: the clip, how loud it plays, and whether each play gets a small random pitch change (±4%).
    [System.Serializable]
    public class Sound
    {
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
        public bool varyPitch;

        public Sound() { }
        public Sound(bool varyPitch) { this.varyPitch = varyPitch; }
    }

    /// Every sound and music track in the game. Drag a clip into a slot and the game plays it; an empty slot is silent.
    /// The game loads Resources/SoundLibrary. Untangle > Audio > Fill Library From Resources fills empty slots
    /// from Resources/Audio/<cue>; Report Missing Clips lists the slots still empty.
    [CreateAssetMenu(fileName = "SoundLibrary", menuName = "Untangle/Sound Library")]
    public class SoundLibrary : ScriptableObject
    {
        public const string ResourcePath = "SoundLibrary";

        [Header("Board")]
        [Tooltip("Pick up a yarn (cue: boop)")] [SerializeField] Sound pickUp = new Sound(true);
        [Tooltip("Put a selected yarn back down (cue: putdown)")] [SerializeField] Sound putDown = new Sound(true);
        [Tooltip("Dragging onto a slot the yarn can go to (cue: hover)")] [SerializeField] Sound hoverSlot = new Sound(true);
        [Tooltip("Yarn lands in a slot; level tile turns Done (cue: pop)")] [SerializeField] Sound landInSlot = new Sound(true);
        [Tooltip("Refused move, locked / sleeping yarn, locked tile, can't afford (cue: bonk)")] [SerializeField] Sound refused = new Sound();
        [Tooltip("A crossing is resolved; pitch rises with each extra crossing fixed in one move (cue: uncross)")] [SerializeField] Sound uncross = new Sound();
        [Tooltip("A new crossing appears (cue: cross)")] [SerializeField] Sound cross = new Sound();
        [Tooltip("Mochi disturbed (cue: mrrp)")] [SerializeField] Sound mochiDisturbed = new Sound();
        [Tooltip("Thin lace slot tears (cue: tear)")] [SerializeField] Sound laceTears = new Sound();
        [Tooltip("Locked yarn unlocks; next level unlocks (cue: unlock)")] [SerializeField] Sound unlock = new Sound();
        [Tooltip("Switch pressed (cue: click)")] [SerializeField] Sound switchPressed = new Sound();
        [Tooltip("Sleepy yarn falls asleep (cue: yawn)")] [SerializeField] Sound fallAsleep = new Sound();

        [Header("Tools & Economy")]
        [Tooltip("Undo; restart (cue: rewind)")] [SerializeField] Sound undoRestart = new Sound();
        [Tooltip("Hint bought (cue: chime)")] [SerializeField] Sound hintBought = new Sound();
        [Tooltip("Eraser removes a yarn (cue: poof)")] [SerializeField] Sound eraser = new Sound();
        [Tooltip("Coins / diamonds spent (cue: spend)")] [SerializeField] Sound spend = new Sound();
        [Tooltip("Coins land in the pill (cue: coin)")] [SerializeField] Sound coinsLand = new Sound();
        [Tooltip("2 and 1 moves left (cue: warn)")] [SerializeField] Sound movesLeftWarn = new Sound();

        [Header("Results")]
        [Tooltip("Level won (cue: win)")] [SerializeField] Sound win = new Sound();
        [Tooltip("Win sheet opens (cue: confetti)")] [SerializeField] Sound confetti = new Sound();
        [Tooltip("Level lost (cue: lose)")] [SerializeField] Sound lose = new Sound();

        [Header("UI")]
        [Tooltip("Button tap; plays at 60% of this volume (cue: tap)")] [SerializeField] Sound tap = new Sound(true);
        [Tooltip("Sheet / popup opens (cue: sheet_open)")] [SerializeField] Sound sheetOpen = new Sound();
        [Tooltip("Sheet / popup closes (cue: sheet_close)")] [SerializeField] Sound sheetClose = new Sound();
        [Tooltip("Toast message (cue: toast)")] [SerializeField] Sound toast = new Sound();
        [Tooltip("Screen slide / push (cue: swipe)")] [SerializeField] Sound swipe = new Sound();

        [Header("Music")]
        [Tooltip("Every screen outside a level (track: music_menu)")] [SerializeField] AudioClip menu;
        [Tooltip("In a level (track: music_game)")] [SerializeField] AudioClip game;

        Dictionary<string, Sound> sfx;

        void OnEnable() => sfx = null;
        void OnValidate() => sfx = null;

        /// Every sound slot keyed by its cue name (Cue.Pop, Cue.Tap, ...).
        public IReadOnlyDictionary<string, Sound> Sfx => sfx ??= new Dictionary<string, Sound>
        {
            { Cue.Boop, pickUp }, { Cue.Putdown, putDown }, { Cue.Hover, hoverSlot }, { Cue.Pop, landInSlot },
            { Cue.Bonk, refused }, { Cue.Uncross, uncross }, { Cue.Cross, cross }, { Cue.Mrrp, mochiDisturbed },
            { Cue.Tear, laceTears }, { Cue.Unlock, unlock }, { Cue.Click, switchPressed }, { Cue.Yawn, fallAsleep },
            { Cue.Rewind, undoRestart }, { Cue.Chime, hintBought }, { Cue.Poof, eraser }, { Cue.Spend, spend },
            { Cue.Coin, coinsLand }, { Cue.Warn, movesLeftWarn },
            { Cue.Win, win }, { Cue.Confetti, confetti }, { Cue.Lose, lose },
            { Cue.Tap, tap }, { Cue.SheetOpen, sheetOpen }, { Cue.SheetClose, sheetClose }, { Cue.Toast, toast }, { Cue.Swipe, swipe },
        };

        public Sound Get(string cue) => Sfx.TryGetValue(cue, out var s) ? s : null;

        /// The clip for a music track (Cue.MusicMenu / Cue.MusicGame).
        public AudioClip Music(string track) => track == Cue.MusicMenu ? menu : track == Cue.MusicGame ? game : null;

        public void SetMusic(string track, AudioClip clip)
        {
            if (track == Cue.MusicMenu) menu = clip;
            else if (track == Cue.MusicGame) game = clip;
        }
    }
}
