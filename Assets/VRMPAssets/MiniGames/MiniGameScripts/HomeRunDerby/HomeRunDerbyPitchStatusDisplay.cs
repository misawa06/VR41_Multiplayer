using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace XRMultiplayer.MiniGames
{
    /// <summary>打者とコース選択役の各画面に投球状況と打球結果を表示します。</summary>
    public class HomeRunDerbyPitchStatusDisplay : MonoBehaviour
    {
        public static HomeRunDerbyPitchStatusDisplay Instance { get; private set; }

        [SerializeField] TMP_FontAsset japaneseFont;
        [SerializeField, Min(0.1f)] float distanceFromCamera = 1.35f;
        [SerializeField] Vector2 displayOffset = new(0f, -0.32f);

        CanvasGroup canvasGroup;
        TMP_Text headingText;
        TMP_Text valueText;
        Coroutine hideRoutine;
        string pendingHeading;
        string pendingValue;
        float pendingDuration;
        bool pendingShow;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            if (canvasGroup != null)
                Destroy(canvasGroup.gameObject);
        }

        void Update()
        {
            if (canvasGroup == null && Camera.main != null)
                CreateDisplay();
            if (pendingShow && canvasGroup != null)
                DisplayPending();
        }

        public static void ShowPlay()
        {
            Instance?.Show("投球開始", "プレイ！", 4.5f);
        }

        public static void ShowResult(string result, float distance)
        {
            if (Instance == null)
                return;

            string value = result == "飛距離" ? $"{distance:F1} m" : result;
            Instance.Show("投球結果", value, 6f);
        }

        void Show(string heading, string value, float duration)
        {
            pendingHeading = heading;
            pendingValue = value;
            pendingDuration = duration;
            pendingShow = true;
            if (canvasGroup == null)
                CreateDisplay();
            if (canvasGroup == null)
                return;

            DisplayPending();
        }

        void DisplayPending()
        {
            pendingShow = false;
            headingText.text = pendingHeading;
            valueText.text = pendingValue;
            canvasGroup.gameObject.SetActive(true);
            canvasGroup.alpha = 1f;
            if (hideRoutine != null)
                StopCoroutine(hideRoutine);
            hideRoutine = StartCoroutine(HideAfter(pendingDuration));
        }

        void CreateDisplay()
        {
            Camera camera = Camera.main;
            if (camera == null || canvasGroup != null)
                return;

            GameObject panel = new("Home Run Derby Pitch Status", typeof(RectTransform), typeof(Canvas));
            panel.transform.SetParent(camera.transform, false);
            panel.transform.localPosition = new Vector3(displayOffset.x, displayOffset.y, distanceFromCamera);
            panel.transform.localRotation = Quaternion.identity;
            panel.transform.localScale = Vector3.one * 0.001f;

            Canvas canvas = panel.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = camera;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 50;

            RectTransform panelRect = panel.GetComponent<RectTransform>();
            panelRect.sizeDelta = new Vector2(960f, 280f);
            Image background = panel.AddComponent<Image>();
            background.color = new Color(0.035f, 0.07f, 0.13f, 0.94f);
            background.raycastTarget = false;

            canvasGroup = panel.AddComponent<CanvasGroup>();
            canvasGroup.alpha = 0f;
            CreateText(panel.transform, "Heading", new Vector2(0f, 68f), new Vector2(900f, 64f), 36f, out headingText);
            CreateText(panel.transform, "Value", new Vector2(0f, -38f), new Vector2(900f, 140f), 76f, out valueText);
            panel.SetActive(false);
        }

        void CreateText(Transform parent, string objectName, Vector2 position, Vector2 size, float fontSize, out TMP_Text text)
        {
            GameObject textObject = new(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;

            text = textObject.GetComponent<TextMeshProUGUI>();
            text.font = japaneseFont;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
        }

        IEnumerator HideAfter(float duration)
        {
            yield return new WaitForSeconds(duration);
            float elapsed = 0f;
            while (elapsed < 0.35f)
            {
                elapsed += Time.deltaTime;
                canvasGroup.alpha = 1f - Mathf.Clamp01(elapsed / 0.35f);
                yield return null;
            }

            canvasGroup.alpha = 0f;
            canvasGroup.gameObject.SetActive(false);
            hideRoutine = null;
        }
    }
}
