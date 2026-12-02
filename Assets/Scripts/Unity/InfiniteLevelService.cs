using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LevelGen.AI;
using LevelGen.Core;
using UnityEngine;

namespace LevelGen.Unity
{
    /// <summary>
    /// Drop this on a GameObject. It gives the game an endless, personalised level supply:
    ///
    ///   LevelData level = await service.NextLevelAsync();     // build the board from it (GameState / your own view)
    ///   ... player plays ...
    ///   service.ReportResult(level, won, movesUsed, retries, secondsSpent);
    ///
    /// ReportResult teaches the AI about the player (skill estimate), appends to a session log that you can export
    /// to retrain the player model, and starts generating the next level in the background while the result screen shows.
    /// Generation runs on a worker thread. (Not available on WebGL, which has no threads.)
    /// </summary>
    public class InfiniteLevelService : MonoBehaviour
    {
        [Header("Assets (drag from the Project window)")]
        public LevelAIConfigAsset ConfigAsset;
        [Tooltip("surrogate.txt produced by the training tool. Optional, but gives much better difficulty accuracy.")]
        public TextAsset SurrogateAsset;
        [Tooltip("player_model.txt produced by 'fit-player'. Optional, defaults are used otherwise.")]
        public TextAsset PlayerModelAsset;

        [Header("Player")]
        public string PlayerId = "local";
        public bool ResetProfileOnStart;

        public PlayerProfile Profile { get; private set; }
        public PlayerModel Model { get; private set; }
        public SurrogateModel Surrogate { get; private set; }

        private InfiniteLevelProvider _provider;
        private Task<LevelData> _pending;
        private int _pendingIndex = -1;
        private readonly object _lock = new object();
        private System.Collections.Generic.List<SessionRecord> _log = new System.Collections.Generic.List<SessionRecord>();
        private int _salt;

        private string ProfilePath { get { return Path.Combine(Application.persistentDataPath, "level_ai_profile_" + PlayerId + ".txt"); } }
        private string LogPath { get { return Path.Combine(Application.persistentDataPath, "level_ai_sessions.csv"); } }

        private void Awake()
        {
            LevelAIConfig cfg = ConfigAsset != null && ConfigAsset.Config != null
                ? ConfigAsset.Config
                : new LevelAIConfig();
            if (cfg.Curve == null) cfg.Curve = new CurveSpec();

            Model = LoadPlayerModel(PlayerModelAsset);
            Surrogate = LoadSurrogate(SurrogateAsset);

            _provider = new InfiniteLevelProvider(cfg.Curve, Surrogate, Model);

            Profile = null;
            if (!ResetProfileOnStart && File.Exists(ProfilePath))
            {
                try { Profile = PlayerProfile.FromText(File.ReadAllText(ProfilePath)); }
                catch (Exception e) { Debug.LogWarning("LevelAI: could not read profile: " + e.Message); }
            }
            if (Profile == null)
            {
                Profile = new PlayerProfile();
                Profile.Id = PlayerId;
            }
        }

        private static PlayerModel LoadPlayerModel(TextAsset asset)
        {
            if (asset == null) return new PlayerModel();
            try
            {
                PlayerModel model = PlayerModel.FromText(asset.text);
                return model ?? new PlayerModel();
            }
            catch (Exception e)
            {
                Debug.LogWarning("LevelAI: player model asset could not be read. Using defaults. " + e.Message);
                return new PlayerModel();
            }
        }

        private static SurrogateModel LoadSurrogate(TextAsset asset)
        {
            if (asset == null) return null;
            try
            {
                SurrogateModel model = SurrogateModel.FromText(asset.text);
                if (model == null)
                    Debug.LogWarning("LevelAI: surrogate asset is invalid or from an older version. Retrain it. Falling back to bot-only generation.");
                return model;
            }
            catch (Exception e)
            {
                Debug.LogWarning("LevelAI: surrogate asset could not be read. Falling back to bot-only generation. " + e.Message);
                return null;
            }
        }

        /// <summary>Replaces the player's profile (used when restoring a cloud save) and saves it.</summary>
        public void ReplaceProfile(string text)
        {
            PlayerProfile p = null;
            try { p = PlayerProfile.FromText(text); } catch (Exception e) { Debug.LogWarning("LevelAI: bad profile text: " + e.Message); }
            if (p == null) return;
            p.Id = PlayerId;
            Profile = p;
            try { File.WriteAllText(ProfilePath, Profile.ToText()); } catch (Exception e) { Debug.LogWarning("LevelAI: could not save profile: " + e.Message); }
            Prefetch();
        }

        /// <summary>The next level for this player. Completes immediately if it was prefetched.</summary>
        public Task<LevelData> NextLevelAsync()
        {
            lock (_lock)
            {
                if (_pending != null && _pendingIndex == Profile.NextIndex)
                {
                    Task<LevelData> t = _pending;
                    _pending = null;
                    return t;
                }
            }
            return StartGenerate(Profile.NextIndex, ++_salt);
        }

        /// <summary>Generate the level that comes after the current one. ReportResult calls this for you.</summary>
        public void Prefetch()
        {
            lock (_lock)
            {
                if (_pending != null && _pendingIndex == Profile.NextIndex) return;
                _pendingIndex = Profile.NextIndex;
                _pending = StartGenerate(Profile.NextIndex, 0);
            }
        }

        private Task<LevelData> StartGenerate(int index, int salt)
        {
            // snapshot, so the worker thread never reads a profile that the main thread is changing
            PlayerProfile snap = PlayerProfile.FromText(Profile.ToText());
            return Task.Run(() =>
            {
                try { return _provider.Generate(snap, index, salt, null); }
                catch (Exception e)
                {
                    Debug.LogError("LevelAI generate failed (level " + (index + 1) + "): " + e);
                    throw;
                }
            });
        }

        /// <summary>Call when the player finishes (or fails) a level. Retries = how many times they restarted this level.</summary>
        public void ReportResult(LevelData level, bool won, int movesUsed, int retries, float seconds)
        {
            if (level == null) { Debug.LogError("LevelAI: ReportResult called with a null level"); return; }
            if (Model == null) Model = new PlayerModel();
            if (Profile == null) { Profile = new PlayerProfile(); Profile.Id = PlayerId; }

            SessionRecord rec = null;
            try
            {
                rec = new SessionRecord();
                rec.PlayerId = Profile.Id;
                rec.LevelIndex = level.Index;
                rec.LevelId = level.Id;
                rec.Seed = level.Seed;
                rec.LevelDifficulty = level.Difficulty;
                rec.SkillBefore = Profile.Skill;
                rec.Win = won;
                rec.MovesUsed = movesUsed;
                rec.MovesTotal = level.Moves;
                rec.Retries = retries;
                rec.Seconds = seconds;
                rec.Timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                if (_log == null) _log = new System.Collections.Generic.List<SessionRecord>();
                _log.Add(rec);
            }
            catch (Exception e) { Debug.LogError("LevelAI ReportResult[record]: " + e); }

            // A level that needed several tries is evidence that it was harder than predicted for this player.
            bool effectiveWin = won && retries == 0;
            try { Model.Update(Profile, level.Difficulty, effectiveWin); }
            catch (Exception e) { Debug.LogError("LevelAI ReportResult[model]: " + e); Profile.NextIndex = Math.Max(Profile.NextIndex, level.Index + 1); }

            // Failing a level does not move the player on: the next generated level keeps the same number (and is
            // tuned for the lower skill estimate).
            if (!won) Profile.NextIndex = level.Index;

            try { if (rec != null) SaveState(rec); }
            catch (Exception e) { Debug.LogError("LevelAI ReportResult[save]: " + e); }
            try { Prefetch(); }
            catch (Exception e) { Debug.LogError("LevelAI ReportResult[prefetch]: " + e); }
        }

        private void SaveState(SessionRecord rec)
        {
            try
            {
                File.WriteAllText(ProfilePath, Profile.ToText());
                bool exists = File.Exists(LogPath);
                using (StreamWriter w = new StreamWriter(LogPath, true, new UTF8Encoding(false)))
                {
                    if (!exists) w.WriteLine(SessionRecord.Header);
                    w.WriteLine(rec.ToCsv());
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("LevelAI: could not save state: " + e.Message);
            }
        }

        /// <summary>Path of the CSV session log. Collect these from testers/players and feed them to the player-model trainer.</summary>
        public string SessionLogPath { get { return LogPath; } }

        [ContextMenu("Print profile")]
        private void PrintProfile()
        {
            Debug.Log(Profile.ToText());
        }
    }
}
