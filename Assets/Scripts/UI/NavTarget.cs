using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Gắn lên một Button: bấm vào sẽ chuyển tới màn có tên targetScreen.
/// Giá trị đặc biệt "Back" = quay lại màn trước. Để trống = chưa có màn đích (chỉ ghi log).
/// Đặt ở Assets/Scripts/UI/NavTarget.cs
/// </summary>
[RequireComponent(typeof(Button))]
public class NavTarget : MonoBehaviour
{
    [SerializeField] private string targetScreen;

    public string TargetScreen
    {
        get => targetScreen;
        set => targetScreen = value;
    }

    /// <summary>ScreenRouter gọi hàm này lúc khởi động để nối sự kiện bấm.</summary>
    public void Bind(ScreenRouter router)
    {
        GetComponent<Button>().onClick.AddListener(() =>
        {
            if (string.IsNullOrEmpty(targetScreen))
            {
                Debug.Log($"Nút '{name}' chưa có màn đích.");
                return;
            }
            if (targetScreen == "Back") router.Back();
            else router.Show(targetScreen);
        });
    }
}
