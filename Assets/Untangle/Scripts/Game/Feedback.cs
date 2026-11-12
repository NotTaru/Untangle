using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace Untangle.Game
{
    /// Every sound in the game. A cue plays the clip at Resources/Audio/<cue> (any format Unity imports);
    /// music tracks live in Resources/Audio/Music/<track>. A missing file is skipped silently.
    /// Untangle > Audio > Report Missing Clips lists what is still to supply.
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

    /// Sound, music and vibration. Haptics: only error/success vibrate (Handheld.Vibrate);
    /// plug a vibration plugin (e.g. Nice Vibrations) into Haptic() for light/medium.
    public static class Feedback
    {
        const int Voices = 8;
        const float MusicVolume = 0.5f, DuckLevel = 0.3f, CrossFade = 0.8f, DuckFade = 0.4f;

        static AudioSource[] voices;
        static int nextVoice;
        static AudioSource music, musicOld;   // music = the track playing (or fading in); musicOld = fading out
        static string track;
        static float duck = 1f;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            voices = null; nextVoice = 0; music = musicOld = null; track = null; duck = 1f;
            clips.Clear(); lastPlayed.Clear();
        }

        public static void Init(GameObject host)
        {
            voices = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++) voices[i] = NewSource(host, false);
            music = NewSource(host, true);
            musicOld = NewSource(host, true);
        }

        static AudioSource NewSource(GameObject host, bool loop)
        {
            var s = host.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = loop;
            if (loop) s.volume = 0;
            return s;
        }

        static AudioClip Clip(string path)
        {
            if (!clips.TryGetValue(path, out var c)) clips[path] = c = Resources.Load<AudioClip>(path);
            return c;
        }

        // ------------------------------------------------------------ sound effects

        static float Cooldown(string cue) => cue == Cue.Hover ? 0.08f : 0.05f;
        static bool Varied(string cue) => cue == Cue.Tap || cue == Cue.Pop || cue == Cue.Boop || cue == Cue.Hover || cue == Cue.Putdown;

        /// Plays a cue once. The same cue can't restart within ~50 ms, so a loop of events reads as one sound.
        public static void Play(string cue, float volume = 1f, float pitch = 1f)
        {
            if (!Save.Data.sound || voices == null) return;
            float now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(cue, out var last) && now - last < Cooldown(cue)) return;
            var clip = Clip("Audio/" + cue);
            if (clip == null) return;
            lastPlayed[cue] = now;

            // a free voice if there is one, else the oldest
            AudioSource s = null;
            for (int i = 0; i < voices.Length && s == null; i++)
            {
                var v = voices[(nextVoice + i) % voices.Length];
                if (!v.isPlaying) s = v;
            }
            if (s == null) s = voices[nextVoice];
            nextVoice = (System.Array.IndexOf(voices, s) + 1) % voices.Length;

            s.clip = clip;
            s.volume = volume;
            s.pitch = pitch * (Varied(cue) ? Random.Range(0.96f, 1.04f) : 1f);
            s.Play();
        }

        public static void Tap() => Play(Cue.Tap, 0.6f);

        public static void Haptic(string kind)
        {
            if (!Save.Data.vibration) return;
#if UNITY_ANDROID || UNITY_IOS
            if (kind == "error" || kind == "success") Handheld.Vibrate();
#endif
        }

        // ------------------------------------------------------------ music

        static float MusicTarget => MusicVolume * duck;

        /// Switches to a music track (Cue.MusicMenu / Cue.MusicGame), crossfading. Same track: nothing happens.
        public static void Music(string name)
        {
            if (name == track) return;
            track = name;
            RefreshMusic();
        }

        /// Starts, swaps or fades out the music to match the current track and the Music setting.
        public static void RefreshMusic()
        {
            if (music == null) return;
            var clip = Save.Data.music && track != null ? Clip("Audio/Music/" + track) : null;
            if (clip != null && music.clip == clip && music.isPlaying) { FadeTo(music, MusicTarget, CrossFade); return; }

            // the current track becomes the old one and fades out; the other source takes the new track
            (music, musicOld) = (musicOld, music);
            if (musicOld.isPlaying) FadeTo(musicOld, 0, CrossFade, stop: true);
            music.DOKill();
            music.Stop();
            if (clip == null) return;
            music.clip = clip;
            music.volume = 0;
            music.Play();
            FadeTo(music, MusicTarget, CrossFade);
        }

        /// Lowers the music under a result or an ad (mute = silent), and brings it back.
        public static void Duck(bool on, bool mute = false)
        {
            float d = on ? (mute ? 0f : DuckLevel) : 1f;
            if (Mathf.Approximately(d, duck)) return;
            duck = d;
            if (music != null && music.isPlaying) FadeTo(music, MusicTarget, DuckFade);
        }

        static void FadeTo(AudioSource s, float volume, float time, bool stop = false)
        {
            s.DOKill();
            var t = s.DOFade(volume, time).SetUpdate(true).SetEase(Ease.InOutSine);
            if (stop) t.OnComplete(s.Stop);
        }
    }
}
