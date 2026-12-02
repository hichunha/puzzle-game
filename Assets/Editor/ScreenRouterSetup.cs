#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Dựng sẵn ScreenRouter trong scene từ các prefab Assets/Prefabs/UI/Screen_*.prefab.
/// Đặt ở Assets/Editor/ScreenRouterSetup.cs. Menu: ĐATN > Điều hướng > Tạo ScreenRouter trong scene
/// </summary>
public static class ScreenRouterSetup
{
    // Tên màn (khớp với phần sau "Screen_" của tên prefab)
    private static readonly string[] ScreenNames =
        { "Splash", "Home", "TutorialConnect", "TutorialSquare", "PlanetMap" };

    [MenuItem("ĐATN/Điều hướng/Tạo ScreenRouter trong scene")]
    public static void Setup()
    {
        var existing = Object.FindAnyObjectByType<ScreenRouter>();
        if (existing != null)
        {
            Debug.LogWarning("Scene đã có ScreenRouter. Hãy xoá nó trong Hierarchy nếu muốn tạo lại.");
            Selection.activeGameObject = existing.gameObject;
            return;
        }

        var root = new GameObject("ScreenRouter");
        Undo.RegisterCreatedObjectUndo(root, "Tạo ScreenRouter");
        root.AddComponent<ScreenRouter>();

        var missing = new List<string>();
        foreach (var n in ScreenNames)
        {
            var path = $"Assets/Prefabs/UI/Screen_{n}.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) { missing.Add(path); continue; }

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            var sid = inst.GetComponent<ScreenId>();
            if (sid == null) sid = inst.AddComponent<ScreenId>();
            sid.id = n;
        }

        DatnUI.EnsureEventSystem();
        Selection.activeGameObject = root;

        if (missing.Count > 0)
            Debug.LogWarning("Chưa có các prefab sau (hãy dựng màn tương ứng trước):\n- " +
                             string.Join("\n- ", missing));
        else
            Debug.Log("Đã tạo ScreenRouter với đủ 5 màn. Bấm Play để thử.");
    }
}
#endif
