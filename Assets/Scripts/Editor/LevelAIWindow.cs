using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using LevelGen.AI;
using LevelGen.Core;
using LevelGen.Unity;
using UnityEditor;
using UnityEngine;

namespace LevelGen.EditorTools
{
    /// <summary>
    /// Tools > Level AI. The designer edits the curve and thresholds, presses Generate, reviews the result
    /// against the target curve, locks the levels they like and saves them as JSON.
    /// Generation runs on a background thread, so the editor stays responsive.
    /// </summary>
    public class LevelAIWindow : EditorWindow
    {
        private const string OutputFolder = "Assets/Levels/Generated";

        private LevelAIConfigAsset _asset;
        private SerializedObject _so;
        private Vector2 _scroll;
        private bool _showSettings = true;

        private List<LevelData> _levels = new List<LevelData>();
        private int _selected = -1;

        private Task _task;
        private volatile bool _cancel;
        private readonly object _lock = new object();
        private string _status = "Idle";
        private int _done;
        private int _total;
        private List<LevelData> _result;
        private int _runFirst, _runCount;

        [MenuItem("Tools/Level AI")]
        public static void Open()
        {
            GetWindow<LevelAIWindow>("Level AI");
        }

        private void OnEnable()
        {
            EnsureAsset();
            LoadFromDisk();
        }

        private void EnsureAsset()
        {
            if (_asset != null) return;
            string[] guids = AssetDatabase.FindAssets("t:LevelAIConfigAsset");
            if (guids.Length > 0)
                _asset = AssetDatabase.LoadAssetAtPath<LevelAIConfigAsset>(AssetDatabase.GUIDToAssetPath(guids[0]));
            if (_asset == null)
            {
                Directory.CreateDirectory("Assets/Levels");
                _asset = CreateInstance<LevelAIConfigAsset>();
                AssetDatabase.CreateAsset(_asset, "Assets/Levels/LevelAIConfig.asset");
                AssetDatabase.SaveAssets();
            }
            _so = new SerializedObject(_asset);
        }

        private void OnGUI()
        {
            EnsureAsset();
            _so.Update();
            bool running = _task != null && !_task.IsCompleted;
            ConsumeResult();

            _scroll = EditorGUILayout.BeginScrollView(_scroll);

            EditorGUILayout.Space(4);
            _showSettings = EditorGUILayout.Foldout(_showSettings, "Settings (curve, thresholds, optimizer)", true);
            if (_showSettings)
            {
                using (new EditorGUI.DisabledScope(running))
                {
                    EditorGUILayout.PropertyField(_so.FindProperty("Config"), true);
                }
            }
            _so.ApplyModifiedProperties();

            EditorGUILayout.Space(6);
            DrawRunControls(running);
            EditorGUILayout.Space(6);
            DrawTraining(running);
            EditorGUILayout.Space(6);
            DrawCurve();
            EditorGUILayout.Space(6);
            DrawList();
            DrawSelected();

            EditorGUILayout.EndScrollView();
            if (running) Repaint();
        }

        // ------------------------------------------------------------------ run controls

        private void DrawRunControls(bool running)
        {
            LevelAIConfig cfg = _asset.Config;
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(running))
                {
                    if (GUILayout.Button("Generate", GUILayout.Height(28))) StartRun(cfg);
                    if (GUILayout.Button("Quick preset", GUILayout.Height(28), GUILayout.Width(100)))
                    {
                        Undo.RecordObject(_asset, "Quick preset");
                        LevelAIConfig q = LevelAIConfig.Quick();
                        q.Curve = cfg.Curve;
                        _asset.Config = q;
                        EditorUtility.SetDirty(_asset);
                    }
                }
                using (new EditorGUI.DisabledScope(!running))
                {
                    if (GUILayout.Button("Cancel", GUILayout.Height(28), GUILayout.Width(80))) _cancel = true;
                }
            }

            string status;
            int done, total;
            lock (_lock)
            {
                status = _status;
                done = _done;
                total = _total;
            }
            Rect r = EditorGUILayout.GetControlRect(false, 18);
            EditorGUI.ProgressBar(r, total > 0 ? done / (float)total : 0f, running ? done + "/" + total : "");
            EditorGUILayout.LabelField(status, EditorStyles.miniLabel);

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(running || _levels.Count == 0))
                {
                    if (GUILayout.Button("Save all to " + OutputFolder)) SaveToDisk();
                }
                using (new EditorGUI.DisabledScope(running))
                {
                    if (GUILayout.Button("Reload from disk")) LoadFromDisk();
                }
            }
        }

        private void StartRun(LevelAIConfig cfg)
        {
            // copy so the worker thread does not touch Unity serialized objects
            LevelAIConfig copy = JsonUtility.FromJson<LevelAIConfig>(JsonUtility.ToJson(cfg));
            List<LevelData> existing = new List<LevelData>(_levels);
            _cancel = false;
            _result = null;
            _runFirst = copy.FirstIndex;
            _runCount = copy.Count;
            lock (_lock)
            {
                _done = 0;
                _total = copy.Count;
                _status = "Starting...";
            }

            _task = Task.Run(() =>
            {
                try
                {
                    List<LevelData> list = LevelPipeline.Run(copy, existing, null, () => _cancel, (d, t, msg) =>
                    {
                        lock (_lock)
                        {
                            _done = d;
                            _total = t;
                            _status = msg;
                        }
                    });
                    lock (_lock)
                    {
                        _result = list;
                        _status = _cancel ? "Cancelled" : "Done";
                    }
                }
                catch (Exception e)
                {
                    lock (_lock) { _status = "Error: " + e.Message; }
                    Debug.LogException(e);
                }
            });
        }

        // ------------------------------------------------------------------ training the surrogate network

        private int _trainRows = 600;
        private int _trainEpochs = 400;
        private volatile bool _needRefresh;

        private void DrawTraining(bool running)
        {
            EditorGUILayout.LabelField("Learning: neural difficulty predictor", EditorStyles.boldLabel);
            _trainRows = EditorGUILayout.IntField("New rows to collect", _trainRows);
            _trainEpochs = EditorGUILayout.IntField("Training epochs", _trainEpochs);
            using (new EditorGUI.DisabledScope(running))
            {
                if (GUILayout.Button("Collect data + train surrogate")) StartTraining(_asset.Config, _trainRows, _trainEpochs);
            }
            EditorGUILayout.HelpBox(
                "Plays random level recipes with the bots and trains a small neural network on the results. " +
                "Output: " + SurrogatePath + " (assign it to InfiniteLevelService). Data accumulates in " + DataPath +
                ", so run it again to improve the model. Large runs are faster with the console tool in Tools/LevelAI.Console.",
                MessageType.Info);
        }

        private const string SurrogatePath = "Assets/Levels/surrogate.txt";
        private const string DataPath = "Assets/Levels/surrogate_data.csv";

        private void StartTraining(LevelAIConfig cfg, int rows, int epochs)
        {
            LevelAIConfig copy = JsonUtility.FromJson<LevelAIConfig>(JsonUtility.ToJson(cfg));
            _cancel = false;
            lock (_lock)
            {
                _done = 0;
                _total = rows;
                _status = "Collecting training data...";
            }

            _task = Task.Run(() =>
            {
                try
                {
                    List<TrainingRow> all = new List<TrainingRow>();
                    if (File.Exists(DataPath)) all = SurrogateTrainer.ParseCsv(File.ReadAllText(DataPath));
                    int before = all.Count;

                    List<TrainingRow> fresh = SurrogateTrainer.Collect(rows, copy.Curve, copy.Optimizer,
                        Environment.TickCount, () => _cancel, (d, t) =>
                        {
                            lock (_lock)
                            {
                                _done = d;
                                _total = t;
                                _status = "Collecting training data " + d + "/" + t;
                            }
                        });
                    all.AddRange(fresh);
                    Directory.CreateDirectory("Assets/Levels");
                    File.WriteAllText(DataPath, SurrogateTrainer.ToCsv(all));

                    if (_cancel) { lock (_lock) { _status = "Cancelled (data saved)"; } _needRefresh = true; return; }
                    if (all.Count < 40)
                    {
                        lock (_lock) { _status = "Only " + all.Count + " rows, need at least 40"; }
                        _needRefresh = true;
                        return;
                    }

                    lock (_lock) { _status = "Training on " + all.Count + " rows..."; }
                    SurrogateModel model = SurrogateModel.Train(all, epochs, 24, 0.01f, 1, null);
                    File.WriteAllText(SurrogatePath, model.ToText());
                    lock (_lock)
                    {
                        _status = "Trained on " + all.Count + " rows (+" + fresh.Count + " new), held-out MAE " +
                                  model.ValMae.ToString("0.000") + ". Saved " + SurrogatePath;
                    }
                    _needRefresh = true;
                }
                catch (Exception e)
                {
                    lock (_lock) { _status = "Error: " + e.Message; }
                    Debug.LogException(e);
                }
            });
        }

        private void ConsumeResult()
        {
            if (_needRefresh)
            {
                _needRefresh = false;
                AssetDatabase.Refresh();
            }
            List<LevelData> r;
            lock (_lock)
            {
                r = _result;
                _result = null;
            }
            if (r == null) return;

            // replace levels in the generated range, keep the rest
            _levels.RemoveAll(l => l.Index >= _runFirst && l.Index < _runFirst + _runCount);
            _levels.AddRange(r);
            _levels.Sort((a, b) => a.Index.CompareTo(b.Index));
            _selected = -1;
        }

        // ------------------------------------------------------------------ curve plot

        private void DrawCurve()
        {
            EditorGUILayout.LabelField("Difficulty: target (blue) vs measured (orange)", EditorStyles.boldLabel);
            Rect rect = GUILayoutUtility.GetRect(10, 150, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, new Color(0.15f, 0.15f, 0.15f));
            if (_levels.Count < 2 || Event.current.type != EventType.Repaint) return;

            int minIdx = int.MaxValue, maxIdx = int.MinValue;
            foreach (LevelData l in _levels)
            {
                minIdx = Math.Min(minIdx, l.Index);
                maxIdx = Math.Max(maxIdx, l.Index);
            }
            float span = Math.Max(1, maxIdx - minIdx);

            Handles.BeginGUI();
            Handles.color = new Color(1, 1, 1, 0.12f);
            for (int g = 1; g < 5; g++)
            {
                float y = rect.yMax - rect.height * g / 5f;
                Handles.DrawLine(new Vector3(rect.x, y), new Vector3(rect.xMax, y));
            }

            List<Vector3> target = new List<Vector3>();
            List<Vector3> actual = new List<Vector3>();
            foreach (LevelData l in _levels)
            {
                float x = rect.x + 6 + (rect.width - 12) * (l.Index - minIdx) / span;
                target.Add(new Vector3(x, rect.yMax - 4 - (rect.height - 8) * Mathf.Clamp01(l.TargetDifficulty)));
                actual.Add(new Vector3(x, rect.yMax - 4 - (rect.height - 8) * Mathf.Clamp01(l.Difficulty)));
            }
            Handles.color = new Color(0.35f, 0.6f, 1f);
            Handles.DrawAAPolyLine(2f, target.ToArray());
            Handles.color = new Color(1f, 0.6f, 0.2f);
            Handles.DrawAAPolyLine(2f, actual.ToArray());
            Handles.EndGUI();
        }

        // ------------------------------------------------------------------ list and details

        private void DrawList()
        {
            EditorGUILayout.LabelField("Levels (" + _levels.Count + ")", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("Lock", GUILayout.Width(36));
                GUILayout.Label("ID", GUILayout.Width(48));
                GUILayout.Label("Role", GUILayout.Width(60));
                GUILayout.Label("Target", GUILayout.Width(48));
                GUILayout.Label("Diff", GUILayout.Width(48));
                GUILayout.Label("Qual", GUILayout.Width(48));
                GUILayout.Label("Rnd/Grd/Str", GUILayout.Width(100));
                GUILayout.Label("Status");
            }

            for (int i = 0; i < _levels.Count; i++)
            {
                LevelData l = _levels[i];
                bool bad = !string.IsNullOrEmpty(l.Notes);
                Color old = GUI.backgroundColor;
                if (i == _selected) GUI.backgroundColor = new Color(0.5f, 0.7f, 1f);
                else if (bad) GUI.backgroundColor = new Color(1f, 0.6f, 0.6f);

                using (new EditorGUILayout.HorizontalScope(EditorStyles.helpBox))
                {
                    l.Locked = EditorGUILayout.Toggle(l.Locked, GUILayout.Width(36));
                    if (GUILayout.Button(l.Id, EditorStyles.label, GUILayout.Width(48))) _selected = i;
                    GUILayout.Label(l.Role, GUILayout.Width(60));
                    GUILayout.Label(l.TargetDifficulty.ToString("0.00"), GUILayout.Width(48));
                    GUILayout.Label(l.Difficulty.ToString("0.00"), GUILayout.Width(48));
                    GUILayout.Label(l.Quality.ToString("0.00"), GUILayout.Width(48));
                    GUILayout.Label(l.WinRandom.ToString("0.00") + "/" + l.WinGreedy.ToString("0.00") + "/" + l.WinStrong.ToString("0.00"),
                                    GUILayout.Width(100));
                    GUILayout.Label(bad ? l.Notes : (l.Locked ? "locked" : "ok"), EditorStyles.miniLabel);
                }
                GUI.backgroundColor = old;
            }
        }

        private void DrawSelected()
        {
            if (_selected < 0 || _selected >= _levels.Count) return;
            LevelData l = _levels[_selected];
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField(l.Id + " (" + l.Role + ")", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Board " + l.Width + "x" + l.Height + ", colors " + l.ColorCount + ", moves " + l.Moves +
                                       ", anchor supply " + l.AnchorSupply);
            foreach (GoalData g in l.Goals)
                EditorGUILayout.LabelField("Goal: " + g.Type + (g.Type == GoalType.CollectColor ? " color " + g.Color : "") + " x " + g.Count);

            GameState preview = new GameState(l, l.Seed);
            GUIStyle mono = new GUIStyle(EditorStyles.label);
            mono.font = Font.CreateDynamicFontFromOSFont("Courier New", 14);
            EditorGUILayout.LabelField(preview.Dump(), mono, GUILayout.Height(l.Height * 16));
            EditorGUILayout.HelpBox("Legend: A-F colors, a-f frozen dots, @ anchor, # block", MessageType.None);

            EditorGUILayout.LabelField("Notes");
            l.Notes = EditorGUILayout.TextField(l.Notes);
            if (GUILayout.Button("Delete this level")) { _levels.RemoveAt(_selected); _selected = -1; }
        }

        // ------------------------------------------------------------------ disk

        private void SaveToDisk()
        {
            Directory.CreateDirectory(OutputFolder);
            foreach (LevelData l in _levels)
                File.WriteAllText(Path.Combine(OutputFolder, l.Id + ".json"), LevelJson.ToJson(l));
            AssetDatabase.Refresh();
            lock (_lock) { _status = "Saved " + _levels.Count + " levels to " + OutputFolder; }
        }

        private void LoadFromDisk()
        {
            _levels = new List<LevelData>();
            if (!Directory.Exists(OutputFolder)) return;
            foreach (string path in Directory.GetFiles(OutputFolder, "*.json"))
            {
                LevelData l = LevelJson.FromJson(File.ReadAllText(path));
                if (l != null) _levels.Add(l);
            }
            _levels.Sort((a, b) => a.Index.CompareTo(b.Index));
            _selected = -1;
        }
    }
}
