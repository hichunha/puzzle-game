using System;
using System.Collections.Generic;
using LevelGen.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LevelGen.Game
{
    /// <summary>
    /// Draws a GameState as a grid of dots and turns touch/mouse input into moves.
    /// Put it on the board card (an Image, so it receives pointer events) and call Setup() once.
    ///  - drag across neighbouring dots of the same colour to draw a path, release to play it
    ///  - drag back over the previous dot to undo a step
    ///  - close a square (return to a dot of the path, at least 4 dots) to make a loop: every dot of that colour clears
    /// </summary>
    public class BoardView : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        /// <summary>Raised on release with the cells of the path and whether it is a closed loop.</summary>
        public event Action<int[], bool> PathReleased;
        /// <summary>Raised in TapMode when a cell is tapped (used by the laser / star bomb boosters).</summary>
        public event Action<int> CellTapped;

        public bool Interactable = true;
        public bool TapMode;

        private class Cell
        {
            public RectTransform Rt;
            public Image Dot;
            public Image Ice;
            public TextMeshProUGUI Fuse;
            public int Kind = -99;
            public int Hp = -1;
            public float Delay;
            public float T = 1f;
            public float Punch;
            public int Mode;        // 0 = pop in place, 1 = fall from above
            public float Dist;      // fall distance in canvas units
            public float Dur = 0.26f;
        }

        private class Ghost
        {
            public Image Img;
            public float T;
        }

        private class Particle
        {
            public Image Img;
            public Vector2 Start;
            public Vector2 Dir;
            public float Dist;
            public float T;
        }

        private class HammerFx
        {
            public Image Hammer;
            public Image Ring;
            public Image RingCore;
            public Vector2 Start;
            public Vector2 End;
            public float T;
        }

        private readonly List<Particle> _particles = new List<Particle>();
        private readonly List<HammerFx> _hammerFx = new List<HammerFx>();

        private const float AnimTime = 0.26f;
        private const float GhostTime = 0.22f;

        private RectTransform _rt;
        private RectTransform _lines;
        private RectTransform _cells;
        private RectTransform _fx;
        private Sprite _circle, _ice, _block, _anchor, _pixel, _lock, _bomb;
        private TMP_FontAsset _font;
        private float _padding = 14f;
        private HideFlags _hf;

        private GameState _state;
        private int _w, _h;
        private float _pitch, _ox, _oy;
        private Cell[] _grid = new Cell[0];

        private readonly List<int> _path = new List<int>();
        private readonly List<Image> _segs = new List<Image>();
        private readonly List<int> _lit = new List<int>();
        private readonly List<Ghost> _ghosts = new List<Ghost>();
        private bool _dragging;
        private bool _closed;
        private int _color;

        public void Setup(Sprite circle, Sprite ice, Sprite block, Sprite anchor, Sprite pixel, float padding, HideFlags hideFlags)
        {
            _rt = (RectTransform)transform;
            _circle = circle;
            _ice = ice;
            _block = block;
            _anchor = anchor;
            _pixel = pixel;
            _padding = padding;
            _hf = hideFlags;
            _lines = Layer("Lines");
            _cells = Layer("Cells");
            _fx = Layer("Fx");
        }

        /// <summary>Sprites for the locked cell and the time bomb, plus the font for the bomb's countdown. Call before SetState.</summary>
        public void SetObstacleSprites(Sprite lockSprite, Sprite bombSprite, TMP_FontAsset font)
        {
            _lock = lockSprite;
            _bomb = bombSprite;
            _font = font;
        }

        private RectTransform Layer(string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.hideFlags = _hf;
            RectTransform r = go.GetComponent<RectTransform>();
            r.SetParent(transform, false);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.zero;
            r.offsetMax = Vector2.zero;
            r.pivot = new Vector2(0f, 1f);
            return r;
        }

        // ------------------------------------------------------------------ geometry

        private Vector2 Center(int i)
        {
            int c = i % _w, r = i / _w;
            return new Vector2(_ox + _pitch * (c + 0.5f), -(_oy + _pitch * (r + 0.5f)));
        }

        private int CellAt(Vector2 p, bool strict)
        {
            if (_pitch <= 0f) return -1;
            int c = Mathf.FloorToInt((p.x - _ox) / _pitch);
            int r = Mathf.FloorToInt((-p.y - _oy) / _pitch);
            if (c < 0 || c >= _w || r < 0 || r >= _h) return -1;
            int i = r * _w + c;
            if (strict)
            {
                Vector2 d = p - Center(i);
                if (d.magnitude > _pitch * 0.46f) return -1;
            }
            return i;
        }

        private bool ToLocal(PointerEventData e, out Vector2 local)
        {
            // the board rect has its pivot at the top-left corner, so local x is 0..width and y is -height..0
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(_rt, e.position, e.pressEventCamera, out local);
        }

        // ------------------------------------------------------------------ drawing the state

        /// <summary>Shows a state. intro = dots fall in row by row (use for a new level).</summary>
        public void SetState(GameState state, bool intro)
        {
            _state = state;
            ClearPath();
            Layout();
            Refresh(intro, intro);
        }

        private void Layout()
        {
            if (_state == null || _rt == null) return;
            if (_grid.Length == _state.W * _state.H && _w == _state.W && _h == _state.H) return;

            for (int i = 0; i < _grid.Length; i++)
            {
                if (_grid[i] != null && _grid[i].Rt != null) Kill(_grid[i].Rt.gameObject);
            }

            _w = _state.W;
            _h = _state.H;
            float aw = _rt.rect.width - 2f * _padding;
            float ah = _rt.rect.height - 2f * _padding;
            _pitch = Mathf.Min(aw / _w, ah / _h);
            _ox = (_rt.rect.width - _pitch * _w) * 0.5f;
            _oy = (_rt.rect.height - _pitch * _h) * 0.5f;

            _grid = new Cell[_w * _h];
            for (int i = 0; i < _grid.Length; i++)
            {
                Cell c = new Cell();
                GameObject go = new GameObject("Cell " + i, typeof(RectTransform));
                go.hideFlags = _hf;
                c.Rt = go.GetComponent<RectTransform>();
                c.Rt.SetParent(_cells, false);
                c.Rt.anchorMin = c.Rt.anchorMax = new Vector2(0f, 1f);
                c.Rt.pivot = new Vector2(0.5f, 0.5f);
                c.Rt.anchoredPosition = Center(i);
                c.Rt.sizeDelta = new Vector2(_pitch, _pitch);

                c.Dot = Child(c.Rt, "Dot");
                c.Ice = Child(c.Rt, "Ice");
                c.Ice.sprite = _ice;
                c.Fuse = NewFuse(c.Rt);
                _grid[i] = c;
            }
        }

        private TextMeshProUGUI NewFuse(RectTransform parent)
        {
            GameObject go = new GameObject("Fuse", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.hideFlags = _hf;
            RectTransform r = go.GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(0f, -_pitch * 0.05f);
            r.sizeDelta = new Vector2(_pitch, _pitch * 0.5f);
            TextMeshProUGUI t = go.GetComponent<TextMeshProUGUI>();
            if (_font != null) t.font = _font;
            t.alignment = TextAlignmentOptions.Center;
            t.fontStyle = FontStyles.Bold;
            t.fontSize = _pitch * 0.34f;
            t.raycastTarget = false;
            t.enabled = false;
            return t;
        }

        private Image Child(RectTransform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.hideFlags = _hf;
            RectTransform r = go.GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = Vector2.zero;
            Image img = go.GetComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// Updates every cell that changed since the last call. animate = pieces slide / drop in with gravity,
        /// all = a whole new board (every dot drops in, row by row).
        /// </summary>
        public void Refresh(bool animate, bool all)
        {
            if (_state == null) return;
            int[] origin = _state.Origin;
            for (int i = 0; i < _grid.Length; i++)
            {
                Cell c = _grid[i];
                int kind = _state.Kind[i];
                int hp = _state.Hp[i];
                bool moved = origin != null && origin[i] != i;
                if (c.Kind == kind && c.Hp == hp && !(animate && moved)) continue;

                // same bomb / lock, only its number changed: update the number in place with a small pulse (no re-spawn)
                bool inPlace = origin == null || origin[i] == i;
                bool sameThing = inPlace && c.Kind == kind && c.Kind != -99 &&
                                 (kind == Piece.Lock || (kind >= 0 && c.Hp >= Piece.BombBase && hp >= Piece.BombBase));
                if (sameThing)
                {
                    c.Hp = hp;
                    Paint(c, kind, hp);
                    c.Punch = 1f;
                    continue;
                }

                bool first = c.Kind == -99;
                c.Kind = kind;
                c.Hp = hp;
                Paint(c, kind, hp);

                if (!animate || (first && !all))
                {
                    c.T = 1f;
                    c.Delay = 0f;
                    c.Rt.localScale = Vector3.one;
                    c.Rt.anchoredPosition = Center(i);
                    continue;
                }

                int row = i / _w, col = i % _w;
                if (all)
                {
                    StartAnim(c, i, 1, _h * _pitch, (_h - 1 - row) * 0.05f + col * 0.015f);
                }
                else if (origin != null && origin[i] >= 0 && origin[i] != i && origin[i] / _w < row)
                {
                    // a piece that slid down: it waits a moment so the pop of the cleared dots can be seen first
                    StartAnim(c, i, 1, (row - origin[i] / _w) * _pitch, 0.09f);
                }
                else if (origin != null && origin[i] == -1 && !LockAbove(i))
                {
                    // a new piece drops in from above the board; pieces of one column follow each other
                    int m = SpawnCount(col);
                    StartAnim(c, i, 1, m * _pitch + _pitch * 0.2f, 0.09f + 0.035f * Mathf.Max(0, m - 1 - row));
                }
                else
                {
                    StartAnim(c, i, 0, 0f, 0.05f);
                }
            }
        }

        private bool LockAbove(int i)
        {
            int col = i % _w;
            for (int r = i / _w - 1; r >= 0; r--)
            {
                if (_state.Kind[r * _w + col] == Piece.Lock) return true;
            }
            return false;
        }

        private int SpawnCount(int col)
        {
            int n = 0;
            for (int r = 0; r < _h; r++)
            {
                if (_state.Origin[r * _w + col] == -1) n++;
            }
            return n;
        }

        private void StartAnim(Cell c, int i, int mode, float dist, float delay)
        {
            c.Mode = mode;
            c.Dist = dist;
            c.Delay = delay;
            c.T = 0f;
            c.Dur = mode == 1 ? 0.2f + 0.06f * Mathf.Sqrt(dist / Mathf.Max(1f, _pitch)) : 0.24f;
            ApplyAnim(c, i);
        }

        private void Paint(Cell c, int kind, int hp)
        {
            float dot = _pitch * 0.5f;
            if (kind >= 0)
            {
                c.Dot.enabled = true;
                c.Dot.sprite = _circle;
                c.Dot.color = GameTheme.Dot(kind);
                c.Dot.rectTransform.sizeDelta = new Vector2(dot, dot);
            }
            else if (kind == Piece.Anchor)
            {
                c.Dot.enabled = true;
                c.Dot.sprite = _anchor;
                c.Dot.color = Color.white;
                c.Dot.rectTransform.sizeDelta = new Vector2(_pitch * 0.62f, _pitch * 0.62f);
            }
            else if (kind == Piece.Block)
            {
                c.Dot.enabled = true;
                c.Dot.sprite = _block;
                float shade = Mathf.Clamp01((hp - 1) * 0.22f);
                c.Dot.color = Color.Lerp(Color.white, new Color(0.62f, 0.68f, 0.72f, 1f), shade);
                c.Dot.rectTransform.sizeDelta = new Vector2(_pitch * 0.7f, _pitch * 0.7f);
            }
            else if (kind == Piece.Lock)
            {
                c.Dot.enabled = true;
                c.Dot.sprite = _lock;
                c.Dot.color = Color.white;
                c.Dot.rectTransform.sizeDelta = new Vector2(_pitch * 0.82f, _pitch * 0.82f);
            }
            else
            {
                c.Dot.enabled = false;
            }

            bool bomb = kind >= 0 && hp >= Piece.BombBase;
            bool lockCell = kind == Piece.Lock;
            bool iced = kind >= 0 && hp > 0 && !bomb;

            // a bomb is an ordinary colored dot with a ring + fuse drawn on top and its countdown in the middle
            c.Dot.rectTransform.anchoredPosition = bomb ? new Vector2(0f, -_pitch * 0.0625f) : Vector2.zero;
            if (bomb) c.Dot.rectTransform.sizeDelta = new Vector2(_pitch * 0.54f, _pitch * 0.54f);

            c.Ice.enabled = iced || bomb;
            if (iced)
            {
                c.Ice.sprite = _ice;
                c.Ice.color = Color.white;
                c.Ice.rectTransform.sizeDelta = new Vector2(dot * 1.4f, dot * 1.4f);
            }
            else if (bomb)
            {
                int fuse = hp - Piece.BombBase;
                c.Ice.sprite = _bomb;
                c.Ice.color = fuse <= 3 ? GameTheme.Hex(0xE5483B) : GameTheme.Dark;
                c.Ice.rectTransform.sizeDelta = new Vector2(_pitch * 0.8f, _pitch * 0.8f);
            }

            c.Fuse.enabled = bomb || lockCell;
            if (bomb || lockCell)
            {
                c.Fuse.text = (bomb ? hp - Piece.BombBase : hp).ToString();
                c.Fuse.color = Color.white;
                c.Fuse.fontSize = _pitch * (bomb ? 0.3f : 0.28f);
                c.Fuse.rectTransform.anchoredPosition = new Vector2(0f, -_pitch * (bomb ? 0.0625f : 0.106f));
            }
        }

        private void ApplyAnim(Cell c, int idx)
        {
            Vector2 home = Center(idx);
            if (c.Delay > 0f)
            {
                if (c.Mode == 1)
                {
                    // still shown where it was before the move
                    c.Rt.localScale = Vector3.one;
                    c.Rt.anchoredPosition = home + new Vector2(0f, c.Dist);
                }
                else
                {
                    c.Rt.localScale = Vector3.zero;
                    c.Rt.anchoredPosition = home;
                }
                return;
            }

            float t = Mathf.Clamp01(c.T);
            if (c.Mode == 1)
            {
                // accelerate down, land, small bounce
                const float split = 0.72f;
                float d;
                if (t < split)
                {
                    float u = t / split;
                    d = c.Dist * (1f - u * u);
                }
                else
                {
                    float u = (t - split) / (1f - split);
                    float bounce = Mathf.Min(_pitch * 0.1f, 0.03f * c.Dist + _pitch * 0.04f);
                    d = bounce * Mathf.Sin(Mathf.PI * u);
                }
                c.Rt.anchoredPosition = home + new Vector2(0f, d);
                // tiny squash when it lands
                float sq = 1f;
                if (t >= split) sq = 1f - 0.08f * Mathf.Sin(Mathf.PI * Mathf.Min(1f, (t - split) / (1f - split) * 2f));
                c.Rt.localScale = new Vector3(1f + (1f - sq) * 0.6f, sq, 1f);
            }
            else
            {
                float s = Mathf.LerpUnclamped(0.5f, 1f, EaseOutBack(t));
                c.Rt.anchoredPosition = home;
                c.Rt.localScale = new Vector3(s, s, 1f);
            }
        }

        private static float EaseOutBack(float t)
        {
            const float k = 1.70158f;
            float u = t - 1f;
            return 1f + (k + 1f) * u * u * u + k * u * u;
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            float dt = Time.deltaTime;

            for (int i = 0; i < _grid.Length; i++)
            {
                Cell c = _grid[i];
                if (c == null || c.T >= 1f) continue;
                if (c.Delay > 0f)
                {
                    c.Delay -= dt;
                    if (c.Delay > 0f)
                    {
                        ApplyAnim(c, i);
                        continue;
                    }
                    c.Delay = 0f;
                }
                c.T += dt / c.Dur;
                if (c.T >= 1f)
                {
                    c.T = 1f;
                    c.Rt.localScale = Vector3.one;
                    c.Rt.anchoredPosition = Center(i);
                }
                else
                {
                    ApplyAnim(c, i);
                }
            }

            for (int i = 0; i < _grid.Length; i++)
            {
                Cell c = _grid[i];
                if (c == null || c.Punch <= 0f) continue;
                c.Punch -= dt / 0.35f;
                float k = c.Punch <= 0f ? 1f : 1f + 0.5f * Mathf.Sin(Mathf.PI * (1f - c.Punch));
                c.Fuse.rectTransform.localScale = new Vector3(k, k, 1f);
            }

            // dots of the path breathe
            if (_lit.Count > 0)
            {
                float s = 1.2f + 0.05f * Mathf.Sin(Time.time * 14f);
                for (int k = 0; k < _lit.Count; k++)
                {
                    Cell c = _grid[_lit[k]];
                    if (c.T >= 1f) c.Rt.localScale = new Vector3(s, s, 1f);
                }
            }

            for (int g = _ghosts.Count - 1; g >= 0; g--)
            {
                Ghost gh = _ghosts[g];
                gh.T += dt / GhostTime;
                if (gh.T >= 1f)
                {
                    Kill(gh.Img.gameObject);
                    _ghosts.RemoveAt(g);
                    continue;
                }
                float s = Mathf.Lerp(1f, 1.55f, 1f - (1f - gh.T) * (1f - gh.T));
                gh.Img.rectTransform.localScale = new Vector3(s, s, 1f);
                Color col = gh.Img.color;
                col.a = 1f - gh.T;
                gh.Img.color = col;
            }

            for (int g = _particles.Count - 1; g >= 0; g--)
            {
                Particle p = _particles[g];
                p.T += dt / 0.42f;
                if (p.T >= 1f)
                {
                    Kill(p.Img.gameObject);
                    _particles.RemoveAt(g);
                    continue;
                }
                float e = 1f - (1f - p.T) * (1f - p.T);
                p.Img.rectTransform.anchoredPosition = p.Start + p.Dir * (p.Dist * e);
                float sc = 1f - 0.75f * p.T;
                p.Img.rectTransform.localScale = new Vector3(sc, sc, 1f);
                Color col = p.Img.color;
                col.a = 1f - p.T * p.T;
                p.Img.color = col;
            }

            for (int g = _hammerFx.Count - 1; g >= 0; g--)
            {
                HammerFx fx = _hammerFx[g];
                fx.T += dt / 0.48f;
                if (fx.T >= 1f)
                {
                    if (fx.Hammer != null) Kill(fx.Hammer.gameObject);
                    if (fx.Ring != null) Kill(fx.Ring.gameObject);
                    if (fx.RingCore != null) Kill(fx.RingCore.gameObject);
                    _hammerFx.RemoveAt(g);
                    continue;
                }

                float swing = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(fx.T / 0.58f));
                if (fx.Hammer != null)
                {
                    fx.Hammer.rectTransform.anchoredPosition = Vector2.Lerp(fx.Start, fx.End, swing);
                    float angle = Mathf.Lerp(38f, -28f, swing);
                    fx.Hammer.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
                    float scale = fx.T < 0.58f ? 1f + 0.1f * Mathf.Sin(swing * Mathf.PI) : 1f - 0.2f * (fx.T - 0.58f) / 0.42f;
                    fx.Hammer.rectTransform.localScale = new Vector3(scale, scale, 1f);
                    Color hammerColor = fx.Hammer.color;
                    hammerColor.a = fx.T > 0.68f ? Mathf.Clamp01((1f - fx.T) / 0.32f) : 1f;
                    fx.Hammer.color = hammerColor;
                }
                if (fx.Ring != null && fx.T > 0.46f)
                {
                    float impact = Mathf.Clamp01((fx.T - 0.46f) / 0.54f);
                    float size = Mathf.Lerp(_pitch * 0.25f, _pitch * 1.75f, impact);
                    fx.Ring.rectTransform.sizeDelta = new Vector2(size, size);
                    if (fx.RingCore != null) fx.RingCore.rectTransform.sizeDelta = new Vector2(size * 0.72f, size * 0.72f);
                    Color ringColor = fx.Ring.color;
                    ringColor.a = 0.75f * (1f - impact);
                    fx.Ring.color = ringColor;
                    if (fx.RingCore != null)
                    {
                        Color coreColor = fx.RingCore.color;
                        coreColor.a = ringColor.a;
                        fx.RingCore.color = coreColor;
                    }
                }
            }
        }

        /// <summary>
        /// Effect on the cells that were just cleared: the dot swells and fades, a few small bits fly outwards.
        /// oldKinds = Kind array from before the move.
        /// </summary>
        public void PopCleared(bool[] mask, int[] oldKinds)
        {
            if (mask == null || oldKinds == null || !Application.isPlaying) return;
            int total = 0;
            for (int i = 0; i < mask.Length && i < oldKinds.Length; i++)
            {
                if (mask[i] && oldKinds[i] >= 0) total++;
            }
            int bits = total > 14 ? 3 : 5;

            float dot = _pitch * 0.5f;
            for (int i = 0; i < mask.Length && i < oldKinds.Length; i++)
            {
                if (!mask[i] || oldKinds[i] < 0) continue;
                Color col = GameTheme.Dot(oldKinds[i]);

                Image img = NewFx("Pop", Center(i), dot * 1.12f, Color.Lerp(col, Color.white, 0.3f));
                Ghost gh = new Ghost();
                gh.Img = img;
                _ghosts.Add(gh);

                for (int k = 0; k < bits; k++)
                {
                    float angle = (i * 0.9f + k * (2f * Mathf.PI / bits));
                    Particle p = new Particle();
                    p.Start = Center(i);
                    p.Dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    p.Dist = _pitch * (0.5f + 0.35f * (((i * 31 + k * 17) % 100) / 100f));
                    p.Img = NewFx("Bit", p.Start, dot * 0.34f, col);
                    _particles.Add(p);
                }
            }
        }

        /// <summary>Swings the hammer into a cell and sends a bright impact ring across the board.</summary>
        public void PlayHammerImpact(int cell, Sprite hammerSprite)
        {
            if (!Application.isPlaying || _fx == null || cell < 0 || cell >= _grid.Length) return;
            Vector2 end = Center(cell);
            float size = Mathf.Max(22f, _pitch * 0.7f);
            Image hammer = NewFx("HammerSwing", end + new Vector2(_pitch * 0.8f, _pitch * 0.9f), size, Color.white);
            if (hammerSprite != null) hammer.sprite = hammerSprite;
            hammer.preserveAspect = true;
            Image ring = NewFx("HammerImpact", end, _pitch * 0.25f, new Color(1f, 0.78f, 0.28f, 0.75f));
            Image ringCore = NewFx("HammerImpactCore", end, _pitch * 0.18f, Color.white);
            HammerFx fx = new HammerFx();
            fx.Hammer = hammer;
            fx.Ring = ring;
            fx.RingCore = ringCore;
            fx.Start = hammer.rectTransform.anchoredPosition;
            fx.End = end;
            _hammerFx.Add(fx);
        }

        private Image NewFx(string name, Vector2 pos, float size, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.hideFlags = _hf;
            RectTransform r = go.GetComponent<RectTransform>();
            r.SetParent(_fx, false);
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = pos;
            r.sizeDelta = new Vector2(size, size);
            Image img = go.GetComponent<Image>();
            img.sprite = _circle;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        // ------------------------------------------------------------------ input

        public void OnPointerDown(PointerEventData e)
        {
            if (!Interactable || _state == null || _state.IsOver) return;
            Vector2 p;
            if (!ToLocal(e, out p)) return;

            if (TapMode)
            {
                int tapped = CellAt(p, false);
                if (tapped >= 0 && CellTapped != null) CellTapped(tapped);
                return;
            }

            int c = CellAt(p, true);
            if (c < 0 || !_state.IsPlayable(c)) return;
            _path.Clear();
            _path.Add(c);
            _color = _state.Kind[c];
            _closed = false;
            _dragging = true;
            UpdatePath();
        }

        public void OnDrag(PointerEventData e)
        {
            if (!_dragging || _state == null) return;
            Vector2 p;
            if (!ToLocal(e, out p)) return;
            int c = CellAt(p, true);
            if (c < 0) return;

            int last = _path[_path.Count - 1];
            if (c == last) return;

            // going back over the previous dot undoes the last step (also opens a closed loop)
            if (_path.Count >= 2 && c == _path[_path.Count - 2])
            {
                _path.RemoveAt(_path.Count - 1);
                _closed = false;
                UpdatePath();
                return;
            }

            if (_closed) return;
            if (!_state.IsPlayable(c) || _state.Kind[c] != _color || !_state.Adjacent(last, c)) return;

            int idx = _path.IndexOf(c);
            if (idx < 0)
            {
                _path.Add(c);
            }
            else if (_path.Count - idx >= 4)
            {
                _path.Add(c);
                _closed = true;
            }
            else
            {
                return;
            }
            UpdatePath();
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (!_dragging) return;
            _dragging = false;
            int[] cells = _path.ToArray();
            bool loop = _closed;
            ClearPath();
            if (cells.Length >= 2 && PathReleased != null) PathReleased(cells, loop);
        }

        /// <summary>Cancels a path in progress (use when a popup opens).</summary>
        public void CancelInput()
        {
            _dragging = false;
            ClearPath();
        }

        // ------------------------------------------------------------------ path visuals

        private void UpdatePath()
        {
            // restore the dots that were enlarged last time
            for (int k = 0; k < _lit.Count; k++)
            {
                Cell c = _grid[_lit[k]];
                if (c.T >= 1f) c.Rt.localScale = Vector3.one;
            }
            _lit.Clear();

            int segCount = Mathf.Max(0, _path.Count - 1);
            while (_segs.Count < segCount) _segs.Add(NewSegment());
            Color col = GameTheme.Dot(_color);
            for (int s = 0; s < _segs.Count; s++)
            {
                Image img = _segs[s];
                if (s >= segCount)
                {
                    img.gameObject.SetActive(false);
                    continue;
                }
                img.gameObject.SetActive(true);
                Vector2 a = Center(_path[s]);
                Vector2 b = Center(_path[s + 1]);
                Vector2 d = b - a;
                RectTransform r = img.rectTransform;
                r.anchoredPosition = (a + b) * 0.5f;
                r.sizeDelta = new Vector2(d.magnitude + 7f, 7f);
                r.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                img.color = col;
            }

            if (_closed)
            {
                for (int i = 0; i < _grid.Length; i++)
                {
                    if (_state.Kind[i] == _color && _state.Hp[i] == 0) Light(i);
                }
            }
            else
            {
                for (int k = 0; k < _path.Count; k++) Light(_path[k]);
            }
        }

        private void Light(int i)
        {
            Cell c = _grid[i];
            if (c.T >= 1f) c.Rt.localScale = new Vector3(1.22f, 1.22f, 1f);
            _lit.Add(i);
        }

        private Image NewSegment()
        {
            GameObject go = new GameObject("Segment", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.hideFlags = _hf;
            RectTransform r = go.GetComponent<RectTransform>();
            r.SetParent(_lines, false);
            r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
            r.pivot = new Vector2(0.5f, 0.5f);
            Image img = go.GetComponent<Image>();
            img.sprite = _pixel;
            img.raycastTarget = false;
            return img;
        }

        private void ClearPath()
        {
            _path.Clear();
            _closed = false;
            for (int k = 0; k < _lit.Count; k++)
            {
                if (_lit[k] < _grid.Length)
                {
                    Cell c = _grid[_lit[k]];
                    if (c != null && c.T >= 1f) c.Rt.localScale = Vector3.one;
                }
            }
            _lit.Clear();
            for (int s = 0; s < _segs.Count; s++) _segs[s].gameObject.SetActive(false);
        }

        private static void Kill(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Destroy(go);
            else DestroyImmediate(go);
        }
    }
}
