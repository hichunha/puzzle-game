using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using LevelGen.Core;
using LevelGen.Unity;
using UnityEngine;
using UnityEngine.Networking;

namespace LevelGen.Game
{
    /// <summary>
    /// Mirrors the player's data to a Supabase (Postgres) project over its REST API, offline-first:
    /// the game always plays from the local data; this component pushes changes in the background and, on a fresh
    /// install, restores the cloud copy. The player is an anonymous Supabase user (no login screen). Put one in the scene
    /// (menu Level AI / Cloud / Add Supabase Sync), paste the project URL and the anon key.
    /// </summary>
    public class CloudSave : MonoBehaviour
    {
        [Tooltip("https://xxxx.supabase.co")] public string Url = "";
        [Tooltip("Project Settings -> API -> anon / publishable key")] public string AnonKey = "";
        public InfiniteLevelService Service;
        public bool Enabled = true;
        public float PushInterval = 4f;
        public bool Log = true;

        /// <summary>PlayerPrefs keys mirrored to the cloud (quests, stats, name...). New features add their keys here.</summary>
        public static readonly List<string> IntKeys = new List<string>
        {
            "levelai_quest_day", "levelai_quest_coins",
            "levelai_quest_p_0", "levelai_quest_p_1", "levelai_quest_p_2", "levelai_quest_p_3",
            "levelai_quest_c_0", "levelai_quest_c_1", "levelai_quest_c_2", "levelai_quest_c_3",
            "levelai_quest_p_4", "levelai_quest_p_5", "levelai_quest_c_4", "levelai_quest_c_5",
            "levelai_quest_salt", "levelai_quest_bonus", "levelai_ach_claimed", "levelai_stat_dots", "levelai_ci_total", "levelai_stat_quests", "levelai_stat_helpers", "levelai_ci_streak", "levelai_ci_last",
            "levelai_stat_loops", "levelai_stat_wins",
        };
        public static readonly List<string> StringKeys = new List<string> { "levelai_name", "levelai_avatar", "levelai_avatar_url" };

        public static CloudSave Instance { get; private set; }
        public static event Action Synced;

        private static readonly Dictionary<string, Sprite> LeaderboardAvatarCache = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, List<Action<Sprite>>> LeaderboardAvatarPending = new Dictionary<string, List<Action<Sprite>>>();

        private const string KRefresh = "levelai_sb_refresh";
        private const string KUser = "levelai_sb_user";
        private const string KGoogle = "levelai_sb_google";
        private const string KEmail = "levelai_sb_email";
        // the one anonymous account of this device: kept while signed in with Google, so signing out goes back to it
        private const string KAnonRefresh = "levelai_sb_anon_refresh";
        private const string KAnonUser = "levelai_sb_anon_user";
        private const string KAnonExpectedNext = "levelai_sb_anon_expected_next";
        private const string KPendingPlayerWipe = "levelai_pending_player_wipe";
        private const string KPendingPlayerWipeType = "levelai_pending_player_wipe_type";
        private const string KGuestTransferSource = "levelai_guest_transfer_source";
        private const string KGuestTransferGoogle = "levelai_guest_transfer_google";
        private const int Port = 47821;
        private const string DeepLink = "datn://auth";

        public static bool IsGoogle { get { return PlayerPrefs.GetInt(KGoogle, 0) == 1; } }
        public static string Email { get { return PlayerPrefs.GetString(KEmail, ""); } }
        public static string UserId
        {
            get { return Instance != null && !string.IsNullOrEmpty(Instance._uid) ? Instance._uid : PlayerPrefs.GetString(KUser, ""); }
        }
        public static bool Online { get { return Instance != null && Instance._ready; } }
        public static bool PlayerWipePending
        {
            get { return Instance != null && !string.IsNullOrEmpty(Instance._uid)
                && HasPendingPlayerWipe(Instance._uid); }
        }
        public static bool LoginBusy { get; private set; }
        public static event Action AccountChanged;

        private volatile string _cb;

        private string _access = "";
        private string _uid = "";
        private bool _ready;
        private bool _busy;
        private bool _dirty;
        private float _last;
        private bool _started;          // Start() has waited for the local profile: sync attempts may begin
        private bool _syncing;          // a SyncStart is running
        private float _lastSyncTry = -100f;
        private bool _signInBusy;       // only one sign-in at a time (refresh tokens rotate: two at once would burn the token)
        private bool _playerWipeBusy;
        private readonly HashSet<int> _levelQueue = new HashSet<int>();
        private readonly List<string> _sessionQueue = new List<string>();

        // ---- rows (flat, so JsonUtility can write them)
        [Serializable] public class LbRow { public string user_id; public string name; public string avatar; public int levels; public int stars; public int rank_levels; public int rank_stars; }
        [Serializable] private class LbOut { public string user_id; public string name; public string avatar; public int levels; public int stars; public string updated_at; }
        [Serializable] private class LbList { public LbRow[] items; }
        [Serializable] private class UrlResp { public string url; }
        [Serializable] private class UserMeta { public string full_name; public string name; public string avatar_url; public string picture; }
        [Serializable] private class UserResp { public string id; public string email; public UserMeta user_metadata; }
        [Serializable] private class AuthUser { public string id; }
        [Serializable] private class AuthResp { public string access_token; public string refresh_token; public AuthUser user; }

        [Serializable]
        private class StateRow
        {
            public string user_id; public string profile_text; public int next_index; public int hearts;
            public long hearts_stamp; public int coins; public string boosters; public string extras; public string updated_at;
        }
        [Serializable] private class StateList { public StateRow[] items; }

        [Serializable]
        private class LevelRow
        {
            public string user_id; public int level_index; public int stars; public string level_json; public string updated_at;
        }
        [Serializable] private class LevelList { public LevelRow[] items; }

        [Serializable]
        private class SessionRow
        {
            public string user_id; public int level_index; public string level_id; public float difficulty; public bool win;
            public int moves_used; public int moves_total; public int retries; public float seconds; public float skill_after;
        }

        // ------------------------------------------------------------------ static API (safe to call without an instance)

        public static void MarkDirty()
        {
            if (Instance != null) Instance._dirty = true;
        }

        public static void QueueLevel(int index)
        {
            if (Instance != null) Instance._levelQueue.Add(index);
        }

        public static void LogSession(LevelData level, bool won, int movesUsed, int retries, float seconds, float skillAfter)
        {
            if (Instance == null || level == null) return;
            SessionRow r = new SessionRow();
            r.user_id = Instance._uid;
            r.level_index = level.Index;
            r.level_id = level.Id;
            r.difficulty = level.Difficulty;
            r.win = won;
            r.moves_used = movesUsed;
            r.moves_total = level.Moves;
            r.retries = retries;
            r.seconds = seconds;
            r.skill_after = skillAfter;
            Instance._sessionQueue.Add(JsonUtility.ToJson(r));
            Instance._dirty = true;
        }

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            _staleLink = Application.absoluteURL;   // the link the app was started with: never a reply to a login we start later
            Application.deepLinkActivated += OnDeepLink;
        }

        private static string _staleLink = "";

        private void OnDeepLink(string url)
        {
            if (string.IsNullOrEmpty(url) || !url.StartsWith("datn://")) return;
            if (url == _staleLink) return;
            // the answer can be in the fragment (#access_token=...) and/or the query (?error=...): merge both
            string frag = "", query = "";
            int h = url.IndexOf('#');
            string head = h >= 0 ? url.Substring(0, h) : url;
            if (h >= 0) frag = url.Substring(h + 1);
            int q = head.IndexOf('?');
            if (q >= 0) query = head.Substring(q + 1);
            _cb = frag.Length > 0 && query.Length > 0 ? frag + "&" + query : frag + query;
            if (_cb.Length == 0) _cb = "error_description=Không nhận được kết quả đăng nhập";
        }

        private void OnDestroy()
        {
            Application.deepLinkActivated -= OnDeepLink;
            if (Instance == this) Instance = null;
        }

        private IEnumerator Start()
        {
            if (!Enabled) yield break;
            if (string.IsNullOrEmpty(Url) || string.IsNullOrEmpty(AnonKey))
            {
                Debug.LogWarning("CloudSave: Url / AnonKey are empty, cloud sync is off.");
                yield break;
            }
            if (Service == null) Service = FindService();
            for (int i = 0; Service != null && Service.Profile == null && i < 300; i++) yield return null;
            _started = true;
            yield return SyncRoutine();
        }

        private IEnumerator SyncRoutine()
        {
            _syncing = true;
            yield return SyncStart();
            _syncing = false;
            _lastSyncTry = Time.unscaledTime;
        }

        private void Update()
        {
            if (!Enabled) return;
            if (!_ready)
            {
                // the first sync failed (started offline, server unreachable...): keep trying until it works,
                // then the local progress (e.g. level 35) is uploaded over the older cloud copy (level 32)
                if (_started && !_syncing && !LoginBusy && Time.unscaledTime - _lastSyncTry >= 10f
                    && Application.internetReachability != NetworkReachability.NotReachable)
                {
                    _lastSyncTry = Time.unscaledTime;
                    StartCoroutine(SyncRoutine());
                }
                return;
            }
            if (HasPendingPlayerWipe(_uid))
            {
                // Keep a failed/offline account wipe queued; never republish data while deletion is pending.
                if (!_busy && !_playerWipeBusy && Time.unscaledTime - _lastSyncTry >= 10f
                    && Application.internetReachability != NetworkReachability.NotReachable)
                {
                    _lastSyncTry = Time.unscaledTime;
                    StartCoroutine(DeleteCurrentPlayerCloudData(_uid, null));
                }
                return;
            }
            if (_busy) return;
            if (!_dirty && _levelQueue.Count == 0 && _sessionQueue.Count == 0) return;
            if (Time.unscaledTime - _last < PushInterval) return;
            StartCoroutine(Push());
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused && !_ready) _lastSyncTry = -100f;   // back in the app: retry the sync right away
            if (paused && _ready && !_busy && !HasPendingPlayerWipe(_uid)
                && (_dirty || _levelQueue.Count > 0 || _sessionQueue.Count > 0)) StartCoroutine(Push());
        }

        // ------------------------------------------------------------------ first sync: restore or push

        private IEnumerator SyncStart()
        {
            yield return SignIn();
            if (string.IsNullOrEmpty(_uid)) yield break;
            KeepOnlyLatestGuest();

            // A wipe requested while offline must run before any cloud state can be restored.
            if (HasPendingPlayerWipe(_uid))
            {
                bool wiped = false;
                yield return DeleteCurrentPlayerCloudData(_uid, ok => wiped = ok);
                if (!wiped)
                {
                    // Stay usable for gameplay and account switching, but never restore or upload
                    // this account's old state while its deletion is still pending.
                    _ready = true;
                    if (Synced != null) Synced();
                    if (AccountChanged != null) AccountChanged();
                    yield break;
                }
            }

            long code = 0; string text = null;
            yield return Request("GET", "/rest/v1/player_state?select=*&user_id=eq." + _uid, null, (c, t) => { code = c; text = t; }, null);
            if (code != 200) { Say("could not read state (" + code + "): " + text); yield break; }

            StateRow remote = null;
            StateList sl = JsonUtility.FromJson<StateList>("{\"items\":" + text + "}");
            if (sl != null && sl.items != null && sl.items.Length > 0) remote = sl.items[0];

            int localNext = Service != null && Service.Profile != null ? Service.Profile.NextIndex : 0;
            if (remote != null && remote.next_index > localNext)
            {
                Say("restoring from the cloud (level " + (remote.next_index + 1) + ")");
                yield return Restore(remote);
            }
            else
            {
                // Merge cloud results even when the level index is equal. The state row can be current
                // while a local device is missing one or more per-level star records.
                yield return RestoreLevelResults();

                // local is ahead (or equal, or the cloud is empty): upload everything we have
                _dirty = true;
                QueueAllLocalLevels();
            }

            _ready = true;
            StartCoroutine(LoadAvatar(false));
            if (Synced != null) Synced();
        }

        private void QueueAllLocalLevels()
        {
            try
            {
                string dir = Path.Combine(Application.persistentDataPath, "levels");
                if (!Directory.Exists(dir)) return;
                foreach (string f in Directory.GetFiles(dir, "level_*.json"))
                {
                    int idx;
                    string n = Path.GetFileNameWithoutExtension(f).Substring("level_".Length);
                    if (int.TryParse(n, out idx)) _levelQueue.Add(idx);
                }
            }
            catch (Exception e) { Say("scan failed: " + e.Message); }
        }

        private IEnumerator Restore(StateRow r)
        {
            if (Service != null && !string.IsNullOrEmpty(r.profile_text)) Service.ReplaceProfile(r.profile_text);

            PlayerPrefs.SetInt("levelai_hearts", r.hearts);
            PlayerPrefs.SetString("levelai_hearts_t", r.hearts_stamp.ToString());
            PlayerPrefs.SetInt("levelai_coins", r.coins);
            if (!string.IsNullOrEmpty(r.boosters))
            {
                string[] p = r.boosters.Split(',');
                for (int i = 0; i < p.Length; i++)
                {
                    int v;
                    if (int.TryParse(p[i], out v)) PlayerPrefs.SetInt("levelai_booster_" + i, v);
                }
            }
            ApplyExtras(r.extras);
            PlayerPrefs.Save();

            yield return RestoreLevelResults();
            CoinWallet.Add(0);   // tells the UI that the coin balance changed
        }

        private IEnumerator RestoreLevelResults()
        {
            long code = 0; string text = null;
            yield return Request("GET", "/rest/v1/level_results?select=level_index,stars,level_json&user_id=eq." + _uid + "&limit=5000",
                null, (c, t) => { code = c; text = t; }, null);
            if (code != 200)
            {
                Say("could not restore level results (" + code + "): " + text);
                yield break;
            }

            LevelList ll = JsonUtility.FromJson<LevelList>("{\"items\":" + text + "}");
            if (ll == null || ll.items == null) yield break;
            for (int i = 0; i < ll.items.Length; i++)
            {
                LevelRow row = ll.items[i];
                if (!string.IsNullOrEmpty(row.level_json)) LevelStore.WriteRaw(row.level_index, row.level_json);
                if (row.stars > 0) LevelStore.ForceStars(row.level_index, row.stars);
            }
        }

        // ------------------------------------------------------------------ extras (quests, stats, name)

        // one line per key: "i|key|value" (int) or "s|key|escaped value" (string)
        private static string BuildExtras()
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < IntKeys.Count; i++)
                if (PlayerPrefs.HasKey(IntKeys[i]))
                    sb.Append("i|").Append(IntKeys[i]).Append('|').Append(PlayerPrefs.GetInt(IntKeys[i])).Append('\n');
            for (int i = 0; i < StringKeys.Count; i++)
                if (PlayerPrefs.HasKey(StringKeys[i]))
                    sb.Append("s|").Append(StringKeys[i]).Append('|').Append(Uri.EscapeDataString(PlayerPrefs.GetString(StringKeys[i]))).Append('\n');
            return sb.ToString();
        }

        private static void ApplyExtras(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string[] p = lines[i].Split(new char[] { '|' }, 3);
                if (p.Length < 3) continue;
                if (p[0] == "i")
                {
                    int v;
                    if (IntKeys.Contains(p[1]) && int.TryParse(p[2], out v)) PlayerPrefs.SetInt(p[1], v);
                }
                else if (p[0] == "s" && StringKeys.Contains(p[1]))
                {
                    PlayerPrefs.SetString(p[1], Uri.UnescapeDataString(p[2]));
                }
            }
        }

        // ------------------------------------------------------------------ push

        private IEnumerator Push()
        {
            _busy = true;
            _last = Time.unscaledTime;
            bool ok = true;

            if (_dirty)
            {
                _dirty = false;
                StateRow s = new StateRow();
                s.user_id = _uid;
                s.profile_text = Service != null && Service.Profile != null ? Service.Profile.ToText() : "";
                s.next_index = Service != null && Service.Profile != null ? Service.Profile.NextIndex : 0;
                s.hearts = PlayerPrefs.GetInt("levelai_hearts", HeartSystem.Max);
                long st; long.TryParse(PlayerPrefs.GetString("levelai_hearts_t", "0"), out st);
                s.hearts_stamp = st;
                s.coins = PlayerPrefs.GetInt("levelai_coins", CoinWallet.StartCoins);
                StringBuilder b = new StringBuilder();
                for (int i = 0; i < 6; i++) { if (i > 0) b.Append(','); b.Append(BoosterInventory.Count((Booster)i)); }
                s.boosters = b.ToString();
                s.extras = BuildExtras();
                s.updated_at = DateTime.UtcNow.ToString("o");

                long code = 0; string text = null;
                yield return Request("POST", "/rest/v1/player_state?on_conflict=user_id", JsonUtility.ToJson(s),
                    (c, t) => { code = c; text = t; }, "resolution=merge-duplicates,return=minimal");
                if (code < 200 || code >= 300) { ok = false; _dirty = true; Say("state push failed (" + code + "): " + text); }
            }

            if (ok) yield return PushLeaderboard(false);

            if (_levelQueue.Count > 0)
            {
                List<int> idx = new List<int>(_levelQueue);
                _levelQueue.Clear();
                StringBuilder sb = new StringBuilder("[");
                int n = 0;
                for (int i = 0; i < idx.Count; i++)
                {
                    string raw = LevelStore.ReadRaw(idx[i]);
                    if (raw == null) continue;
                    LevelRow r = new LevelRow();
                    r.user_id = _uid; r.level_index = idx[i]; r.stars = LevelStore.Stars(idx[i]);
                    r.level_json = raw; r.updated_at = DateTime.UtcNow.ToString("o");
                    if (n++ > 0) sb.Append(',');
                    sb.Append(JsonUtility.ToJson(r));
                }
                sb.Append(']');
                if (n > 0)
                {
                    long code = 0; string text = null;
                    yield return Request("POST", "/rest/v1/level_results?on_conflict=user_id,level_index", sb.ToString(),
                        (c, t) => { code = c; text = t; }, "resolution=merge-duplicates,return=minimal");
                    if (code < 200 || code >= 300)
                    {
                        ok = false;
                        for (int i = 0; i < idx.Count; i++) _levelQueue.Add(idx[i]);
                        Say("level push failed (" + code + "): " + text);
                    }
                }
            }

            if (_sessionQueue.Count > 0)
            {
                List<string> rows = new List<string>(_sessionQueue);
                _sessionQueue.Clear();
                long code = 0; string text = null;
                yield return Request("POST", "/rest/v1/sessions", ("[" + string.Join(",", rows.ToArray()) + "]").Replace("\"user_id\":\"\"", "\"user_id\":\"" + _uid + "\""),
                    (c, t) => { code = c; text = t; }, "return=minimal");
                if (code < 200 || code >= 300)
                {
                    ok = false;
                    _sessionQueue.InsertRange(0, rows);
                    Say("session push failed (" + code + "): " + text);
                }
            }

            if (ok) Say("synced");
            _busy = false;
        }


        // ------------------------------------------------------------------ leaderboard

        private string _lbSig = "";

        /// <summary>Publishes my levels / stars / name / avatar to the public leaderboard table (only when something changed).</summary>
        private IEnumerator PushLeaderboard(bool force)
        {
            AchievementSystem.Snapshot snap = AchievementSystem.Now();
            string nm = PageKit.PlayerName;
            string av = AvatarKit.Choice;
            string sig = snap.Levels + "|" + snap.Stars + "|" + nm + "|" + av + "|" + _uid;
            if (!force && sig == _lbSig) yield break;
            LbOut o = new LbOut();
            o.user_id = _uid; o.name = nm; o.avatar = av; o.levels = snap.Levels; o.stars = snap.Stars;
            o.updated_at = DateTime.UtcNow.ToString("o");
            long code = 0; string text = null;
            yield return Request("POST", "/rest/v1/leaderboard?on_conflict=user_id", JsonUtility.ToJson(o),
                (c, t) => { code = c; text = t; }, "resolution=merge-duplicates,return=minimal");
            if (code >= 200 && code < 300) _lbSig = sig;
            else Say("leaderboard push failed (" + code + "): " + text);
        }

        /// <summary>top 50 of one board, my own row, and how many players there are. err == null on success.</summary>
        public static void LoadLeaderboard(bool byStars, Action<LbRow[], LbRow, int, string> done)
        {
            if (Instance == null) { done(null, null, 0, "Không thấy đối tượng CloudSave trong scene. Chạy menu Level AI → Cloud → Add Supabase Sync."); return; }
            if (string.IsNullOrEmpty(Instance.Url) || string.IsNullOrEmpty(Instance.AnonKey)) { done(null, null, 0, "CloudSave chưa có Url / Anon Key. Điền trong Inspector của đối tượng CloudSave."); return; }
            Instance.StartCoroutine(Instance.LeaderboardFlow(byStars, done));
        }

        public static void LoadLeaderboardAvatar(string userId, Action<Sprite> done)
        {
            if (string.IsNullOrEmpty(userId)) { if (done != null) done(null); return; }
            if (LeaderboardAvatarCache.TryGetValue(userId, out Sprite cached))
            {
                if (done != null) done(cached);
                return;
            }
            if (LeaderboardAvatarPending.TryGetValue(userId, out List<Action<Sprite>> waiters))
            {
                if (done != null) waiters.Add(done);
                return;
            }
            if (Instance == null || !Instance._ready || string.IsNullOrEmpty(Instance.Url))
            {
                if (done != null) done(null);
                return;
            }

            List<Action<Sprite>> callbacks = new List<Action<Sprite>>();
            if (done != null) callbacks.Add(done);
            LeaderboardAvatarPending[userId] = callbacks;
            Instance.StartCoroutine(Instance.LoadLeaderboardAvatarFlow(userId));
        }

        private IEnumerator LoadLeaderboardAvatarFlow(string userId)
        {
            Sprite photo = null;
            string objectPath = "avatars/" + Uri.EscapeDataString(userId) + "/avatar.png";
            string[] routes =
            {
                "/storage/v1/object/authenticated/" + objectPath,
                "/storage/v1/object/public/" + objectPath
            };
            long responseCode = 0;
            string responseError = null;
            string responseBody = null;
            string failedRoute = null;
            for (int i = 0; i < routes.Length && photo == null; i++)
            {
                using (UnityWebRequest r = UnityWebRequest.Get(Url.TrimEnd('/') + routes[i]))
                {
                    r.SetRequestHeader("apikey", AnonKey);
                    if (i == 0 && !string.IsNullOrEmpty(_access)) r.SetRequestHeader("Authorization", "Bearer " + _access);
                    yield return r.SendWebRequest();
                    responseCode = r.responseCode;
                    responseError = r.error;
                    responseBody = r.downloadHandler != null ? r.downloadHandler.text : null;
                    failedRoute = routes[i];
                    if (r.result == UnityWebRequest.Result.Success)
                        photo = AvatarKit.SpriteFromPng(r.downloadHandler.data);
                }
            }
            if (photo == null) Say("leaderboard avatar unavailable for " + userId + " via " + failedRoute
                + " (" + responseCode + "): " + responseError + " | " + responseBody);

            if (photo != null) LeaderboardAvatarCache[userId] = photo;
            if (!LeaderboardAvatarPending.TryGetValue(userId, out List<Action<Sprite>> callbacks)) yield break;
            LeaderboardAvatarPending.Remove(userId);
            for (int i = 0; i < callbacks.Count; i++)
                if (callbacks[i] != null) callbacks[i](photo);
        }

        private IEnumerator LeaderboardFlow(bool byStars, Action<LbRow[], LbRow, int, string> done)
        {
            // wait for the first sign-in (started in Start), then try once ourselves
            for (float w = 0f; string.IsNullOrEmpty(_uid) && w < 8f; w += Time.unscaledDeltaTime) yield return null;
            if (string.IsNullOrEmpty(_uid)) yield return SignIn();
            if (string.IsNullOrEmpty(_uid))
            {
                done(null, null, 0, "Không đăng nhập được vào máy chủ. Kiểm tra mạng và xem Console (dòng 'CloudSave: anonymous sign-in failed').");
                yield break;
            }
            yield return PushLeaderboard(true);
            string sel = "select=user_id,name,avatar,levels,stars,rank_levels,rank_stars";
            string order = byStars ? "rank_stars.asc" : "rank_levels.asc";
            long code = 0; string text = null; string range = null;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                using (UnityWebRequest r = UnityWebRequest.Get(Url.TrimEnd('/') + "/rest/v1/leaderboard_ranked?" + sel + "&order=" + order + "&limit=50"))
                {
                    r.SetRequestHeader("apikey", AnonKey);
                    r.SetRequestHeader("Authorization", "Bearer " + _access);
                    r.SetRequestHeader("Prefer", "count=exact");
                    yield return r.SendWebRequest();
                    code = r.responseCode;
                    text = r.downloadHandler.text;
                    range = r.GetResponseHeader("Content-Range");
                }
                if (code == 401 || code == 403) { yield return SignIn(); continue; }
                break;
            }
            if (code != 200)
            {
                Say("leaderboard failed (" + code + "): " + text);
                done(null, null, 0, "Không tải được bảng xếp hạng (" + code + "). Đã chạy lệnh SQL tạo bảng chưa?");
                yield break;
            }
            LbList l = JsonUtility.FromJson<LbList>("{\"items\":" + text + "}");
            LbRow[] rows = l != null && l.items != null ? l.items : new LbRow[0];
            int total = rows.Length;
            if (!string.IsNullOrEmpty(range))
            {
                int slash = range.IndexOf('/');
                int t;
                if (slash >= 0 && int.TryParse(range.Substring(slash + 1), out t)) total = t;
            }
            LbRow me = null;
            for (int i = 0; i < rows.Length; i++) if (rows[i].user_id == _uid) me = rows[i];
            if (me == null)
            {
                long mc = 0; string mt = null;
                yield return Request("GET", "/rest/v1/leaderboard_ranked?" + sel + "&user_id=eq." + _uid, null, (c, t) => { mc = c; mt = t; }, null);
                if (mc == 200)
                {
                    LbList ml = JsonUtility.FromJson<LbList>("{\"items\":" + mt + "}");
                    if (ml != null && ml.items != null && ml.items.Length > 0) me = ml.items[0];
                }
            }
            done(rows, me, total, null);
        }

        // ------------------------------------------------------------------ Google login (Supabase OAuth through the browser)

        /// <summary>
        /// Opens Google sign-in as a separate account. Guest progress is synced first; if Google already has a save,
        /// done(null) on success, done(message) on failure.
        /// </summary>
        public static void BeginGoogleLogin(Action<string> done)
        {
            if (Instance == null || !Instance._ready) { if (done != null) done("Chưa kết nối được máy chủ. Kiểm tra mạng rồi thử lại."); return; }
            if (LoginBusy) return;
            Instance.StartCoroutine(Instance.GoogleFlow(done));
        }

        public static bool SignOut(Action<string> done)
        {
            if (Instance == null || LoginBusy || !Online
                || Application.internetReachability == NetworkReachability.NotReachable) return false;
            Instance.StartCoroutine(Instance.SignOutFlow(done));
            return true;
        }

        /// <summary>Schedules a wipe for only the currently selected player account. The guest token is left intact.</summary>
        public static void WipeCurrentPlayerCloudData()
        {
            if (Instance == null) return;
            string uid = Instance._uid;
            if (string.IsNullOrEmpty(uid)) uid = PlayerPrefs.GetString(KUser, "");
            SchedulePlayerCloudWipe(uid);
        }

        private static string PendingWipeKey(string uid) { return KPendingPlayerWipe + "_" + uid; }
        private static string PendingWipeTypeKey(string uid) { return KPendingPlayerWipeType + "_" + uid; }

        private static bool HasPendingPlayerWipe(string uid)
        {
            if (string.IsNullOrEmpty(uid)) return false;
            return PlayerPrefs.HasKey(PendingWipeKey(uid)) || PlayerPrefs.GetString(KPendingPlayerWipe, "") == uid;
        }

        private static void SchedulePlayerCloudWipe(string uid)
        {
            if (Instance == null || string.IsNullOrEmpty(uid)) return;
            PlayerPrefs.SetInt(PendingWipeKey(uid), 1);
            PlayerPrefs.SetString(PendingWipeTypeKey(uid), "manual");
            PlayerPrefs.Save();
            if (Instance._ready && Instance._uid == uid && !Instance._playerWipeBusy)
                Instance.StartCoroutine(Instance.DeleteCurrentPlayerCloudData(uid, null));
        }

        private static void ScheduleTransferredGuestWipe(string uid)
        {
            if (Instance == null || string.IsNullOrEmpty(uid)) return;
            PlayerPrefs.SetInt(PendingWipeKey(uid), 1);
            PlayerPrefs.SetString(PendingWipeTypeKey(uid), "transfer");
            PlayerPrefs.Save();
        }

        private static void ClearLegacyTransferWipe(string uid)
        {
            if (string.IsNullOrEmpty(uid)) return;
            string typeKey = PendingWipeTypeKey(uid);
            // Old builds used the same marker for guest-transfer wipes and had no type key.
            // When Google already has its own save, that old marker must not erase the guest.
            if (PlayerPrefs.HasKey(PendingWipeKey(uid))
                && (!PlayerPrefs.HasKey(typeKey) || PlayerPrefs.GetString(typeKey, "") == "transfer"))
            {
                PlayerPrefs.DeleteKey(PendingWipeKey(uid));
                PlayerPrefs.DeleteKey(typeKey);
            }
            if (PlayerPrefs.GetString(KPendingPlayerWipe, "") == uid)
                PlayerPrefs.DeleteKey(KPendingPlayerWipe);
            PlayerPrefs.Save();
        }

        private IEnumerator DeleteCurrentPlayerCloudData(string targetUid, Action<bool> done)
        {
            if (_playerWipeBusy) { if (done != null) done(false); yield break; }
            _playerWipeBusy = true;
            LoginBusy = true;
            while (_busy) yield return null;
            // Account switching while a wipe is queued must never redirect it to the guest account.
            if (string.IsNullOrEmpty(targetUid) || targetUid != _uid)
            {
                _playerWipeBusy = false;
                LoginBusy = false;
                if (done != null) done(false);
                yield break;
            }
            _busy = true;
            _dirty = false;
            _levelQueue.Clear();
            _sessionQueue.Clear();

            // These rows are filtered by the active user's ID; the saved guest account is never touched.
            string[] paths = {
                "/rest/v1/player_state?user_id=eq." + targetUid,
                "/rest/v1/level_results?user_id=eq." + targetUid,
                "/rest/v1/leaderboard?user_id=eq." + targetUid
            };
            bool ok = true;
            for (int i = 0; i < paths.Length; i++)
            {
                long code = 0; string text = null;
                yield return Request("DELETE", paths[i], null, (c, t) => { code = c; text = t; }, null);
                if (code < 200 || code >= 300)
                {
                    ok = false;
                    Say("player data delete failed (" + code + "): " + text);
                    break;
                }
            }
            if (ok)
            {
                // Session history is auxiliary; some projects grant insert-only access to this table.
                long sessionCode = 0; string sessionText = null;
                yield return Request("DELETE", "/rest/v1/sessions?user_id=eq." + targetUid, null,
                    (c, t) => { sessionCode = c; sessionText = t; }, null);
                if (sessionCode < 200 || sessionCode >= 300)
                    Say("session history could not be deleted (" + sessionCode + "): " + sessionText);
                PlayerPrefs.DeleteKey(PendingWipeKey(targetUid));
                PlayerPrefs.DeleteKey(PendingWipeTypeKey(targetUid));
                if (PlayerPrefs.GetString(KPendingPlayerWipe, "") == targetUid)
                    PlayerPrefs.DeleteKey(KPendingPlayerWipe);
                _lbSig = "";
                PlayerPrefs.Save();
            }
            _busy = false;
            _playerWipeBusy = false;
            LoginBusy = false;
            if (done != null) done(ok);
        }

        private static string RedirectUri()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            return "http://localhost:" + Port + "/";
#else
            return DeepLink;
#endif
        }

        private static Dictionary<string, string> ParseParams(string s)
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(s)) return d;
            string[] parts = s.Split('&');
            for (int i = 0; i < parts.Length; i++)
            {
                int eq = parts[i].IndexOf('=');
                if (eq <= 0) continue;
                string k = parts[i].Substring(0, eq);
                string v = parts[i].Substring(eq + 1).Replace('+', ' ');
                try { d[k] = Uri.UnescapeDataString(v); } catch { d[k] = v; }
            }
            return d;
        }

        private IEnumerator GoogleFlow(Action<string> done)
        {
            LoginBusy = true;
            string result = "Đăng nhập chưa hoàn tất.";
            string redirect = RedirectUri();
            if (!IsGoogle && !HasPendingPlayerWipe(_uid))
            {
                _dirty = true;
                QueueAllLocalLevels();
                while (_busy) yield return null;
                if (Application.internetReachability == NetworkReachability.NotReachable)
                {
                    result = "Cần kết nối mạng để lưu tài khoản khách trước khi đăng nhập Google.";
                    LoginBusy = false;
                    if (done != null) done(result);
                    yield break;
                }
                yield return Push();
                if (_dirty || _levelQueue.Count > 0)
                {
                    result = "Chưa lưu được tiến trình khách. Hãy thử lại khi kết nối ổn định.";
                    LoginBusy = false;
                    if (done != null) done(result);
                    yield break;
                }

                // Verify the guest snapshot from the server before OAuth can replace local data.
                // A successful HTTP write alone is not enough to risk wiping the only local copy.
                int guestNext = Service != null && Service.Profile != null ? Service.Profile.NextIndex : 0;
                if (guestNext > 0)
                {
                    long verifyCode = 0; string verifyText = null;
                    string guestUid = _uid;
                    yield return Request("GET", "/rest/v1/player_state?select=next_index&user_id=eq." + guestUid,
                        null, (c, t) => { verifyCode = c; verifyText = t; }, null);
                    StateRow guestRemote = null;
                    if (verifyCode == 200)
                    {
                        StateList verifyList = JsonUtility.FromJson<StateList>("{\"items\":" + verifyText + "}");
                        if (verifyList != null && verifyList.items != null && verifyList.items.Length > 0)
                            guestRemote = verifyList.items[0];
                    }
                    if (verifyCode != 200 || guestRemote == null || guestRemote.next_index < guestNext || _uid != guestUid)
                    {
                        result = "Chua xac nhan duoc tien trinh khach tren may chu. Du lieu van duoc giu; hay dong bo lai truoc khi dang nhap Google.";
                        LoginBusy = false;
                        if (done != null) done(result);
                        yield break;
                    }
                }
            }
            // Keep guest and Google as separate player IDs; attempting to link first makes
            // existing Google identities return identity_already_exists and opens OAuth twice.
            bool link = false;

            for (int round = 0; round < 2; round++)
            {
                string authUrl = null;
                if (link)
                {
                    long c = 0; string t = null;
                    yield return Request("GET", "/auth/v1/user/identities/authorize?provider=google&skip_http_redirect=true&redirect_to=" + Uri.EscapeDataString(redirect),
                        null, (cc, tt) => { c = cc; t = tt; }, null);
                    if (c == 200)
                    {
                        UrlResp u = JsonUtility.FromJson<UrlResp>(t);
                        if (u != null && !string.IsNullOrEmpty(u.url)) authUrl = u.url;
                    }
                    else Say("link start failed (" + c + "): " + t + " - falling back to a normal sign-in");
                    if (authUrl == null) link = false;
                }
                if (authUrl == null)
                    authUrl = Url.TrimEnd('/') + "/auth/v1/authorize?provider=google&redirect_to=" + Uri.EscapeDataString(redirect);

                _cb = null;
                StartReceiver();
                Application.OpenURL(authUrl);
                float t0 = Time.realtimeSinceStartup;
                while (_cb == null && Time.realtimeSinceStartup - t0 < 240f) yield return null;
                StopReceiver();
                if (_cb == null) { result = "Hết thời gian chờ đăng nhập. Hãy thử lại."; break; }

                Dictionary<string, string> p = ParseParams(_cb);
                _cb = null;
                string at, rt;
                p.TryGetValue("access_token", out at);
                p.TryGetValue("refresh_token", out rt);

                if (string.IsNullOrEmpty(at))
                {
                    string code, desc;
                    p.TryGetValue("error_code", out code);
                    p.TryGetValue("error_description", out desc);
                    if (code == "identity_already_exists" && link)
                    {
                        link = false;   // that Google account already belongs to someone: sign in to it instead of linking
                        continue;
                    }
                    result = string.IsNullOrEmpty(desc) ? "Đăng nhập bị huỷ." : desc;
                    break;
                }

                // keep the previous (anonymous) session so we can go back to it
                string oldAccess = _access, oldUid = _uid, oldRefresh = PlayerPrefs.GetString(KRefresh, "");
                bool oldWasGoogle = IsGoogle;
                _access = at;
                long uc = 0; string ut = null;
                yield return Request("GET", "/auth/v1/user", null, (cc, tt) => { uc = cc; ut = tt; }, null);
                UserResp user = uc == 200 ? JsonUtility.FromJson<UserResp>(ut) : null;
                if (user == null || string.IsNullOrEmpty(user.id))
                {
                    _access = oldAccess;
                    result = "Không đọc được thông tin tài khoản (" + uc + ").";
                    break;
                }

                if (user.id == oldUid)
                {
                    // This Google identity is already attached to the guest UID. Keep that
                    // session as the return account; deleting it would create a blank guest on logout.
                    if (!string.IsNullOrEmpty(oldRefresh))
                    {
                        PlayerPrefs.SetString(KAnonRefresh, oldRefresh);
                        PlayerPrefs.SetString(KAnonUser, oldUid);
                        PlayerPrefs.SetInt(KAnonExpectedNext, Service != null && Service.Profile != null ? Service.Profile.NextIndex : 0);
                    }
                    StoreSession(user, rt);
                    ApplyGoogleProfile(user);
                    _dirty = true;
                    result = null;
                    break;
                }

                // a different account: does it already have a save?
                _uid = user.id;
                long sc = 0; string st = null;
                yield return Request("GET", "/rest/v1/player_state?select=*&user_id=eq." + _uid, null, (cc, tt) => { sc = cc; st = tt; }, null);
                StateRow remote = null;
                if (sc == 200)
                {
                    StateList sl = JsonUtility.FromJson<StateList>("{\"items\":" + st + "}");
                    if (sl != null && sl.items != null && sl.items.Length > 0) remote = sl.items[0];
                }

                // A failed read is not evidence that the Google account is empty. Restore the
                // previous session and leave its local/guest progress untouched for a retry.
                if (sc != 200 || _uid != user.id)
                {
                    _access = oldAccess;
                    _uid = oldUid;
                    if (oldWasGoogle)
                    {
                        PlayerPrefs.SetString(KRefresh, oldRefresh);
                        PlayerPrefs.SetString(KUser, oldUid);
                        PlayerPrefs.SetInt(KGoogle, 1);
                    }
                    else
                    {
                        PlayerPrefs.SetString(KRefresh, oldRefresh);
                        PlayerPrefs.SetString(KUser, oldUid);
                        PlayerPrefs.DeleteKey(KGoogle);
                        PlayerPrefs.DeleteKey(KEmail);
                    }
                    PlayerPrefs.Save();
                    result = "Khong kiem tra duoc tien trinh Google. Du lieu khach van duoc giu; hay thu lai khi mang on dinh.";
                    break;
                }

                // An existing Google save always wins for the active screen. The guest save was
                // synced before opening OAuth and remains in its own cloud account for sign-out.
                bool take = remote != null;

                // the old anonymous session is still the device's anonymous account: remember it for sign-out
                // (only while we really were anonymous; if we were already Google, the anon token is already stored)
                if (!IsGoogle && !string.IsNullOrEmpty(oldRefresh))
                {
                    PlayerPrefs.SetString(KAnonRefresh, oldRefresh);
                    PlayerPrefs.SetString(KAnonUser, oldUid);
                    PlayerPrefs.SetInt(KAnonExpectedNext, Service != null && Service.Profile != null ? Service.Profile.NextIndex : 0);
                }

                StoreSession(user, rt);
                if (take)
                {
                    // The Google account has its own existing save. Migrate/cancel the old
                    // transfer-wipe marker so signing out keeps this guest UID and progress.
                    if (!oldWasGoogle && !string.IsNullOrEmpty(oldUid))
                    {
                        ClearLegacyTransferWipe(oldUid);
                        if (PlayerPrefs.GetString(KGuestTransferSource, "") == oldUid)
                        {
                            PlayerPrefs.DeleteKey(KGuestTransferSource);
                            PlayerPrefs.DeleteKey(KGuestTransferGoogle);
                            PlayerPrefs.Save();
                        }
                    }
                    LocalData.Wipe(Service);
                    yield return Restore(remote);
                    _levelQueue.Clear();
                }
                else
                {
                    // Defer resetting the guest until SignOutFlow confirms this progress has
                    // actually synced to the empty Google account.
                    if (!oldWasGoogle && !string.IsNullOrEmpty(oldUid) && oldUid != user.id)
                    {
                        PlayerPrefs.SetString(KGuestTransferSource, oldUid);
                        PlayerPrefs.SetString(KGuestTransferGoogle, user.id);
                        PlayerPrefs.Save();
                    }

                    // The Google account is now the owner of the local guest progress.
                    _dirty = true;
                    QueueAllLocalLevels();
                }
                ApplyGoogleProfile(user);
                result = null;
                break;
            }

            LoginBusy = false;
            if (result == null)
            {
                _ready = true;
                if (Synced != null) Synced();
                if (AccountChanged != null) AccountChanged();
            }
            if (done != null) done(result);
        }

        /// <summary>Takes the display name and photo from the Google account (only where the player has not chosen their own).</summary>
        private void ApplyGoogleProfile(UserResp u)
        {
            UserMeta m = u != null ? u.user_metadata : null;
            if (m == null) return;
            string pic = !string.IsNullOrEmpty(m.avatar_url) ? m.avatar_url : m.picture;
            if (!string.IsNullOrEmpty(pic))
            {
                PlayerPrefs.SetString("levelai_avatar_url", pic);
                if (!PlayerPrefs.HasKey("levelai_avatar")) PlayerPrefs.SetString("levelai_avatar", "g");
            }
            PlayerPrefs.Save();
            _dirty = true;
            StartCoroutine(LoadAvatar(true));
        }

        /// <summary>Loads the Google photo (from the disk cache, or downloads it) and hands it to AvatarKit.</summary>
        public static void UploadAvatar(byte[] png)
        {
            if (Instance != null && Instance._ready && png != null) Instance.StartCoroutine(Instance.UploadAvatarFlow(png));
        }

        private IEnumerator UploadAvatarFlow(byte[] png)
        {
            string path = "/storage/v1/object/avatars/" + _uid + "/avatar.png";
            using (UnityWebRequest r = new UnityWebRequest(Url.TrimEnd('/') + path, "POST"))
            {
                r.uploadHandler = new UploadHandlerRaw(png);
                r.downloadHandler = new DownloadHandlerBuffer();
                r.SetRequestHeader("apikey", AnonKey);
                if (!string.IsNullOrEmpty(_access)) r.SetRequestHeader("Authorization", "Bearer " + _access);
                r.SetRequestHeader("Content-Type", "image/png");
                r.SetRequestHeader("x-upsert", "true");
                yield return r.SendWebRequest();
                if (r.result != UnityWebRequest.Result.Success) Say("avatar upload failed (" + r.responseCode + "): " + r.downloadHandler.text);
            }
        }

        private IEnumerator LoadCustomAvatar()
        {
            string file = AvatarKit.CustomFile;
            if (File.Exists(file))
            {
                Sprite s = AvatarKit.SpriteFromPng(File.ReadAllBytes(file));
                if (s != null) AvatarKit.SetCustom(s);
                yield break;
            }
            if (PlayerPrefs.GetString("levelai_avatar", "") != "c" || string.IsNullOrEmpty(_uid)) yield break;
            using (UnityWebRequest r = UnityWebRequest.Get(Url.TrimEnd('/') + "/storage/v1/object/authenticated/avatars/" + _uid + "/avatar.png"))
            {
                r.SetRequestHeader("apikey", AnonKey);
                if (!string.IsNullOrEmpty(_access)) r.SetRequestHeader("Authorization", "Bearer " + _access);
                yield return r.SendWebRequest();
                if (r.result != UnityWebRequest.Result.Success) { Say("avatar download (custom) failed: " + r.responseCode); yield break; }
                byte[] data = r.downloadHandler.data;
                try { File.WriteAllBytes(file, data); } catch (Exception e) { Say("avatar cache: " + e.Message); }
                Sprite s = AvatarKit.SpriteFromPng(data);
                if (s != null) AvatarKit.SetCustom(s);
            }
        }

        public IEnumerator LoadAvatar(bool force)
        {
            yield return LoadCustomAvatar();
            string url = PlayerPrefs.GetString("levelai_avatar_url", "");
            if (string.IsNullOrEmpty(url)) { AvatarKit.SetGoogle(null); yield break; }
            string file = Path.Combine(Application.persistentDataPath, "level_ai_avatar.png");
            if (!force && File.Exists(file))
            {
                Texture2D t = new Texture2D(2, 2);
                if (t.LoadImage(File.ReadAllBytes(file))) { AvatarKit.SetGoogle(ToSprite(t)); yield break; }
            }
            string u = url.Replace("=s96-c", "=s256-c");
            using (UnityWebRequest r = UnityWebRequestTexture.GetTexture(u))
            {
                yield return r.SendWebRequest();
                if (r.result != UnityWebRequest.Result.Success) { Say("avatar download failed: " + r.error); yield break; }
                Texture2D tex = DownloadHandlerTexture.GetContent(r);
                try { File.WriteAllBytes(file, tex.EncodeToPNG()); } catch (Exception e) { Say("avatar cache: " + e.Message); }
                AvatarKit.SetGoogle(ToSprite(tex));
            }
        }

        private static Sprite ToSprite(Texture2D t)
        {
            t.filterMode = FilterMode.Bilinear;
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private void StoreSession(UserResp u, string refresh)
        {
            _uid = u.id;
            PlayerPrefs.SetString(KRefresh, refresh ?? "");
            PlayerPrefs.SetString(KUser, u.id);
            PlayerPrefs.SetInt(KGoogle, 1);
            PlayerPrefs.SetString(KEmail, u.email ?? "");
            PlayerPrefs.Save();
        }

        private IEnumerator SignOutFlow(Action<string> done)
        {
            if (!_ready || Application.internetReachability == NetworkReachability.NotReachable)
            {
                LoginBusy = false;
                if (done != null) done("Đang ngoại tuyến. Kết nối mạng rồi thử đăng xuất lại.");
                yield break;
            }
            LoginBusy = true;
            float w = 0f;
            while (_busy && w < 10f) { w += Time.unscaledDeltaTime; yield return null; }
            if (!_ready || Application.internetReachability == NetworkReachability.NotReachable)
            {
                LoginBusy = false;
                if (done != null) done("Đang ngoại tuyến. Kết nối mạng rồi thử đăng xuất lại.");
                yield break;
            }
            if (_ready && (_dirty || _levelQueue.Count > 0 || _sessionQueue.Count > 0)) yield return Push();
            if (Application.internetReachability == NetworkReachability.NotReachable)
            {
                LoginBusy = false;
                if (done != null) done("Chưa đồng bộ xong dữ liệu Google. Tiến trình vẫn được giữ; hãy thử lại.");
                yield break;
            }

            // Do not switch back to the guest if the Google save did not finish syncing.
            // In particular, do not wipe the guest as part of a half-completed transfer.
            if (_dirty || _levelQueue.Count > 0 || _sessionQueue.Count > 0)
            {
                LoginBusy = false;
                if (Synced != null) Synced();
                if (AccountChanged != null) AccountChanged();
                if (done != null) done("Chưa đồng bộ xong dữ liệu Google. Tiến trình vẫn được giữ; hãy thử lại.");
                yield break;
            }

            string transferSource = PlayerPrefs.GetString(KGuestTransferSource, "");
            bool transferReady = !string.IsNullOrEmpty(transferSource)
                && PlayerPrefs.GetString(KGuestTransferGoogle, "") == _uid
                && PlayerPrefs.GetString(KAnonUser, "") == transferSource;
            string googleAccess = _access;
            string googleUid = _uid;
            string googleRefresh = PlayerPrefs.GetString(KRefresh, "");
            string googleUser = PlayerPrefs.GetString(KUser, "");
            string googleEmail = PlayerPrefs.GetString(KEmail, "");
            string savedGuestRefresh = PlayerPrefs.GetString(KAnonRefresh, "");
            string savedGuestUid = PlayerPrefs.GetString(KAnonUser, "");
            _access = ""; _uid = ""; _ready = false;
            PlayerPrefs.DeleteKey(KRefresh);
            PlayerPrefs.DeleteKey(KUser);
            PlayerPrefs.DeleteKey(KGoogle);
            PlayerPrefs.DeleteKey(KEmail);
            _levelQueue.Clear();
            _sessionQueue.Clear();
            _dirty = false;

            // go back to this device's own anonymous account instead of creating a new one every time
            // (if there is none, SignIn falls through to a fresh anonymous sign-up)
            PlayerPrefs.SetString(KRefresh, PlayerPrefs.GetString(KAnonRefresh, ""));
            yield return SignIn();

            if (string.IsNullOrEmpty(_uid))
            {
                // Guest re-authentication failed. Restore the Google session and keep its local save intact.
                _access = googleAccess;
                _uid = googleUid;
                _ready = !string.IsNullOrEmpty(googleUid);
                PlayerPrefs.SetString(KRefresh, googleRefresh);
                PlayerPrefs.SetString(KUser, googleUser);
                PlayerPrefs.SetInt(KGoogle, 1);
                PlayerPrefs.SetString(KEmail, googleEmail);
                PlayerPrefs.Save();
                LoginBusy = false;
                if (AccountChanged != null) AccountChanged();
                if (done != null) done("Không khôi phục được tài khoản khách. Tài khoản Google và dữ liệu hiện tại vẫn được giữ.");
                yield break;
            }
            if (!string.IsNullOrEmpty(savedGuestUid) && _uid != savedGuestUid)
            {
                // SignIn may create a fresh anonymous user after a rejected/expired guest refresh
                // token. Never report that as a successful logout: it would look like the guest reset.
                _access = googleAccess;
                _uid = googleUid;
                _ready = !string.IsNullOrEmpty(googleUid);
                PlayerPrefs.SetString(KRefresh, googleRefresh);
                PlayerPrefs.SetString(KUser, googleUser);
                PlayerPrefs.SetInt(KGoogle, 1);
                PlayerPrefs.SetString(KEmail, googleEmail);
                PlayerPrefs.SetString(KAnonRefresh, savedGuestRefresh);
                PlayerPrefs.SetString(KAnonUser, savedGuestUid);
                PlayerPrefs.Save();
                LoginBusy = false;
                if (AccountChanged != null) AccountChanged();
                if (done != null) done("Không khôi phục được đúng tài khoản khách đã lưu. Game giữ nguyên tài khoản Google để tránh tạo nick khách trắng.");
                yield break;
            }
            if (transferReady)
            {
                // Only reset the guest after Google synced and the original guest UID
                // authenticated successfully. A failed guest restore must leave it intact.
                ScheduleTransferredGuestWipe(transferSource);
                PlayerPrefs.DeleteKey(KGuestTransferSource);
                PlayerPrefs.DeleteKey(KGuestTransferGoogle);
                PlayerPrefs.Save();
            }
            // Sign out only after the device guest has authenticated successfully; keep exactly this guest session.
            PlayerPrefs.SetString(KAnonRefresh, PlayerPrefs.GetString(KRefresh, ""));
            PlayerPrefs.SetString(KAnonUser, _uid);
            if (HasPendingPlayerWipe(_uid))
            {
                LocalData.Wipe(Service);
                bool wiped = false;
                yield return DeleteCurrentPlayerCloudData(_uid, ok => wiped = ok);
                if (!wiped)
                {
                    // Do not restore the guest's old cloud save while that same guest wipe is pending.
                    _ready = true;
                    _dirty = false;
                    LoginBusy = false;
                    if (Synced != null) Synced();
                    if (AccountChanged != null) AccountChanged();
                    if (done != null) done("Chưa tải được dữ liệu tài khoản khách. Tài khoản Google vẫn được giữ nguyên.");
                    yield break;
                }
                LoginBusy = true;
                _ready = true;
                _dirty = true;
                StartCoroutine(LoadAvatar(true));
            }
            else
            {
                // that anonymous account may already have progress in the cloud: bring it back
                long sc = 0; string st = null;
                yield return Request("GET", "/rest/v1/player_state?select=*&user_id=eq." + _uid, null, (c, t) => { sc = c; st = t; }, null);
                if (sc != 200)
                {
                    // The guest save was not verified, so leave the Google profile and local data untouched.
                    _access = googleAccess;
                    _uid = googleUid;
                    _ready = !string.IsNullOrEmpty(googleUid);
                    PlayerPrefs.SetString(KRefresh, googleRefresh);
                    PlayerPrefs.SetString(KUser, googleUser);
                    PlayerPrefs.SetInt(KGoogle, 1);
                    PlayerPrefs.SetString(KEmail, googleEmail);
                    PlayerPrefs.Save();
                    LoginBusy = false;
                    if (AccountChanged != null) AccountChanged();
                    if (done != null) done("Dữ liệu khách trên máy chủ không khớp với tiến trình đã lưu. Tài khoản Google vẫn được giữ nguyên.");
                    yield break;
                }
                StateRow guestRemote = null;
                StateList guestList = JsonUtility.FromJson<StateList>("{\"items\":" + st + "}");
                if (guestList != null && guestList.items != null && guestList.items.Length > 0)
                    guestRemote = guestList.items[0];
                int expectedGuestNext = PlayerPrefs.GetInt(KAnonExpectedNext, 0);
                if (expectedGuestNext > 0 && (guestRemote == null || guestRemote.next_index < expectedGuestNext))
                {
                    // Never erase the currently available data if the guest's cloud save is
                    // missing or behind the snapshot verified before Google sign-in.
                    _access = googleAccess;
                    _uid = googleUid;
                    _ready = !string.IsNullOrEmpty(googleUid);
                    PlayerPrefs.SetString(KRefresh, googleRefresh);
                    PlayerPrefs.SetString(KUser, googleUser);
                    PlayerPrefs.SetInt(KGoogle, 1);
                    PlayerPrefs.SetString(KEmail, googleEmail);
                    PlayerPrefs.Save();
                    LoginBusy = false;
                    if (AccountChanged != null) AccountChanged();
                    string serverProgress = guestRemote == null
                        ? "không tìm thấy bản lưu tài khoản khách"
                        : "bản lưu khách trên máy chủ đang ở màn " + (guestRemote.next_index + 1);
                    string mismatch = "Tiến trình khách đã xác nhận là màn " + (expectedGuestNext + 1)
                        + ", nhưng " + serverProgress + ". Game giữ nguyên tài khoản Google để tránh ghi đè dữ liệu.";
                    Say(mismatch);
                    if (done != null) done(mismatch);
                    yield break;
                }
                LocalData.Wipe(Service);
                if (guestRemote != null && guestRemote.next_index > 0) yield return Restore(guestRemote);
                _ready = true; _dirty = true;
                StartCoroutine(LoadAvatar(true));
            }
            // Revoke the Google session using its token while retaining the newly active guest session.
            string guestAccess = _access;
            _access = googleAccess;
            yield return Request("POST", "/auth/v1/logout", "{}", (c, t) => { }, null);
            _access = guestAccess;
            LoginBusy = false;
            if (Synced != null) Synced();
            if (AccountChanged != null) AccountChanged();
            if (done != null) done(null);
        }

#if UNITY_EDITOR || UNITY_STANDALONE
        private System.Net.HttpListener _http;
        private System.Threading.Thread _httpThread;

        private const string CallbackPage =
            "<!doctype html><meta charset=utf-8><title>DATN</title>" +
            "<body style=\"font-family:sans-serif;text-align:center;padding-top:80px;color:#183D50;background:#EDF6F6\">" +
            "<h2 id=m>Đang hoàn tất đăng nhập...</h2><p>Bạn có thể đóng tab này và quay lại game.</p>" +
            "<script>var a=[location.hash.substring(1),location.search.substring(1)].filter(Boolean).join('&');" +
            "fetch('/cb?'+a).then(function(){document.getElementById('m').textContent='Đăng nhập xong!';});</script>";

        private void StartReceiver()
        {
            StopReceiver();
            try
            {
                _http = new System.Net.HttpListener();
                _http.Prefixes.Add("http://localhost:" + Port + "/");
                _http.Start();
                System.Net.HttpListener l = _http;
                _httpThread = new System.Threading.Thread(() =>
                {
                    while (l.IsListening)
                    {
                        System.Net.HttpListenerContext ctx;
                        try { ctx = l.GetContext(); } catch { break; }
                        try
                        {
                            string path = ctx.Request.Url.AbsolutePath;
                            byte[] body;
                            if (path == "/cb")
                            {
                                string q = ctx.Request.Url.Query;
                                _cb = string.IsNullOrEmpty(q) ? "" : q.Substring(1);
                                body = Encoding.UTF8.GetBytes("ok");
                            }
                            else if (path == "/")
                            {
                                body = Encoding.UTF8.GetBytes(CallbackPage);
                                ctx.Response.ContentType = "text/html; charset=utf-8";
                            }
                            else { ctx.Response.StatusCode = 404; body = new byte[0]; }
                            ctx.Response.OutputStream.Write(body, 0, body.Length);
                            ctx.Response.Close();
                        }
                        catch { }
                    }
                });
                _httpThread.IsBackground = true;
                _httpThread.Start();
            }
            catch (Exception e) { Say("could not open the local callback port " + Port + ": " + e.Message); }
        }

        private void StopReceiver()
        {
            try { if (_http != null) { _http.Close(); } } catch { }
            _http = null;
            _httpThread = null;
        }
#else
        private void StartReceiver()
        {
            // nothing to start: Android hands the reply to Application.deepLinkActivated
        }
        private void StopReceiver() { }
#endif

        // ------------------------------------------------------------------ auth + http

        private IEnumerator SignIn()
        {
            while (_signInBusy) yield return null;
            _signInBusy = true;
            yield return SignInInner();
            _signInBusy = false;
        }

        private IEnumerator SignInInner()
        {
            long code = 0; string text = null;
            string rt = PlayerPrefs.GetString(KRefresh, "");
            if (!string.IsNullOrEmpty(rt))
            {
                yield return Request("POST", "/auth/v1/token?grant_type=refresh_token", "{\"refresh_token\":\"" + rt + "\"}",
                    (c, t) => { code = c; text = t; }, null);
                // when the stored session is not a Google one it is the device's anonymous account: remember its (rotated) token
                if (code == 200 && ApplyAuth(text, !IsGoogle)) yield break;
                // no real answer from the server (offline, timeout, server busy): do NOT create a new account, just try again later
                if (code == 0 || code == 429 || code >= 500)
                {
                    Say("sign-in postponed, no answer from the server (" + code + ")");
                    yield break;
                }

                // If the Google session was revoked, return to this device's one retained guest
                // before creating any new anonymous identity. This prevents needless guest accounts.
                string guestRefresh = PlayerPrefs.GetString(KAnonRefresh, "");
                if (IsGoogle && !string.IsNullOrEmpty(guestRefresh) && guestRefresh != rt)
                {
                    code = 0; text = null;
                    yield return Request("POST", "/auth/v1/token?grant_type=refresh_token",
                        "{\"refresh_token\":\"" + guestRefresh + "\"}",
                        (c, t) => { code = c; text = t; }, null);
                    if (code == 200 && ApplyAuth(text, true))
                    {
                        PlayerPrefs.DeleteKey(KGoogle);
                        PlayerPrefs.DeleteKey(KEmail);
                        PlayerPrefs.Save();
                        yield break;
                    }
                    if (code == 0 || code == 429 || code >= 500)
                    {
                        Say("guest sign-in postponed, no answer from the server (" + code + ")");
                        yield break;
                    }
                }
            }

            code = 0; text = null;
            yield return Request("POST", "/auth/v1/signup", "{\"data\":{}}", (c, t) => { code = c; text = t; }, null);
            if (code == 200 && ApplyAuth(text, true))
            {
                // When rotating the device guest token, retain it separately from the active Google session.
                PlayerPrefs.DeleteKey(KGoogle);
                PlayerPrefs.DeleteKey(KEmail);
                yield break;
            }
            Debug.LogWarning("CloudSave: anonymous sign-in failed (" + code + "). Is 'Allow anonymous sign-ins' on? " + text);
        }

        private void KeepOnlyLatestGuest()
        {
            if (IsGoogle || string.IsNullOrEmpty(_uid)) return;
            string refresh = PlayerPrefs.GetString(KRefresh, "");
            if (string.IsNullOrEmpty(refresh)) return;

            // The currently active guest is the newest one. Keep only its credentials on this device.
            if (PlayerPrefs.GetString(KAnonUser, "") != _uid
                || PlayerPrefs.GetString(KAnonRefresh, "") != refresh)
            {
                PlayerPrefs.SetString(KAnonUser, _uid);
                PlayerPrefs.SetString(KAnonRefresh, refresh);
                PlayerPrefs.Save();
            }
        }

        private bool ApplyAuth(string json, bool anon)
        {
            AuthResp a = JsonUtility.FromJson<AuthResp>(json);
            if (a == null || string.IsNullOrEmpty(a.access_token) || a.user == null) return false;
            _access = a.access_token;
            _uid = a.user.id;
            PlayerPrefs.SetString(KRefresh, a.refresh_token ?? "");
            PlayerPrefs.SetString(KUser, _uid);
            if (anon)
            {
                PlayerPrefs.SetString(KAnonRefresh, a.refresh_token ?? "");
                PlayerPrefs.SetString(KAnonUser, _uid);
            }
            PlayerPrefs.Save();
            return true;
        }

        private IEnumerator Request(string method, string path, string body, Action<long, string> done, string prefer)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                long code;
                string text;
                using (UnityWebRequest r = new UnityWebRequest(Url.TrimEnd('/') + path, method))
                {
                    if (body != null)
                    {
                        r.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                        r.SetRequestHeader("Content-Type", "application/json");
                    }
                    r.downloadHandler = new DownloadHandlerBuffer();
                    r.SetRequestHeader("apikey", AnonKey);
                    // the new "sb_publishable_..." keys are not JWTs: only send Authorization once we have the user's token
                    if (!string.IsNullOrEmpty(_access)) r.SetRequestHeader("Authorization", "Bearer " + _access);
                    if (prefer != null) r.SetRequestHeader("Prefer", prefer);
                    r.timeout = 15;
                    yield return r.SendWebRequest();
                    code = r.responseCode;
                    text = r.downloadHandler != null ? r.downloadHandler.text : "";
                }

                // the access token expired: refresh once and retry
                if ((code == 401 || code == 403) && attempt == 0 && path.StartsWith("/rest"))
                {
                    yield return SignIn();
                    continue;
                }
                done(code, text);
                yield break;
            }
        }

        private void Say(string s)
        {
            if (Log) Debug.Log("[CloudSave] " + s);
        }

        private static InfiniteLevelService FindService()
        {
#if UNITY_2023_1_OR_NEWER
            return FindFirstObjectByType<InfiniteLevelService>();
#else
            return FindObjectOfType<InfiniteLevelService>();
#endif
        }
    }
}
