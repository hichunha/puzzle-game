using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Quản lý chuyển màn: mỗi lúc chỉ bật 1 màn, tắt các màn còn lại.
/// Đặt ở Assets/Scripts/UI/ScreenRouter.cs
/// Dùng menu ĐATN > Điều hướng > Tạo ScreenRouter trong scene để dựng sẵn.
/// </summary>
public class ScreenRouter : MonoBehaviour
{
    public static ScreenRouter Instance { get; private set; }

    [Tooltip("Tên màn hiện lên đầu tiên (đúng với ScreenId.id).")]
    [SerializeField] private string startScreen = "Splash";

    private readonly Dictionary<string, GameObject> _screens = new Dictionary<string, GameObject>();
    private readonly Stack<string> _history = new Stack<string>();
    private string _current;

    private void Awake()
    {
        Instance = this;

        // Tìm mọi màn con (kể cả màn đang tắt)
        foreach (var s in GetComponentsInChildren<ScreenId>(true))
            _screens[s.Id] = s.gameObject;

        // Nối mọi nút có NavTarget
        foreach (var t in GetComponentsInChildren<NavTarget>(true))
            t.Bind(this);

        // Tắt hết, Start sẽ bật màn đầu tiên
        foreach (var go in _screens.Values)
            go.SetActive(false);
    }

    private void Start()
    {
        Show(startScreen, false);
    }

    /// <summary>Chuyển tới màn có tên id.</summary>
    public void Show(string id)
    {
        Show(id, true);
    }

    /// <summary>Quay lại màn trước đó.</summary>
    public void Back()
    {
        if (_history.Count == 0) return;
        Show(_history.Pop(), false);
    }

    private void Show(string id, bool pushHistory)
    {
        if (!_screens.TryGetValue(id, out var target))
        {
            Debug.LogWarning($"ScreenRouter: không có màn '{id}'. Các màn đang có: {string.Join(", ", _screens.Keys)}");
            return;
        }

        if (_current != null)
        {
            if (pushHistory) _history.Push(_current);
            _screens[_current].SetActive(false);
        }

        _current = id;
        target.SetActive(true);
    }
}
