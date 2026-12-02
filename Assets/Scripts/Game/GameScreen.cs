using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using LevelGen.AI;
using LevelGen.Core;
using LevelGen.Unity;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LevelGen.Game
{
    public enum GamePhase { Idle, Loading, Playing, Paused, Result }

    /// <summary>
    /// The play screen from the Figma design ("Màn chơi tiêu chuẩn"), wired to the level AI:
    ///   level  = await InfiniteLevelService.NextLevelAsync()
    ///   play it (BoardView + GameState rules)
    ///   InfiniteLevelService.ReportResult(...)  -> the AI learns the player and prepares the next level.
    /// The whole UI is built from code in the 390x844 design space and scaled to fit the canvas, so the only things to
    /// assign are the sprites (GameScreenBuilder does it) and, optionally, the service and a font.
    /// </summary>
    [ExecuteAlways]
    public class GameScreen : MonoBehaviour
    {
        [Header("AI")]
        [Tooltip("Optional. Found automatically in the scene if left empty.")]
        public InfiniteLevelService Service;

        [Header("Sprites (Assets/UI/Game)")]
        public Sprite Card12;
        public Sprite Card16;
        public Sprite Card22;
        public Sprite Plate;
        public Sprite Circle;
        public Sprite Ice;
        public Sprite Block;
        public Sprite Anchor;
        public Sprite Lock;
        public Sprite Bomb;
        public Sprite Pixel;
        public Sprite IconBack;
        public Sprite IconPause;
        public Sprite BtnExtra;
        public Sprite BtnHammer;
        public Sprite BtnUndo;

        [Header("Text")]
        [Tooltip("Dynamic TMP font that contains Vietnamese. Empty = TMP default font.")]
        public TMP_FontAsset Font;

        [Header("Behaviour")]
        public bool AutoStart = true;
        [Tooltip("Every N levels the player gets one random booster (0 = never).")]
        public int BoosterRewardEvery = 3;

        [Header("Events")]
        [Tooltip("Called by Back / Exit. Hook your screen router here (e.g. show the level-select or home screen).")]
        public UnityEvent OnExit = new UnityEvent();

        public event System.Action<LevelData, bool> LevelFinished;
        /// <summary>Raised when the player leaves the game screen (back to the level map).</summary>
        public event System.Action Exited;

        public GamePhase Phase { get { return _phase; } }
        public LevelData CurrentLevel { get { return _level; } }

        private class GoalSlot
        {
            public RectTransform Root;
            public Image Chip;
            public Image Track;
            public Image Fill;
            public TextMeshProUGUI Label;
            public Color Tint;
        }

        private class BoosterSlot
        {
            public Booster Type;
            public Image Card;
            public TextMeshProUGUI Count;
            public CanvasGroup Group;
        }

        private bool _built;
        private bool _started;
        private HideFlags _hf;
        private RectTransform _design;
        private BoardView _board;
        private TextMeshProUGUI _planet, _title, _moves, _hint;
        private TextMeshProUGUI _loading;
        private RectTransform _goalCard;
        private readonly List<GoalSlot> _goals = new List<GoalSlot>();
        private readonly List<BoosterSlot> _boosters = new List<BoosterSlot>();

        private RectTransform _overlay;
        private TextMeshProUGUI _ovTitle, _ovSub;
        private CanvasGroup _ovGroup;
        private RectTransform _ovPanel;
        private RectTransform _pauseSoundControl;
        private Slider _volumeSlider;
        private TextMeshProUGUI _volumePercent;
        private float _ovT = 1f;

        private class Pulse
        {
            public RectTransform Rt;
            public float T;
        }

        private readonly List<Pulse> _pulses = new List<Pulse>();
        private TextMeshProUGUI _float;
        private float _floatT = 1f;
        private readonly Button[] _ovButtons = new Button[3];
        private readonly TextMeshProUGUI[] _ovLabels = new TextMeshProUGUI[3];

        private GamePhase _phase = GamePhase.Idle;
        private GameState _game;
        private LevelData _level;
        private LevelData _resume;
        private int _retries;
        private float _startTime;
        private bool _reported;
        private int _run;
        private int _armed = -1;
        private int _fallbackIndex;
        private bool _replay;
        // an unfinished board kept when the player leaves with Back, so the map can offer "Tiếp tục"
        private GameState _savedGame;
        private LevelData _savedLevel;
        private bool _savedReplay;
        private int _savedRetries;

        private static readonly Booster[] Rewards = { Booster.ExtraMoves, Booster.Hammer, Booster.Undo };

        private const string DefaultHint = "Một nét nối, cả vũ trụ chuyển động.";

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            LocalData.Reset += ForgetProgress;
        }

        private void OnDestroy()
        {
            LocalData.Reset -= ForgetProgress;
        }

        private void ForgetProgress()
        {
            _resume = null;
            _savedGame = null;
            _savedLevel = null;
        }

        private void OnEnable()
        {
            Build();
            if (!Application.isPlaying)
            {
                Preview();
            }
        }

        private void Start()
        {
            if (!Application.isPlaying) return;
            GameAudio.Ensure();
            _started = true;
            if (AutoStart && _phase != GamePhase.Playing && _phase != GamePhase.Loading) Begin();
        }

        private void OnDisable()
        {
            if (Application.isPlaying) Debug.Log("[GameScreen] disabled (phase " + _phase + ")");
            if (!Application.isPlaying) Teardown();
        }

        // ------------------------------------------------------------------ public API

        /// <summary>Continue the level that was left with Back, or ask the AI for the next one.</summary>
        public void Begin()
        {
            if (_resume != null) BeginLevel(_resume);
            else NextLevel();
        }

        /// <summary>Asks the AI for the next level and starts it.</summary>
        public void NextLevel()
        {
            _resume = null;
            _replay = false;
            StartCoroutine(LoadRoutine());
        }

        /// <summary>Play the level the player has reached (the stored one if it was left unfinished, else a new AI level).</summary>
        public void PlayCurrent()
        {
            gameObject.SetActive(true);
            if (_savedGame != null)
            {
                if (!_savedReplay) { ResumeSaved(); return; }

                // A replay's saved board belongs only to that replay. It must not be resumed
                // when the player chooses the current progression level from the map.
                _savedGame = null;
                _savedLevel = null;
                _savedReplay = false;
                _savedRetries = 0;
            }
            _replay = false;
            _resume = null;
            NextLevel();
        }

        /// <summary>True when an unfinished board of this level index is kept (it can be continued).</summary>
        public bool HasSaved(int index)
        {
            return _savedGame != null && _savedLevel != null && _savedLevel.Index == index && !_savedGame.IsOver;
        }

        private void ResumeSaved()
        {
            _replay = _savedReplay;
            _retries = _savedRetries;
            _resume = _savedReplay ? null : _savedLevel;
            GameState g = _savedGame;
            LevelData lv = _savedLevel;
            _savedGame = null;
            _savedLevel = null;
            BeginLevel(lv, g);
        }

        /// <summary>Replay a finished level with exactly the same layout and difficulty. Does not touch the AI profile.</summary>
        public bool PlayReplay(int index)
        {
            LevelData lv = LevelStore.Load(index);
            if (lv == null) return false;
            gameObject.SetActive(true);
            if (HasSaved(index)) { ResumeSaved(); return true; }
            _replay = true;
            _retries = 0;
            _resume = null;
            _savedGame = null;
            BeginLevel(lv);
            return true;
        }

        public void RestartLevel()
        {
            if (_level == null) return;
            _retries++;
            BeginLevel(_level);
        }

        public void Pause()
        {
            if (_phase != GamePhase.Playing) return;
            _phase = GamePhase.Paused;
            _board.CancelInput();
            _board.Interactable = false;
            ShowOverlay("Tạm dừng", "", "Tiếp tục", Resume, "Chơi lại", RestartLevel, "Thoát", ExitMidLevel);
        }

        public void Resume()
        {
            if (_phase != GamePhase.Paused) return;
            HideOverlay();
            _phase = GamePhase.Playing;
            _board.Interactable = true;
            GameAudio.PlayStartLevel();
        }

        // ------------------------------------------------------------------ level flow

        private IEnumerator LoadRoutine()
        {
            int run = ++_run;
            _phase = GamePhase.Loading;
            HideOverlay();
            _board.Interactable = false;
            _loading.gameObject.SetActive(true);

            if (Service == null) Service = FindService();
            // the service creates its profile in Awake; wait if that has not happened yet
            for (int wait = 0; Service != null && Service.Profile == null && wait < 120; wait++) yield return null;

            LevelData lv = null;
            if (Service != null && Service.Profile != null) lv = LevelStore.Load(Service.Profile.NextIndex);
            if (lv == null && Service != null && Service.Profile != null)
            {
                Task<LevelData> t = Service.NextLevelAsync();
                while (!t.IsCompleted) yield return null;
                if (run != _run) yield break;
                if (t.IsFaulted || t.IsCanceled)
                {
                    Debug.LogError("LevelAI: level generation failed, using a simple level. " +
                                   (t.Exception != null ? t.Exception.GetBaseException().ToString() : "cancelled"));
                }
                else
                {
                    lv = t.Result;
                }
            }

            if (lv == null)
            {
                int idx = (Service != null && Service.Profile != null) ? Service.Profile.NextIndex : _fallbackIndex++;
                lv = MakeFallback(idx, 3, 30, 1, 10);
            }

            _loading.gameObject.SetActive(false);
            _retries = 0;
            if (!LevelStore.Has(lv.Index)) LevelStore.Save(lv);
            BeginLevel(lv);
        }

        private void BeginLevel(LevelData level, GameState existing = null)
        {
            ++_run;
            _level = level;
            _resume = level;
            _reported = false;
            _startTime = Time.time;
            _armed = -1;
            if (existing != null)
            {
                _game = existing;
            }
            else
            {
                _savedGame = null;
                _game = new GameState(level, level.Seed * 31 + _retries * 7919 + 1);
                _game.RecordUndo = true;
                _game.EnableOriginTracking();
            }
            Debug.Log("[GameScreen] level " + (level.Index + 1) + " role=" + level.Role + " moves=" + level.Moves +
                      " goals=" + level.Goals.Length + "\n" + _game.Dump());

            _planet.text = "HÀNH TINH " + GameTheme.PlanetName(level.Index);
            _title.text = "Màn " + (level.Index + 1);
            BuildGoals();
            RefreshBoosters();
            SetHint(DefaultHint);
            HideOverlay();
            _loading.gameObject.SetActive(false);

            _board.TapMode = false;
            _board.SetState(_game, true);
            RefreshHud();
            _board.Interactable = true;
            _phase = GamePhase.Playing;
            GameAudio.PlayStartLevel();
        }

        private void OnPathReleased(int[] cells, bool loop)
        {
            if (_phase != GamePhase.Playing || _game == null || _game.IsOver) return;
            Move m = new Move(cells, loop, _game.Kind[cells[0]]);
            if (!_game.IsValid(m)) return;

            int[] old = (int[])_game.Kind.Clone();
            int[] oldGoals = (int[])_game.GoalProgress.Clone();
            _game.Apply(m);
            PlayMoveAudio(oldGoals);
            QuestSystem.OnPath(cells.Length, loop);
            _board.PopCleared(_game.LastClearMask, old);
            _board.Refresh(true, false);
            RefreshHud();
            CheckEnd();
        }

        private void CheckEnd()
        {
            if (_game != null && _game.IsOver) StartCoroutine(EndRoutine(_run));
        }

        private IEnumerator EndRoutine(int run)
        {
            _phase = GamePhase.Result;
            _board.Interactable = false;
            yield return new WaitForSeconds(0.7f);
            if (run != _run) yield break;

            float seconds = Time.time - _startTime;
            Debug.Log("[GameScreen] level over: won=" + _game.Won + " lost=" + _game.Lost + " exploded=" + _game.Exploded +
                      " movesLeft=" + _game.MovesLeft);
            if (_game.Won)
            {
                GameAudio.PlayWin();
                // every side effect is guarded: a failure in one of them must never leave the player stuck without the result screen
                try { Report(true, seconds); } catch (System.Exception e) { Debug.LogError("[GameScreen] Report failed: " + e); }
                int stars = LevelStore.StarsFor(_game.MovesLeft, _level.Moves);
                bool firstClear = true;
                try { firstClear = LevelStore.Stars(_level.Index) == 0; } catch (System.Exception e) { Debug.LogError("[GameScreen] Stars failed: " + e); }
                try { LevelStore.SetStars(_level.Index, stars); } catch (System.Exception e) { Debug.LogError("[GameScreen] SetStars failed: " + e); }
                try { QuestSystem.OnWin(stars); } catch (System.Exception e) { Debug.LogError("[GameScreen] OnWin failed: " + e); }
                int coins = 0;
                if (!_replay && firstClear)
                {
                    try
                    {
                        coins = CoinWallet.RewardFor(stars, _level.Role == "Boss");
                        CoinWallet.Add(coins);
                    }
                    catch (System.Exception e) { Debug.LogError("[GameScreen] coins failed: " + e); }
                }
                string sub = stars + "/3 sao" + "\n" +
                             (_game.MovesLeft > 0 ? "Còn dư " + _game.MovesLeft + " lượt" : "Vừa đủ lượt!");
                if (coins > 0) sub += "\n+" + coins + " xu";
                string reward = null;
                try { reward = _replay ? null : GiveReward(); } catch (System.Exception e) { Debug.LogError("[GameScreen] reward failed: " + e); }
                if (reward != null) sub += "\nThưởng: " + reward;
                if (_replay) ShowOverlay("Hoàn thành!", sub, "Chơi lại", RestartLevel, "Về bản đồ", ExitToMenu, null, null);
                else ShowOverlay("Hoàn thành!", sub, "Màn tiếp theo", NextLevel, "Về bản đồ", ExitToMenu, null, null);
            }
            else
            {
                GameAudio.PlayLose();
                string why = _game.Exploded ? "Bom đã phát nổ!" : "Chưa đạt đủ mục tiêu.";
                if (_replay)
                {
                    ShowOverlay("Hết lượt", why, "Chơi lại", RestartLevel, "Về bản đồ", ExitToMenu, null, null);
                }
                else
                {
                    HeartSystem.TrySpend();
                    if (HeartSystem.HasHeart)
                        ShowOverlay("Hết lượt", why + "\nTim còn lại: " + HeartSystem.Hearts + "/" + HeartSystem.Max,
                            "Chơi lại", RestartLevel, "Thoát", ExitAfterLoss, null, null);
                    else
                        ShowOverlay("Hết tim", why + "\nTim sẽ hồi sau " + HeartSystem.Format(HeartSystem.SecondsToNext),
                            "Về bản đồ", ExitAfterLoss, null, null, null, null);
                }
            }
        }

        private void Report(bool won, float seconds)
        {
            if (_reported || _level == null || _replay) return;
            _reported = true;
            if (Service != null)
            {
                Service.ReportResult(_level, won, _game != null ? _game.MovesMade : 0, _retries, seconds);
                CloudSave.LogSession(_level, won, _game != null ? _game.MovesMade : 0, _retries, seconds, Service.Profile != null ? Service.Profile.Skill : 0f);
            }
            if (LevelFinished != null) LevelFinished(_level, won);
        }

        private string GiveReward()
        {
            if (BoosterRewardEvery <= 0 || _level == null) return null;
            if ((_level.Index + 1) % BoosterRewardEvery != 0) return null;
            Booster b = Rewards[Random.Range(0, Rewards.Length)];
            BoosterInventory.Add(b, 1);
            RefreshBoosters();
            return BoosterInventory.DisplayName(b) + " +1";
        }

        // ------------------------------------------------------------------ leaving

        private void ExitToMenu()
        {
            _resume = null;
            DoExit();
        }

        private void ExitAfterLoss()
        {
            Report(false, Time.time - _startTime);
            // the AI re-tunes the level the player failed, so forget the stored one
            if (!_replay && _level != null) LevelStore.Delete(_level.Index);
            _resume = null;
            DoExit();
        }

        /// <summary>Back / pause menu: leave without finishing. The same level is offered again next time.</summary>
        private void ExitMidLevel()
        {
            _run++;
            if (_game != null && _level != null && !_game.IsOver && _game.MovesMade > 0)
            {
                _savedGame = _game;
                _savedLevel = _level;
                _savedReplay = _replay;
                _savedRetries = _retries;
            }
            DoExit();
        }

        private void DoExit()
        {
            Debug.Log("[GameScreen] DoExit called from:\n" + System.Environment.StackTrace);
            HideOverlay();
            _phase = GamePhase.Idle;
            _board.CancelInput();
            if (Exited != null) Exited();
            if (OnExit != null && OnExit.GetPersistentEventCount() > 0) OnExit.Invoke();
            else gameObject.SetActive(false);
        }

        private void OnBackClicked()
        {
            if (_phase == GamePhase.Playing || _phase == GamePhase.Paused) ExitMidLevel();
        }

        // ------------------------------------------------------------------ boosters

        private void OnBoosterClicked(BoosterSlot slot)
        {
            if (_phase != GamePhase.Playing) return;

            if (_armed == (int)slot.Type)
            {
                Disarm();
                return;
            }
            if (BoosterInventory.Count(slot.Type) <= 0)
            {
                SetHint("Hết " + BoosterInventory.DisplayName(slot.Type).ToLower() + " rồi.");
                return;
            }

            if (slot.Type == Booster.Hammer)
            {
                // needs a target cell
                _armed = (int)Booster.Hammer;
                _board.TapMode = true;
                SetHint("Chạm vào một ô để đập bằng búa.");
                RefreshBoosters();
                return;
            }

            // Thêm lượt and Hoàn tác act at once
            if (_armed >= 0) Disarm();
            UseBooster(slot.Type, 0);
        }

        private void OnCellTapped(int cell)
        {
            if (_phase != GamePhase.Playing || _armed < 0) return;
            UseBooster((Booster)_armed, cell);
        }

        private void UseBooster(Booster b, int cell)
        {
            int[] old = (int[])_game.Kind.Clone();
            if (_game.UseBooster(b, cell))
            {
                GameAudio.PlayBooster();
                BoosterInventory.TryConsume(b);
                if (b == Booster.Undo && _game.UndoneAction >= 0)
                {
                    // undoing a booster gives that booster back
                    BoosterInventory.Add((Booster)_game.UndoneAction, 1);
                }
                _board.PopCleared(_game.LastClearMask, old);
                if (b == Booster.Hammer) _board.PlayHammerImpact(cell, BtnHammer);
                _board.Refresh(true, false);
                Disarm();
                RefreshHud();
                if (b == Booster.ExtraMoves) FloatText("+5 lượt");
                CheckEnd();
            }
            else
            {
                switch (b)
                {
                    case Booster.Undo: SetHint("Chưa có nước đi nào để hoàn tác."); break;
                    case Booster.Hammer: SetHint("Ô này trống, không đập được."); break;
                    default: SetHint("Không có tác dụng."); break;
                }
            }
        }

        private void PlayMoveAudio(int[] previousGoals)
        {
            if (_game == null || previousGoals == null) return;
            bool collected = false;
            bool completed = false;
            GoalData[] goals = _level != null ? _level.Goals : null;
            for (int i = 0; i < _game.GoalProgress.Length && i < previousGoals.Length; i++)
            {
                if (_game.GoalProgress[i] <= previousGoals[i]) continue;
                collected = true;
                if (goals != null && i < goals.Length && previousGoals[i] < goals[i].Count &&
                    _game.GoalProgress[i] >= goals[i].Count) completed = true;
            }

            if (completed) GameAudio.PlayGoalComplete();
            else if (collected) GameAudio.PlayCollect();
            else GameAudio.PlayMove();
        }

        private void Disarm()
        {
            _armed = -1;
            _board.TapMode = false;
            SetHint(DefaultHint);
            RefreshBoosters();
        }

        private void RefreshBoosters()
        {
            for (int i = 0; i < _boosters.Count; i++)
            {
                BoosterSlot s = _boosters[i];
                int n = BoosterInventory.Count(s.Type);
                s.Count.text = "Còn " + n;
                s.Group.alpha = n > 0 ? 1f : 0.45f;
                s.Card.color = _armed == (int)s.Type ? GameTheme.Hex(0xCFEAF3) : Color.white;
            }
        }

        // ------------------------------------------------------------------ HUD

        private void RefreshHud()
        {
            if (_game == null) return;
            string movesText = _game.MovesLeft.ToString();
            if (_moves.text != movesText)
            {
                _moves.text = movesText;
                PulseOf(_moves.rectTransform);
            }
            _moves.color = _game.MovesLeft <= 3 ? GameTheme.Danger : GameTheme.Dark;

            GoalData[] goals = _level.Goals;
            for (int i = 0; i < _goals.Count && i < goals.Length; i++)
            {
                int done = Mathf.Min(goals[i].Count, _game.GoalProgress[i]);
                string goalText = done + " / " + goals[i].Count;
                if (_goals[i].Label.text != goalText)
                {
                    _goals[i].Label.text = goalText;
                    PulseOf(_goals[i].Label.rectTransform);
                }
                bool complete = done >= goals[i].Count;
                _goals[i].Label.color = complete ? GameTheme.Hex(0x3E9C80) : GameTheme.Dark;
                if (_goals[i].Chip != null)
                    _goals[i].Chip.color = complete ? GameTheme.Hex(0xDFF3EA) : _goals[i].Tint;
                if (_goals[i].Fill != null && _goals[i].Track != null)
                {
                    float ratio = Mathf.Clamp01(done / (float)goals[i].Count);
                    RectTransform fill = _goals[i].Fill.rectTransform;
                    fill.sizeDelta = new Vector2(_goals[i].Track.rectTransform.sizeDelta.x * ratio, fill.sizeDelta.y);
                    _goals[i].Fill.color = complete ? GameTheme.Hex(0x3E9C80) : GameTheme.Accent;
                }
            }
        }

        private void BuildGoals()
        {
            for (int i = 0; i < _goals.Count; i++) Kill(_goals[i].Root.gameObject);
            _goals.Clear();

            GoalData[] goals = _level.Goals;
            int n = goals.Length;
            for (int i = 0; i < n; i++)
            {
                GoalSlot s = new GoalSlot();
                float slotWidth = 342f / n;
                float cellWidth = slotWidth - (n > 1 ? 8f : 0f);
                float cx = slotWidth * (i + 0.5f);
                s.Root = NewRect("Goal " + i, _goalCard, cx - cellWidth * 0.5f, 2f, cellWidth, 54f);

                Sprite sprite = Circle;
                Color col = Color.white;
                switch (goals[i].Type)
                {
                    case GoalType.CollectColor: col = GameTheme.Dot(goals[i].Color); break;
                    case GoalType.CollectAnchors: sprite = Anchor; col = GameTheme.Hex(0x4294B4); break;
                    case GoalType.BreakIce: col = GameTheme.Hex(0x9CC9E4); break;
                    default: sprite = Block; col = GameTheme.Hex(0x607F8D); break;
                }
                s.Tint = Color.Lerp(Color.white, col, 0.13f);
                s.Chip = NewImage("Chip", s.Root, 0f, 0f, cellWidth, 54f, Card12, s.Tint);
                NewImage("IconBadge", s.Root, 8f, 8f, 30f, 30f, Circle, Color.Lerp(Color.white, col, 0.22f));
                Image goalIcon = NewImage("Icon", s.Root, 14f, 14f, 18f, 18f, sprite, col);
                goalIcon.preserveAspect = true;
                s.Label = NewText("Value", s.Root, 41f, 6f, cellWidth - 47f, 34f, "0 / " + goals[i].Count, 13f,
                    GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
                s.Track = NewImage("ProgressTrack", s.Root, 8f, 45f, cellWidth - 16f, 4f, Card12, new Color(0.68f, 0.78f, 0.82f, 0.72f));
                s.Fill = NewImage("ProgressFill", s.Root, 8f, 45f, 0f, 4f, Card12, GameTheme.Accent);
                _goals.Add(s);
            }
        }

        private void SetHint(string text)
        {
            if (_hint != null) _hint.text = text;
        }

        // ------------------------------------------------------------------ overlay

        private void ShowOverlay(string title, string sub,
            string l1, UnityAction a1, string l2, UnityAction a2, string l3, UnityAction a3)
        {
            _ovTitle.text = title;
            _ovSub.text = sub;
            SetOverlayButton(0, l1, a1);
            SetOverlayButton(1, l2, a2);
            SetOverlayButton(2, l3, a3);
            bool showSoundControl = title == "Tạm dừng";
            _pauseSoundControl.gameObject.SetActive(showSoundControl);
            if (showSoundControl)
            {
                _volumeSlider.SetValueWithoutNotify(GameAudio.Volume);
                UpdateVolumePercent(GameAudio.Volume);
            }
            _overlay.gameObject.SetActive(true);
            _ovT = 0f;
            if (!Application.isPlaying) _ovT = 1f;
            ApplyOverlayAnim();
        }

        private void SetOverlayButton(int i, string label, UnityAction action)
        {
            Button b = _ovButtons[i];
            b.onClick.RemoveAllListeners();
            if (label == null || action == null)
            {
                b.gameObject.SetActive(false);
                return;
            }
            b.gameObject.SetActive(true);
            _ovLabels[i].text = label;
            b.onClick.AddListener(action);
        }

        private void HideOverlay()
        {
            if (_overlay != null) _overlay.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ building the UI

        private void Build()
        {
            if (_built) return;
            _hf = Application.isPlaying ? HideFlags.None : HideFlags.DontSave;
            RectTransform root = (RectTransform)transform;

            // background + fitter (the fitter scales the "Design" object to fit this screen)
            RectTransform bg = Stretch("Background", root);
            Image bgImg = bg.gameObject.AddComponent<Image>();
            bgImg.color = Color.white;
            bgImg.raycastTarget = true;
            VerticalGradient bgGradient = bg.gameObject.AddComponent<VerticalGradient>();
            bgGradient.Set(GameTheme.Hex(0x08182F), GameTheme.Hex(0x123A56));
            BuildAtmosphere(bg);

            _design = NewRect("Design", root, 0f, 0f, 390f, 844f);
            DesignSpaceFitter fit = bg.gameObject.AddComponent<DesignSpaceFitter>();
            fit.Targets = new RectTransform[] { _design };

            // header
            NewImage("BackBorder", _design, 22.5f, 52f, 51f, 47f, Card12, GameTheme.Border);
            RectTransform back = NewButton("Back", _design, 24f, 53.5f, 48f, 44f, Card12, Color.white, OnBackClicked);
            NewImage("Icon", back, 14f, 12f, 20f, 20f, IconBack, GameTheme.Dark);
            NewImage("PauseBorder", _design, 316.5f, 52f, 51f, 47f, Card12, GameTheme.Border);
            RectTransform pause = NewButton("Pause", _design, 318f, 53.5f, 48f, 44f, Card12, Color.white, Pause);
            NewImage("Icon", pause, 14f, 12f, 20f, 20f, IconPause, GameTheme.Dark);

            Image header = NewImage("HeaderPanel", _design, 76f, 45f, 238f, 62f, Card22, Color.white);
            VerticalGradient headerGradient = header.gameObject.AddComponent<VerticalGradient>();
            headerGradient.Set(GameTheme.Hex(0x183D5A), GameTheme.Hex(0x0E7896));
            _planet = NewText("Planet", _design, 80f, 49f, 230f, 16f, "HÀNH TINH TERRA", 10f, GameTheme.Hex(0xA7F1EF),
                FontStyles.Normal, TextAlignmentOptions.Center);
            _planet.characterSpacing = 2f;
            _title = NewText("Title", _design, 80f, 67f, 230f, 34f, "Màn 1", 26f, Color.white,
                FontStyles.Bold, TextAlignmentOptions.Center);

            // objectives
            Image goalBg = NewImage("Goals", _design, 24f, 114f, 342f, 58f, Card16, Color.white);
            _goalCard = goalBg.rectTransform;

            // moves row
            NewText("Label", _design, 24f, 184f, 220f, 20f, "Thu thập theo mục tiêu", 13f, GameTheme.Hex(0xB4C9D7),
                FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            NewImage("MovesPill", _design, 252f, 176f, 114f, 38f, Card12, GameTheme.Hex(0xDDF1F6));
            _moves = NewText("Moves", _design, 260f, 175f, 68f, 40f, "0", 28f, GameTheme.Dark,
                FontStyles.Bold, TextAlignmentOptions.MidlineRight);
            _float = NewText("Float", _design, 107f, 207f, 176f, 24f, "", 16f, GameTheme.Hex(0x3E9C80),
                FontStyles.Bold, TextAlignmentOptions.MidlineRight);
            _float.enabled = false;
            NewText("MovesUnit", _design, 332f, 186f, 29f, 20f, "lượt", 11f, GameTheme.Muted,
                FontStyles.Bold, TextAlignmentOptions.MidlineLeft);

            // board
            NewImage("BoardShadow", _design, 18f, 235f, 354f, 354f, Card22, new Color(0.08f, 0.25f, 0.32f, 0.07f));
            NewImage("BoardRim", _design, 21f, 235f, 348f, 348f, Card22, GameTheme.Border);
            Image boardImg = NewImage("Board", _design, 24f, 238f, 342f, 342f, Card22, Color.white);
            boardImg.raycastTarget = true;
            boardImg.gameObject.AddComponent<RectMask2D>();
            _board = boardImg.gameObject.AddComponent<BoardView>();
            _board.Setup(Circle, Ice, Block, Anchor, Pixel, 14f, _hf);
            _board.SetObstacleSprites(Lock, Bomb, Font);
            _board.PathReleased += OnPathReleased;
            _board.CellTapped += OnCellTapped;

            _loading = NewText("Loading", _design, 24f, 238f, 342f, 342f, "Đang tạo màn chơi...", 15f, GameTheme.Muted,
                FontStyles.Normal, TextAlignmentOptions.Center);
            _loading.gameObject.SetActive(false);

            NewImage("HintPlate", _design, 43f, 593f, 304f, 28f, Card12, new Color(1f, 1f, 1f, 0.72f));
            _hint = NewText("Hint", _design, 24f, 598f, 342f, 17f, DefaultHint, 12f, GameTheme.Muted,
                FontStyles.Normal, TextAlignmentOptions.Center);

            // boosters
            AddBooster(Booster.ExtraMoves, 24f, 633f, BtnExtra);
            AddBooster(Booster.Hammer, 142f, 633f, BtnHammer);
            AddBooster(Booster.Undo, 260f, 633f, BtnUndo);

            BuildOverlay();
            _built = true;
        }

        private void AddBooster(Booster type, float x, float y, Sprite icon)
        {
            BoosterSlot s = new BoosterSlot();
            s.Type = type;
            RectTransform card = NewButton("Booster " + type, _design, x, y, 106f, 110f, Card16, Color.white, null);
            s.Card = card.GetComponent<Image>();
            VerticalGradient gradient = s.Card.gameObject.AddComponent<VerticalGradient>();
            gradient.Set(Color.white, type == Booster.Hammer ? GameTheme.Hex(0xFFF8EB) :
                type == Booster.Undo ? GameTheme.Hex(0xF2F0FC) : GameTheme.Hex(0xEAF8F9));
            s.Group = card.gameObject.AddComponent<CanvasGroup>();
            BoosterSlot captured = s;
            card.GetComponent<Button>().onClick.AddListener(delegate { OnBoosterClicked(captured); });

            Color tint = type == Booster.Hammer ? GameTheme.Hex(0xFFF0D7) :
                type == Booster.Undo ? GameTheme.Hex(0xE6E4F7) : GameTheme.Hex(0xDDF2F5);
            NewImage("IconTile", card, 28f, 7f, 50f, 48f, Card12, tint);
            Image boosterIcon = NewImage("Icon", card, 35f, 13f, 36f, 36f, icon, Color.white);
            boosterIcon.preserveAspect = true;
            NewImage("CountPill", card, 20f, 84f, 66f, 18f, Card12, new Color(0.86f, 0.93f, 0.95f, 0.9f));
            NewText("Name", card, 2f, 61f, 102f, 21f, BoosterInventory.DisplayName(type), 14f, GameTheme.Dark,
                FontStyles.Bold, TextAlignmentOptions.Center);
            s.Count = NewText("Count", card, 0f, 83f, 106f, 20f, "Còn 0", 11.5f, GameTheme.Muted,
                FontStyles.Bold, TextAlignmentOptions.Center);
            _boosters.Add(s);
        }

        private void BuildAtmosphere(RectTransform bg)
        {
            System.Random random = new System.Random(3127);
            for (int i = 0; i < 12; i++)
            {
                float x = (float)random.NextDouble() * 390f;
                float y = 120f + (float)random.NextDouble() * 670f;
                float size = i % 5 == 0 ? 3f : 2f;
                NewImage("AmbientStar", bg, x, y, size, size, Circle,
                    new Color(0.2f, 0.53f, 0.69f, i % 4 == 0 ? 0.12f : 0.06f));
            }
        }

        private void BuildOverlay()
        {
            _overlay = NewRect("Overlay", _design, 0f, 0f, 390f, 844f);
            RectTransform dim = NewRect("Dim", _overlay, -2000f, -2000f, 4390f, 4844f);
            Image dimImg = dim.gameObject.AddComponent<Image>();
            dimImg.color = GameTheme.Dim;
            dimImg.raycastTarget = true;

            _ovGroup = _overlay.gameObject.AddComponent<CanvasGroup>();
            Image panel = NewImage("Panel", _overlay, 45f, 250f, 300f, 330f, Card22, Color.white);
            panel.raycastTarget = true;
            _ovPanel = panel.rectTransform;
            _ovPanel.pivot = new Vector2(0.5f, 0.5f);
            _ovPanel.anchoredPosition = new Vector2(45f + 150f, -(250f + 165f));
            _ovTitle = NewText("Title", panel.rectTransform, 0f, 26f, 300f, 38f, "", 26f, GameTheme.Dark,
                FontStyles.Bold, TextAlignmentOptions.Center);
            _ovSub = NewText("Sub", panel.rectTransform, 10f, 70f, 280f, 50f, "", 14f, GameTheme.Muted,
                FontStyles.Normal, TextAlignmentOptions.Center);

            _pauseSoundControl = NewRect("Pause Sound Control", panel.rectTransform, 30f, 78f, 240f, 48f);
            NewText("Volume Label", _pauseSoundControl, 42f, 0f, 120f, 18f, "Âm lượng", 12f,
                GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            _volumePercent = NewText("Volume Percent", _pauseSoundControl, 174f, 0f, 34f, 18f, "80%", 12f,
                GameTheme.Muted, FontStyles.Bold, TextAlignmentOptions.MidlineRight);

            // Blocky speaker body and radiating waves, drawn from the same pixel UI sprite as the rest of the HUD.
            Color speakerColor = GameTheme.Hex(0x087B9F);
            NewImage("Speaker Body", _pauseSoundControl, 2f, 25f, 10f, 14f, Pixel, speakerColor);
            NewImage("Speaker Horn A", _pauseSoundControl, 11f, 21f, 5f, 22f, Pixel, speakerColor);
            NewImage("Speaker Horn B", _pauseSoundControl, 15f, 24f, 4f, 16f, Pixel, speakerColor);
            NewText("Speaker Waves", _pauseSoundControl, 19f, 22f, 22f, 22f, "))", 15f,
                speakerColor, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);

            RectTransform sliderRoot = NewRect("Volume Slider", _pauseSoundControl, 42f, 21f, 196f, 24f);
            Image track = NewImage("Track", sliderRoot, 0f, 8f, 190f, 8f, Card12, GameTheme.Border);
            track.raycastTarget = true;
            Image fill = NewImage("Fill", track.rectTransform, 0f, 0f, 190f, 8f, Card12, GameTheme.Accent);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;
            RectTransform handleArea = NewRect("Handle Area", sliderRoot, 0f, 0f, 190f, 24f);
            Image handle = NewImage("Handle", handleArea, 0f, 0f, 18f, 18f, Circle, GameTheme.Accent);
            handle.raycastTarget = true;
            handle.type = Image.Type.Simple;
            handle.preserveAspect = true;
            handle.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            handle.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            _volumeSlider = sliderRoot.gameObject.AddComponent<Slider>();
            _volumeSlider.minValue = 0f;
            _volumeSlider.maxValue = 1f;
            _volumeSlider.direction = Slider.Direction.LeftToRight;
            _volumeSlider.fillRect = fill.rectTransform;
            _volumeSlider.handleRect = handle.rectTransform;
            _volumeSlider.targetGraphic = handle;
            _volumeSlider.value = GameAudio.Volume;
            _volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
            _pauseSoundControl.gameObject.SetActive(false);

            for (int i = 0; i < 3; i++)
            {
                bool primary = i == 0;
                RectTransform b = NewButton("Button " + i, panel.rectTransform, 30f, 130f + i * 62f, 240f, 50f,
                    Card12, primary ? GameTheme.Accent : Color.white, null);
                _ovButtons[i] = b.GetComponent<Button>();
                _ovLabels[i] = NewText("Label", b, 0f, 0f, 240f, 50f, "", 16f,
                    primary ? Color.white : GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);
            }
            _overlay.gameObject.SetActive(false);
        }

        private void OnVolumeChanged(float value)
        {
            GameAudio.SetVolume(value);
            UpdateVolumePercent(value);
        }

        private void UpdateVolumePercent(float value)
        {
            if (_volumePercent != null) _volumePercent.text = Mathf.RoundToInt(value * 100f) + "%";
        }

        // ------------------------------------------------------------------ small animations

        private void PulseOf(RectTransform rt)
        {
            if (!Application.isPlaying) return;
            for (int i = 0; i < _pulses.Count; i++)
            {
                if (_pulses[i].Rt == rt)
                {
                    _pulses[i].T = 0f;
                    return;
                }
            }
            // scale around the centre of the text, not its top-left corner (the position stays where it is)
            if (rt.pivot != new Vector2(0.5f, 0.5f))
            {
                Vector2 size = rt.sizeDelta;
                Vector2 old = rt.pivot;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition += new Vector2((0.5f - old.x) * size.x, (0.5f - old.y) * size.y);
            }
            Pulse p = new Pulse();
            p.Rt = rt;
            _pulses.Add(p);
        }

        private void FloatText(string text)
        {
            if (_float == null || !Application.isPlaying) return;
            _float.text = text;
            _float.enabled = true;
            _floatT = 0f;
            UpdateFloat();
        }

        private void UpdateFloat()
        {
            if (_float == null) return;
            if (_floatT >= 1f)
            {
                _float.enabled = false;
                return;
            }
            float e = 1f - (1f - _floatT) * (1f - _floatT);
            _float.rectTransform.anchoredPosition = new Vector2(107f, -(207f + 18f * e));
            Color c = _float.color;
            c.a = _floatT < 0.6f ? 1f : 1f - (_floatT - 0.6f) / 0.4f;
            _float.color = c;
        }

        private void ApplyOverlayAnim()
        {
            if (_ovGroup == null || _ovPanel == null) return;
            float t = Mathf.Clamp01(_ovT);
            _ovGroup.alpha = Mathf.Clamp01(t * 3f);
            const float k = 1.70158f;
            float u = t - 1f;
            float back = 1f + (k + 1f) * u * u * u + k * u * u;
            float s = Mathf.LerpUnclamped(0.8f, 1f, back);
            _ovPanel.localScale = new Vector3(s, s, 1f);
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            float dt = Time.deltaTime;

            for (int i = _pulses.Count - 1; i >= 0; i--)
            {
                Pulse p = _pulses[i];
                p.T += dt / 0.3f;
                if (p.Rt == null || p.T >= 1f)
                {
                    if (p.Rt != null) p.Rt.localScale = Vector3.one;
                    _pulses.RemoveAt(i);
                    continue;
                }
                float k = 1f + 0.3f * Mathf.Sin(Mathf.PI * p.T);
                p.Rt.localScale = new Vector3(k, k, 1f);
            }

            if (_floatT < 1f)
            {
                _floatT += dt / 0.9f;
                UpdateFloat();
            }

            if (_ovT < 1f)
            {
                _ovT += dt / 0.28f;
                ApplyOverlayAnim();
            }
        }

        private void Teardown()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Kill(transform.GetChild(i).gameObject);
            _goals.Clear();
            _boosters.Clear();
            _pulses.Clear();
            _built = false;
        }

        private void Preview()
        {
            if (!_built) return;
            try
            {
                _level = MakeFallback(17, 4, 24, 2, 14);
                // show the obstacles in the editor preview: a lock and a bomb
                _level.Kinds[14] = Piece.Lock;
                _level.Hp[21] = Piece.BombBase + 9;   // a colored dot that is a bomb with a 9-move fuse
                _level.Hp[14] = 2;
                _game = new GameState(_level, 12345);
                _planet.text = "HÀNH TINH " + GameTheme.PlanetName(_level.Index);
                _title.text = "Màn " + (_level.Index + 1);
                BuildGoals();
                RefreshBoosters();
                _board.SetState(_game, false);
                RefreshHud();
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("GameScreen preview failed: " + e.Message);
            }
        }

        // ------------------------------------------------------------------ helpers

        private static LevelData MakeFallback(int index, int colors, int moves, int goalKinds, int amount)
        {
            GeneratorParams gp = new GeneratorParams();
            gp.ColorCount = colors;
            gp.Moves = moves;
            gp.ColorGoalKinds = goalKinds;
            gp.ColorGoalAmount = amount;
            return LevelGenerator.Generate(gp, 1000 + index, index, new LevelLimits());
        }

        private static InfiniteLevelService FindService()
        {
#if UNITY_2023_1_OR_NEWER
            return FindFirstObjectByType<InfiniteLevelService>();
#else
            return FindObjectOfType<InfiniteLevelService>();
#endif
        }

        private static void Kill(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }

        private RectTransform Stretch(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.hideFlags = _hf;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        /// <summary>A rect positioned by its top-left corner in design units (y grows downwards).</summary>
        private RectTransform NewRect(string name, Transform parent, float x, float y, float w, float h)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.hideFlags = _hf;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        private Image NewImage(string name, Transform parent, float x, float y, float w, float h, Sprite sprite, Color color)
        {
            RectTransform rt = NewRect(name, parent, x, y, w, h);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            if (sprite != null && (sprite == Card12 || sprite == Card16 || sprite == Card22 || sprite.border.sqrMagnitude > 0f))
                img.type = Image.Type.Sliced;
            return img;
        }

        private RectTransform NewButton(string name, Transform parent, float x, float y, float w, float h,
            Sprite sprite, Color color, UnityAction onClick)
        {
            Image img = NewImage(name, parent, x, y, w, h, sprite, color);
            img.raycastTarget = true;
            Button b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            img.gameObject.AddComponent<ButtonPressFeedback>();
            if (onClick != null) b.onClick.AddListener(onClick);
            return img.rectTransform;
        }

        private TextMeshProUGUI NewText(string name, Transform parent, float x, float y, float w, float h,
            string text, float size, Color color, FontStyles style, TextAlignmentOptions align)
        {
            RectTransform rt = NewRect(name, parent, x, y, w, h);
            TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (Font != null) t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.fontStyle = style;
            t.alignment = align;
            t.overflowMode = TextOverflowModes.Overflow;
#if UNITY_6000_0_OR_NEWER
            t.textWrappingMode = TextWrappingModes.NoWrap;
#else
            t.enableWordWrapping = false;
#endif
            t.raycastTarget = false;
            return t;
        }
    }
}
