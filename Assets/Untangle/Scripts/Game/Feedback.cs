using System.Collections.Generic;
using UnityEngine;
using EventDescription = FMOD.Studio.EventDescription;
using EventInstance = FMOD.Studio.EventInstance;
using RuntimeManager = FMODUnity.RuntimeManager;
using STOP_MODE = FMOD.Studio.STOP_MODE;

namespace Untangle.Game
{
    /// Every sound in the game. Each cue is an FMOD event of the same name in the FMOD Studio project (FMOD/Untangle):
    /// sound effects are event:/SFX/<cue>, music tracks event:/Music/<track>. A cue with no event in the bank is skipped.
    public static class Cue
    {
        // board
        public const string Boop = "boop";          // pick up a yarn
        public const string Putdown = "putdown";    // put a selected yarn back down
        public const string Hover = "hover";        // dragging onto a slot the yarn can go to
        public const string Pop = "pop";            // yarn lands in a slot; level tile turns Done
        public const string Bonk = "bonk";          // refused move, locked / sleeping yarn, locked tile, can't afford
        public const string Uncross = "uncross";    // a crossing is resolved
        public const string Cross = "cross";        // a new crossing appears
        public const string Mrrp = "mrrp";          // Mochi disturbed
        public const string Tear = "tear";          // thin lace slot tears
        public const string Unlock = "unlock";      // locked yarn unlocks; next level unlocks
        public const string Click = "click";        // switch pressed
        public const string Yawn = "yawn";          // sleepy yarn falls asleep
        // tools & economy
        public const string Rewind = "rewind";      // undo; restart
        public const string Chime = "chime";        // hint bought
        public const string Poof = "poof";          // eraser removes a yarn
        public const string Spend = "spend";        // coins / diamonds spent
        public const string Coin = "coin";          // coins land in the pill
        public const string Warn = "warn";          // 2 and 1 moves left
        // results
        public const string Win = "win";
        public const string Confetti = "confetti";  // win sheet opens
        public const string Lose = "lose";
        // UI
        public const string Tap = "tap";
        public const string SheetOpen = "sheet_open";
        public const string SheetClose = "sheet_close";
        public const string Toast = "toast";
        public const string Swipe = "swipe";        // screen slide / push

        public const string MusicMenu = "music_menu";
        public const string MusicGame = "music_game";

        public static readonly string[] AllSfx =
        {
            Boop, Putdown, Hover, Pop, Bonk, Uncross, Cross, Mrrp, Tear, Unlock, Click, Yawn,
            Rewind, Chime, Poof, Spend, Coin, Warn, Win, Confetti, Lose, Tap, SheetOpen, SheetClose, Toast, Swipe,
        };
        public static readonly string[] AllMusic = { MusicMenu, MusicGame };
    }

    /// Sound, music and vibration. Sound goes through FMOD: pitch randomisation, distance attenuation, the combo pitch,
    /// music fades and ducking are all set up in FMOD Studio; this class only starts and stops events.
    /// Haptics: only error/success vibrate (Handheld.Vibrate); plug a vibration plugin (e.g. Nice Vibrations) into Haptic() for light/medium.
    public static class Feedback
    {
        const string SfxFolder = "event:/SFX/", MusicFolder = "event:/Music/";
        const string DuckSnapshot = "snapshot:/Duck", MuteSnapshot = "snapshot:/Mute";
        const string ComboParameter = "Combo";
        const int MaxCombo = 5;
        /// Spatial sounds sit on a plane through the listener: screen centre = on the listener,
        /// a screen edge = SpatialSpan / 2 units to that side (the events attenuate from 2 to 12 units).
        const float SpatialSpan = 8f;

        static bool ready;
        static readonly Dictionary<string, EventDescription> events = new Dictionary<string, EventDescription>();
        static readonly HashSet<string> missing = new HashSet<string>();
        static readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();
        static EventInstance music, snapshot;
        static string track;        // the track the game wants (Cue.MusicMenu / Cue.MusicGame)
        static string musicPath;    // the event the music instance plays
        static int duckState;       // 0 = none, 1 = ducked, 2 = muted

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ready = false; events.Clear(); missing.Clear(); lastPlayed.Clear();
            music = snapshot = default; track = musicPath = null; duckState = 0;
        }

        /// Starts FMOD (it loads the banks itself) and checks the Master bank is there.
        public static void Init()
        {
            ready = true;
            if (!RuntimeManager.HasBankLoaded("Master"))
                Debug.LogWarning("[Untangle] The FMOD Master bank is not loaded: the game will be silent. Build the banks in FMOD Studio (File > Build).");
        }

        /// The event at an FMOD path (event:/... or snapshot:/...), cached; a missing one is reported once and skipped.
        static bool TryEvent(string path, out EventDescription desc)
        {
            if (events.TryGetValue(path, out desc) && desc.isValid()) return true;
            if (RuntimeManager.StudioSystem.getEvent(path, out desc) == FMOD.RESULT.OK && desc.isValid()) { events[path] = desc; return true; }
            if (missing.Add(path)) Debug.LogWarning($"[Untangle] No FMOD event {path} in the banks: skipped.");
            return false;
        }

        // ------------------------------------------------------------ sound effects

        static float Cooldown(string cue) => cue == Cue.Hover ? 0.08f : 0.05f;

        /// Plays a cue once at (volume, pitch). at = the UI position it comes from (a yarn, a slot): spatial events pan to that
        /// side of the screen and soften with distance from the centre; null = the centre.
        /// The same cue can't restart within ~50 ms, so a loop of events reads as one sound.
        public static void Play(string cue, float volume = 1f, float pitch = 1f, Vector3? at = null) => Start(cue, volume, pitch, at, -1);

        /// Plays a cue with its Combo parameter set (0..5), e.g. Cue.Uncross: FMOD raises the pitch with each extra crossing fixed in one move.
        public static void PlayCombo(string cue, int combo, Vector3? at = null) => Start(cue, 1f, 1f, at, Mathf.Clamp(combo, 0, MaxCombo));

        public static void Tap() => Play(Cue.Tap, 0.6f);

        static void Start(string cue, float volume, float pitch, Vector3? at, int combo)
        {
            if (!ready || !Save.Data.sound) return;
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(cue, out var last) && now - last < Cooldown(cue)) return;
            if (!TryEvent(SfxFolder + cue, out var desc)) return;
            lastPlayed[cue] = now;

            if (desc.createInstance(out var inst) != FMOD.RESULT.OK) return;
            inst.setVolume(volume);
            inst.setPitch(pitch);
            if (combo >= 0) inst.setParameterByName(ComboParameter, combo);
            if (desc.is3D(out bool is3D) == FMOD.RESULT.OK && is3D) inst.set3DAttributes(Placement(at));
            inst.start();
            inst.release();   // FMOD frees it when it finishes
        }

        /// Where a spatial sound plays: the listener's position, moved across the listener's view by the UI position's offset from the screen centre.
        static FMOD.ATTRIBUTES_3D Placement(Vector3? at)
        {
            RuntimeManager.StudioSystem.getListenerAttributes(0, out var listener);
            Vector3 pos = ToUnity(listener.position);
            if (at.HasValue && Screen.width > 0 && Screen.height > 0)
            {
                Vector3 up = ToUnity(listener.up), right = Vector3.Cross(up, ToUnity(listener.forward));
                Vector2 screen = RectTransformUtility.WorldToScreenPoint(null, at.Value);   // overlay canvas: UI world position = screen pixels
                pos += right.normalized * ((screen.x / Screen.width - 0.5f) * SpatialSpan)
                     + up.normalized * ((screen.y / Screen.height - 0.5f) * SpatialSpan);
            }
            var a = listener;   // face the same way as the listener
            a.position = FMODUnity.RuntimeUtils.ToFMODVector(pos);
            a.velocity = default;
            return a;
        }

        static Vector3 ToUnity(FMOD.VECTOR v) => new Vector3(v.x, v.y, v.z);

        public static void Haptic(string kind)
        {
            if (!Save.Data.vibration) return;
#if UNITY_ANDROID || UNITY_IOS
            if (kind == "error" || kind == "success") Handheld.Vibrate();
#endif
        }

        // ------------------------------------------------------------ music

        /// Switches to a music track (Cue.MusicMenu / Cue.MusicGame). Same track: nothing happens.
        public static void Music(string name)
        {
            if (name == track) return;
            track = name;
            RefreshMusic();
        }

        /// Starts, swaps or stops the music to match the current track and the Music setting.
        /// The old track stops with its fade-out and the new one fades in (the ADSR on the music events in FMOD Studio).
        public static void RefreshMusic()
        {
            if (!ready) return;
            string want = Save.Data.music && track != null ? MusicFolder + track : null;
            if (want != null && want == musicPath && music.isValid()) return;

            if (music.isValid()) { music.stop(STOP_MODE.ALLOWFADEOUT); music.release(); }
            music = default; musicPath = null;
            if (want == null || !TryEvent(want, out var desc) || desc.createInstance(out music) != FMOD.RESULT.OK) return;
            musicPath = want;
            music.start();
        }

        /// Lowers the music under a result or an ad (mute = silent), and brings it back:
        /// starts the FMOD snapshot snapshot:/Duck or snapshot:/Mute, or stops it.
        public static void Duck(bool on, bool mute = false)
        {
            int d = on ? (mute ? 2 : 1) : 0;
            if (!ready || d == duckState) return;
            duckState = d;
            if (snapshot.isValid()) { snapshot.stop(STOP_MODE.ALLOWFADEOUT); snapshot.release(); }
            snapshot = default;
            if (d == 0) return;
            if (TryEvent(d == 2 ? MuteSnapshot : DuckSnapshot, out var desc) && desc.createInstance(out snapshot) == FMOD.RESULT.OK)
                snapshot.start();
        }
    }
}
