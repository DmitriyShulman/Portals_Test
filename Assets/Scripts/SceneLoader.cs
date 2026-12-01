using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace App.Presentation.Common
{
    public class SceneLoader : MonoBehaviour
    {
        [SerializeField] private ScriptableRendererData rendererData;
        [SerializeField] private string[] transitionFeatureNames = { "FirstTransition", "SecondTransition" };
        [SerializeField] private float duration = 1f;
        [SerializeField] private bool flipScreenshotVertically;
        [SerializeField] private int firstSceneBuildIndex = 0;
        private const int FallbackFps = 90;

        private static Runner runner;

        private static int selectedIndex;
        private static readonly Stack<int> history = new Stack<int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            selectedIndex = 0;
            history.Clear();
            runner = null;
        }
        
        private void Awake()
        {
            QualitySettings.vSyncCount = 0;

            int refreshRate = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
            Application.targetFrameRate = refreshRate > 0 ? refreshRate : FallbackFps;
        }

        private void Start()
        {
            if (runner != null && runner.IsBusy) return;
            foreach (var f in GetFeatures())
                if (f != null) f.SetActive(false);
        }

        public void SelectTransition(int index)
        {
            selectedIndex = index;
        }

        public void LoadScene(int buildIndex)
        {
            Load(buildIndex, pushToHistory: true);
        }
        
        public void LoadPreviousScene()
        {
            if (history.Count > 0)
            {
                Load(history.Peek(), pushToHistory: false, popOnStart: true);
                return;
            }

            if (SceneManager.GetActiveScene().buildIndex != firstSceneBuildIndex)
                Load(firstSceneBuildIndex, pushToHistory: false);
        }

        public void LoadFirstScene()
        {
            if (SceneManager.GetActiveScene().buildIndex == firstSceneBuildIndex)
                return;

            Load(firstSceneBuildIndex, pushToHistory: false, clearHistory: true);
        }

        private void Load(int buildIndex, bool pushToHistory, bool popOnStart = false, bool clearHistory = false)
        {
            var features = GetFeatures();
            FullScreenPassRendererFeature chosen =
                selectedIndex >= 0 && selectedIndex < features.Count ? features[selectedIndex] : null;

            if (chosen == null || chosen.passMaterial == null)
            {
                ApplyHistory(pushToHistory, popOnStart, clearHistory);
                SceneManager.LoadScene(buildIndex);
                return;
            }
            
            if (runner == null)
            {
                var go = new GameObject("[SceneTransitionRunner]");
                DontDestroyOnLoad(go);
                runner = go.AddComponent<Runner>();
            }

            if (runner.IsBusy) return;

            ApplyHistory(pushToHistory, popOnStart, clearHistory);
            runner.Run(buildIndex, features, chosen, duration, flipScreenshotVertically);
        }

        private static void ApplyHistory(bool push, bool pop, bool clear)
        {
            if (clear)
                history.Clear();
            if (pop && history.Count > 0)
                history.Pop();
            if (push)
                history.Push(SceneManager.GetActiveScene().buildIndex);
        }

        private List<FullScreenPassRendererFeature> GetFeatures()
        {
            var result = new List<FullScreenPassRendererFeature>();
            if (rendererData == null) return result;

            foreach (var featureName in transitionFeatureNames)
            {
                FullScreenPassRendererFeature found = null;
                foreach (var f in rendererData.rendererFeatures)
                {
                    if (f != null && f.name == featureName)
                    {
                        found = f as FullScreenPassRendererFeature;
                        break;
                    }
                }

                result.Add(found);
            }

            return result;
        }

        private class Runner : MonoBehaviour
        {
            private static readonly int FromTexId = Shader.PropertyToID("_FromTex");
            private static readonly int ProgressId = Shader.PropertyToID("_Progress");

            public bool IsBusy { get; private set; }

            public void Run(int buildIndex, List<FullScreenPassRendererFeature> all,
                FullScreenPassRendererFeature chosen, float duration, bool flip)
            {
                if (IsBusy) return;
                StartCoroutine(Routine(buildIndex, all, chosen, duration, flip));
            }

            // Need to replace with UniTask in future
            private IEnumerator Routine(int buildIndex, List<FullScreenPassRendererFeature> all,
                FullScreenPassRendererFeature chosen, float duration, bool flip)
            {
                IsBusy = true;
                var mat = chosen.passMaterial;

                var op = SceneManager.LoadSceneAsync(buildIndex);
                op.allowSceneActivation = false;
                while (op.progress < 0.9f)
                    yield return null;

                yield return new WaitForEndOfFrame();
                var rt = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
                ScreenCapture.CaptureScreenshotIntoRenderTexture(rt);

                if (flip)
                {
                    var flipped = new RenderTexture(rt.descriptor);
                    Graphics.Blit(rt, flipped, new Vector2(1f, -1f), new Vector2(0f, 1f));
                    rt.Release();
                    Destroy(rt);
                    rt = flipped;
                }

                mat.SetTexture(FromTexId, rt);
                mat.SetFloat(ProgressId, 0f);
                
                foreach (var f in all)
                    if (f != null) f.SetActive(f == chosen);

#if UNITY_EDITOR
                UnityEditor.Selection.activeObject = null;
#endif

              
                op.allowSceneActivation = true;
                while (!op.isDone)
                    yield return null;
                yield return null;
                yield return null;
                
                for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
                {
                    mat.SetFloat(ProgressId, t / duration);
                    yield return null;
                }

                mat.SetFloat(ProgressId, 1f);
                mat.SetTexture(FromTexId, null);
                foreach (var f in all)
                    if (f != null) f.SetActive(false);

                rt.Release();
                Destroy(rt);

                IsBusy = false;
            }
        }
    }
}