using System.Text;
using UnityEngine;

namespace LevelGen.Game
{
    /// <summary>
    /// Runs automatically on the phone: locks the screen to portrait and, in Development Builds only,
    /// shows the newest error with its stack trace on screen (tap the box to hide it, "Copy" is not needed - just photograph it).
    /// </summary>
    public class MobileSetup : MonoBehaviour
    {
        private static MobileSetup _inst;
        private readonly StringBuilder _text = new StringBuilder();
        private int _count;
        private bool _show;
        private Vector2 _scroll;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            Screen.autorotateToPortrait = true;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = false;
            Screen.autorotateToLandscapeRight = false;
            Screen.orientation = ScreenOrientation.Portrait;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            if (!Debug.isDebugBuild || _inst != null) return;
            GameObject go = new GameObject("MobileSetup");
            DontDestroyOnLoad(go);
            _inst = go.AddComponent<MobileSetup>();
        }

        private void OnEnable() { Application.logMessageReceived += OnLog; }
        private void OnDisable() { Application.logMessageReceived -= OnLog; }

        private void OnLog(string msg, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error) return;
            if (_count >= 3) return;   // the first errors are the interesting ones
            _count++;
            _text.Append("#").Append(_count).Append(' ').Append(msg).Append('\n').Append(stack).Append("\n\n");
            _show = true;
        }

        private void OnGUI()
        {
            if (!_show) return;
            float w = Screen.width - 20f, h = Screen.height * 0.45f;
            GUI.depth = -100;
            GUIStyle st = new GUIStyle(GUI.skin.label);
            st.fontSize = Mathf.Max(14, Screen.width / 48);
            st.wordWrap = true;
            st.normal.textColor = Color.white;
            GUI.color = new Color(0f, 0f, 0f, 0.9f);
            GUI.DrawTexture(new Rect(10f, 10f, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (GUI.Button(new Rect(10f + w - 150f, 10f, 150f, 60f), "Đóng")) { _show = false; return; }
            GUILayout.BeginArea(new Rect(16f, 70f, w - 12f, h - 66f));
            _scroll = GUILayout.BeginScrollView(_scroll);
            GUILayout.Label(_text.ToString(), st);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }
    }
}
