using UnityEngine;

/// <summary>
/// Gắn lên gốc (Canvas) của mỗi màn để ScreenRouter nhận biết màn đó.
/// Đặt ở Assets/Scripts/UI/ScreenId.cs
/// </summary>
public class ScreenId : MonoBehaviour
{
    public string id;
    public string Id => id;
}
