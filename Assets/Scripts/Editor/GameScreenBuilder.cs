using LevelGen.Game;
using LevelGen.Unity;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LevelGen.EditorTools
{
    public static class GameScreenBuilder
    {
        private const string Dir = "Assets/UI/Game/";

        [MenuItem("Level AI/Game/Create Game Screen in open scene")]
        public static void Create()
        {
            CreateInternal(false);
        }

        /// <summary>Own Canvas on top of everything, so a screen router cannot hide it. Good for testing the game alone.</summary>
        [MenuItem("Level AI/Game/Create Game Screen (own Canvas, for testing)")]
        public static void CreateOwnCanvas()
        {
            CreateInternal(true);
        }

        private static void CreateInternal(bool ownCanvas)
        {
            // 1. AI service
            InfiniteLevelService service = Find<InfiniteLevelService>();
            if (service == null)
            {
                GameObject sg = new GameObject("LevelAI Service", typeof(InfiniteLevelService));
                Undo.RegisterCreatedObjectUndo(sg, "Create LevelAI Service");
                service = sg.GetComponent<InfiniteLevelService>();
                service.ConfigAsset = FirstAsset<LevelAIConfigAsset>("t:LevelAIConfigAsset");
                service.SurrogateAsset = FirstAsset<TextAsset>("surrogate t:TextAsset");
                service.PlayerModelAsset = FirstAsset<TextAsset>("player_model t:TextAsset");
            }

            // 2. canvas + event system
            Canvas canvas = ownCanvas ? null : Find<Canvas>();
            if (canvas == null)
            {
                GameObject cg = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                Undo.RegisterCreatedObjectUndo(cg, "Create Canvas");
                canvas = cg.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                if (ownCanvas)
                {
                    cg.name = "GameCanvas";
                    canvas.sortingOrder = 50;
                }
                CanvasScaler cs = cg.GetComponent<CanvasScaler>();
                cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                cs.referenceResolution = new Vector2(390f, 844f);
                cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                cs.matchWidthOrHeight = 0.5f;
            }
            if (Find<EventSystem>() == null)
            {
                GameObject eg = new GameObject("EventSystem", typeof(EventSystem));
                Undo.RegisterCreatedObjectUndo(eg, "Create EventSystem");
                System.Type inputSystemModule = System.Type.GetType(
                    "UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
                if (inputSystemModule != null) eg.AddComponent(inputSystemModule);
                else eg.AddComponent<StandaloneInputModule>();
            }

            // 3. the screen
            GameObject go = new GameObject("GameScreen", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Create Game Screen");
            // parent: the object selected in the Hierarchy (e.g. ScreenRouter, next to your other screens), else the canvas
            Transform parent = canvas.transform;
            if (!ownCanvas && Selection.activeTransform is RectTransform) parent = Selection.activeTransform;
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            GameScreen gs = go.AddComponent<GameScreen>();
            gs.Service = service;
            gs.Card12 = Sp("ui_card_r12");
            gs.Card16 = Sp("ui_card_r16");
            gs.Card22 = Sp("ui_card_r22");
            gs.Plate = Sp("ui_btn_plate");
            gs.Circle = Sp("dot_circle");
            gs.Ice = Sp("dot_ice");
            gs.Block = Sp("dot_block");
            gs.Anchor = Sp("dot_anchor");
            gs.Lock = Sp("dot_lock");
            gs.Bomb = Sp("dot_bomb");
            gs.Pixel = Sp("ui_pixel");
            gs.IconBack = Sp("ic_chevron_left");
            gs.IconPause = Sp("ic_pause");
            gs.BtnExtra = Sp("ui_btn_extra");
            gs.BtnHammer = Sp("ui_btn_hammer");
            gs.BtnUndo = Sp("ui_btn_undo");
            gs.Font = FindFont();
            EditorUtility.SetDirty(gs);
            EditorSceneManager.MarkSceneDirty(go.scene);
            Selection.activeGameObject = go;
            Debug.Log("Level AI: Game Screen created under '" + parent.name + "'. Press Play.");
        }

        [MenuItem("Level AI/Game/Create Level Select Screen (next to GameScreen)")]
        public static void CreateLevelSelect()
        {
            GameScreen gs = Find<GameScreen>();
            if (gs == null)
            {
                Debug.LogWarning("Level AI: create the Game Screen first (menu Level AI/Game/Create Game Screen...).");
                return;
            }
            Transform parent = gs.transform.parent;
            GameObject go = new GameObject("LevelSelectScreen", typeof(RectTransform));
            Undo.RegisterCreatedObjectUndo(go, "Create Level Select Screen");
            go.transform.SetParent(parent, false);
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

            LevelSelectScreen ls = go.AddComponent<LevelSelectScreen>();
            ls.Game = gs;
            ls.Service = gs.Service;
            ls.Card12 = Sp("ui_card_r12"); ls.Heart = Sp("ic_heart"); ls.Coin = Sp("ic_coin"); ls.BtnExtra = Sp("ui_btn_extra"); ls.BtnHammer = Sp("ui_btn_hammer"); ls.BtnUndo = Sp("ui_btn_undo"); ls.Card16 = Sp("ui_card_r16");
            ls.Card22 = Sp("ui_card_r22");
            ls.Plate = Sp("ui_btn_plate");
            ls.Circle = Sp("dot_circle");
            ls.Pixel = Sp("ui_pixel");
            ls.IconBack = Sp("ic_chevron_left");
            ls.IconLock = Sp("ic_lock");
            ls.StarOn = Sp("ui_star");
            ls.StarOff = Sp("ui_star_off"); ls.Soft = Sp("ui_soft"); ls.Fade = Sp("ui_fade"); ls.Tri = Sp("ui_tri"); ls.Sparkle = Sp("ui_sparkle"); ls.PlanetBall = Sp("ui_planet"); ls.PlanetRing = Sp("ui_ring"); ls.Trail = Sp("ui_trail"); ls.Rocket = Sp("ui_rocket"); ls.Flame = Sp("ui_flame");
            ls.Font = FindFont();

            // the map is the entry screen; the game opens from it
            gs.AutoStart = false;
            gs.transform.SetAsLastSibling();
            gs.gameObject.SetActive(false);
            EditorUtility.SetDirty(gs);
            EditorUtility.SetDirty(ls);
            EditorSceneManager.MarkSceneDirty(go.scene);
            Selection.activeGameObject = go;
            Debug.Log("Level AI: Level Select Screen created. Press Play, then tap 'Khoi hanh'.");
        }

        private static void FillShell(AppShell sh)
        {
            sh.Card16 = Sp("ui_card_r16"); sh.Card22 = Sp("ui_card_r22"); sh.Circle = Sp("dot_circle");
            sh.Pixel = Sp("ui_pixel"); sh.Soft = Sp("ui_soft");
            sh.IconMap = Sp("ic_nav_map"); sh.IconTasks = Sp("ic_nav_tasks"); sh.IconEvents = Sp("ic_nav_events");
            sh.IconShop = Sp("ic_nav_shop"); sh.IconProfile = Sp("ic_nav_profile");
            sh.Heart = Sp("ic_heart"); sh.Coin = Sp("ic_coin"); sh.StarOn = Sp("ui_star"); sh.Card12 = Sp("ui_card_r12");
            sh.IconQuestRoute = Sp("ic_q_route"); sh.IconQuestFlag = Sp("ic_q_flag"); sh.IconQuestLoop = Sp("ic_q_loop");
            sh.IconQuestStar = Sp("ic_q_star"); sh.IconRadar = Sp("ic_q_radar");
            sh.IconMedal = Sp("ic_medal"); sh.IconTrophy = Sp("ic_trophy"); sh.IconGoogle = Sp("ic_google"); sh.IconArrow = Sp("ic_arrow_right"); sh.IconCrown = Sp("ic_crown");
            sh.IconEdit = Sp("ic_edit"); sh.IconCheck = Sp("ic_check"); sh.IconGift = Sp("ic_gift"); sh.IconHammer = Sp("ic_hammer"); sh.IconUndo = Sp("ic_undo"); sh.IconMoves = Sp("ic_moves"); sh.IconLock = Sp("ic_lock");
            if (sh.Font == null) sh.Font = FindFont();
        }

        [MenuItem("Level AI/Game/Create Navigation Bar (App Shell)")]
        public static void CreateShell()
        {
            LevelSelectScreen map = Find<LevelSelectScreen>();
            GameScreen gs = Find<GameScreen>();
            if (map == null || gs == null)
            {
                Debug.LogWarning("Level AI: create the Game Screen and the Level Select Screen first.");
                return;
            }
            AppShell sh = Find<AppShell>();
            if (sh == null)
            {
                GameObject go = new GameObject("AppShell", typeof(RectTransform));
                Undo.RegisterCreatedObjectUndo(go, "Create App Shell");
                go.transform.SetParent(map.transform.parent, false);
                RectTransform rt = (RectTransform)go.transform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                sh = go.AddComponent<AppShell>();
            }
            sh.Map = map;
            sh.Game = gs;
            FillShell(sh);
            // order: map, shell (pages + bar), game on top
            map.transform.SetAsFirstSibling();
            sh.transform.SetSiblingIndex(map.transform.GetSiblingIndex() + 1);
            gs.transform.SetAsLastSibling();
            EditorUtility.SetDirty(sh);
            EditorSceneManager.MarkSceneDirty(sh.gameObject.scene);
            Selection.activeGameObject = sh.gameObject;
            Debug.Log("Level AI: App Shell (navigation bar) created. Press Play.");
        }

        [MenuItem("Level AI/Game/Fix sprite references (existing screens)")]
        public static void FixReferences()
        {
            AssetDatabase.ImportAsset("Assets/UI/Game", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
            int n = 0;
            foreach (GameScreen gs in Object.FindObjectsByType<GameScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(gs, "Fix sprites");
                gs.Card12 = Sp("ui_card_r12"); gs.Card16 = Sp("ui_card_r16"); gs.Card22 = Sp("ui_card_r22");
                gs.Plate = Sp("ui_btn_plate"); gs.Circle = Sp("dot_circle"); gs.Ice = Sp("dot_ice");
                gs.Block = Sp("dot_block"); gs.Anchor = Sp("dot_anchor"); gs.Lock = Sp("dot_lock"); gs.Bomb = Sp("dot_bomb");
                gs.Pixel = Sp("ui_pixel"); gs.IconBack = Sp("ic_chevron_left"); gs.IconPause = Sp("ic_pause");
                gs.BtnExtra = Sp("ui_btn_extra"); gs.BtnHammer = Sp("ui_btn_hammer"); gs.BtnUndo = Sp("ui_btn_undo");
                if (gs.Font == null) gs.Font = FindFont();
                EditorUtility.SetDirty(gs);
                n++;
            }
            foreach (AppShell sh in Object.FindObjectsByType<AppShell>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(sh, "Fix sprites");
                FillShell(sh);
                EditorUtility.SetDirty(sh);
                n++;
            }
            foreach (LevelSelectScreen ls in Object.FindObjectsByType<LevelSelectScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(ls, "Fix sprites");
                ls.Card12 = Sp("ui_card_r12"); ls.Heart = Sp("ic_heart"); ls.Coin = Sp("ic_coin"); ls.BtnExtra = Sp("ui_btn_extra"); ls.BtnHammer = Sp("ui_btn_hammer"); ls.BtnUndo = Sp("ui_btn_undo"); ls.Card16 = Sp("ui_card_r16"); ls.Card22 = Sp("ui_card_r22"); ls.Plate = Sp("ui_btn_plate");
                ls.Circle = Sp("dot_circle"); ls.Pixel = Sp("ui_pixel"); ls.IconBack = Sp("ic_chevron_left");
                ls.IconLock = Sp("ic_lock"); ls.StarOn = Sp("ui_star"); ls.StarOff = Sp("ui_star_off"); ls.Soft = Sp("ui_soft"); ls.Fade = Sp("ui_fade"); ls.Tri = Sp("ui_tri"); ls.Sparkle = Sp("ui_sparkle"); ls.PlanetBall = Sp("ui_planet"); ls.PlanetRing = Sp("ui_ring"); ls.Trail = Sp("ui_trail"); ls.Rocket = Sp("ui_rocket"); ls.Flame = Sp("ui_flame");
                if (ls.Font == null) ls.Font = FindFont();
                EditorUtility.SetDirty(ls);
                n++;
            }
            Debug.Log("Level AI: sprite references fixed on " + n + " screen(s). Save the scene.");
        }

        [MenuItem("Level AI/Debug/Add 500 coins")]
        public static void AddCoins() { LevelGen.Game.CoinWallet.Add(500); Debug.Log("Level AI: +500 coins."); }

        [MenuItem("Level AI/Cloud/Add Supabase Sync")]
        public static void AddCloud()
        {
            CloudSave cs = Find<CloudSave>();
            if (cs == null)
            {
                GameObject g = new GameObject("CloudSave", typeof(CloudSave));
                Undo.RegisterCreatedObjectUndo(g, "Create CloudSave");
                cs = g.GetComponent<CloudSave>();
            }
            cs.Service = Find<InfiniteLevelService>();
            EditorUtility.SetDirty(cs);
            Selection.activeGameObject = cs.gameObject;
            EditorSceneManager.MarkSceneDirty(cs.gameObject.scene);
            Debug.Log("Level AI: CloudSave added. Paste the Supabase Url and Anon Key in the Inspector.");
        }

        [MenuItem("Level AI/Debug/Open data folder")]
        public static void OpenData()
        {
            EditorUtility.RevealInFinder(Application.persistentDataPath);
            Debug.Log("Level AI data folder: " + Application.persistentDataPath);
        }

        [MenuItem("Level AI/Debug/Reset ALL progress (levels, profile, stars, hearts, coins)")]
        public static void ResetAll()
        {
            if (Application.isPlaying) { Debug.LogWarning("Level AI: stop Play first."); return; }
            if (!EditorUtility.DisplayDialog("Reset all progress?", "Deletes the AI profile, saved levels, stars, hearts, coins and helpers on this computer.", "Reset", "Cancel")) return;
            string dir = Application.persistentDataPath;
            try
            {
                string lv = System.IO.Path.Combine(dir, "levels");
                if (System.IO.Directory.Exists(lv)) System.IO.Directory.Delete(lv, true);
                foreach (string f in System.IO.Directory.GetFiles(dir, "level_ai_*")) System.IO.File.Delete(f);
            }
            catch (System.Exception e) { Debug.LogWarning("Level AI: " + e.Message); }
            for (int i = 0; i < 2000; i++) PlayerPrefs.DeleteKey("levelai_stars_" + i);
            for (int i = 0; i < 8; i++) PlayerPrefs.DeleteKey("levelai_booster_" + i);
            PlayerPrefs.DeleteKey("levelai_hearts"); PlayerPrefs.DeleteKey("levelai_hearts_t"); PlayerPrefs.DeleteKey("levelai_coins");
            foreach (string k in LevelGen.Game.CloudSave.IntKeys) PlayerPrefs.DeleteKey(k);
            foreach (string k in LevelGen.Game.CloudSave.StringKeys) PlayerPrefs.DeleteKey(k);
            PlayerPrefs.Save();
            Debug.Log("Level AI: all progress reset. Press Play to start from level 1.");
        }

        [MenuItem("Level AI/Debug/Refill hearts")]
        public static void RefillHearts() { LevelGen.Game.HeartSystem.Refill(); Debug.Log("Level AI: hearts refilled."); }

        [MenuItem("Level AI/Debug/Empty hearts")]
        public static void EmptyHearts() { LevelGen.Game.HeartSystem.Empty(); Debug.Log("Level AI: hearts emptied (1 heart back every " + LevelGen.Game.HeartSystem.RegenSeconds + " s)."); }

        [MenuItem("Level AI/Game/Reimport UI sprites")]
        public static void Reimport()
        {
            AssetDatabase.ImportAsset("Assets/UI/Game", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        }

        private static Sprite Sp(string name)
        {
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(Dir + name + ".png");
            if (s == null) Debug.LogWarning("Level AI: missing sprite " + Dir + name + ".png (is it imported as Sprite?)");
            return s;
        }

        private static T FirstAsset<T>(string filter) where T : Object
        {
            string[] guids = AssetDatabase.FindAssets(filter);
            for (int i = 0; i < guids.Length; i++)
            {
                T a = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[i]));
                if (a != null) return a;
            }
            return null;
        }

        private static T Find<T>() where T : Object
        {
#if UNITY_2023_1_OR_NEWER
            return Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
#else
            return Object.FindObjectOfType<T>(true);
#endif
        }

        /// <summary>A dynamic TMP font (needed for Vietnamese). Reuses one in the project or builds one from Assets/Fonts.</summary>
        private static TMP_FontAsset FindFont()
        {
            string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset");
            TMP_FontAsset any = null;
            for (int i = 0; i < guids.Length; i++)
            {
                string p = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (p.Contains("LiberationSans")) continue;
                TMP_FontAsset f = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(p);
                if (f == null) continue;
                if (f.atlasPopulationMode == AtlasPopulationMode.Dynamic) return f;
                if (any == null) any = f;
            }
            if (any != null) return any;

            try
            {
                string[] fonts = AssetDatabase.FindAssets("t:Font", new[] { "Assets/Fonts" });
                if (fonts.Length == 0) return null;
                Font src = AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(fonts[0]));
                TMP_FontAsset fa = TMP_FontAsset.CreateFontAsset(src);
                string path = "Assets/Fonts/GameFont SDF.asset";
                AssetDatabase.CreateAsset(fa, path);
                fa.name = "GameFont SDF";
                if (fa.material != null) AssetDatabase.AddObjectToAsset(fa.material, fa);
                if (fa.atlasTextures != null)
                {
                    for (int t = 0; t < fa.atlasTextures.Length; t++)
                        AssetDatabase.AddObjectToAsset(fa.atlasTextures[t], fa);
                }
                AssetDatabase.SaveAssets();
                return fa;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Level AI: could not create a TMP font from Assets/Fonts: " + e.Message);
                return null;
            }
        }
    }
}
