#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Phần dùng chung cho các trình dựng màn: lưu prefab, tạo EventSystem, và menu "Dựng cả 4 màn".
/// Đặt ở Assets/Editor/ScreenBuildMenu.cs
/// </summary>
public static class ScreenBuildMenu
{
    [MenuItem("ĐATN/Dựng màn/Dựng cả 4 màn (chỉ lưu prefab)")]
    public static void BuildAll()
    {
        Finish(HomeScreenBuilder.Build(), false);
        Finish(TutorialConnectScreenBuilder.Build(), false);
        Finish(TutorialSquareScreenBuilder.Build(), false);
        Finish(PlanetMapScreenBuilder.Build(), false);
        Debug.Log("ĐATN: đã lưu 4 prefab vào Assets/Prefabs/UI. Kéo từng prefab vào scene để xem.");
    }

    /// <summary>Lưu thành prefab. keepInScene = false thì xoá bản trong scene, chỉ giữ prefab.</summary>
    public static void Finish(GameObject go, bool keepInScene)
    {
        // Gắn tên màn để ScreenRouter nhận biết: "Canvas_Home" -> "Home"
        var sid = go.GetComponent<ScreenId>();
        if (sid == null) sid = go.AddComponent<ScreenId>();
        sid.id = go.name.Replace("Canvas_", "");

        DatnUI.SavePrefab(go, go.name.Replace("Canvas_", "Screen_"));
        if (keepInScene)
        {
            DatnUI.EnsureEventSystem();
            Selection.activeGameObject = go;
        }
        else
        {
            Object.DestroyImmediate(go);
        }
        DatnUI.ReportMissing();
    }
}
#endif
