using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Điều khiển màn "Khởi động": thanh tiến độ chạy, chữ phần trăm, 5 chấm màu nhún nhảy.
/// Đặt ở Assets/Scripts/UI/SplashScreenController.cs
/// </summary>
public class SplashScreenController : MonoBehaviour
{
    [SerializeField] private RectTransform progressTrack;
    [SerializeField] private RectTransform progressFill;
    [SerializeField] private TMP_Text statusLabel;
    [SerializeField] private Image[] dots;

    [Header("Cài đặt")]
    [SerializeField] private float loadDuration = 3f;
    [Tooltip("Để trống nếu chưa muốn chuyển cảnh.")]
    [SerializeField] private string nextSceneName = "";
    [Tooltip("Tên màn trong ScreenRouter sẽ chuyển tới khi tải xong. Để trống nếu không dùng.")]
    [SerializeField] private string nextScreenId = "";

    private float _elapsed;

    private void Awake()
    {
        // Nếu quên gán trong Inspector thì tự tìm theo tên con (đúng tên do trình dựng đặt)
        if (progressTrack == null) progressTrack = FindRect("LoadingTrack");
        if (progressFill == null) progressFill = FindRect("LoadingProgress");
        if (statusLabel == null)
        {
            var r = FindRect("StatusLabel");
            if (r != null) statusLabel = r.GetComponent<TMP_Text>();
        }
        if (dots == null || dots.Length == 0)
        {
            var parent = FindRect("LoadingDots");
            if (parent != null) dots = parent.GetComponentsInChildren<Image>(true);
        }

        if (progressTrack == null || progressFill == null || statusLabel == null)
        {
            Debug.LogError("SplashScreenController: thiếu LoadingTrack / LoadingProgress / StatusLabel. " +
                           "Hãy xoá Canvas_Splash rồi chạy lại ĐATN > Dựng màn > Khởi động.", this);
            enabled = false;
        }
    }

    private RectTransform FindRect(string childName)
    {
        foreach (var rt in GetComponentsInChildren<RectTransform>(true))
            if (rt.name == childName) return rt;
        return null;
    }

    private void Update()
    {
        _elapsed += Time.deltaTime;
        float p = Mathf.Clamp01(_elapsed / Mathf.Max(0.01f, loadDuration));

        // Thanh tiến độ: fill neo bên trái, rộng = % của track
        progressFill.SetSizeWithCurrentAnchors(
            RectTransform.Axis.Horizontal, progressTrack.rect.width * p);

        statusLabel.text = $"Đang khởi động tàu… {Mathf.RoundToInt(p * 100f)}%";

        // 5 chấm nhún lần lượt
        for (int i = 0; i < dots.Length; i++)
        {
            float wave = Mathf.Max(0f, Mathf.Sin(Time.time * 6f - i * 0.6f));
            float s = 1f + 0.4f * wave;
            dots[i].rectTransform.localScale = new Vector3(s, s, 1f);
        }

        if (p >= 1f)
        {
            enabled = false;
            if (ScreenRouter.Instance != null && !string.IsNullOrEmpty(nextScreenId))
                ScreenRouter.Instance.Show(nextScreenId);
            else if (!string.IsNullOrEmpty(nextSceneName))
                SceneManager.LoadScene(nextSceneName);
            else
                gameObject.SetActive(false); // reveal the main app canvas already running behind the splash
        }
    }
}
